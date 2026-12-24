using System;
using HollowCrown.Sim.Claimants;

namespace HollowCrown.Sim.Items
{
    /// <summary>Why the shop will not sell a piece, gold aside.</summary>
    public enum ShopRefusal : byte
    {
        None,
        /// <summary>All six slots are full and none holds anything cheaper to hand in.</summary>
        NoRoom,
        /// <summary>One of each finished piece.</summary>
        HasIt,
        /// <summary>One pair of boots, and those worn are the same or the better.</summary>
        WearsBoots,
        /// <summary>Not yet at the level it is sold from.</summary>
        LevelTooLow,
        /// <summary>One draught at a time; the next in the last minute of this one.</summary>
        StillDrunk,
        /// <summary>As many of that device as one can carry.</summary>
        CarriesEnough,
        /// <summary>Sold to the hunter, and one's role is another.</summary>
        NotTheHunter,
        /// <summary>One piece of the hunt, and the one held is the same or the better.</summary>
        HuntsAlready,
    }

    /// <summary>
    /// What buying a piece would come to now. The one place that says so: the server buys by it, the player's shop
    /// shows it and bots reckon with it. Parts held come off the price. With no slot left the cheapest piece held is
    /// handed in at its selling price, if it costs less than the new one and is neither boots nor of the hunt: one that
    /// grows only when there is no other, for its growth is lost. Boots are handed in for other boots that cost no less,
    /// and so is a piece of the hunt for another.
    /// </summary>
    public readonly struct Deal
    {
        /// <summary>In the last minute of a draught the next may be drunk.</summary>
        public const int DrinkAgainTicks = 60 * SimInfo.TicksPerSecond;

        /// <summary>The gold it takes, parts and what is handed in taken off.</summary>
        public readonly int Price;
        /// <summary>The slots whose pieces go into it: one bit each.</summary>
        public readonly int UsedSlots;
        /// <summary>The slot whose piece is handed in; −1 for none.</summary>
        public readonly int HandedIn;
        public readonly ShopRefusal Refusal;

        private Deal(int price, int usedSlots, int handedIn, ShopRefusal refusal)
        {
            Price = price;
            UsedSlots = usedSlots;
            HandedIn = handedIn;
            Refusal = refusal;
        }

        /// <param name="held">The six slots.</param>
        /// <param name="draughtTicks">How long the draught it is under still works; 0 for none.</param>
        /// <param name="carried">For a device: how many of it are carried.</param>
        /// <param name="role">The buyer's role; null: whatever it is, it may buy this.</param>
        public static Deal For(RegaliaCatalogue catalogue, ReadOnlySpan<RegaliaDefinition?> held, RegaliaDefinition piece, int level, long draughtTicks, int carried = 0,
                               ClaimantRole? role = null)
        {
            if (piece.Kind == RegaliaKind.Hunt && role != null && role != Hunting.Role) return new Deal(piece.Cost, 0, -1, ShopRefusal.NotTheHunter);
            if (level < piece.FromLevel) return new Deal(piece.Cost, 0, -1, ShopRefusal.LevelTooLow);
            if (piece.Kind == RegaliaKind.Draught)
                return new Deal(piece.Cost, 0, -1, draughtTicks > DrinkAgainTicks ? ShopRefusal.StillDrunk : ShopRefusal.None);

            if (piece.Device != null) return new Deal(piece.Cost, 0, -1, carried >= piece.Device.Ability.MaxRank ? ShopRefusal.CarriesEnough : ShopRefusal.None);

            int price = Shop.PriceFor(held, piece, out int used), handedIn = -1;
            int other = Excluded(held, piece, used);
            if (other >= 0)
            {
                if (!piece.IsOneOfItsKind) return new Deal(price, used, -1, ShopRefusal.HasIt);
                if (held[other] == piece || held[other]!.Cost > piece.Cost)
                    return new Deal(price, used, -1, piece.Kind == RegaliaKind.Boots ? ShopRefusal.WearsBoots : ShopRefusal.HuntsAlready);
                handedIn = other;
            }
            else if (Shop.SlotFor(held, used) < 0)
            {
                handedIn = Cheapest(held, piece.Cost);
                if (handedIn < 0) return new Deal(price, used, -1, ShopRefusal.NoRoom);
            }
            if (handedIn >= 0) price = Math.Max(0, price - catalogue.SellPriceOf(held[handedIn]!)); // a swap never pays out
            return new Deal(price, used, handedIn, ShopRefusal.None);
        }

        /// <summary>The slot of a piece that may not be held beside this one; −1 for none.</summary>
        private static int Excluded(ReadOnlySpan<RegaliaDefinition?> held, RegaliaDefinition piece, int used)
        {
            for (int s = 0; s < held.Length; s++)
                if ((used & (1 << s)) == 0 && held[s] is RegaliaDefinition other && piece.Excludes(other)) return s;
            return -1;
        }

        private static int Cheapest(ReadOnlySpan<RegaliaDefinition?> held, int below)
        {
            int at = -1;
            for (int s = 0; s < held.Length; s++)
            {
                if (!(held[s] is RegaliaDefinition piece) || piece.IsOneOfItsKind || piece.Cost >= below) continue;
                if (at < 0 || GoesFirst(piece, held[at]!)) at = s;
            }
            return at;
        }

        private static bool GoesFirst(RegaliaDefinition piece, RegaliaDefinition than)
        {
            bool grows = piece.Grows != GrowsWith.Nothing, other = than.Grows != GrowsWith.Nothing;
            return grows == other ? piece.Cost < than.Cost : other;
        }
    }
}
