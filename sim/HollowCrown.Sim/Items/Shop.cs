using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// Buying and selling Regalia (docs/BLUEPRINT.md §13). A Claimant shops within the catalogue's shop range of its
    /// team's spawn point, or anywhere while dead. Buying uses up owned components of the piece (one slot each) and
    /// charges the full price minus their prices; with no slot free an old piece is handed in (<see cref="Deal"/>). What
    /// the purse does not reach is begun instead: whatever parts of it can be paid, the dearest first. A
    /// draught is drunk on the spot (<see cref="Draughts"/>). Selling pays back the sell refund of the full price. What was
    /// bought or sold in this visit can be undone (<see cref="Trades"/>). Commands reach these through <see cref="Commands.CommandSystem"/>.
    /// </summary>
    public sealed class Shop
    {
        /// <summary>The most purchases one press comes to: no piece has more parts, and theirs, than this.</summary>
        public const int MostParts = 12;

        private readonly Vec2[] _shopOf = new Vec2[3];
        private readonly RegaliaDefinition?[] _trial = new RegaliaDefinition?[Inventory.Slots];
        private readonly int[] _parts = new int[MostParts];

        public Shop(MapDefinition map, RegaliaCatalogue catalogue, Spells.SpellCatalogue? spells = null)
        {
            Catalogue = catalogue;
            Spells = spells;
            for (int i = 0; i < map.Spawns.Count; i++) _shopOf[(int)map.Spawns[i].Team] = map.Spawns[i].Position;
        }

        public RegaliaCatalogue Catalogue { get; }
        /// <summary>The spells to choose from; null in a world without.</summary>
        public Spells.SpellCatalogue? Spells { get; }

        public Vec2 ShopOf(TeamId team) => _shopOf[(int)team];

        public bool CanShop(Unit unit) => CanShop(unit.Role, unit.Team, unit.Position, unit.IsDead);

        /// <summary>It sells to a Claimant wherever it stands, as in a practice match.</summary>
        public bool SellsEverywhere { get; set; }

        /// <summary>Whether a unit of this role, team and place may shop now: a Claimant dead or near its own shop.</summary>
        public bool CanShop(UnitRole role, TeamId team, Vec2 position, bool isDead) =>
            role == UnitRole.Claimant && (isDead || SellsEverywhere || (team != TeamId.Neutral &&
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

        /// <summary>Where a bought piece goes: the first slot free once the used ones are; −1 without room.</summary>
        public static int SlotFor(System.ReadOnlySpan<RegaliaDefinition?> inventory, int usedSlots)
        {
            for (int s = 0; s < Inventory.Slots; s++)
                if ((usedSlots & (1 << s)) != 0 || inventory[s] == null) return s;
            return -1;
        }

        /// <summary>What <paramref name="regalia"/> would come to for this unit now.</summary>
        public Deal DealFor(Unit unit, RegaliaDefinition regalia, long tick) =>
            Deal.For(Catalogue, unit.Regalia.AsSpan(), regalia, unit.Stats.Level, unit.Regalia.DraughtTicks(tick),
                regalia.Device == null ? 0 : unit.Abilities[regalia.Device.Slot].Rank, unit.Calling);

        /// <summary>
        /// What <paramref name="gold"/> buys towards a piece it is not enough for: the dearest part in reach, and again,
        /// until none is. Nothing is handed in for a part, so it ends when the slots are full. Their places in the
        /// catalogue go to <paramref name="into"/> in the order they are bought.
        /// </summary>
        /// <returns>How many there are.</returns>
        public int PartsInReach(System.ReadOnlySpan<RegaliaDefinition?> held, int gold, RegaliaDefinition regalia, int[] into, out int price)
        {
            held.CopyTo(_trial);
            price = 0;
            int count = 0;
            while (count < into.Length && DearestPart(Catalogue, _trial, gold - price, regalia) is RegaliaDefinition part)
            {
                Deal deal = Deal.For(Catalogue, _trial, part, 0, 0);
                int at = SlotFor(_trial, deal.UsedSlots);
                for (int s = 0; s < _trial.Length; s++) if ((deal.UsedSlots & (1 << s)) != 0) _trial[s] = null;
                _trial[at] = part;
                price += deal.Price;
                into[count++] = part.Index;
            }
            return count;
        }

        /// <summary>The dearest part still wanting for a piece that this gold buys without handing anything in; null for none.</summary>
        public static RegaliaDefinition? DearestPart(RegaliaCatalogue catalogue, System.ReadOnlySpan<RegaliaDefinition?> held, int gold, RegaliaDefinition piece)
        {
            RegaliaDefinition? best = null;
            int taken = 0;
            DearestPart(catalogue, held, gold, piece, ref taken, ref best);
            return best;
        }

        private static void DearestPart(RegaliaCatalogue catalogue, System.ReadOnlySpan<RegaliaDefinition?> held, int gold, RegaliaDefinition piece, ref int taken, ref RegaliaDefinition? best)
        {
            for (int c = 0; c < piece.Components.Length; c++)
            {
                RegaliaDefinition part = piece.Components[c];
                if (Take(held, part, ref taken)) continue; // has it
                Deal deal = Deal.For(catalogue, held, part, 0, 0);
                if (deal.Refusal == ShopRefusal.None && deal.HandedIn < 0 && gold >= deal.Price && (best == null || part.Cost > best.Cost)) best = part;
                DearestPart(catalogue, held, gold, part, ref taken, ref best);
            }
        }

        /// <summary>Buys the piece, or as much of it as can be paid; false if that is nothing.</summary>
        public bool TryBuy(World world, Unit unit, int regaliaIndex)
        {
            if (regaliaIndex < 0 || regaliaIndex >= Catalogue.Count || !CanShop(unit)) return false;
            RegaliaDefinition regalia = Catalogue[regaliaIndex];
            Deal deal = DealFor(unit, regalia, world.Tick);
            if (deal.Refusal != ShopRefusal.None) return false;
            if (regalia.Device != null || regalia.Kind == RegaliaKind.Draught)
            {
                // Used up, or soon set down: nothing before it can be undone either, for its gold is gone.
                if (unit.Gold < deal.Price || !Buy(world, unit, regalia, deal)) return false;
                unit.Regalia.Trades?.Forget();
                return true;
            }
            int gold = unit.Gold, count = gold >= deal.Price ? 0 : PartsInReach(unit.Regalia.AsSpan(), gold, regalia, _parts, out _);
            if (gold < deal.Price && count == 0) return false;
            Trades trades = unit.Regalia.KeepTrades();
            trades.Begin(unit.Regalia, count == 1 ? Catalogue[_parts[0]] : regalia, sale: false);
            if (count == 0) Buy(world, unit, regalia, deal);
            for (int i = 0; i < count; i++) Buy(world, unit, Catalogue[_parts[i]], DealFor(unit, Catalogue[_parts[i]], world.Tick));
            trades.Settle(gold - unit.Gold);
            return true;
        }

        /// <summary>Undoes the last of what was bought and sold in this visit.</summary>
        public bool TryUndo(Unit unit) => CanShop(unit) && unit.Regalia.Trades is Trades trades && trades.Undo(unit);

        private static bool Buy(World world, Unit unit, RegaliaDefinition regalia, in Deal deal)
        {
            if (regalia.Device != null && (unit.Abilities[regalia.Device.Slot].Definition != regalia.Device.Ability || !unit.Abilities.Learn(regalia.Device.Slot))) return false;
            unit.Gold -= deal.Price;
            if (regalia.Device != null) return true;
            if (regalia.Kind == RegaliaKind.Draught)
            {
                Draughts.Drink(world, unit, regalia);
                return true;
            }
            int gone = deal.UsedSlots | (deal.HandedIn < 0 ? 0 : 1 << deal.HandedIn);
            int target = SlotFor(unit.Regalia.AsSpan(), gone);
            for (int s = 0; s < Inventory.Slots; s++)
                if ((gone & (1 << s)) != 0) Remove(unit, s);
            Add(world, unit, target, regalia);
            return true;
        }

        /// <summary>Puts a spell in one of the two slots for them; <paramref name="code"/> as <see cref="Command.Choose"/> has it.</summary>
        public bool TryChoose(Unit unit, int code) => Spells != null && CanShop(unit) && Spells.Choose(unit, code);

        /// <summary>
        /// Takes this role from now on. Whoever holds a piece of the hunt sells it first: it is made for the hunter alone.
        /// </summary>
        public bool TryServe(Unit unit, int role)
        {
            if (role < 0 || role >= ClaimantCatalogue.Roles || (int)unit.Calling == role || !CanShop(unit) || Hunting.Holds(unit)) return false;
            unit.Calling = (ClaimantRole)role;
            unit.Regalia.Trades?.Forget(); // a piece of the hunt sold for it does not come back
            return true;
        }

        public bool TrySell(Unit unit, int slot)
        {
            if (!Inventory.IsValidSlot(slot) || !CanShop(unit)) return false;
            RegaliaDefinition? regalia = unit.Regalia[slot];
            if (regalia == null) return false;
            Trades trades = unit.Regalia.KeepTrades();
            trades.Begin(unit.Regalia, regalia, sale: true);
            Remove(unit, slot);
            unit.Gold += Catalogue.SellPriceOf(regalia);
            trades.Settle(-Catalogue.SellPriceOf(regalia));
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
