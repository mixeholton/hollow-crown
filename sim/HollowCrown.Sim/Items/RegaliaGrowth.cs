using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// Pieces that grow while they are held (docs/BLUEPRINT.md, Regalia): by blows, falls, camps, minutes or duels, up to so many
    /// times. How often is counted in the slot and goes with the piece when it is sold. Called by the economy system,
    /// which knows who felled whom.
    /// </summary>
    public static class RegaliaGrowth
    {
        public const long MinuteTicks = 60 * SimInfo.TicksPerSecond;

        /// <summary>Puts a piece's stats on its owner as grown as it is.</summary>
        public static void Wear(Unit unit, RegaliaDefinition piece, ModifierSource source, int grown)
        {
            for (int i = 0; i < piece.FlatStats.Length; i++)
                unit.Stats.AddModifier(new StatModifier(piece.FlatStats[i], ModifierKind.Flat, piece.FlatValues[i], source));
            for (int i = 0; i < piece.PercentStats.Length; i++)
                unit.Stats.AddModifier(new StatModifier(piece.PercentStats[i], ModifierKind.PercentAdd, piece.PercentValues[i], source));
            for (int i = 0; grown > 0 && i < piece.GrowthStats.Length; i++)
                unit.Stats.AddModifier(new StatModifier(piece.GrowthStats[i], ModifierKind.Flat, piece.GrowthValues[i] * grown, source));
            if (piece.Brawn > 0f) Brawn.Give(unit, piece.Brawn, source); // last: of the health it gives itself too
        }

        /// <summary>Everything this Claimant holds that grows with <paramref name="what"/> grows once.</summary>
        public static void Count(Unit unit, GrowsWith what)
        {
            for (int s = 0; s < Inventory.Slots; s++)
                if (unit.Regalia[s] is RegaliaDefinition piece && piece.Grows == what) Grow(unit, s, piece);
        }

        /// <summary>Once a tick: what grows with time, each piece by its own minutes.</summary>
        public static void Tick(Unit unit, long tick)
        {
            for (int s = 0; s < Inventory.Slots; s++)
                if (unit.Regalia[s] is RegaliaDefinition piece && piece.Grows == GrowsWith.Minutes &&
                    tick > unit.Regalia.HeldSince(s) && (tick - unit.Regalia.HeldSince(s)) % MinuteTicks == 0) Grow(unit, s, piece);
        }

        public const float DuelEverySeconds = 8f;
        private static readonly long DuelEveryTicks = SimInfo.SecondsToTicks(DuelEverySeconds);

        /// <summary>It has traded blows with an enemy Claimant: what grows with duels grows, once in a while.</summary>
        public static void Duel(Unit unit, long tick)
        {
            if (tick < unit.Regalia.DuelReadyAt || !unit.Regalia.Duels) return;
            unit.Regalia.DuelReadyAt = tick + DuelEveryTicks;
            Count(unit, GrowsWith.Duels);
        }

        private static void Grow(Unit unit, int slot, RegaliaDefinition piece)
        {
            int grown = unit.Regalia.Grown(slot);
            if (grown >= piece.GrowsMost) return;
            float health = unit.Stats.Get(StatId.MaxHealth), resource = unit.Stats.Get(StatId.MaxResource);
            ModifierSource source = unit.Regalia.SourceAt(slot);
            unit.Stats.RemoveSource(source);
            unit.Regalia.SetGrown(slot, grown + 1);
            Wear(unit, piece, source, grown + 1);
            if (unit.IsDead) return;
            // What it gains is full, as at a level-up.
            unit.Fill(unit.Stats.Get(StatId.MaxHealth) - health);
            unit.AddResource(System.Math.Max(0f, unit.Stats.Get(StatId.MaxResource) - resource));
        }
    }
}
