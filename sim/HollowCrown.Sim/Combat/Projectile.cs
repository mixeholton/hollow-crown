using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    public enum ProjectileKind : byte
    {
        /// <summary>Chases one unit and deals fixed damage on arrival (ranged auto-attacks).</summary>
        Homing,
        /// <summary>Flies straight for a set range and runs its effects on the first units it touches (skillshots).</summary>
        Line,
    }

    /// <summary>Something in flight. Owned and recycled by <see cref="ProjectilePool"/>.</summary>
    public sealed class Projectile
    {
        /// <summary>Most units one line projectile can hit; also the size of its hit memory.</summary>
        public const int MaxHits = 16;

        private readonly UnitId[] _hit = new UnitId[MaxHits];

        public bool IsAlive { get; internal set; }

        /// <summary>True on the tick it was launched; it starts moving on the next tick.</summary>
        public bool JustSpawned { get; internal set; }

        public ProjectileKind Kind { get; internal set; }
        /// <summary>The ability that launched it, or "" for an auto-attack. For clients to draw it: not hashed.</summary>
        public string Ability { get; internal set; } = "";
        public UnitId Source { get; internal set; }
        /// <summary>What the other side knew its source by when it was launched (<see cref="Unit.Guise"/>): only told, so not hashed.</summary>
        public UnitId Guise { get; internal set; }
        public TeamId Team { get; internal set; }
        public Vec2 Position { get; internal set; }

        /// <summary>Metres per second.</summary>
        public float Speed { get; internal set; }

        // ---- Homing ----
        public UnitId Target { get; internal set; }
        public DamageType DamageType { get; internal set; }
        /// <summary>Damage fixed at launch, before the target's defences.</summary>
        public float Amount { get; internal set; }
        /// <summary>How often it springs on yet (<see cref="SpringState"/>), and whether it already has: then it is no attack any more.</summary>
        public int Springs { get; internal set; }
        public bool HasSprung { get; internal set; }
        /// <summary>One of Fitch's that bursts where it strikes (<see cref="LoadState"/>).</summary>
        public bool Bursts { get; internal set; }

        // ---- Line ----
        /// <summary>Unit-length flight direction.</summary>
        public Vec2 Direction { get; internal set; }
        /// <summary>Metres left before it vanishes.</summary>
        public float RangeLeft { get; internal set; }
        /// <summary>Full width of the projectile, in metres.</summary>
        public float Width { get; internal set; }
        /// <summary>Metres it leaps on from its caster's looking-glass; 0 for a shot that knows none, or has leapt.</summary>
        public float Leap { get; internal set; }
        /// <summary>It has yet to swing back to its caster (<see cref="SpawnProjectileEffect.Returns"/>).</summary>
        public bool Returns { get; internal set; }
        /// <summary>Units it may still hit; it vanishes at 0.</summary>
        public int HitsLeft { get; internal set; }
        public Affects Affects { get; internal set; }
        /// <summary>Rank of the ability that launched it, passed on to its effects.</summary>
        public int Rank { get; internal set; }
        /// <summary>What its effects' damage is worth (<see cref="EffectContext.Strength"/>).</summary>
        public float Strength { get; internal set; } = 1f;
        /// <summary>Effects run on each unit hit (shared, immutable ability data).</summary>
        public IEffect[] OnHit { get; internal set; } = System.Array.Empty<IEffect>();

        public int HitCount { get; private set; }
        public UnitId HitAt(int index) => _hit[index];

        internal bool HasHit(UnitId id)
        {
            for (int i = 0; i < HitCount; i++)
                if (_hit[i] == id) return true;
            return false;
        }

        internal void RecordHit(UnitId id)
        {
            if (HitCount < MaxHits) _hit[HitCount++] = id;
        }

        /// <summary>From where it is back to <paramref name="caster"/>, with nobody struck yet.</summary>
        internal void SwingBack(Vec2 caster)
        {
            Returns = false;
            HitCount = 0;
            HitsLeft = MaxHits;
            RangeLeft = Vec2.Distance(caster, Position);
            if (RangeLeft > 0f) Direction = (caster - Position).Normalized;
        }

        internal void Reset()
        {
            JustSpawned = false;
            Kind = ProjectileKind.Homing;
            Ability = "";
            Source = Guise = UnitId.None;
            Team = TeamId.Neutral;
            Position = Vec2.Zero;
            Speed = 0f;
            Target = UnitId.None;
            DamageType = default;
            Amount = 0f;
            Springs = 0;
            HasSprung = Bursts = false;
            Direction = Vec2.Zero;
            RangeLeft = 0f;
            Width = 0f;
            Leap = 0f;
            Returns = false;
            HitsLeft = 0;
            Affects = Affects.Enemies;
            Rank = 0;
            Strength = 1f;
            OnHit = System.Array.Empty<IEffect>();
            HitCount = 0;
        }

        internal Projectile(int slot) => Slot = slot;

        /// <summary>Its place in the pool, fixed for life: a client's handle for "the same shot" from tick to tick.</summary>
        public int Slot { get; }
    }
}
