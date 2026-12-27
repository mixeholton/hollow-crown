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
            var run = new ReplayRun(content, replay);
            Exception? failure = null;
            try
            {
                while (run.Step()) { }
            }
            catch (Exception e) // it was kept because the match failed, and it fails again: what it is for
            {
                failure = e;
            }
            var check = new ReplayCheck
            {
                ContentChanged = content.Fingerprint != replay.ContentFingerprint,
                FirstDifferentCheckpoint = run.StraysAt,
                EndTick = run.World.Tick,
                Result = run.World.Result,
                Matches = failure == null && run.EndsAsRecorded && run.StraysAt < 0,
            };
            check.Summary = failure != null ? $"fails at {Clock(check.EndTick)} (tick {check.EndTick}): {failure}" : check.Matches ? $"matches ({Clock(replay.EndTick)}, {replay.Result})" : Explain(check, replay);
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
