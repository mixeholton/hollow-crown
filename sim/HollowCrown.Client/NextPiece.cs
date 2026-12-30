using System;
using HollowCrown.Sim.Items;

namespace HollowCrown.Client
{
    /// <summary>
    /// How far the player is with the piece of Regalia it works towards (<see cref="OwnAdvice.Goal"/>; the owner's note of
    /// 2026-12-29: "better visible in the shop what is yours and what is next"): what its parts held are worth, what the
    /// purse adds, and what is still wanting. Without a definition when there is nothing to save up for.
    /// </summary>
    public readonly struct NextPiece
    {
        public readonly RegaliaDefinition? Definition;
        /// <summary>Of its whole cost: paid already in parts, or in what is handed in for it; and to be had from the purse.</summary>
        public readonly int InParts, InGold;

        private NextPiece(RegaliaDefinition definition, int price, int gold)
        {
            Definition = definition;
            InParts = Math.Max(0, definition.Cost - price);
            InGold = Math.Min(Math.Max(0, gold), definition.Cost - InParts);
        }

        public int Cost => Definition?.Cost ?? 0;
        /// <summary>The gold still wanting.</summary>
        public int Left => Cost - InParts - InGold;
        public bool IsReady => Definition != null && Left == 0;
        /// <summary>From 0 to 1, how far: with the parts alone, and with the purse.</summary>
        public float PartsShare => Cost == 0 ? 0f : InParts / (float)Cost;
        public float Share => Cost == 0 ? 0f : (InParts + InGold) / (float)Cost;

        /// <summary>Nothing while the goal is not to be had for gold: no slot free, too low a level, a draught still at work.</summary>
        public static NextPiece Of(OwnAdvice advice, OwnShop shop, int gold)
        {
            if (advice == null) throw new ArgumentNullException(nameof(advice));
            if (shop == null) throw new ArgumentNullException(nameof(shop));
            if (advice.Goal < 0) return default;
            ref readonly ShopOffer offer = ref shop[advice.Build[advice.Goal].Index];
            return offer.Refusal == ShopRefusal.None ? new NextPiece(offer.Definition, offer.Price, gold) : default;
        }

        /// <summary>"800 paid in parts and 442 in your purse: 1258 gold more."</summary>
        public string Words()
        {
            if (Definition == null) return "";
            string parts = InParts > 0 ? $"{InParts} of its {Cost} gold is paid in what you hold" : $"It costs {Cost} gold";
            return parts + (IsReady ? ", and the rest is in your purse: go and buy it." : $", {InGold} is in your purse: {Left} more.");
        }
    }
}
