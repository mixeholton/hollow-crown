namespace HollowCrown.Sim.Abilities
{
    /// <summary>How the player aims an ability.</summary>
    public enum TargetingType : byte
    {
        /// <summary>No aiming: affects the caster or around the caster.</summary>
        Self,
        /// <summary>A spot on the ground within range.</summary>
        Point,
        /// <summary>A unit within range.</summary>
        Unit,
        /// <summary>A direction from the caster (skillshots, dashes).</summary>
        Direction,
    }

    /// <summary>Which units a unit-targeted ability may be cast on.</summary>
    public enum TargetFilter : byte
    {
        Enemy,
        Ally,
        Any,
        /// <summary>An enemy Claimant.</summary>
        Rival,
        /// <summary>A monster or an enemy Levy.</summary>
        Beast,
        /// <summary>A Levy of the own side.</summary>
        OwnLevy,
        /// <summary>Another of the own side: whoever is on it but the caster.</summary>
        Companion,
    }

    /// <summary>Aiming rules of an ability.</summary>
    public readonly struct Targeting
    {
        public readonly TargetingType Type;
        /// <summary>Maximum cast distance in metres (centre of caster to point or target edge).</summary>
        public readonly float Range;
        public readonly TargetFilter Filter;

        public Targeting(TargetingType type, float range, TargetFilter filter)
        {
            Type = type;
            Range = range;
            Filter = filter;
        }
    }
}
