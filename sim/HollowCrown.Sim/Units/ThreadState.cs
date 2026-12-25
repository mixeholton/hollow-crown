namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Isolde's thread from this unit to another on its side: a share of what hurts this one hurts that one too
    /// (<see cref="Combat.CombatService"/>). A pair is tied both ways. Hashed.
    /// </summary>
    public sealed class ThreadState
    {
        private Unit? _other;

        /// <summary>The one at the other end; None: no thread.</summary>
        public UnitId Other { get; private set; }
        public UnitId Weaver { get; private set; }
        public float Share { get; private set; }
        /// <summary>First tick on which it is gone.</summary>
        public long Until { get; private set; }
        /// <summary>Ticks it was tied for.</summary>
        public long Lasts { get; private set; }
        /// <summary>It snaps when the two are further apart, in metres.</summary>
        public float Snap { get; private set; }

        public bool IsTied => Other != UnitId.None;

        /// <summary>The one at the other end if it is still there and alive.</summary>
        public Unit? LivingOther => _other != null && _other.Id == Other && _other.IsAlive && !_other.IsDead ? _other : null;

        internal void Tie(Unit other, UnitId weaver, float share, float snap, long until, long lasts)
        {
            _other = other;
            Other = other.Id;
            Weaver = weaver;
            Share = share;
            Snap = snap;
            Until = until;
            Lasts = lasts;
        }

        internal void Clear()
        {
            _other = null;
            Other = UnitId.None;
            Weaver = UnitId.None;
            Share = 0f;
            Snap = 0f;
            Until = 0;
            Lasts = 0;
        }
    }
}
