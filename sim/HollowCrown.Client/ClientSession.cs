using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>Where a <see cref="ClientSession"/> stands with the server.</summary>
    public enum ClientState
    {
        /// <summary>Waiting for the transport to connect.</summary>
        Connecting,
        /// <summary>Connected; the hello is sent and the answer not yet in.</summary>
        Greeting,
        /// <summary>The seat is ours and the match not made yet: its players choose whom they play (<see cref="ClientSession.Choosing"/>).</summary>
        Choosing,
        /// <summary>Welcomed: the seat and its Claimant are ours, snapshots arrive, inputs go out.</summary>
        Joined,
        /// <summary>The server said no (<see cref="ClientSession.Refusal"/> says why) and hung up.</summary>
        Refused,
        /// <summary>The connection ended for any other reason.</summary>
        Disconnected,
    }

    /// <summary>Why a try to connect came to nothing before a server could answer.</summary>
    public enum ConnectTrouble
    {
        None,
        /// <summary>The server's name has no address: mistyped, or there is no network to ask.</summary>
        NoAddress,
        /// <summary>The computer gives the game no way onto the network.</summary>
        NoSocket,
    }

    /// <summary>What a session has received and sent.</summary>
    public struct ClientStats
    {
        public long BytesReceived;
        public long BytesSent;
        public int FullSnapshots;
        public int Deltas;
        /// <summary>Snapshots that could not be kept: late or repeated (packets reorder), or their baseline is gone.</summary>
        public int SnapshotsDropped;
        /// <summary>Messages that were malformed or came where they made no sense.</summary>
        public int Refused;
        /// <summary>Input messages sent (unreliable: some are lost, and the next one carries what they did).</summary>
        public int InputsSent;
        /// <summary>Input frames made: one per message that carried new commands.</summary>
        public int Frames;
        /// <summary>Times it came back to its seat after the connection ended.</summary>
        public int Reconnects;
        /// <summary>
        /// Frames given up on coming back: the server never took them, and the seat played on past them (another
        /// session held it with the token meanwhile).
        /// </summary>
        public int FramesLost;
    }

    /// <summary>
    /// The client end of one match (docs/BLUEPRINT.md §3), the same for the Unity client and headless bot clients:
    /// says hello once connected, takes the welcome, keeps every snapshot it is sent (full ones and deltas against its
    /// own copies), and sends one input message per frame or tick, unreliably: the newest snapshot tick it has (the
    /// baseline of the server's next delta) and every input frame the server has not yet acknowledged, so a lost
    /// message is made good by the next and nothing waits for a resend. A frame is the commands queued between two
    /// messages; snapshots say which frame the server took last, and those frames are let go.
    /// Single-threaded and allocation-free after construction; never throws on bytes from the network.
    /// </summary>
    public sealed class ClientSession
    {
        private readonly WireContent _wire;
        private readonly IClientTransport _transport;
        private readonly byte[] _buffer = new byte[Math.Max(ClientInput.MaxBytes, Hello.MaxBytes)];
        private readonly BitWriter _writer;
        private readonly BitReader _reader = new BitReader(Array.Empty<byte>(), 0);
        private readonly ClientInput _input = new ClientInput();
        private readonly Welcome _welcome = new Welcome();
        private readonly Refusal _refusal = new Refusal();
        private readonly Choice _choice = new Choice();
        private readonly SeatWish _wish = new SeatWish();
        private ClientStats _stats;

        /// <summary>Frames sent but not yet acknowledged, oldest first, in a ring: about 2 s of frames.</summary>
        public const int MaxPendingFrames = 64;
        private readonly Command[][] _pending = new Command[MaxPendingFrames][];
        private readonly int[] _pendingLength = new int[MaxPendingFrames];
        private int _pendingFirst, _pendingCount;
        /// <summary>The frame being filled: commands queued since the last message.</summary>
        private readonly Command[] _open = new Command[ClientInput.MaxCommandsPerFrame];
        private int _openCount;

        /// <summary>
        /// A session for one seat. <paramref name="token"/> is the seat's token from an earlier session's welcome, to
        /// take the seat back (after a crash or a restart, <see cref="SeatMemory"/>); 0 for a first join. If the seat
        /// turns out not to be that token's, it was another match's: it is forgotten, and the session ends as one
        /// nobody answered, to <see cref="Retry"/> as new.
        /// </summary>
        /// <param name="id">Says which session this is to the server (see <see cref="Id"/>); 0 draws a random one.</param>
        public ClientSession(WireContent wire, IClientTransport transport, TeamId team, int pick, ulong token = 0, uint id = 0)
        {
            _wire = wire ?? throw new ArgumentNullException(nameof(wire));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            if (pick < 0) throw new ArgumentOutOfRangeException(nameof(pick));
            Team = team;
            Pick = pick;
            Token = token;
            Id = id != 0 ? id : NewId();
            _writer = new BitWriter(_buffer);
            for (int i = 0; i < MaxPendingFrames; i++) _pending[i] = new Command[ClientInput.MaxCommandsPerFrame];
        }

        public ClientState State { get; private set; } = ClientState.Connecting;
        /// <summary>The seat asked for, and from the server's first word about it, the seat given.</summary>
        public TeamId Team { get; private set; }
        public int Pick { get; private set; }
        /// <summary>The private match to join, a <see cref="RoomCode"/>; 0 opens one, whose number it then is. Always 0 with a server of one match.</summary>
        public uint Room { get; set; }
        /// <summary>Who shall play the seats left over in a match this opens.</summary>
        public BotTier Bots { get; set; } = BotTier.Medium;
        /// <summary>One this opens is for practice, against dummies.</summary>
        public bool Practice { get; set; }
        /// <summary>What the player is called, for the others; "" for none.</summary>
        public string Name { get; set; } = "";
        /// <summary>What everybody is called, as the server last said.</summary>
        public SeatNames Names { get; } = new SeatNames();
        /// <summary>The Claimant this client plays, once joined.</summary>
        public UnitId Claimant { get; private set; }
        /// <summary>The seat's token: given in the welcome, and what takes the seat back after a drop. 0 until then for a first join.</summary>
        public ulong Token { get; private set; }
        /// <summary>This session's id in its hellos, so that coming back it learns whether the seat's frames are its own.</summary>
        public uint Id { get; }
        /// <summary>The server's tick when it welcomed us.</summary>
        public uint JoinedAtTick { get; private set; }
        public RefusalReason Refusal { get; private set; }
        /// <summary>It was welcomed at least once: the seat in <see cref="Token"/> is this match's.</summary>
        public bool HasJoined { get; private set; }
        /// <summary>A try to connect ended without an answer, and no welcome has come yet.</summary>
        public bool Unanswered { get; private set; }
        /// <summary>What was in the way of the last try to connect, before any server was asked.</summary>
        public ConnectTrouble Trouble { get; private set; }
        /// <summary>It has had a place among those who choose.</summary>
        public bool HasChosen => ChoosingVersion > 0;
        /// <summary>The newest snapshot says the match has ended, or the server has told how it went.</summary>
        public bool IsOver => Result != MatchResult.Ongoing;
        public MatchResult Result => Report?.Result ?? Latest?.Result ?? MatchResult.Ongoing;
        public ClientStats Stats => _stats;
        /// <summary>What felled the player's Claimant the last time it fell; null before, and after a new connection until it falls again.</summary>
        public DeathRecap? Recap { get; private set; }
        /// <summary>What everybody did, which the server tells when the match is over; null before.</summary>
        public MatchReport? Report { get; private set; }
        /// <summary>The match's replay file, which the server sends when it is over; null before, and from a server that records nothing.</summary>
        public byte[]? Recording { get; private set; }
        /// <summary>Who sits where and has chosen whom, as the server last said, while <see cref="State"/> is <see cref="ClientState.Choosing"/>.</summary>
        public Choosing Choosing { get; } = new Choosing();
        /// <summary>Counts the server's words about it, so that a page need not look again at what it has shown.</summary>
        public int ChoosingVersion { get; private set; }
        public WireContent Wire => _wire;

        /// <summary>Every snapshot kept, for interpolation between the last two and for decoding deltas.</summary>
        public SnapshotHistory History { get; } = new SnapshotHistory();
        /// <summary>The newest snapshot, or null before the first.</summary>
        public Snapshot? Latest { get; private set; }
        /// <summary>The newest snapshot's tick, or 0 before the first: what the next input acknowledges.</summary>
        public uint LatestTick => Latest == null ? 0 : Latest.Tick;
        /// <summary>The sequence of the last input frame made (frames are numbered from 1).</summary>
        public ushort Sequence { get; private set; }
        /// <summary>The last frame the server says it took.</summary>
        public ushort AcknowledgedFrame { get; private set; }
        /// <summary>Frames sent and not yet acknowledged: each goes again in every message.</summary>
        public int Unacknowledged => _pendingCount;
        /// <summary>Commands waiting for the next message.</summary>
        public int Queued => _openCount;
        /// <summary>The commands of the last frame made, while it waits for its acknowledgement; empty after.</summary>
        public ReadOnlySpan<Command> LastFrame
        {
            get
            {
                if (_pendingCount == 0) return default;
                int slot = (_pendingFirst + _pendingCount - 1) % MaxPendingFrames;
                return new ReadOnlySpan<Command>(_pending[slot], 0, _pendingLength[slot]);
            }
        }

        // ---------------- Transport events ----------------

        /// <summary>The transport connected: asks for the seat.</summary>
        public void OnConnected()
        {
            if (State != ClientState.Connecting) return;
            Trouble = ConnectTrouble.None;
            var hello = new Hello { Fingerprint = _wire.Fingerprint, Team = Team, Pick = Pick, Token = Token, Session = Id, Room = Room, Bots = Bots, Practice = Practice, Name = Name };
            _writer.Reset();
            hello.Write(_writer);
            Send(reliable: true);
            State = ClientState.Greeting;
        }

        /// <summary>This try to connect came to nothing: no server was asked. It ends as one nobody answered, to be tried again.</summary>
        public void OnFailed(ConnectTrouble trouble)
        {
            if (State != ClientState.Connecting) return;
            Trouble = trouble;
            State = ClientState.Disconnected;
            if (!HasJoined) Unanswered = true;
        }

        /// <summary>
        /// The connection ended. <paramref name="data"/> is the server's last message, if any: a refusal says why it
        /// turned us away.
        /// </summary>
        public void OnDisconnected(byte[]? data, int count)
        {
            if (State == ClientState.Refused || State == ClientState.Disconnected) return;
            if (data != null && count > 0 && count <= data.Length && data[0] == (byte)MessageType.Refusal)
            {
                _reader.Reset(data, count);
                if (_refusal.TryRead(_reader))
                {
                    if (_refusal.Reason == RefusalReason.SeatTaken && Token != 0 && !HasJoined)
                    {
                        Token = 0;
                        State = ClientState.Disconnected;
                        return;
                    }
                    if ((_refusal.Reason == RefusalReason.ServerFull || _refusal.Reason == RefusalReason.TooMany) && (HasJoined || HasChosen))
                    {
                        State = ClientState.Disconnected; // a place is ours, and there will be room again
                        return;
                    }
                    Refusal = _refusal.Reason;
                    State = ClientState.Refused;
                    return;
                }
                _stats.Refused++;
            }
            bool chose = State == ClientState.Choosing;
            State = ClientState.Disconnected;
            if (!HasJoined && !chose) Unanswered = true;
        }

        /// <summary>A message from the server: the welcome, a refusal, a snapshot, or the recording. Never throws on bad bytes.</summary>
        public void OnReceived(byte[] data, int count)
        {
            if (data == null || count < 1 || count > data.Length)
            {
                _stats.Refused++;
                return;
            }
            _stats.BytesReceived += count;
            var type = (MessageType)data[0];
            bool waits = State == ClientState.Greeting || State == ClientState.Choosing;
            if (waits && type == MessageType.Welcome) TakeWelcome(data, count);
            else if (waits && type == MessageType.Choosing) TakeChoosing(data, count);
            else if (waits && type == MessageType.Refusal) OnDisconnected(data, count);
            else if ((waits || State == ClientState.Joined) && type == MessageType.SeatNames) TakeNames(data, count);
            else if (State == ClientState.Joined && (type == MessageType.Snapshot || type == MessageType.Delta)) TakeSnapshot(data, count, type);
            else if (State == ClientState.Joined && type == MessageType.DeathRecap) TakeRecap(data, count);
            else if (State == ClientState.Joined && type == MessageType.MatchReport) TakeReport(data, count);
            else if (State == ClientState.Joined && Recording == null && Net.Recording.Unpack(data, count) is byte[] file) Recording = file;
            else _stats.Refused++;
        }

        private void TakeNames(byte[] data, int count)
        {
            _reader.Reset(data, count);
            if (!Names.TryRead(_reader)) _stats.Refused++;
        }

        private void TakeRecap(byte[] data, int count)
        {
            _reader.Reset(data, count);
            DeathRecap? recap = DeathRecap.TryRead(_reader, _wire);
            if (recap == null) _stats.Refused++;
            else Recap = recap;
        }

        private void TakeReport(byte[] data, int count)
        {
            _reader.Reset(data, count);
            MatchReport? report = MatchReport.TryRead(_reader, _wire);
            if (report == null) _stats.Refused++;
            else Report = report;
        }

        private void TakeChoosing(byte[] data, int count)
        {
            _reader.Reset(data, count);
            if (!Choosing.TryRead(_reader, _wire))
            {
                _stats.Refused++;
                return;
            }
            (Room, Team, Pick) = (Choosing.Room, Choosing.Team, Choosing.Pick);
            ChoosingVersion++;
            Unanswered = false;
            if (State == ClientState.Choosing) return;
            State = ClientState.Choosing;
            // Back after a drop: the server has let go of the choice with the seat.
            if (_choice.Claimant != 0) Choose(_choice.Claimant, false);
        }

        /// <summary>
        /// Says whom this client wants to play, by wire archetype, and whether that is its last word. What came of it is
        /// in <see cref="Choosing"/> once the server answers: somebody may have been quicker. False when it is no time to choose.
        /// </summary>
        public bool Choose(int claimant, bool ready)
        {
            if (State != ClientState.Choosing || claimant <= 0 || claimant >= _wire.ArchetypeCount) return false;
            (_choice.Claimant, _choice.Ready) = (claimant, ready);
            _writer.Reset();
            _choice.Write(_writer);
            Send(reliable: true);
            return true;
        }

        /// <summary>
        /// Asks for another seat, on either side; <see cref="Team"/> and <see cref="Pick"/> say it once the server has given
        /// it, and stay if somebody has it. False when it is no time to choose.
        /// </summary>
        public bool Move(TeamId team, int pick)
        {
            if (State != ClientState.Choosing || pick < 0 || pick >= Choosing.TeamSize) return false;
            (_wish.Team, _wish.Pick) = (team, pick);
            _writer.Reset();
            _wish.Write(_writer);
            Send(reliable: true);
            return true;
        }

        private void TakeWelcome(byte[] data, int count)
        {
            _reader.Reset(data, count);
            // Only a private match gives another seat than the one asked for.
            if (!_welcome.TryRead(_reader) || Room == 0 && (_welcome.Team != Team || _welcome.Pick != Pick))
            {
                _stats.Refused++;
                return;
            }
            (Team, Pick, Claimant) = (_welcome.Team, _welcome.Pick, _welcome.Claimant);
            JoinedAtTick = _welcome.Tick;
            Token = _welcome.Token;
            HasJoined = true;
            Unanswered = false;
            Rebase(_welcome.LastFrame, _welcome.Resumes);
            State = ClientState.Joined;
        }

        /// <summary>
        /// The welcome names the seat's last frame applied. If the seat's frames are ours (a reconnect), ours up to
        /// it are done and the rest go again as before. If not (a first welcome, with nothing pending, or another
        /// session with the token played the seat meanwhile: its frame numbers say nothing about ours), what is
        /// pending is given up and the numbering goes on after the seat's last.
        /// </summary>
        private void Rebase(ushort last, bool resumes)
        {
            if (resumes)
            {
                Acknowledge(last);
                return;
            }
            _stats.FramesLost += _pendingCount;
            _pendingFirst = _pendingCount = 0;
            AcknowledgedFrame = Sequence = last;
        }

        private static uint NewId()
        {
            var bytes = new byte[4];
            uint id;
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create())
                do
                {
                    random.GetBytes(bytes);
                    id = BitConverter.ToUInt32(bytes, 0);
                } while (id == 0);
            return id;
        }

        /// <summary>
        /// After the connection ended (not after a refusal: that seat is not ours to take), starts over with the
        /// seat's token: the hello goes once the transport connects again. Pending frames and queued commands are
        /// kept; the welcome says which of them the server already has. False if there is nothing to come back to.
        /// </summary>
        public bool Reconnect()
        {
            if (State != ClientState.Disconnected || Token == 0) return false;
            State = ClientState.Connecting;
            _stats.Reconnects++;
            return true;
        }

        /// <summary>
        /// After a try that never got a welcome (no server there yet), starts over as new: the hello goes once the
        /// transport connects. False in any other state; a session that had a seat comes back with <see cref="Reconnect"/>.
        /// </summary>
        public bool Retry()
        {
            if (State != ClientState.Disconnected || Token != 0) return false;
            State = ClientState.Connecting;
            return true;
        }

        private void TakeSnapshot(byte[] data, int count, MessageType type)
        {
            if (!History.TryReceive(data, count, _wire, out Snapshot? snapshot))
            {
                _stats.SnapshotsDropped++;
                return;
            }
            if (type == MessageType.Delta) _stats.Deltas++;
            else _stats.FullSnapshots++;
            // The history may keep one older than the newest (it fills an empty slot); only a newer tick moves the
            // acknowledgement.
            if (Latest == null || snapshot!.Tick > Latest.Tick) Latest = snapshot;
            Acknowledge(snapshot!.InputAck);
        }

        /// <summary>Lets go of every pending frame up to <paramref name="frame"/>; an older acknowledgement changes nothing.</summary>
        private void Acknowledge(ushort frame)
        {
            int ahead = (ushort)(frame - AcknowledgedFrame);
            // Old (behind wraps to a large number) or naming a frame never sent: either way past what is pending.
            if (ahead == 0 || ahead > _pendingCount) return;
            AcknowledgedFrame = frame;
            _pendingFirst = (_pendingFirst + ahead) % MaxPendingFrames;
            _pendingCount -= ahead;
        }

        // ---------------- Inputs ----------------

        /// <summary>
        /// Queues a command for the next message. Its unit is ignored (the server reads every command as an order for
        /// our Claimant). False if it has no wire form or the frame already holds
        /// <see cref="ClientInput.MaxCommandsPerFrame"/>.
        /// </summary>
        public bool Queue(in Command command)
        {
            if (command.Type == CommandType.None || command.Type > CommandType.Last) return false;
            if ((command.Type == CommandType.Buy || command.Type == CommandType.Sell || command.Type == CommandType.LevelUp || command.Type == CommandType.Choose || command.Type == CommandType.Serve || command.Type == CommandType.Practise) && command.Slot < 0)
                return false;
            if (_openCount == _open.Length) return false;
            _open[_openCount++] = command;
            return true;
        }

        /// <summary>
        /// The commands this session holds that the server has not applied, given how many of its frames the server
        /// says it applied: those in the frames made after the first <paramref name="applied"/> (still pending, since
        /// frames are applied in order and an acknowledged one was applied) and those queued for the next frame. -1 if
        /// the count does not fit: more frames unapplied than are pending, or more applied than were made.
        /// </summary>
        public int CommandsNotApplied(int applied)
        {
            int unapplied = _stats.Frames - _stats.FramesLost - applied;
            if (unapplied < 0 || unapplied > _pendingCount) return -1;
            int commands = _openCount;
            for (int f = _pendingCount - unapplied; f < _pendingCount; f++) commands += _pendingLength[(_pendingFirst + f) % MaxPendingFrames];
            return commands;
        }

        /// <summary>
        /// Sends the acknowledgement and every frame not yet acknowledged, the queued commands as a new frame among
        /// them, unreliably; once a frame or tick. Does nothing until joined. False if nothing was sent. If the server
        /// has acknowledged nothing for <see cref="MaxPendingFrames"/> frames, queued commands wait.
        /// </summary>
        public bool SendInput()
        {
            if (State != ClientState.Joined) return false;
            if (_openCount > 0 && _pendingCount < MaxPendingFrames)
            {
                int slot = (_pendingFirst + _pendingCount) % MaxPendingFrames;
                Array.Copy(_open, _pending[slot], _openCount);
                _pendingLength[slot] = _openCount;
                _pendingCount++;
                _openCount = 0;
                Sequence++;
                _stats.Frames++;
            }
            _input.Clear();
            _input.AckedSnapshotTick = LatestTick;
            // The oldest first: the server can take a frame only after the one before it.
            int frames = 0;
            for (; frames < _pendingCount; frames++)
            {
                int slot = (_pendingFirst + frames) % MaxPendingFrames;
                if (frames == ClientInput.MaxFrames || _input.Count + _pendingLength[slot] > ClientInput.MaxCommands) break;
                _input.BeginFrame();
                for (int i = 0; i < _pendingLength[slot]; i++) _input.TryAdd(in _pending[slot][i]);
            }
            _input.Sequence = (ushort)(AcknowledgedFrame + frames);
            _writer.Reset();
            _input.Write(_writer);
            Send(reliable: false);
            _stats.InputsSent++;
            return true;
        }

        private void Send(bool reliable)
        {
            _stats.BytesSent += _writer.ByteCount;
            _transport.Send(_buffer, _writer.ByteCount, reliable);
        }
    }
}
