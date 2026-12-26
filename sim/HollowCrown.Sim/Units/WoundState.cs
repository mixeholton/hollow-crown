using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>Rolf's cut in this unit: it opens with every metre walked (<see cref="Abilities.WoundSystem"/>). Hashed.</summary>
    public sealed class WoundState
    {
        public UnitId By { get; private set; }
        /// <summary>The ability that cut it. For telling whoever dies of it: not hashed.</summary>
        public string Ability { get; private set; } = "";
        /// <summary>Physical damage for a metre.</summary>
        public float PerMetre { get; private set; }
        /// <summary>First tick on which it is closed; 0: no wound.</summary>
        public long ClosesAt { get; private set; }
        /// <summary>Ticks it was cut to stay open.</summary>
        public long Lasts { get; private set; }
        /// <summary>Metres walked since it last hurt, below 1.</summary>
        public float Walked { get; internal set; }
        /// <summary>Where the unit was at the last look.</summary>
        public Vec2 LastPlace { get; internal set; }

        public bool IsOpen => ClosesAt != 0;

        /// <summary>A new cut takes the old one's place, unless that one is another's and deeper.</summary>
        internal void Cut(UnitId by, float perMetre, long closesAt, Vec2 place, long tick, string ability = "")
        {
            if (IsOpen && tick < ClosesAt && by != By && perMetre < PerMetre) return;
            if (!IsOpen) (Walked, LastPlace) = (0f, place);
            (By, PerMetre, ClosesAt, Lasts, Ability) = (by, perMetre, closesAt, closesAt - tick, ability);
        }

        internal void Clear()
        {
            By = UnitId.None;
            PerMetre = 0f;
            ClosesAt = 0;
            Lasts = 0;
            Walked = 0f;
            LastPlace = Vec2.Zero;
        }
    }
}
