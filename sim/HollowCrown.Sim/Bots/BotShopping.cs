using System.Collections.Generic;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Items;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What a bot buys: what the <see cref="BuildAdvisor"/> says is best for its Claimant in this match, one after the other. While it
    /// cannot pay for the next whole it buys the dearest part of it that it can; with nothing of it in reach it saves.
    /// It holds to the build however rich it is, and hands in only what is no part of it; when it has it all it drinks
    /// the draught at the build's end whenever it can. One purchase each time it thinks.
    /// </summary>
    public static class BotShopping
    {
        /// <param name="advice">The bot's own, written anew.</param>
        public static void Shop(BotContext context, LaneSeat seat, BuildAdvice advice)
        {
            Shop? shop = context.Shop;
            BotSelf me = context.Me;
            if (shop == null || seat.Advisor == null || !shop.CanShop(me.Role, me.Team, me.Position, me.IsDead)) return;
            seat.Advisor.Advise(seat.Claimant, me.Id, me.Team, me.Level, me.Regalia, context.News.Muster, advice);
            int piece = Next(shop.Catalogue, me.Regalia, me.Gold, me.Level, me.DraughtTicks, advice);
            if (piece < 0) piece = BotDevices.ToBuy(shop.Catalogue, me);
            if (piece >= 0) context.Commands.Enqueue(Command.Buy(me.Id, piece));
        }

        /// <summary>The place in the catalogue of what to buy now with this purse; −1 for nothing.</summary>
        public static int Next(RegaliaCatalogue catalogue, RegaliaDefinition?[] held, int gold, int level, long draughtTicks, IReadOnlyList<RegaliaDefinition> build)
        {
            for (int i = 0; i < build.Count; i++)
            {
                if (Holds(held, build[i])) continue;
                Deal deal = Deal.For(catalogue, held, build[i], level, draughtTicks);
                if (deal.Refusal == ShopRefusal.None && gold >= deal.Price && (deal.HandedIn < 0 || !Wants(build, held[deal.HandedIn]!))) return build[i].Index;
                RegaliaDefinition? part = null;
                int taken = 0;
                DearestPart(catalogue, held, gold, build[i], ref taken, ref part);
                return part == null ? -1 : part.Index;
            }
            return -1;
        }

        private static void DearestPart(RegaliaCatalogue catalogue, RegaliaDefinition?[] held, int gold, RegaliaDefinition piece, ref int taken, ref RegaliaDefinition? best)
        {
            for (int c = 0; c < piece.Components.Length; c++)
            {
                RegaliaDefinition part = piece.Components[c];
                if (Items.Shop.Take(held, part, ref taken)) continue; // has it
                Deal deal = Deal.For(catalogue, held, part, 0, 0);
                if (deal.Refusal == ShopRefusal.None && deal.HandedIn < 0 && gold >= deal.Price && (best == null || part.Cost > best.Cost)) best = part;
                DearestPart(catalogue, held, gold, part, ref taken, ref best);
            }
        }

        private static bool Wants(IReadOnlyList<RegaliaDefinition> build, RegaliaDefinition piece)
        {
            for (int i = 0; i < build.Count; i++) if (build[i] == piece) return true;
            return false;
        }

        private static bool Holds(RegaliaDefinition?[] held, RegaliaDefinition piece)
        {
            for (int s = 0; s < held.Length; s++) if (held[s] == piece) return true;
            return false;
        }
    }
}
