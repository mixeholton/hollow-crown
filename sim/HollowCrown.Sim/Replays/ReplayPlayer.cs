using System;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Sim.Replays
{
    /// <summary>What playing a replay back found.</summary>
    public sealed class ReplayCheck
    {
        /// <summary>True when every checkpoint, the end tick, the result and the final hash matched.</summary>
        public bool Matches { get; internal set; }
        /// <summary>The content differs from the content it was recorded with (it was still played, for the report).</summary>
        public bool ContentChanged { get; internal set; }
        /// <summary>The first checkpoint tick whose hash differed, or −1.</summary>
        public long FirstDifferentCheckpoint { get; internal set; } = -1;
        public long EndTick { get; internal set; }
        public MatchResult Result { get; internal set; }
        /// <summary>One line for a person: "matches" or what went another way, and when.</summary>
        public string Summary { get; internal set; } = "";
    }

    /// <summary>
    /// Plays a replay's commands back on a fresh match (no bots) and compares the state hash at every checkpoint
    /// and at the end. Golden replays (docs/BLUEPRINT.md §10) are checked this way on every verify: a difference is a
    /// gameplay change, which must be intended and recorded again in the same commit.
    /// </summary>
    public static class ReplayPlayer
    {
        public static ReplayCheck Check(GameContent content, Replay replay)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (replay == null) throw new ArgumentNullException(nameof(replay));
            var config = new MatchConfig { Seed = replay.Seed, Team1 = replay.Team1, Team2 = replay.Team2 };
            MatchSession session = MatchFactory.Create(content, config);
            World world = session.World;
            var hasher = new StateHasher();
            var check = new ReplayCheck { ContentChanged = content.Fingerprint != replay.ContentFingerprint };

            int next = 0;
            while (world.Tick < replay.EndTick && !world.IsOver)
            {
                long tick = world.Tick + 1;
                while (next < replay.Commands.Count && replay.Commands[next].Tick < tick) next++; // tick 0: only a hand-made file
                while (next < replay.Commands.Count && replay.Commands[next].Tick == tick)
                    world.Commands.Enqueue(replay.Commands[next++].Command);
                session.Match.Step();

                if (world.Tick % replay.CheckpointTicks != 0 || check.FirstDifferentCheckpoint >= 0) continue;
                int k = (int)(world.Tick / replay.CheckpointTicks) - 1;
                if (k < replay.Checkpoints.Count && hasher.Hash(world) != replay.Checkpoints[k]) check.FirstDifferentCheckpoint = world.Tick;
            }

            check.EndTick = world.Tick;
            check.Result = world.Result;
            // The state hash covers the tick and the result, so the final hash alone says whether the end matched.
            check.Matches = hasher.Hash(world) == replay.FinalHash && check.FirstDifferentCheckpoint < 0;
            check.Summary = check.Matches ? $"matches ({Clock(replay.EndTick)}, {replay.Result})" : Explain(check, replay);
            return check;
        }

        private static string Explain(ReplayCheck c, Replay r)
        {
            string why = c.FirstDifferentCheckpoint >= 0
                ? $"went another way by {Clock(c.FirstDifferentCheckpoint)} (tick {c.FirstDifferentCheckpoint})"
                : c.EndTick != r.EndTick || c.Result != r.Result
                    ? $"ended {Clock(c.EndTick)} {c.Result}, recorded {Clock(r.EndTick)} {r.Result}"
                    : "same checkpoints, different final state";
            return c.ContentChanged ? $"content changed since recording; {why}" : why;
        }

        private static string Clock(long tick)
        {
            long seconds = tick / SimInfo.TicksPerSecond;
            return $"{seconds / 60}:{seconds % 60:00}";
        }
    }
}
