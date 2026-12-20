using System;
using HollowCrown.Net;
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
        /// <summary>Welcomed: the seat and its Claimant are ours, snapshots arrive, inputs go out.</summary>
        Joined,
        /// <summary>The server said no (<see cref="ClientSession.Refusal"/> says why) and hung up.</summary>
        Refused,
        /// <summary>The connection ended for any other reason.</summary>
        Disconnected,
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
        public int InputsSent;
    }

    /// <summary>
    /// The client end of one match (docs/BLUEPRINT.md §3), the same for the Unity client and headless bot clients:
    /// says hello once connected, takes the welcome, keeps every snapshot it is sent (full ones and deltas against its
    /// own copies), and sends inputs that carry the commands queued since the last one and acknowledge the newest
    /// snapshot it has, which is the baseline of the server's next delta. Inputs go over the reliable channel: a lost
    /// order would otherwise be lost for good, and the server takes each sequence number once, in order.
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
        private ClientStats _stats;

        public ClientSession(WireContent wire, IClientTransport transport, TeamId team, int pick)
        {
            _wire = wire ?? throw new ArgumentNullException(nameof(wire));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            if (pick < 0) throw new ArgumentOutOfRangeException(nameof(pick));
            Team = team;
            Pick = pick;
            _writer = new BitWriter(_buffer);
        }

        public ClientState State { get; private set; } = ClientState.Connecting;
        /// <summary>The seat asked for, and once joined, the seat given.</summary>
        public TeamId Team { get; }
        public int Pick { get; }
        /// <summary>The Claimant this client plays, once joined.</summary>
        public UnitId Claimant { get; private set; }
        /// <summary>The server's tick when it welcomed us.</summary>
        public uint JoinedAtTick { get; private set; }
        public RefusalReason Refusal { get; private set; }
        public ClientStats Stats => _stats;
        public WireContent Wire => _wire;

        /// <summary>Every snapshot kept, for interpolation between the last two and for decoding deltas.</summary>
        public SnapshotHistory History { get; } = new SnapshotHistory();
        /// <summary>The newest snapshot, or null before the first.</summary>
        public Snapshot? Latest { get; private set; }
        /// <summary>The newest snapshot's tick, or 0 before the first: what the next input acknowledges.</summary>
        public uint LatestTick => Latest == null ? 0 : Latest.Tick;
        /// <summary>The sequence number of the last input sent.</summary>
        public ushort Sequence { get; private set; }
        /// <summary>Commands waiting for the next input.</summary>
        public int Queued => _input.Count;

        // ---------------- Transport events ----------------

        /// <summary>The transport connected: asks for the seat.</summary>
        public void OnConnected()
        {
            if (State != ClientState.Connecting) return;
            var hello = new Hello { Fingerprint = _wire.Fingerprint, Team = Team, Pick = Pick };
            _writer.Reset();
            hello.Write(_writer);
            Send(reliable: true);
            State = ClientState.Greeting;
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
                    Refusal = _refusal.Reason;
                    State = ClientState.Refused;
                    return;
                }
                _stats.Refused++;
            }
            State = ClientState.Disconnected;
        }

        /// <summary>A message from the server: the welcome, a refusal, or a snapshot. Never throws on bad bytes.</summary>
        public void OnReceived(byte[] data, int count)
        {
            if (data == null || count < 1 || count > data.Length)
            {
                _stats.Refused++;
                return;
            }
            _stats.BytesReceived += count;
            var type = (MessageType)data[0];
            if (State == ClientState.Greeting && type == MessageType.Welcome) TakeWelcome(data, count);
            else if (State == ClientState.Greeting && type == MessageType.Refusal) OnDisconnected(data, count);
            else if (State == ClientState.Joined && (type == MessageType.Snapshot || type == MessageType.Delta)) TakeSnapshot(data, count, type);
            else _stats.Refused++;
        }

        private void TakeWelcome(byte[] data, int count)
        {
            _reader.Reset(data, count);
            if (!_welcome.TryRead(_reader) || _welcome.Team != Team || _welcome.Pick != Pick)
            {
                _stats.Refused++;
                return;
            }
            Claimant = _welcome.Claimant;
            JoinedAtTick = _welcome.Tick;
            State = ClientState.Joined;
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
        }

        // ---------------- Inputs ----------------

        /// <summary>
        /// Queues a command for the next input. Its unit is ignored (the server reads every command as an order for
        /// our Claimant). False if it has no wire form or the input already holds <see cref="ClientInput.MaxCommands"/>.
        /// </summary>
        public bool Queue(in Command command)
        {
            if (command.Type == CommandType.None || command.Type > CommandType.Claim) return false;
            if ((command.Type == CommandType.Buy || command.Type == CommandType.Sell || command.Type == CommandType.LevelUp) && command.Slot < 0)
                return false;
            return _input.TryAdd(in command);
        }

        /// <summary>
        /// Sends the queued commands and the acknowledgement, once a frame (or once a tick for bots). Does nothing
        /// until joined. False if nothing was sent.
        /// </summary>
        public bool SendInput()
        {
            if (State != ClientState.Joined) return false;
            Sequence++;
            _input.Sequence = Sequence;
            _input.AckedSnapshotTick = LatestTick;
            _writer.Reset();
            _input.Write(_writer);
            _input.Clear();
            Send(reliable: true);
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
