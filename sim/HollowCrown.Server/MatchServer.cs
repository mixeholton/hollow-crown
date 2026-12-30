using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Server
{
    /// <summary>What the server has sent to and taken from one connection.</summary>
    public struct PeerStats
    {
        public long BytesSent;
        /// <summary>Bytes of every message the connection sent us, good or not (payload: no transport headers).</summary>
        public long BytesReceived;
        public int FullSnapshots;
        public int Deltas;
        /// <summary>Snapshots that went over the reliable channel: full ones, and deltas too big for one datagram.</summary>
        public int Reliable;
        /// <summary>Input messages read (each a snapshot acknowledgement and the frames not yet acknowledged).</summary>
        public int InputsAccepted;
        /// <summary>Input messages that were malformed, skipped a frame, or arrived before the welcome.</summary>
        public int InputsRefused;
        /// <summary>Input frames applied: every command the client issued, once, in order.</summary>
        public int FramesApplied;
        /// <summary>Frames that came again (a resend until acknowledged), skipped.</summary>
        public int FramesRepeated;
        /// <summary>Frames left for a later tick because this tick's command allowance was spent (they come again).</summary>
        public int FramesDeferred;
        /// <summary>Commands lost to a full command queue.</summary>
        public int CommandsDropped;

        /// <summary>Both counts together: a seat's over every connection that held it.</summary>
        public static PeerStats operator +(PeerStats a, PeerStats b) => new PeerStats
        {
            BytesSent = a.BytesSent + b.BytesSent,
            BytesReceived = a.BytesReceived + b.BytesReceived,
            FullSnapshots = a.FullSnapshots + b.FullSnapshots,
            Deltas = a.Deltas + b.Deltas,
            Reliable = a.Reliable + b.Reliable,
            InputsAccepted = a.InputsAccepted + b.InputsAccepted,
            InputsRefused = a.InputsRefused + b.InputsRefused,
            FramesApplied = a.FramesApplied + b.FramesApplied,
            FramesRepeated = a.FramesRepeated + b.FramesRepeated,
            FramesDeferred = a.FramesDeferred + b.FramesDeferred,
            CommandsDropped = a.CommandsDropped + b.CommandsDropped,
        };
    }

    /// <summary>
    /// One match, server-authoritative (docs/BLUEPRINT.md §3). Clients say hello and get a seat; their input frames
    /// become orders for the Claimant they own, each once and in order (a message names no unit, so it can steer no other), bots play
    /// the seats nobody holds, the match steps (recorded, so it can be replayed exactly), and every seated client gets
    /// its team's snapshot: a delta against the newest one it acknowledged, else a full one now and then until it
    /// does. Deltas go over the unreliable channel; full snapshots, deltas too big for one datagram, and the last tick's go reliable.
    /// Single-threaded: the host polls the transport, then calls <see cref="Tick"/>, 30 times a second.
    /// </summary>
    public sealed class MatchServer : IServerEvents
    {
        private sealed class Peer
        {
            public int Id;
            public bool Seated;
            public TeamId Team;
            public int Pick;
            public UnitId Claimant;
            public int Seat;
            public long JoinedAt;
            public uint Acked;
            public long LastFullTick = -1_000_000; // long ago: the first snapshot goes at once
            public int CommandsThisTick;
            public PeerStats Stats;
        }

        /// <summary>Plays a seat's bot only while nobody is connected to that seat.</summary>
        private sealed class SeatBot : IBot
        {
            private readonly IBot _inner;
            public SeatBot(IBot inner) => _inner = inner;
            public bool Held;
            public UnitId Unit => _inner.Unit;
            public int ReactionTicks => _inner.ReactionTicks;
            public void Think(BotContext context)
            {
                if (!Held) _inner.Think(context);
            }
        }

        private readonly MatchSession _session;
        private readonly ServerOptions _options;
        private readonly IServerTransport _transport;
        private readonly WireContent _wire;
        private readonly ReplayRecorder? _recorder;
        private readonly BotDriver? _driver;
        private readonly SeatBot[]? _bots;
        private readonly List<Peer> _peers = new List<Peer>();
        private readonly Peer?[] _seats;
        // Per seat, kept across connections: the token that takes it back (0 until first claimed), the last input frame
        // applied (frames are numbered from 1, and go on across reconnects), and the tick its client dropped (−1: none
        // waiting; its bot is quiet until the grace passes).
        private readonly ulong[] _tokens;
        private readonly ushort[] _lastFrame;
        private readonly long[] _awaySince;
        private readonly PeerStats[] _pastStats; // of the connections that held each seat before
        private readonly uint[] _frameSession; // the client session whose frames each seat holds
        // Bytes each way this second, per seat, and whether a client held the seat at any point of it.
        private readonly int[] _secondDown, _secondUp;
        private readonly bool[] _heldThisSecond;
        private readonly Bandwidth[] _bandwidth;
        private readonly SnapshotHistory _team1 = new SnapshotHistory();
        private readonly SnapshotHistory _team2 = new SnapshotHistory();
        private readonly byte[] _buffer = new byte[64 * 1024];
        private readonly BitWriter _writer;
        private readonly BitReader _reader = new BitReader(Array.Empty<byte>(), 0);
        private readonly ClientInput _input = new ClientInput();
        private readonly Hello _hello = new Hello();
        private readonly Welcome _welcome = new Welcome();
        private readonly Refusal _refusal = new Refusal();
        private readonly DeathRecap _recap = new DeathRecap();
        private readonly SeatNames _names;
        private bool _named;

        public MatchServer(GameContent content, MatchConfig config, IServerTransport transport, ServerOptions? options = null)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (config == null) throw new ArgumentNullException(nameof(config));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _options = options ?? new ServerOptions();
            if (_options.FullSnapshotEveryTicks < 1) throw new ArgumentOutOfRangeException(nameof(options), "FullSnapshotEveryTicks");
            _session = _options.Practice ? PracticeGround.Create(content, config) : _options.Fight ? MatchFactory.Create(content, config, new TeamFight(content)) : MatchFactory.Create(content, config);
            _wire = new WireContent(content);
            _writer = new BitWriter(_buffer);
            TeamSize = _session.Team1.Count;
            _names = new SeatNames(TeamSize);
            if (_options.ReconnectGraceTicks < 0) throw new ArgumentOutOfRangeException(nameof(options), "ReconnectGraceTicks");
            if (_options.WaitForPlayers < 0 || _options.WaitForPlayers > 2 * TeamSize) throw new ArgumentOutOfRangeException(nameof(options), "WaitForPlayers");
            _seats = new Peer?[2 * TeamSize];
            _tokens = new ulong[2 * TeamSize];
            _lastFrame = new ushort[2 * TeamSize];
            _awaySince = new long[2 * TeamSize];
            _pastStats = new PeerStats[2 * TeamSize];
            _frameSession = new uint[2 * TeamSize];
            _secondDown = new int[2 * TeamSize];
            _secondUp = new int[2 * TeamSize];
            _heldThisSecond = new bool[2 * TeamSize];
            _bandwidth = new Bandwidth[2 * TeamSize];
            for (int i = 0; i < _bandwidth.Length; i++) _bandwidth[i] = new Bandwidth();
            for (int i = 0; i < _awaySince.Length; i++) _awaySince[i] = -1;
            if (_options.RecordReplay && !_options.Fight && !_options.Practice) _recorder = new ReplayRecorder(_session, content, config, "server");
            if (_options.Bots != null && !_options.Practice)
            {
                IBot[] inner = BotMatch.Seat(_session, content, config, _options.Bots);
                _bots = new SeatBot[inner.Length];
                for (int i = 0; i < inner.Length; i++) _bots[i] = new SeatBot(inner[i]);
                _driver = new BotDriver(_session.World, _bots);
            }
        }

        /// <summary>The bots' driver (null without bots): its team brains know which Claimants a person holds.</summary>
        public BotDriver? Driver => _driver;

        public World World => _session.World;
        public MatchSession Session => _session;
        public WireContent Wire => _wire;
        public int TeamSize { get; }
        public bool IsOver => World.IsOver;
        /// <summary>Clients in seats now.</summary>
        public int Players { get; private set; }
        /// <summary>The match has not begun: fewer clients than <see cref="ServerOptions.WaitForPlayers"/> hold seats.</summary>
        public bool IsWaiting => World.Tick == 0 && Players < _options.WaitForPlayers;
        /// <summary>Orders the server gave itself, in the recording beside the clients' and bots': a stop for each client that dropped.</summary>
        public int OwnCommands { get; private set; }
        /// <summary>Messages from connections that were malformed or made no sense where they came (counted, then dropped).</summary>
        public int Refused { get; private set; }

        /// <summary>The connected client in a seat, or −1.</summary>
        public int PeerAt(TeamId team, int pick)
        {
            Peer? p = _seats[Seat(team, pick)];
            return p == null ? -1 : p.Id;
        }

        /// <summary>Nobody has a claim to the seat: whoever comes new may have it, in the bot's place.</summary>
        public bool IsOpen(TeamId team, int pick)
        {
            int seat = Seat(team, pick);
            return _tokens[seat] == 0 || IsLeft(seat);
        }

        /// <summary>Whether this is the token of whoever has a claim to the seat.</summary>
        internal bool IsHeldBy(ulong token, TeamId team, int pick) => token != 0 && _tokens[Seat(team, pick)] == token;

        /// <summary>The tick the client holding a seat now was welcomed at, or −1 if nobody holds it.</summary>
        public long JoinedAt(TeamId team, int pick)
        {
            Peer? p = _seats[Seat(team, pick)];
            return p == null ? -1 : p.JoinedAt;
        }

        /// <summary>True while a seat's client is gone and the seat waits for it (its Claimant idle, its bot quiet).</summary>
        public bool IsAwaited(TeamId team, int pick) => _awaySince[Seat(team, pick)] >= 0;

        /// <summary>
        /// A seat's bytes per second each way, over every whole second of match time a client held it (part of a
        /// second counts as one, so a client that comes and goes is not flattered by its absent seconds).
        /// </summary>
        public BandwidthStats SeatBandwidth(TeamId team, int pick) => _bandwidth[Seat(team, pick)].Stats;

        /// <summary>A seat's counts over every connection that has held it: frames go on across reconnects, so do these.</summary>
        public PeerStats SeatStats(TeamId team, int pick)
        {
            int seat = Seat(team, pick);
            Peer? p = _seats[seat];
            return p == null ? _pastStats[seat] : _pastStats[seat] + p.Stats;
        }

        public bool TryGetStats(int peer, out PeerStats stats)
        {
            Peer? p = Find(peer);
            stats = p == null ? default : p.Stats;
            return p != null;
        }

        // ---------------- Transport events ----------------

        public void OnConnected(int peer)
        {
            if (Find(peer) != null) return;
            _peers.Add(new Peer { Id = peer });
        }

        public void OnDisconnected(int peer)
        {
            Peer? p = Find(peer);
            if (p == null) return;
            if (p.Seated) Unseat(p);
            _peers.Remove(p);
        }

        /// <summary>A message from a connection: a hello before it has a seat, inputs after. Never throws on bad bytes.</summary>
        public void OnReceived(int peer, byte[] data, int count)
        {
            Peer? p = Find(peer);
            if (p == null || data == null || count < 1 || count > data.Length)
            {
                Refused++;
                return;
            }
            p.Stats.BytesReceived += count;
            if (p.Seated) _secondUp[p.Seat] += count;
            var type = (MessageType)data[0];
            if (!p.Seated)
            {
                if (type == MessageType.Hello) Greet(p, data, count);
                else Refuse(p, type == MessageType.ClientInput);
                return;
            }
            if (type != MessageType.ClientInput)
            {
                Refused++; // a second hello, or anything else: ignored
                return;
            }
            TakeInput(p, data, count);
        }

        // ---------------- The tick ----------------

        /// <summary>
        /// One server tick: bots think for empty seats, the match steps, snapshots go out. False once over. Nothing
        /// happens, and no snapshot goes, while the match waits for its players (<see cref="IsWaiting"/>).
        /// </summary>
        public bool Tick()
        {
            if (World.IsOver) return false;
            if (IsWaiting) return true;
            for (int seat = 0; seat < _awaySince.Length; seat++)
                if (_awaySince[seat] >= 0 && World.Tick - _awaySince[seat] >= _options.ReconnectGraceTicks) Release(seat);
            _driver?.Think();
            if (_recorder != null) _recorder.Step();
            else _session.Match.Step();
            SendSnapshots();
            TellTheFallen();
            if (World.IsOver) SendReport();
            if (World.IsOver && _recorder != null && _options.SendRecording) SendRecording(_recorder.Finish());
            for (int i = 0; i < _peers.Count; i++) _peers[i].CommandsThisTick = 0;
            CountSecond();
            return !World.IsOver;
        }

        /// <summary>To each player whose Claimant fell in this tick, what felled it.</summary>
        private void TellTheFallen()
        {
            MatchScore score = World.Score;
            for (int i = score.RecentFalls - 1; i >= 0 && score.Recent(i).Tick == World.Tick; i--)
            {
                Fall fall = score.Recent(i);
                UnitId fallen = score.UnitAt(fall.Victim);
                for (int p = 0; p < _peers.Count; p++)
                {
                    if (!_peers[p].Seated || _peers[p].Claimant != fallen) continue;
                    _recap.Capture(World, in fall, _wire);
                    _writer.Reset();
                    if (_recap.Write(_writer)) Send(_peers[p], reliable: true);
                }
            }
        }

        /// <summary>To every player, how it went and what everybody did.</summary>
        private void SendReport()
        {
            var report = new MatchReport();
            report.Capture(World, _wire);
            _writer.Reset();
            if (!report.Write(_writer)) return;
            for (int i = 0; i < _peers.Count; i++)
                if (_peers[i].Seated) Send(_peers[i], reliable: true);
        }

        /// <summary>Not in the seats' bandwidth: that is what playing costs.</summary>
        private void SendRecording(Replay replay)
        {
            byte[]? message = Net.Recording.Pack(replay);
            if (message == null) return;
            for (int i = 0; i < _peers.Count; i++)
                if (_peers[i].Seated) _transport.Send(_peers[i].Id, message, message.Length, reliable: true);
        }

        /// <summary>Closes each second of match time: every seat a client held during it gets its bytes counted.</summary>
        private void CountSecond()
        {
            for (int seat = 0; seat < _seats.Length; seat++)
                if (_seats[seat] != null) _heldThisSecond[seat] = true;
            if (World.Tick % SimInfo.TicksPerSecond != 0 && !World.IsOver) return;
            for (int seat = 0; seat < _seats.Length; seat++)
            {
                if (_heldThisSecond[seat]) _bandwidth[seat].Add(_secondDown[seat], _secondUp[seat]);
                _secondDown[seat] = _secondUp[seat] = 0;
                _heldThisSecond[seat] = false;
            }
        }

        /// <summary>The recording so far (null when RecordReplay is off); <see cref="FinishReplay"/> seals it.</summary>
        public Replay? Recording => _recorder?.Replay;

        /// <summary>The match as played so far, every command included; seals the recording.</summary>
        public Replay FinishReplay()
        {
            if (_recorder == null) throw new InvalidOperationException("RecordReplay is off");
            return _recorder.Finish();
        }

        // ---------------- Seats ----------------

        private int Seat(TeamId team, int pick)
        {
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            if (pick < 0 || pick >= TeamSize) throw new ArgumentOutOfRangeException(nameof(pick));
            return (team == TeamId.Team1 ? 0 : TeamSize) + pick;
        }

        private void Greet(Peer p, byte[] data, int count)
        {
            _reader.Reset(data, count);
            RefusalReason reason = _hello.TryRead(_reader) ? _hello.Flaw(_wire.Fingerprint) : RefusalReason.Malformed;
            if (reason != RefusalReason.None) { }
            else if (World.IsOver) reason = RefusalReason.MatchOver;
            else if (_hello.Pick >= TeamSize) reason = RefusalReason.NoSuchSeat;
            // A seat once claimed is its holder's: only its token takes it, even while the old connection lingers
            // (a dropped link is noticed only when it times out). A token for a seat never claimed is as wrong.
            // Before the match begins a seat left is free again: nothing was played on it.
            else if (_hello.Token != _tokens[Seat(_hello.Team, _hello.Pick)] && !(_hello.Token == 0 && IsLeft(Seat(_hello.Team, _hello.Pick))))
                reason = RefusalReason.SeatTaken;
            if (reason != RefusalReason.None)
            {
                Refused++;
                Turn(p, reason);
                return;
            }

            int seat = Seat(_hello.Team, _hello.Pick);
            if (_hello.Token == 0) _tokens[seat] = 0; // a new holder: the one who left cannot take it back
            Peer? stale = _seats[seat];
            if (stale != null)
            {
                Players--;
                _pastStats[seat] += stale.Stats;
                Turn(stale, RefusalReason.Replaced); // forgotten: its later time-out finds nothing
            }
            // The seat's frames are this session's only if it played the seat before (a first join resumes nothing).
            bool resumes = _tokens[seat] != 0 && _hello.Session == _frameSession[seat];
            if (_tokens[seat] == 0) _tokens[seat] = NewToken();
            _seats[seat] = p;
            Players++;
            _awaySince[seat] = -1;
            if (_bots != null) _bots[seat].Held = true;
            _driver?.SetHeld(_session.Team(_hello.Team)[_hello.Pick].Id, true);
            p.Seated = true;
            p.Seat = seat;
            p.JoinedAt = World.Tick;
            p.Team = _hello.Team;
            p.Pick = _hello.Pick;
            p.Claimant = _session.Team(p.Team)[p.Pick].Id;
            // A new connection has acknowledged nothing, so its first snapshot is a full one, sent at once.
            _welcome.Team = p.Team;
            _welcome.Pick = p.Pick;
            _welcome.Claimant = p.Claimant;
            _welcome.Tick = (uint)World.Tick;
            _welcome.Token = _tokens[seat];
            _welcome.LastFrame = _lastFrame[seat];
            _welcome.Resumes = resumes;
            _frameSession[seat] = _hello.Session; // the frames from here on are this session's
            _writer.Reset();
            _welcome.Write(_writer);
            Send(p, reliable: true);
            _names[p.Team, p.Pick] = _hello.Name;
            TellNames();
        }

        /// <summary>To every player, what the others are called; nothing while nobody ever had a name.</summary>
        private void TellNames()
        {
            if (!(_named |= _names.Any)) return;
            _writer.Reset();
            _names.Write(_writer);
            for (int i = 0; i < _peers.Count; i++)
                if (_peers[i].Seated) Send(_peers[i], reliable: true);
        }

        /// <summary>Nobody has the seat any more, or a bot.</summary>
        private void Forget(int seat)
        {
            (TeamId team, int pick) = seat < TeamSize ? (TeamId.Team1, seat) : (TeamId.Team2, seat - TeamSize);
            _names[team, pick] = "";
            TellNames();
        }

        /// <summary>Left by its client before the first tick of a match that waits.</summary>
        private bool IsLeft(int seat) => IsWaiting && _seats[seat] == null;

        /// <summary>Sends a refusal on the disconnect and forgets the connection.</summary>
        private void Turn(Peer p, RefusalReason reason)
        {
            _refusal.Reason = reason;
            _writer.Reset();
            _refusal.Write(_writer);
            _transport.Disconnect(p.Id, _buffer, _writer.ByteCount);
            _peers.Remove(p);
        }

        /// <summary>A seat's client dropped: its Claimant stops and waits for it (or the bot plays at once, with no grace).</summary>
        private void Unseat(Peer p)
        {
            bool waiting = IsWaiting;
            _seats[p.Seat] = null;
            Players--;
            _pastStats[p.Seat] += p.Stats;
            p.Seated = false;
            if (!waiting && World.Commands.Enqueue(Command.Stop(p.Claimant))) OwnCommands++; // recorded like any order; a full queue skips it
            if (IsWaiting) Forget(p.Seat); // free again
            _awaySince[p.Seat] = World.Tick;
            if (_options.ReconnectGraceTicks == 0) Release(p.Seat);
        }

        /// <summary>The wait is over: the seat's bot plays it (and the team brain plans with it) until its client comes back.</summary>
        private void Release(int seat)
        {
            _awaySince[seat] = -1;
            if (_bots != null) _bots[seat].Held = false;
            UnitId claimant = seat < TeamSize ? _session.Team1[seat].Id : _session.Team2[seat - TeamSize].Id;
            _driver?.SetHeld(claimant, false);
            Forget(seat);
        }

        /// <summary>Not from the match's stream: tokens must not be guessable from the seed, and the sim never sees them.</summary>
        private static ulong NewToken()
        {
            Span<byte> bytes = stackalloc byte[8];
            ulong token;
            do
            {
                System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
                token = BitConverter.ToUInt64(bytes);
            } while (token == 0);
            return token;
        }

        /// <summary>Counts a message out of place; an input before the welcome is counted against the connection.</summary>
        private void Refuse(Peer p, bool input)
        {
            Refused++;
            if (input) p.Stats.InputsRefused++;
        }

        // ---------------- Inputs ----------------

        private void TakeInput(Peer p, byte[] data, int count)
        {
            _reader.Reset(data, count);
            if (!_input.TryRead(_reader, p.Claimant) || !Consecutive(p))
            {
                Refused++;
                p.Stats.InputsRefused++;
                return;
            }
            p.Stats.InputsAccepted++;
            // An acknowledgement can only move forward, and only to a tick that was sent (messages reorder).
            uint acked = _input.AckedSnapshotTick;
            if (acked > p.Acked && acked <= (uint)World.Tick) p.Acked = acked;
            CommandQueue queue = World.Commands;
            for (int f = 0; f < _input.FrameCount; f++)
            {
                ushort frame = _input.FrameSequence(f);
                if (!Newer(frame, _lastFrame[p.Seat]))
                {
                    p.Stats.FramesRepeated++;
                    continue;
                }
                int start = _input.FrameStart(f), length = _input.FrameLength(f);
                // Before the match begins every frame waits; then within the allowance, or the tick's first frame (so no frame can be too big ever to apply).
                if (IsWaiting || p.CommandsThisTick > 0 && p.CommandsThisTick + length > _options.MaxCommandsPerTick)
                {
                    p.Stats.FramesDeferred += _input.FrameCount - f;
                    break;
                }
                for (int i = start; i < start + length; i++)
                    if (!queue.Enqueue(in _input[i])) p.Stats.CommandsDropped++;
                p.CommandsThisTick += length;
                _lastFrame[p.Seat] = frame;
                p.Stats.FramesApplied++;
            }
        }

        /// <summary>
        /// A message's frames are consecutive by construction; the first one not yet applied must follow the last one
        /// applied. A gap (a frame missing for good) means a broken or hostile client: the whole message is refused.
        /// </summary>
        private bool Consecutive(Peer p)
        {
            for (int f = 0; f < _input.FrameCount; f++)
            {
                ushort frame = _input.FrameSequence(f);
                if (Newer(frame, _lastFrame[p.Seat])) return frame == (ushort)(_lastFrame[p.Seat] + 1);
            }
            return true;
        }

        /// <summary>Sequence numbers wrap at 65,536: newer means up to half the circle ahead.</summary>
        private static bool Newer(ushort sequence, ushort last)
        {
            int ahead = (ushort)(sequence - last);
            return ahead != 0 && ahead < 32768;
        }

        // ---------------- Snapshots ----------------

        private void SendSnapshots()
        {
            bool team1 = false, team2 = false;
            for (int i = 0; i < _peers.Count; i++)
            {
                if (!_peers[i].Seated) continue;
                if (_peers[i].Team == TeamId.Team1) team1 = true;
                else team2 = true;
            }
            if (team1) _team1.Capture(World, TeamId.Team1, _wire);
            if (team2) _team2.Capture(World, TeamId.Team2, _wire);

            uint tick = (uint)World.Tick;
            for (int i = 0; i < _peers.Count; i++)
            {
                Peer p = _peers[i];
                if (!p.Seated) continue;
                SnapshotHistory history = p.Team == TeamId.Team1 ? _team1 : _team2;
                bool canDelta = p.Acked > 0 && p.Acked < tick && history.TryGet(p.Acked, out _) &&
                    tick - p.Acked < (uint)history.Capacity;
                // Until a delta is possible, a full snapshot now and then, and always the last one.
                if (!canDelta && !World.IsOver && World.Tick - p.LastFullTick < _options.FullSnapshotEveryTicks) continue;
                _writer.Reset();
                history.Write(_writer, tick, p.Acked, out bool delta, _lastFrame[p.Seat]);
                // The last snapshot goes reliable too: no later one would make up for losing it.
                bool reliable = !delta || World.IsOver || _writer.ByteCount > _transport.MaxUnreliableBytes(p.Id);
                if (delta) p.Stats.Deltas++;
                else
                {
                    p.Stats.FullSnapshots++;
                    p.LastFullTick = World.Tick;
                }
                if (reliable) p.Stats.Reliable++;
                Send(p, reliable);
            }
        }

        private void Send(Peer p, bool reliable)
        {
            p.Stats.BytesSent += _writer.ByteCount;
            _secondDown[p.Seat] += _writer.ByteCount; // only seated connections are sent to
            _transport.Send(p.Id, _buffer, _writer.ByteCount, reliable);
        }

        private Peer? Find(int peer)
        {
            for (int i = 0; i < _peers.Count; i++)
                if (_peers[i].Id == peer) return _peers[i];
            return null;
        }
    }
}
