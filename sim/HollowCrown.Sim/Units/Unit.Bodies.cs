using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Several bodies under one player (<see cref="Claimants.Bodies"/>). Each body is a unit: it stands somewhere, walks, strikes,
    /// is seen, slowed and stunned by itself. What makes the person is there once, in the first body, and the others look it up
    /// there: resource, level and stats, abilities, gold, Regalia, the seat in the score, and whether they live. So nothing has to
    /// be kept in step. Health and shields are there once too, and what strikes two of them has struck the one twice, unless the
    /// content gives each its own (<see cref="Claimants.Bodies.Apart"/>).
    /// </summary>
    public sealed partial class Unit
    {
        /// <summary>The most bodies one player has.</summary>
        public const int MaxBodies = 3;

        private readonly UnitStats _stats = new UnitStats(MaxModifiers);
        private ShieldList _shields = new ShieldList();
        private readonly AbilitySlots _abilities = new AbilitySlots();
        private readonly Items.Inventory _regalia = new Items.Inventory();
        private Unit _whole;
        private Unit? _second, _third;
        private bool _isDead;
        private UnitId _killer;
        private int _seat = Scoring.MatchScore.NoSeat;
        private int _gold, _skillPoints;
        private float _experience, _health, _resource;
        private Claimants.ClaimantRole _calling;
        private long _respawnAtTick;

        /// <summary>The first body of the one this is a body of; for nearly everybody it is this unit.</summary>
        public Unit Whole => _whole;

        /// <summary>Which body it is: 0 the first, or the only one.</summary>
        public int Body { get; private set; }

        /// <summary>One more body of somebody: whoever counts Claimants leaves it out.</summary>
        public bool IsOther => Body > 0;

        /// <summary>A Claimant, counted once however many bodies it has.</summary>
        public bool IsPerson => Role == UnitRole.Claimant && Body == 0;

        /// <summary>How many bodies this one has, itself with them.</summary>
        public int BodyCount => _whole._third != null ? 3 : _whole._second != null ? 2 : 1;

        /// <summary>Body 0 is the first; null for one it does not have.</summary>
        public Unit? BodyAt(int body) => body switch { 0 => _whole, 1 => _whole._second, 2 => _whole._third, _ => null };

        /// <summary>How far its other bodies may be from the first, in metres; 0 without any.</summary>
        public float BodyReach { get; private set; }

        /// <summary>What a blow of one body does, as a share of the attack damage.</summary>
        public float BlowShare { get; private set; } = 1f;

        /// <summary>Whether this body has a health and shields of its own; for whoever has one body only it makes no difference.</summary>
        public bool HasOwnHealth { get; private set; }

        /// <summary>This body's own health, as a share of the max health stat; 1 for nearly everybody.</summary>
        public float HealthShare { get; private set; } = 1f;

        /// <summary>The most health this body can have.</summary>
        public float MaxHealth => HealthShare * Stats.Get(StatId.MaxHealth);

        private Unit Flesh => HasOwnHealth ? this : _whole;

        internal void OwnHealth(float share) => (HasOwnHealth, HealthShare) = (true, share);

        /// <summary>The body from <paramref name="b"/> on with a health to be changed: the first, and each other with its own; null after the last.</summary>
        private Unit? NextFlesh(ref int b)
        {
            for (; b < MaxBodies; b++)
                if (BodyAt(b) is Unit body && !body._isAway && (b == 0 || body.HasOwnHealth)) { b++; return body; }
            return null;
        }

        /// <summary>The max health stat rose by this much: what is gained is full, for each body its share.</summary>
        internal void Fill(float gained)
        {
            if (!(gained > 0f)) return;
            for (int b = 0; NextFlesh(ref b) is Unit body;) body.Health += gained * body.HealthShare;
        }

        /// <summary>Mends itself for a tick, each body with its share.</summary>
        internal void Mend(float amount)
        {
            if (!(amount > 0f)) return;
            amount *= Fester.Left;
            for (int b = 0; NextFlesh(ref b) is Unit body;)
                if (body.Health > 0f) body.Health = System.Math.Min(body.MaxHealth, body.Health + amount * body.HealthShare);
        }

        /// <summary>One of its bodies has lost all its health: they fall together. A likeness breaks alone.</summary>
        internal void Fall(UnitId killer)
        {
            if (IsLikeness)
            {
                Vanish();
                return;
            }
            _whole.LoseCoat();
            IsDead = true;
            Killer = killer;
            for (int b = 0; NextFlesh(ref b) is Unit body;) body.Health = 0f;
            for (int b = 1; b < MaxBodies; b++) BodyAt(b)?.Vanish();
        }

        /// <summary>Whether any of its bodies is so near.</summary>
        public bool IsNear(Vec2 at, float range)
        {
            for (int b = 0; b < MaxBodies; b++)
                if (BodyAt(b) is Unit body && !body.IsLikeness && Vec2.DistanceSquared(body.Position, at) <= range * range) return true;
            return false;
        }

        /// <summary>When an enemy last struck any of its bodies.</summary>
        public long StruckAtTick
        {
            get
            {
                long last = 0;
                for (int b = 0; b < MaxBodies; b++) if (BodyAt(b) is Unit body && !body.IsLikeness && body.LastAttackedAtTick > last) last = body.LastAttackedAtTick;
                return last;
            }
        }

        /// <summary>Makes this unit, newly spawned, the next body of <paramref name="whole"/>.</summary>
        internal void Join(Unit whole)
        {
            Body = whole.BodyCount;
            if (Body == 1) whole._second = this;
            else whole._third = this;
            _whole = whole;
        }

        internal void ShareBlows(float share, float reach) => (BlowShare, BodyReach) = (share, reach);

        /// <summary>Before anything else of a new life, or of its end: until then it writes into whoever it belongs to.</summary>
        private void StandAlone()
        {
            if (_whole._second == this) (_whole._second, _whole._third) = (_whole._third, null);
            else if (_whole._third == this) _whole._third = null;
            _whole = this;
            _second = _third = null;
            Body = 0;
            BodyReach = 0f;
            BlowShare = 1f;
            HasOwnHealth = false;
            HealthShare = 1f;
            IsLikeness = _isAway = false;
            CoatUntil = 0;
            Frailty = 1f;
            FadesAtTick = 0;
            _guise = UnitId.None;
        }
    }
}
