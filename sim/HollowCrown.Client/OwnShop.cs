using HollowCrown.Net;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One piece of Regalia as the shop offers it to the player now.</summary>
    public struct ShopOffer
    {
        public RegaliaDefinition Definition;
        /// <summary>What it costs with the parts owned taken off.</summary>
        public int Price;
        /// <summary>The slots whose pieces would be used up: one bit each.</summary>
        public int UsedSlots;
        public bool Affordable;
        /// <summary>A slot is free, or becomes free as the parts are used up.</summary>
        public bool HasRoom;
        /// <summary>It does not double what is held: one of each finished piece, one pair of boots.</summary>
        public bool MayHold;
        /// <summary>The server would sell it now: the shop is open, it may be held, and the gold and the room are there.</summary>
        public bool CanBuy;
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

        internal OwnShop(GameContent content)
        {
            _shop = new Shop(content.Map, content.Regalia);
            _offers = new ShopOffer[content.Regalia.Count];
            for (int i = 0; i < _offers.Length; i++) _offers[i].Definition = content.Regalia[i];
            Close();
        }

        /// <summary>Near the own fountain, or fallen.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Every piece there is, by its place in the catalogue: what a buy command names.</summary>
        public int Count => _offers.Length;
        public ref readonly ShopOffer this[int regalia] => ref _offers[regalia];

        /// <summary>What selling this slot pays; 0 when it is empty.</summary>
        public int SellPrice(int slot) => _sell[slot];

        internal void Update(in UnitView me, RegaliaDefinition?[] regalia, int gold)
        {
            IsOpen = _shop.CanShop(me.Role, me.Team, me.Position, me.IsDead);
            for (int i = 0; i < _offers.Length; i++)
            {
                ref ShopOffer o = ref _offers[i];
                o.Price = Shop.PriceFor(regalia, o.Definition, out o.UsedSlots);
                o.Affordable = gold >= o.Price;
                o.HasRoom = Shop.SlotFor(regalia, o.UsedSlots) >= 0;
                o.MayHold = Shop.MayHold(regalia, o.Definition, o.UsedSlots);
                o.CanBuy = IsOpen && o.Affordable && o.HasRoom && o.MayHold;
            }
            for (int s = 0; s < _sell.Length; s++) _sell[s] = regalia[s] is RegaliaDefinition piece ? _shop.SellPriceOf(piece) : 0;
        }

        /// <summary>No Claimant to shop for: full prices, nothing to buy or sell.</summary>
        internal void Close()
        {
            IsOpen = false;
            for (int i = 0; i < _offers.Length; i++)
                _offers[i] = new ShopOffer { Definition = _offers[i].Definition, Price = _offers[i].Definition.Cost };
            System.Array.Clear(_sell, 0, _sell.Length);
        }
    }
}
