using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Objectives
{
    public enum CrownStatus : byte
    {
        /// <summary>Not yet on the map (before its spawn time).</summary>
        Absent = 0,
        /// <summary>On the dais or where its last carrier fell: anyone may channel to take it.</summary>
        OnGround,
        /// <summary>Worn by <see cref="CrownState.Carrier"/>.</summary>
        Carried,
    }

    /// <summary>Where the Hollow Crown is and who wears it. One per match; hashed.</summary>
    public sealed class CrownState
    {
        internal CrownState(CrownRules rules, Vec2 dais, ModifierSource source, ModifierSource auraSource)
        {
            AuraSource = auraSource;
            Rules = rules;
            Dais = dais;
            Position = dais;
            Source = source;
            SpawnTick = System.Math.Max(1, SimInfo.SecondsToTicks(rules.SpawnSeconds));
            ChannelTicks = System.Math.Max(1, SimInfo.SecondsToTicks(rules.ChannelSeconds));
        }

        public CrownRules Rules { get; }
        public Vec2 Dais { get; }
        public long SpawnTick { get; }
        public long ChannelTicks { get; }
        /// <summary>The source of every modifier the crown adds, so dropping it removes them exactly.</summary>
        public ModifierSource Source { get; }
        /// <summary>The source of the team aura's modifiers on the Crowned team's Claimants and Levies.</summary>
        public ModifierSource AuraSource { get; }

        public CrownStatus Status { get; internal set; }
        /// <summary>On the ground: where it lies. Carried: where it was picked up (the carrier's position is the truth).</summary>
        public Vec2 Position { get; internal set; }
        public UnitId Carrier { get; internal set; }
        /// <summary>Team of the carrier, or <see cref="TeamId.Neutral"/> while nobody wears it.</summary>
        public TeamId Holder { get; internal set; }
    }
}
