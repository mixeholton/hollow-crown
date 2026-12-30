using System;
using System.Collections.Generic;

namespace HollowCrown.Sim.Items
{
    /// <summary>A way one may go with the next piece.</summary>
    public enum AdviceWay : byte
    {
        /// <summary>To hit harder at once.</summary>
        Strikes,
        /// <summary>To take less of what they deal.</summary>
        Guards,
        /// <summary>To make their healing less.</summary>
        Festers,
        /// <summary>To live by what one takes.</summary>
        Steals,
        /// <summary>To be stronger later.</summary>
        Grows,
        /// <summary>To get through their armor or resist.</summary>
        Pierces,
        /// <summary>To be healed when nearly down.</summary>
        Saves,
        /// <summary>To take a share of their great health.</summary>
        Bites,
    }

    /// <summary>What sort of pieces a Claimant lives by.</summary>
    public enum Buyer : byte
    {
        Blade,
        Candle,
        /// <summary>A Tank.</summary>
        Guard,
        /// <summary>One who helps: a Healer, a Protector, a Control.</summary>
        Aid,
    }

    /// <summary>The pieces for each way and each buyer, the best first: what the content names under <c>ways</c>, and its <see cref="RegaliaAnswers"/>.</summary>
    public sealed class RegaliaWays
    {
        public const int Count = 8, Buyers = 4;
        private readonly RegaliaDefinition[][] _pieces = new RegaliaDefinition[Count * Buyers][];

        internal RegaliaWays()
        {
            for (int i = 0; i < _pieces.Length; i++) _pieces[i] = Array.Empty<RegaliaDefinition>();
        }

        /// <summary>Empty if there is none, and for those that hang on the enemies: guards and piercing pieces are the answers'.</summary>
        public IReadOnlyList<RegaliaDefinition> For(AdviceWay way, Buyer buyer) => _pieces[(int)way * Buyers + (int)buyer];

        internal RegaliaDefinition[] Of(AdviceWay way, Buyer buyer) => _pieces[(int)way * Buyers + (int)buyer];
        internal void Set(AdviceWay way, Buyer buyer, RegaliaDefinition[] pieces) => _pieces[(int)way * Buyers + (int)buyer] = pieces;

        /// <summary>The piece against their healing for such a buyer; not one of armor against those who deal more magic. Null for none.</summary>
        internal RegaliaDefinition? Against(BuildAdvice advice)
        {
            foreach (RegaliaDefinition piece in Of(AdviceWay.Festers, advice.Buyer))
                if (advice.PhysicalShare >= 0.5f || !(piece.FestersBack > 0f)) return piece;
            return null;
        }

        /// <summary>The use of a piece that goes this way; one that saves has none of its own.</summary>
        public static bool Goes(RegaliaDefinition piece, AdviceWay way)
        {
            RegaliaUse uses = RegaliaUses.Of(piece);
            return way switch
            {
                AdviceWay.Strikes => piece.Grows == GrowsWith.Nothing && (uses & (RegaliaUse.Damage | RegaliaUse.Power)) != 0 && (uses & (RegaliaUse.LifeSteal | RegaliaUse.AntiHealing | RegaliaUse.Pierce | RegaliaUse.AntiHealth)) == 0 && !(piece.Rallies > 0f),
                AdviceWay.Guards => piece.Kind == RegaliaKind.Guard && (uses & (RegaliaUse.Armor | RegaliaUse.Resist)) != 0,
                AdviceWay.Festers => (uses & RegaliaUse.AntiHealing) != 0,
                AdviceWay.Steals => (uses & RegaliaUse.LifeSteal) != 0,
                AdviceWay.Grows => (uses & RegaliaUse.Grows) != 0,
                AdviceWay.Pierces => (uses & RegaliaUse.Pierce) != 0,
                AdviceWay.Bites => (uses & RegaliaUse.AntiHealth) != 0,
                _ => piece.Rallies > 0f,
            };
        }
    }
}
