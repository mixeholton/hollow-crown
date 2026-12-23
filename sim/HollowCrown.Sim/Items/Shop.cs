using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// Buying and selling Regalia (docs/BLUEPRINT.md §13). A Claimant shops within the catalogue's shop range of its
    /// team's spawn point, or anywhere while dead. Buying uses up owned components of the piece (one slot each) and
    /// charges the full price minus their prices; it needs a free slot once the components are gone, and may not double a
    /// finished piece or a pair of boots. Selling pays
    /// back the sell refund of the full price. Commands reach these through <see cref="Commands.CommandSystem"/>.
    /// </summary>
    public sealed class Shop
    {
        private readonly Vec2[] _shopOf = new Vec2[3];

        public Shop(MapDefinition map, RegaliaCatalogue catalogue)
        {
            Catalogue = catalogue;
            for (int i = 0; i < map.Spawns.Count; i++) _shopOf[(int)map.Spawns[i].Team] = map.Spawns[i].Position;
        }

        public RegaliaCatalogue Catalogue { get; }

        public Vec2 ShopOf(TeamId team) => _shopOf[(int)team];

        public bool CanShop(Unit unit) => CanShop(unit.Role, unit.Team, unit.Position, unit.IsDead);

        /// <summary>Whether a unit of this role, team and place may shop now: a Claimant dead or near its own shop.</summary>
        public bool CanShop(UnitRole role, TeamId team, Vec2 position, bool isDead) =>
            role == UnitRole.Claimant && (isDead || (team != TeamId.Neutral &&
                Vec2.DistanceSquared(position, ShopOf(team)) <= Catalogue.ShopRange * Catalogue.ShopRange));

        /// <summary>The gold <paramref name="unit"/> would pay for <paramref name="regalia"/> now (components owned count).</summary>
        public static int PriceFor(Unit unit, RegaliaDefinition regalia, out int usedSlots) =>
            PriceFor(unit.Regalia.AsSpan(), regalia, out usedSlots);

        /// <summary>
        /// The gold an owner of <paramref name="inventory"/> (Regalia by slot) would pay for <paramref name="regalia"/>: its
        /// parts held come off, and for a part not held, the parts of that part.
        /// </summary>
        public static int PriceFor(System.ReadOnlySpan<RegaliaDefinition?> inventory, RegaliaDefinition regalia, out int usedSlots)
        {
            usedSlots = 0; // bit mask of the slots whose pieces would be used up
            return regalia.Cost - PartsHeld(inventory, regalia, ref usedSlots);
        }

        private static int PartsHeld(System.ReadOnlySpan<RegaliaDefinition?> inventory, RegaliaDefinition regalia, ref int usedSlots)
        {
            int worth = 0;
            for (int c = 0; c < regalia.Components.Length; c++)
            {
                RegaliaDefinition part = regalia.Components[c];
                worth += Take(inventory, part, ref usedSlots) ? part.Cost : PartsHeld(inventory, part, ref usedSlots);
            }
            return worth;
        }

        /// <summary>Marks the first slot not yet taken that holds <paramref name="piece"/>; false if there is none.</summary>
        internal static bool Take(System.ReadOnlySpan<RegaliaDefinition?> inventory, RegaliaDefinition piece, ref int taken)
        {
            for (int s = 0; s < Inventory.Slots; s++)
            {
                if ((taken & (1 << s)) != 0 || inventory[s] != piece) continue;
                taken |= 1 << s;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Whether <paramref name="regalia"/> may join what is held once the used slots are empty: one of each finished
        /// piece, one pair of boots (<see cref="RegaliaDefinition.Excludes"/>).
        /// </summary>
        public static bool MayHold(System.ReadOnlySpan<RegaliaDefinition?> inventory, RegaliaDefinition regalia, int usedSlots)
        {
            for (int s = 0; s < Inventory.Slots; s++)
                if ((usedSlots & (1 << s)) == 0 && inventory[s] is RegaliaDefinition held && regalia.Excludes(held)) return false;
            return true;
        }

        /// <summary>Where a bought piece goes: the first slot free once the used ones are; −1 without room.</summary>
        public static int SlotFor(System.ReadOnlySpan<RegaliaDefinition?> inventory, int usedSlots)
        {
            for (int s = 0; s < Inventory.Slots; s++)
                if ((usedSlots & (1 << s)) != 0 || inventory[s] == null) return s;
            return -1;
        }

        /// <summary>
        /// The gold paid back for <paramref name="regalia"/>. The cast to float is needed: Unity's Mono multiplies wider
        /// and would show 209 for the 210 the server pays (300 at 0.7).
        /// </summary>
        public int SellPriceOf(RegaliaDefinition regalia) => (int)(float)(regalia.Cost * Catalogue.SellRefund);

        public bool TryBuy(World world, Unit unit, int regaliaIndex)
        {
            if (regaliaIndex < 0 || regaliaIndex >= Catalogue.Count || !CanShop(unit)) return false;
            RegaliaDefinition regalia = Catalogue[regaliaIndex];
            int price = PriceFor(unit, regalia, out int used);
            if (unit.Gold < price || !MayHold(unit.Regalia.AsSpan(), regalia, used)) return false;

            int target = SlotFor(unit.Regalia.AsSpan(), used);
            if (target < 0) return false; // no room

            for (int s = 0; s < Inventory.Slots; s++)
                if ((used & (1 << s)) != 0) Remove(unit, s);
            unit.Gold -= price;
            Add(world, unit, target, regalia);
            return true;
        }

        public bool TrySell(Unit unit, int slot)
        {
            if (!Inventory.IsValidSlot(slot) || !CanShop(unit)) return false;
            RegaliaDefinition? regalia = unit.Regalia[slot];
            if (regalia == null) return false;
            Remove(unit, slot);
            unit.Gold += SellPriceOf(regalia);
            return true;
        }

        private static void Add(World world, Unit unit, int slot, RegaliaDefinition regalia)
        {
            ModifierSource source = world.NewModifierSource();
            unit.Regalia.Put(slot, regalia, source, world.Tick);
            RegaliaGrowth.Wear(unit, regalia, source, 0);
        }

        private static void Remove(Unit unit, int slot)
        {
            unit.Stats.RemoveSource(unit.Regalia.SourceAt(slot));
            unit.Regalia.Take(slot);
            unit.ClampHealth();
        }
    }
}
