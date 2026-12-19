using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Something in flight that deals damage on arrival. Today: homing auto-attack shots. Skillshots that fly in a
    /// line arrive with abilities. Owned and recycled by <see cref="ProjectilePool"/>.
    /// </summary>
    public sealed class Projectile
    {
        public bool IsAlive { get; internal set; }

        /// <summary>True on the tick it was launched; it starts moving on the next tick.</summary>
        public bool JustSpawned { get; internal set; }

        public UnitId Source { get; internal set; }
        public UnitId Target { get; internal set; }
        public TeamId Team { get; internal set; }
        public Vec2 Position { get; internal set; }

        /// <summary>Metres per second.</summary>
        public float Speed { get; internal set; }

        public DamageType DamageType { get; internal set; }

        /// <summary>Damage fixed at launch, before the target's defences.</summary>
        public float Amount { get; internal set; }

        internal Projectile() { }
    }
}
