using System;
using System.IO;
using System.Threading;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// A recorded match played again (<see cref="ReplayRun"/>) as fast as it goes, on a thread of its own, and what a
    /// server would have sent each side in every tick kept: some 10 KB for a second of a 5v5, and any moment is there at
    /// once. A whole snapshot stands every <see cref="WholeEvery"/> ticks, between them each is a delta against the one
    /// before. What is up to <see cref="Ready"/> may be read while the thread writes on.
    /// </summary>
    public sealed class Tape : IDisposable
    {
        /// <summary>Five seconds: a jump reads this many messages at most.</summary>
        public const int WholeEvery = 5 * SimInfo.TicksPerSecond;
        /// <summary>Three hours. A file that says more is damaged, and must not ask for the whole memory.</summary>
        public const long LongestMatch = 3L * 3600 * SimInfo.TicksPerSecond;
        /// <summary>No snapshot is longer.</summary>
        public const int MaxMessage = 64 * 1024;
        private const int ChunkBytes = 1 << 20;

        /// <summary>One side's messages, one after the other in chunks; <see cref="_at"/> says where each tick's ends.</summary>
        private sealed class Track
        {
            private readonly TeamId _team;
            private readonly SnapshotHistory _history = new SnapshotHistory(4);
            private readonly byte[] _buffer = new byte[MaxMessage];
            private readonly BitWriter _writer;
            private readonly (byte[] Chunk, int Start, int Count)[] _at;
            private byte[] _chunk = Array.Empty<byte>();
            private int _used;

            public Track(TeamId team, long ticks)
            {
                _team = team;
                _at = new (byte[], int, int)[ticks + 1];
                _writer = new BitWriter(_buffer);
            }

            public void Take(World world, WireContent wire)
            {
                uint tick = (uint)world.Tick;
                _history.Capture(world, _team, wire);
                _writer.Reset();
                if (!_history.Write(_writer, tick, IsWhole(tick) ? 0 : tick - 1, out _)) throw new InvalidOperationException("a snapshot longer than any");
                int count = _writer.ByteCount;
                if (_used + count > _chunk.Length) (_chunk, _used) = (new byte[ChunkBytes], 0);
                Buffer.BlockCopy(_buffer, 0, _chunk, _used, count);
                _at[tick] = (_chunk, _used, count);
                _used += count;
            }

            public int Read(long tick, byte[] into)
            {
                (byte[] chunk, int start, int count) = _at[tick];
                Buffer.BlockCopy(chunk, start, into, 0, count);
                return count;
            }
        }

        private readonly ReplayRun _run;
        private readonly Track _one, _two;
        private Thread? _thread;
        private volatile bool _enough;
        private long _ready, _end, _straysAt = -1;

        /// <summary>Throws <see cref="InvalidDataException"/> for one that this game cannot play: made with other content, or with line-ups there are none of.</summary>
        public Tape(GameContent content, Replay replay)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (replay == null) throw new ArgumentNullException(nameof(replay));
            if (replay.ContentFingerprint != content.Fingerprint) throw new InvalidDataException("It was played with another version of the game");
            if (replay.EndTick < 1) throw new InvalidDataException("Nothing happened in it");
            if (replay.EndTick > LongestMatch) throw new InvalidDataException("It is damaged");
            Wire = new WireContent(content);
            try
            {
                _run = new ReplayRun(content, replay);
            }
            catch (Exception e) when (e is ArgumentException || e is System.Collections.Generic.KeyNotFoundException)
            {
                throw new InvalidDataException("It is damaged", e);
            }
            _end = replay.EndTick;
            _one = new Track(TeamId.Team1, _end);
            _two = new Track(TeamId.Team2, _end);
        }

        public WireContent Wire { get; }
        public Replay Replay => _run.Replay;
        /// <summary>The last tick that can be read; 0 before the first.</summary>
        public long Ready => Volatile.Read(ref _ready);
        /// <summary>The last tick there will be: the recording's, unless playing it again ends sooner.</summary>
        public long End => Volatile.Read(ref _end);
        /// <summary>From about this tick on it is not the match that was played (the game's rules have changed since), or −1.</summary>
        public long StraysAt => Volatile.Read(ref _straysAt);
        /// <summary>What went wrong while it was played, which ended it there; null when nothing did.</summary>
        public Exception? Fault { get; private set; }

        public static bool IsWhole(long tick) => (tick - 1) % WholeEvery == 0;

        /// <summary>The unit and, as its archetype, the content id of whoever sits in a seat.</summary>
        public Unit Claimant(TeamId team, int pick) => (team == TeamId.Team1 ? _run.Session.Team1 : _run.Session.Team2)[pick];

        /// <summary>Goes on by itself from here, until it is all there or disposed of.</summary>
        public void Start()
        {
            if (_thread != null) throw new InvalidOperationException("it runs already");
            _thread = new Thread(() =>
            {
                while (!_enough && Take()) { }
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Tape" };
            _thread.Start();
        }

        /// <summary>One more tick, by whoever has not called <see cref="Start"/>; false when there is none.</summary>
        public bool Take()
        {
            long tick = _run.World.Tick;
            try
            {
                if (tick < End && _run.Step())
                {
                    _one.Take(_run.World, Wire);
                    _two.Take(_run.World, Wire);
                    Volatile.Write(ref _straysAt, _run.StraysAt);
                    Volatile.Write(ref _ready, tick + 1);
                    return true;
                }
            }
            catch (Exception e)
            {
                Fault = e; // a match that strays may come to what no match comes to: what there is can still be seen
            }
            Volatile.Write(ref _end, _ready);
            return false;
        }

        /// <summary>Copies what a side was sent at a tick that is <see cref="Ready"/>, and says how long it is.</summary>
        public int Read(TeamId team, long tick, byte[] into)
        {
            if (tick < 1 || tick > Ready) throw new ArgumentOutOfRangeException(nameof(tick));
            return (team == TeamId.Team1 ? _one : _two).Read(tick, into);
        }

        public void Dispose()
        {
            _enough = true;
            _thread?.Join();
        }
    }
}
