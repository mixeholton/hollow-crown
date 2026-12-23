using System.Collections.Generic;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Items;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What a bot buys: the pieces its catalogue names for its Claimant's first strength, one after the other. While it
    /// cannot pay for the next whole it buys the dearest part of it that it can; with nothing of it in reach it saves.
    /// It holds to the build however rich it is. One purchase each time it thinks.
    /// </summary>
    public static class BotShopping
    {
        public static void Shop(Shop? shop, CommandQueue commands, BotSelf me, IReadOnlyList<RegaliaDefinition> build)
        {
            if (shop == null || !shop.CanShop(me.Role, me.Team, me.Position, me.IsDead)) return;
            int piece = Next(me.Regalia, me.Gold, build);
            if (piece >= 0) commands.Enqueue(Command.Buy(me.Id, piece));
        }

        /// <summary>The place in the catalogue of what to buy now with this purse; −1 for nothing.</summary>
        public static int Next(RegaliaDefinition?[] held, int gold, IReadOnlyList<RegaliaDefinition> build)
        {
            for (int i = 0; i < build.Count; i++)
            {
                if (Holds(held, build[i])) continue;
                int price = Items.Shop.PriceFor(held, build[i], out int used);
                if (gold >= price && Items.Shop.SlotFor(held, used) >= 0) return build[i].Index;
                RegaliaDefinition? part = null;
                int taken = 0;
                DearestPart(held, gold, build[i], ref taken, ref part);
                return part == null ? -1 : part.Index;
            }
            return -1;
        }

        private static void DearestPart(RegaliaDefinition?[] held, int gold, RegaliaDefinition piece, ref int taken, ref RegaliaDefinition? best)
        {
            for (int c = 0; c < piece.Components.Length; c++)
            {
                RegaliaDefinition part = piece.Components[c];
                if (Items.Shop.Take(held, part, ref taken)) continue; // has it
                int price = Items.Shop.PriceFor(held, part, out int used);
                if (gold >= price && Items.Shop.SlotFor(held, used) >= 0 && (best == null || part.Cost > best.Cost)) best = part;
                DearestPart(held, gold, part, ref taken, ref best);
            }
        }

        private static bool Holds(RegaliaDefinition?[] held, RegaliaDefinition piece)
        {
            for (int s = 0; s < held.Length; s++) if (held[s] == piece) return true;
            return false;
        }
    }
}
