using HollowCrown.Net;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One piece of Regalia as the shop offers it to the player now.</summary>
    public struct ShopOffer
    {
        public RegaliaDefinition Definition;
        /// <summary>What it costs with the parts owned, and what is handed in, taken off.</summary>
        public int Price;
        /// <summary>The slots whose pieces would be used up: one bit each.</summary>
        public int UsedSlots;
        /// <summary>The slot whose piece would be handed in for it; −1 for none.</summary>
        public int HandedIn;
        /// <summary>Why it is not to be had now, gold and place aside.</summary>
        public ShopRefusal Refusal;
        public bool Affordable;
        /// <summary>The server would sell it now: the shop is open, nothing speaks against it and the gold is there.</summary>
        public bool CanBuy;
        /// <summary>What a press costs that buys parts of it, the whole being out of reach; 0 when it buys none.</summary>
        public int PartsPrice;
        /// <summary>A press on it buys something.</summary>
        public bool Sells => CanBuy || PartsPrice > 0;
    }

    /// <summary>
    /// The shop as the player sees it (M6 HUD c), from the own Claimant's snapshots by the server's own rules
    /// (<see cref="Shop"/>). Prices are told anywhere; buying and selling need the shop open. Part of
    /// <see cref="OwnHud"/>. No Unity, no allocation per update.
    /// </summary>
    public sealed class OwnShop
    {
        private readonly Shop _shop;
        private readonly ShopOffer[] _offers;
        private readonly int[] _sell = new int[Inventory.Slots];
        private readonly int[] _parts = new int[Shop.MostParts];
        private readonly RegaliaDefinition?[] _held = new RegaliaDefinition?[Inventory.Slots];
        private int _gold;

        /// <summary>It sells wherever one stands, as the server's does in a practice match.</summary>
        internal bool SellsEverywhere { set => _shop.SellsEverywhere = value; }

        internal OwnShop(GameContent content)
        {
            _shop = new Shop(content.Map, content.Regalia, content.Spells);
            _offers = new ShopOffer[content.Regalia.Count];
            for (int i = 0; i < _offers.Length; i++) _offers[i].Definition = content.Regalia[i];
            Close();
        }

        /// <summary>Near the own fountain, or fallen; anywhere in a practice match.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>A piece of the hunt is among those held.</summary>
        public bool HoldsHunt { get; private set; }

        /// <summary>Every piece there is, by its place in the catalogue: what a buy command names.</summary>
        public int Count => _offers.Length;
        public ref readonly ShopOffer this[int regalia] => ref _offers[regalia];

        /// <summary>The piece whose buying, or whose sale, can be undone now; null for none.</summary>
        public RegaliaDefinition? Undoes { get; private set; }
        /// <summary>It is a sale that would be undone.</summary>
        public bool UndoesSale { get; private set; }
        /// <summary>Only parts of that piece were bought: it is not among those held.</summary>
        public bool UndoesParts => Undoes != null && !UndoesSale && System.Array.IndexOf(_held, Undoes) < 0;

        /// <summary>What selling this slot pays; 0 when it is empty.</summary>
        public int SellPrice(int slot) => _sell[slot];

        /// <summary>The parts a press on this one buys, in their order; empty if it buys the whole, or nothing.</summary>
        public System.ReadOnlySpan<int> PartsOf(int regalia)
        {
            if (_offers[regalia].PartsPrice == 0) return default;
            return new System.ReadOnlySpan<int>(_parts, 0, _shop.PartsInReach(_held, _gold, _offers[regalia].Definition, _parts, out _));
        }

        internal void Update(in UnitView me, RegaliaDefinition?[] regalia, ClaimantPrivate own)
        {
            IsOpen = _shop.CanShop(me.Role, me.Team, me.Position, me.IsDead);
            int gold = _gold = own.Gold;
            Undoes = IsOpen && own.Undoes > 0 ? _shop.Catalogue[own.Undoes - 1] : null;
            UndoesSale = Undoes != null && own.UndoesSale;
            System.Array.Copy(regalia, _held, _held.Length);
            for (int i = 0; i < _offers.Length; i++)
            {
                ref ShopOffer o = ref _offers[i];
                Deal deal = Deal.For(_shop.Catalogue, regalia, o.Definition, me.Level, own.DraughtTicks,
                    o.Definition.Device == null ? 0 : own.Ranks[o.Definition.Device.Slot], own.Calling);
                o.Price = deal.Price;
                o.UsedSlots = deal.UsedSlots;
                o.HandedIn = deal.HandedIn;
                o.Refusal = deal.Refusal;
                o.Affordable = gold >= o.Price;
                o.CanBuy = IsOpen && o.Affordable && o.Refusal == ShopRefusal.None;
                o.PartsPrice = 0;
                if (IsOpen && !o.Affordable && o.Refusal == ShopRefusal.None) _shop.PartsInReach(regalia, gold, o.Definition, _parts, out o.PartsPrice);
            }
            HoldsHunt = false;
            for (int s = 0; s < _sell.Length; s++)
            {
                _sell[s] = regalia[s] is RegaliaDefinition piece ? _shop.Catalogue.SellPriceOf(piece) : 0;
                HoldsHunt |= regalia[s]?.Kind == RegaliaKind.Hunt;
            }
        }

        /// <summary>No Claimant to shop for: full prices, nothing to buy or sell.</summary>
        internal void Close()
        {
            IsOpen = HoldsHunt = UndoesSale = false;
            Undoes = null;
            for (int i = 0; i < _offers.Length; i++)
                _offers[i] = new ShopOffer { Definition = _offers[i].Definition, Price = _offers[i].Definition.Cost, HandedIn = -1 };
            System.Array.Clear(_sell, 0, _sell.Length);
        }
    }
}
