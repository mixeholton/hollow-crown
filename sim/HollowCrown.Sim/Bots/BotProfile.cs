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
        // as they must be to lose the ladder. All retreat at 30%: since Levies let go of a Claimant (Ai/LevySystem) and
        // count in the odds, Hard beat Medium 23 of 32 at 30%, 15 at 40% and 13 at 20%. Going harder for the wounded than Medium does
        // is worth nothing (Hard won 126 of 224 going as hard, 61 of 128 going twice as hard); aiming ahead is: 46 of 64 against 32.

        /// <summary>1200 ms; does not last-hit, six seconds between casts. Loses 23 in 24 to Medium.</summary>
        public static readonly BotProfile Easy = new BotProfile(BotTier.Easy, 36, 6f, 0.3f, 0f);
        /// <summary>500 ms; some last-hitting, 2.5 s between casts.</summary>
        public static readonly BotProfile Medium = new BotProfile(BotTier.Medium, 15, 2.5f, 0.3f, 0.35f);
        /// <summary>167 ms (150 rounded up to whole ticks); chains casts and aims them ahead of who walks.</summary>
        public static readonly BotProfile Hard = new BotProfile(BotTier.Hard, 5, 0f, 0.3f, 0.35f, leads: true, denies: true);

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
        /// <summary>
        /// Whether it takes its team brain's duties at the Hollow Crown and the great monsters: every tier does. While whole
        /// teams went, it cost them games (Hard won 21 of 64 against Medium, and 41 leaving the crown alone); since only a
        /// party goes and the rest hold the lanes it costs nothing, and every match has its events (docs/BLUEPRINT.md §6.1).
        /// </summary>
        public bool TakesObjectives { get; }
        /// <summary>
        /// Whether its hunter clears its side's camps between fights (docs/BLUEPRINT.md §6.1): every tier's does. Until
        /// the hunt had its Regalia it cost them games (24 of 64 against 29); with it, Hard won 35 of 64 against Hard without.
        /// </summary>
        public bool Jungles { get; }
        /// <summary>
        /// Whether it groups and pushes with its team after the laning phase. No tier does yet: over 64 matches against
        /// Medium, Hard won 29 holding lanes and 19 grouping (14 grouping whenever the laning phase was over, ahead or not).
        /// </summary>
        public bool Groups { get; }

        /// <summary>Whether it aims where a walking target will be, not where it was seen (<see cref="BotSkills.Ahead"/>).</summary>
        public bool Leads { get; }

        /// <summary>Whether it denies its own nearly fallen Levies (<see cref="DenyAction"/>).</summary>
        public bool Denies { get; }

        /// <summary>Whether its hunter comes out of the camps to help a road (docs/BLUEPRINT.md §6.1).</summary>
        public bool Helps { get; }

        public BotProfile(BotTier tier, int reactionTicks, float comboGapSeconds, float retreatAt, float focus,
                          bool takesObjectives = true, bool jungles = true, bool groups = false, bool leads = false, bool denies = false, bool helps = true)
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
            TakesObjectives = takesObjectives;
            Jungles = jungles;
            Groups = groups;
            Leads = leads;
            Denies = denies;
            Helps = helps;
        }

        /// <summary>This profile, holding its lane whatever appears: for measuring what the objectives are worth.</summary>
        public BotProfile LeavingObjectives() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, takesObjectives: false, Jungles, Groups, Leads, Denies, Helps);

        /// <summary>This profile, its hunter holding a lane like the rest: for measuring what the camps are worth.</summary>
        public BotProfile LeavingCamps() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, TakesObjectives, jungles: false, Groups, Leads, Denies, Helps);

        /// <summary>This profile, its hunter keeping to the camps: for measuring what its help is worth.</summary>
        public BotProfile KeepingToCamps() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, TakesObjectives, Jungles, Groups, Leads, Denies, helps: false);

        /// <summary>This profile, grouping and pushing with its team after the laning phase.</summary>
        public BotProfile Grouping() =>
            new BotProfile(Tier, ReactionTicks, ComboGapSeconds, RetreatAt, Focus, TakesObjectives, Jungles, groups: true, Leads, Denies, Helps);

        public override string ToString() => Tier.ToString();
    }
}
