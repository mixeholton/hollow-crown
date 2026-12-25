using System;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Sim.Replays
{
    /// <summary>
    /// A replay's match played again, tick by tick: its commands on a fresh match, with no bots. At every checkpoint the
    /// state is compared with the recorded one, so that whoever looks on knows from when on it is another match.
    /// </summary>
    public sealed class ReplayRun
    {
        private readonly StateHasher _hasher = new StateHasher();
        private int _next;

        public ReplayRun(GameContent content, Replay replay)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            Replay = replay ?? throw new ArgumentNullException(nameof(replay));
            Session = MatchFactory.Create(content, new MatchConfig { Seed = replay.Seed, Team1 = replay.Team1, Team2 = replay.Team2 });
        }

        public Replay Replay { get; }
        public MatchSession Session { get; }
        public World World => Session.World;
        public bool IsAtEnd => World.Tick >= Replay.EndTick || World.IsOver;
        /// <summary>The first checkpoint tick whose hash differed, or −1.</summary>
        public long StraysAt { get; private set; } = -1;
        /// <summary>At the end: it is the state that was recorded there. It covers the tick and the result too.</summary>
        public bool EndsAsRecorded => _hasher.Hash(World) == Replay.FinalHash;

        /// <summary>One tick with the commands recorded for it; false, doing nothing, at the end.</summary>
        public bool Step()
        {
            if (IsAtEnd) return false;
            World world = World;
            long tick = world.Tick + 1;
            while (_next < Replay.Commands.Count && Replay.Commands[_next].Tick < tick) _next++; // tick 0: only a hand-made file
            while (_next < Replay.Commands.Count && Replay.Commands[_next].Tick == tick)
                world.Commands.Enqueue(Replay.Commands[_next++].Command);
            Session.Match.Step();
            if (world.Tick % Replay.CheckpointTicks != 0 || StraysAt >= 0) return true;
            int k = (int)(world.Tick / Replay.CheckpointTicks) - 1;
            if (k < Replay.Checkpoints.Count && _hasher.Hash(world) != Replay.Checkpoints[k]) StraysAt = world.Tick;
            return true;
        }
    }
}
