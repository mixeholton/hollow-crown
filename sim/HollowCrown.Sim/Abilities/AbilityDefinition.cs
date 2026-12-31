using System.Collections.Generic;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Immutable description of one ability, loaded from JSON and shared by every unit that has it
    /// (docs/BLUEPRINT.md §2.4). A unit's own rank and cooldown live in its ability slots, not here.
    /// </summary>
    public sealed class AbilityDefinition
    {
        public AbilityDefinition(string id, Targeting targeting, float castTime, int maxRank,
            RankedValue cooldown, RankedValue cost, IReadOnlyList<IEffect> effects)
        {
            Id = id;
            Targeting = targeting;
            CastTime = castTime;
            MaxRank = maxRank;
            Cooldown = cooldown;
            Cost = cost;
            Effects = effects;
            for (int i = 0; i < effects.Count; i++)
            {
                NeedsFeet |= effects[i] is IFootEffect { MovesCaster: true };
                Need ??= effects[i] as INeedEffect;
                IsJourney |= effects[i] is ToBulwarkEffect;
            }
        }

        /// <summary>Lowercase dotted name, e.g. "mason.raise_wall". Also the localisation key.</summary>
        public string Id { get; }
        public Targeting Targeting { get; }
        /// <summary>Seconds of wind-up before the effects happen.</summary>
        public float CastTime { get; }
        public int MaxRank { get; }
        /// <summary>Seconds, before ability haste.</summary>
        public RankedValue Cooldown { get; }
        public RankedValue Cost { get; }
        /// <summary>Applied in order when the cast completes.</summary>
        public IReadOnlyList<IEffect> Effects { get; }

        /// <summary>It moves its caster, so it cannot be cast rooted: that would cost what it costs for nothing.</summary>
        public bool NeedsFeet { get; }

        /// <summary>It takes its caster far away: it is seen where that one stands, not where it was aimed.</summary>
        public bool IsJourney { get; }

        /// <summary>What has to be there for a cast to do anything, or null: without it the cast is dropped before it costs anything.</summary>
        public INeedEffect? Need { get; }

        /// <summary>What it casts is carried and bought, not learned: its rank is how many are left (<see cref="Devices.DeviceDefinition"/>).</summary>
        public bool IsCarried { get; internal set; }

        /// <summary>One chosen in the shop (<see cref="Spells.SpellCatalogue"/>): it grows by itself and takes no haste.</summary>
        public bool IsSpell { get; internal set; }

        /// <summary>Which body of a Claimant with several casts it, 0 the first; and whether the others are seen to do it too.</summary>
        public int Body { get; internal set; }
        public bool Together { get; internal set; }
        /// <summary>What that other body is called; "" for what the first does.</summary>
        public string BodyName { get; internal set; } = "";

        /// <summary>The other side is not told of it, and does not see it cast.</summary>
        public bool Secret { get; internal set; }

        /// <summary>The cost is the caster's health, not its resource (Lenore's cuts); it can never be the last of it.</summary>
        public bool CostsHealth { get; internal set; }

        /// <summary>Whether one with so much resource and health has what a cast at this rank takes.</summary>
        public bool CanPay(int rank, float resource, float health) => CostsHealth ? health > Cost.At(rank) : resource >= Cost.At(rank);

        /// <summary>How many of its effects deal physical and how many magic damage: what it says of its nature.</summary>
        public int PhysicalHits { get; internal set; }
        public int MagicHits { get; internal set; }

        public override string ToString() => Id;
    }
}
