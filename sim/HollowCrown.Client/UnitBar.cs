using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>Whose a unit is to the player: what its bar's colour says.</summary>
    public enum BarSide : byte
    {
        Own,
        Ally,
        Enemy,
        /// <summary>A monster.</summary>
        Neutral,
        /// <summary>Not an ally's, and nothing hurts it now: a Bulwark behind another, a monster walking home.</summary>
        Protected,
    }

    /// <summary>
    /// The bar over one unit (M6 HUD d), from the scene as drawn: which side, how much health and shield, and a
    /// Claimant's level and resource. The fallen, rubble and what the content does not know have
    /// none, nor has a device until it is struck.
    /// </summary>
    public readonly struct UnitBar
    {
        public readonly BarSide Side;
        /// <summary>
        /// Of the whole bar. It is as long as max health, or as health and shield together when they are more, so a
        /// shield always shows; the shield follows the health.
        /// </summary>
        public readonly float Health, Shield;
        /// <summary>0 to 1; −1 without one (every unit but a Claimant, and its other bodies: the first shows it for all).</summary>
        public readonly float Resource;
        /// <summary>0 for every unit but a Claimant, and for its other bodies.</summary>
        public readonly int Level;

        private UnitBar(BarSide side, float health, float shield, float resource, int level)
        {
            Side = side;
            Health = health;
            Shield = shield;
            Resource = resource;
            Level = level;
        }

        /// <param name="u">The unit as drawn.</param>
        /// <param name="me">The player's Claimant, or none before it is known.</param>
        /// <param name="team">The player's team.</param>
        public static bool TryRead(in SceneUnit u, UnitId me, TeamId team, out UnitBar bar)
        {
            if (u.Dead || u.Kind == UnitKind.Unknown || (u.Kind == UnitKind.Device && u.Health >= 1f))
            {
                bar = default;
                return false;
            }
            float whole = Math.Max(1f, u.Health + u.Shield);
            BarSide side = u.IsOf(me) ? BarSide.Own
                : u.Team == team ? BarSide.Ally
                : u.Invulnerable ? BarSide.Protected
                : u.Team == TeamId.Neutral ? BarSide.Neutral
                : BarSide.Enemy;
            bar = new UnitBar(side, u.Health / whole, u.Shield / whole, u.Kind == UnitKind.Claimant && u.Body == 0 ? u.Resource : -1f, u.Body == 0 ? u.Level : 0);
            return true;
        }
    }
}
