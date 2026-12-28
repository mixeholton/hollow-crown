using System;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Whether the player's next basic attack kills a Levy or a monster, for marking its bar. Reckoned as the rules do
    /// (<see cref="CombatService"/>) from what the player's side is told; what would only add to the blow (Gawen's long
    /// shot) is left out, so the mark never promises too much.
    /// </summary>
    public static class LastHit
    {
        /// <param name="u">As drawn.</param>
        /// <param name="look">Its archetype's.</param>
        /// <param name="mine">The player's Claimant's stats.</param>
        /// <param name="share">What one body's blow is of the attack damage, for whoever has several.</param>
        public static bool Kills(in SceneUnit u, in UnitLook look, Func<StatId, float> mine, float share = 1f)
        {
            if (mine == null) throw new ArgumentNullException(nameof(mine));
            if (u.Dead || u.Invulnerable || u.Life <= 0 || (u.Kind != UnitKind.Levy && u.Kind != UnitKind.Monster)) return false;
            return Blow(in look, mine, share) >= u.Life;
        }

        /// <summary>Whether to mark its bar: the next blow kills it, and it is an enemy or an own Levy to deny (<see cref="Denying"/>).</summary>
        public static bool Marks(in SceneUnit u, in UnitLook look, TeamId team, Func<StatId, float> mine, float share = 1f) =>
            (u.Team != team || (u.Kind == UnitKind.Levy && u.Health <= Denying.Below)) && Kills(in u, in look, mine, share);

        /// <summary>What one of the player's basic attacks takes from such a unit.</summary>
        public static float Blow(in UnitLook look, Func<StatId, float> mine, float share = 1f)
        {
            float armor = look.Armor * (1f - Math.Clamp(mine(StatId.ArmorPierce) / 100f, 0f, CombatService.MostPierced));
            return (mine(StatId.AttackDamage) * share + look.AttackBonus) * CombatService.Mitigation(armor);
        }
    }
}
