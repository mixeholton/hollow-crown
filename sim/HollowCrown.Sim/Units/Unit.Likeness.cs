using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Likenesses: bodies of a Claimant that are there only when she calls them, look like her to the other side in everything,
    /// strike lightly and break easily (<see cref="Likenesses"/>). For the other side each of her bodies goes by an id that is
    /// dealt out anew whenever one is called, so that neither what is sent to its games nor what its bots see says which is she.
    /// </summary>
    public sealed partial class Unit
    {
        private bool _isAway;
        private UnitId _guise;

        /// <summary>One of somebody's likenesses, there or not.</summary>
        public bool IsLikeness { get; private set; }

        /// <summary>One of hers, or she whose likenesses they are.</summary>
        public bool HasLikenesses => _whole._second is { IsLikeness: true };

        /// <summary>A likeness nobody has called, or that is broken: nowhere to be seen, and dead to every rule.</summary>
        public bool IsAway => _isAway;

        /// <summary>How many times the damage a likeness takes.</summary>
        public float Frailty { get; private set; } = 1f;

        /// <summary>When a likeness is gone by itself.</summary>
        public long FadesAtTick { get; internal set; }

        /// <summary>The id the other side knows it by; its own for nearly everybody.</summary>
        public UnitId Guise { get => _guise.IsNone ? Id : _guise; internal set => _guise = value; }

        /// <summary>What <paramref name="viewer"/> calls this unit.</summary>
        public UnitId IdFor(TeamId viewer) => viewer == Team ? Id : Guise;

        /// <summary>Whom <paramref name="viewer"/> means by this unit's id: itself, or the body that goes by it.</summary>
        public Unit AsMeantBy(TeamId viewer)
        {
            if (viewer == Team || BodyCount == 1) return this;
            for (int b = 0; b < MaxBodies; b++)
                if (BodyAt(b) is Unit body && body.Guise == Id) return body;
            return this;
        }

        /// <summary>Whether one of its bodies has this id.</summary>
        public bool BodyWith(UnitId id)
        {
            for (int b = 0; b < MaxBodies; b++) if (BodyAt(b) is Unit body && body.Id == id) return true;
            return false;
        }

        /// <summary>What a client is to draw it as for <paramref name="viewer"/>: a likeness is its original for the other side.</summary>
        public string LooksLike(TeamId viewer) => IsLikeness && viewer != Team ? _whole.Archetype : Archetype;

        /// <summary>Its order as its own player knows it, the target by the id that one is shown to it with.</summary>
        public UnitOrder OrderAsTold =>
            _pool.TryGet(Order.Target, out Unit? target) && target.Team != Team ? Order.WithTarget(target.Guise) : Order;

        internal void BeLikeness(float frailty)
        {
            IsLikeness = true;
            Frailty = frailty;
            _isAway = true;
            DeathProcessed = true;
        }

        /// <summary>Broken, faded, or gone with her: the death system clears up after it.</summary>
        internal void Vanish()
        {
            if (!IsLikeness || _isAway) return;
            _isAway = true;
            DeathProcessed = false;
            _health = 0f;
        }

        /// <summary>It is there, as whole and at what she is at.</summary>
        internal void Come(long until)
        {
            _isAway = false;
            DeathProcessed = false;
            FadesAtTick = until;
            ClearCombatState();
            _health = _whole._health;
            _shields.CopyFrom(_whole._shields);
            Facing = _whole.Facing;
            Order = _whole.Order;
            AfterCast = _whole.AfterCast;
            Act = _whole.Act;
            AutoAttack.CooldownLeft = _whole.AutoAttack.CooldownLeft;
            VisibleMask = _whole.VisibleMask;
            SeenSinceTick = _whole.SeenSinceTick;
        }

        /// <summary>
        /// She and one of her likenesses are the other: where each stands, how whole it is, what it is doing. What lies on her,
        /// a slow, a burn, a mark, stays on her, and is what may give her away.
        /// </summary>
        internal static void TradePlaces(Unit a, Unit b)
        {
            (a.Position, b.Position) = (b.Position, a.Position);
            (a.Facing, b.Facing) = (b.Facing, a.Facing);
            (a._health, b._health) = (b._health, a._health);
            (a._shields, b._shields) = (b._shields, a._shields);
            (a.Order, b.Order) = (b.Order, a.Order);
            (a.AfterCast, b.AfterCast) = (b.AfterCast, a.AfterCast);
            (a.Casting, b.Casting) = (b.Casting, a.Casting);
            (a.Act, b.Act) = (b.Act, a.Act);
            (a.AutoAttack, b.AutoAttack) = (b.AutoAttack, a.AutoAttack);
            (a.Displacement, b.Displacement) = (b.Displacement, a.Displacement);
            (a.Path, b.Path) = (b.Path, a.Path);
            (a.VisibleMask, b.VisibleMask) = (b.VisibleMask, a.VisibleMask);
            (a.SeenSinceTick, b.SeenSinceTick) = (b.SeenSinceTick, a.SeenSinceTick);
            (a.Guise, b.Guise) = (b.Guise, a.Guise);
        }
    }
}
