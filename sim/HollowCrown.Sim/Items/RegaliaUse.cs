using System;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Items
{
    /// <summary>What a piece of Regalia is good for: most are for more than one thing. The shop sorts by it.</summary>
    [Flags]
    public enum RegaliaUse : ushort
    {
        None = 0,
        Damage = 1 << 0,
        AttackSpeed = 1 << 1,
        Power = 1 << 2,
        Pierce = 1 << 3,
        LifeSteal = 1 << 4,
        /// <summary>It makes healing less for those it is used on (<see cref="Festering"/>).</summary>
        AntiHealing = 1 << 5,
        Grows = 1 << 6,
        Health = 1 << 7,
        Armor = 1 << 8,
        Resist = 1 << 9,
        /// <summary>It gives health back by itself: regeneration, rest or rally.</summary>
        Healing = 1 << 10,
        Haste = 1 << 11,
        Mana = 1 << 12,
        Speed = 1 << 13,
        /// <summary>It takes a share of max health (<see cref="Biting"/>).</summary>
        AntiHealth = 1 << 14,
    }

    /// <summary>Read from what the piece says it gives, so that no list has to be kept beside the content.</summary>
    public static class RegaliaUses
    {
        public const int Count = 15;

        public static RegaliaUse Of(RegaliaDefinition piece)
        {
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            RegaliaUse uses = RegaliaUse.None;
            foreach (StatId stat in piece.FlatStats) uses |= Of(stat);
            foreach (StatId stat in piece.PercentStats) uses |= Of(stat);
            foreach (StatId stat in piece.GrowthStats) uses |= Of(stat);
            if (piece.Grows != GrowsWith.Nothing) uses |= RegaliaUse.Grows;
            if (piece.Festers + piece.FestersBack > 0f) uses |= RegaliaUse.AntiHealing;
            if (piece.Rests + piece.Rallies > 0f) uses |= RegaliaUse.Healing;
            if (piece.Brawn > 0f) uses |= RegaliaUse.Damage | RegaliaUse.Power;
            if (piece.BiteShare > 0f) uses |= RegaliaUse.AntiHealth;
            return uses;
        }

        private static RegaliaUse Of(StatId stat) => stat switch
        {
            StatId.AttackDamage => RegaliaUse.Damage,
            StatId.AttackSpeed => RegaliaUse.AttackSpeed,
            StatId.AbilityPower => RegaliaUse.Power,
            StatId.ArmorPierce => RegaliaUse.Pierce,
            StatId.ResistPierce => RegaliaUse.Pierce,
            StatId.AttackSteal => RegaliaUse.LifeSteal,
            StatId.AbilitySteal => RegaliaUse.LifeSteal,
            StatId.MaxHealth => RegaliaUse.Health,
            StatId.Armor => RegaliaUse.Armor,
            StatId.Resist => RegaliaUse.Resist,
            StatId.HealthRegen => RegaliaUse.Healing,
            StatId.AbilityHaste => RegaliaUse.Haste,
            StatId.MaxResource => RegaliaUse.Mana,
            StatId.ResourceRegen => RegaliaUse.Mana,
            StatId.MoveSpeed => RegaliaUse.Speed,
            _ => RegaliaUse.None,
        };
    }
}
