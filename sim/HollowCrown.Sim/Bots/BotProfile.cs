using System;

namespace HollowCrown.Sim.Bots
{
    public enum BotTier : byte
    {
        Easy,
        Medium,
        Hard,
    }

    /// <summary>
    /// How well a bot plays (docs/BLUEPRINT.md §6.2). Reaction is a delay on what it perceives, never on what it
    /// does, so a slow bot still moves like a player: it just acts on an older picture of the fight.
    /// </summary>
    public sealed class BotProfile
    {
        // Measured, not assumed (docs/BLUEPRINT.md §6.2): the blueprint's human reaction times (400/250/150 ms) made
        // no difference, because these bots react to nothing (no dodging, no kiting). Easy and Medium are as slow
        // as they must be to lose the ladder. Hard beat Medium 41 of 64 (wide ladder, balanced content) retreating
        // at 40% and leaving the crown; the crown and the 30% retreat it had won 21.

        /// <summary>800 ms; does not last-hit, four seconds between casts. Loses 3 in 4 to Medium and to Hard.</summary>
        public static readonly BotProfile Easy = new BotProfile(BotTier.Easy, 24, 4f, 0.3f, 0f, followsPlan: false);
        /// <summary>500 ms; some last-hitting, 2.5 s between casts.</summary>
        public static readonly BotProfile Medium = new BotProfile(BotTier.Medium, 15, 2.5f, 0.3f, 0.35f, followsPlan: false);
        /// <summary>
        /// 167 ms (150 rounded up to whole ticks); chains casts, goes hardest for the most wounded, gives up a fight at
        /// 40% rather than 30%, and takes its team brain's duties (none of which it acts on yet: every objective
        /// measured as a loss).
        /// </summary>
        public static readonly BotProfile Hard = new BotProfile(BotTier.Hard, 5, 0f, 0.4f, 0.7f, followsPlan: true);

        public static BotProfile For(BotTier tier) =>
            tier == BotTier.Easy ? Easy : tier == BotTier.Medium ? Medium : Hard;

        public BotTier Tier { get; }
        /// <summary>How many ticks old the perception it thinks with is.</summary>
        public int ReactionTicks { get; }
        /// <summary>The least time between two casts: no combos when long.</summary>
        public float ComboGapSeconds { get; }
        /// <summary>The health share around which it gives up and goes home.</summary>
        public float RetreatAt { get; }
        /// <summary>
        /// 0..1: how much a wounded target outranks a healthy one. 0 never prefers the wounded (no last-hitting);
        /// higher focuses the team on whatever is lowest.
        /// </summary>
        public float Focus { get; }
        /// <summary>Whether it takes its team brain's duties (objectives, docs/BLUEPRINT.md §6.2: Hard's).</summary>
        public bool FollowsPlan { get; }
        /// <summary>
        /// Whether, following the plan, it also goes for the Gaoler. No tier does yet: measured over 64 matches, Hard
        /// taking it when ahead beat Medium 18 times and Hard leaving it 25 (docs/BLUEPRINT.md §6.1).
        /// </summary>
        public bool TakesGaoler { get; }
        /// <summary>
        /// Whether its jungler clears its side's camps between fights (docs/BLUEPRINT.md §6.1). No tier does yet: over
        /// 64 matches against Medium, Hard won 29 laning and 24 jungling, and Medium jungling won 28.
        /// </summary>
        public bool Jungles { get; }
        /// <summary>
        /// Whether, following the plan, it groups and pushes with its team after the laning phase. No tier does yet:
        /// over 64 matches against Medium, Hard won 29 holding lanes and 19 grouping (14 grouping whenever the laning
        /// phase was over, ahead or not).
        /// </summary>
        public bool Groups { get; }
        /// <summary>
        /// Whether, following the plan, it gathers for the Hollow Crown and claims it. No tier does yet: over 64 matches
        /// against Medium (balanced content), Hard won 41 leaving it and 21 going for it; Medium going for it won 26.
        /// </summary>
        public bool ContestsCrown { get; }

        public BotProfile(BotTier tier, int reactionTicks, float comboGapSeconds, float retreatAt, float focus, bool followsPlan = false,
                          bool takesGaoler = false, bool jungles = false, bool groups = false,
                          bool contestsCrown = false)
        {
            if (reactionTicks < 0) throw new ArgumentOutOfRangeException(nameof(reactionTicks), reactionTicks, "0 or more");
            if (!(comboGapSeconds >= 0f) || float.IsInfinity(comboGapSeconds))
                throw new ArgumentOutOfRangeException(nameof(comboGapSeconds), comboGapSeconds, "0 or more");
            if (!(retreatAt >= 0f && retreatAt < 1f)) throw new ArgumentOutOfRangeException(nameof(retreatAt), retreatAt, "a share in 0..1");
            if (!(focus >= 0f && focus <= 1f)) throw new ArgumentOutOfRangeException(nameof(focus), focus, "0..1");
            Tier = tier;
            ReactionTicks = reactionTicks;
            ComboGapSeconds = comboGapSeconds;
            RetreatAt = retreatAt;
            Focus = focus;
            FollowsPlan = followsPlan;
            TakesGaoler = takesGaoler;
            Jungles = jungles;
            Groups = groups;
            ContestsCrown = contestsCrown;
        }

        /// <summary>This profile, also taking the Gaoler when its team brain calls for it.</summary>
        public BotProfile TakingTheGaoler() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, FollowsPlan, takesGaoler: true, Jungles, Groups, ContestsCrown);

        /// <summary>This profile, its jungler clearing camps.</summary>
        public BotProfile Jungling() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, FollowsPlan, TakesGaoler, jungles: true, Groups, ContestsCrown);

        /// <summary>This profile, grouping and pushing with its team after the laning phase.</summary>
        public BotProfile Grouping() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, FollowsPlan, TakesGaoler, Jungles, groups: true, ContestsCrown);

        /// <summary>This profile, gathering for the Hollow Crown and claiming it when its team brain calls for it.</summary>
        public BotProfile ContestingTheCrown() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, FollowsPlan, TakesGaoler, Jungles, Groups, contestsCrown: true);

        public override string ToString() => Tier.ToString();
    }
}
