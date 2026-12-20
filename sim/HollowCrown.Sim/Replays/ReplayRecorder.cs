using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Sim.Replays
{
    /// <summary>
    /// Records a match as it is played: call <see cref="Step"/> in place of <c>session.Match.Step()</c>, after the
    /// players or bots have queued this tick's commands. It copies the queue exactly as the command system will see
    /// it, then steps, then takes the checkpoint hash when one is due. <see cref="Finish"/> seals the replay.
    /// </summary>
    public sealed class ReplayRecorder
    {
        private readonly MatchSession _session;
        private readonly StateHasher _hasher = new StateHasher();
        private bool _finished;

        public ReplayRecorder(MatchSession session, GameContent content, MatchConfig config, string note = "",
            int checkpointTicks = Replay.DefaultCheckpointTicks)
        {
            if (checkpointTicks < 1) throw new ArgumentOutOfRangeException(nameof(checkpointTicks));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            if (session.World.Tick != 0) throw new ArgumentException("record from the first tick", nameof(session));
            Replay = new Replay
            {
                ContentFingerprint = content.Fingerprint,
                Seed = config.Seed,
                Team1 = ToArray(config.Team1),
                Team2 = ToArray(config.Team2),
                Note = note ?? "",
                CheckpointTicks = checkpointTicks,
            };
        }

        public Replay Replay { get; }

        public void Step()
        {
            if (_finished) throw new InvalidOperationException("the replay is finished");
            World world = _session.World;
            if (world.IsOver) return;
            long tick = world.Tick + 1; // the tick these commands are applied on
            CommandQueue queue = world.Commands;
            for (int i = 0; i < queue.Count; i++) Replay.Commands.Add(new ReplayCommand(tick, in queue[i]));
            _session.Match.Step();
            if (world.Tick % Replay.CheckpointTicks == 0) Replay.Checkpoints.Add(_hasher.Hash(world));
        }

        /// <summary>Seals the replay where the match now stands (over or not) and returns it.</summary>
        public Replay Finish()
        {
            World world = _session.World;
            Replay.EndTick = world.Tick;
            Replay.Result = world.Result;
            Replay.FinalHash = _hasher.Hash(world);
            _finished = true;
            return Replay;
        }

        private static string[] ToArray(System.Collections.Generic.IReadOnlyList<string> items)
        {
            var a = new string[items.Count];
            for (int i = 0; i < a.Length; i++) a[i] = items[i];
            return a;
        }
    }
}
