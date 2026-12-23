using System;
using System.Collections.Generic;
using System.Text;
using HollowCrown.Sim.Items;

namespace HollowCrown.Client
{
    /// <summary>What the shop says about a piece besides its name, price and stats.</summary>
    public static class ShopText
    {
        private static readonly string[] Places = { "1st", "2nd", "3rd", "4th", "5th", "6th" };

        /// <summary>The heading over a shelf.</summary>
        public static string Shelf(RegaliaKind kind) => kind switch
        {
            RegaliaKind.Part => "Parts: cheap, and what the rest is made of",
            RegaliaKind.Blade => "Blades: attack damage and attack speed",
            RegaliaKind.Candle => "Candles: ability power and mana",
            RegaliaKind.Guard => "Guard: health, armor and resist",
            RegaliaKind.Aid => "Aid: haste and regeneration",
            _ => "Boots: one pair at a time",
        };

        /// <summary>The piece's place in what suits this Claimant, from 0; −1 if it is not in it.</summary>
        public static int PlaceInBuild(OwnHud hud, RegaliaDefinition piece)
        {
            IReadOnlyList<RegaliaDefinition> build = hud.Build;
            for (int i = 0; i < build.Count; i++) if (build[i] == piece) return i;
            return -1;
        }

        /// <summary>
        /// A line each, those that apply: how it grows, what it is made of and goes into, whether it suits the Claimant,
        /// and why one may not have it now though the gold is there.
        /// </summary>
        /// <param name="slot">The inventory slot that holds it; −1 for one on offer.</param>
        public static string About(OwnHud hud, RegaliaDefinition piece, int slot = -1)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            var text = new StringBuilder();
            Line(text, HudText.Growth(piece, slot < 0 ? -1 : hud.Grown(slot)));
            if (piece.Components.Length > 0) Line(text, "Made from " + Names(piece.Components) + ".");
            var into = new List<RegaliaDefinition>();
            for (int i = 0; i < hud.Shop.Count; i++)
                if (Array.IndexOf(hud.Shop[i].Definition.Components, piece) >= 0) into.Add(hud.Shop[i].Definition);
            if (into.Count > 0) Line(text, "Goes into " + Names(into) + ".");
            int place = PlaceInBuild(hud, piece);
            if (place >= 0) Line(text, $"Suits {HudText.ShortName(hud.Claimant!.Name)}: {Places[place]} to buy.");
            if (slot >= 0) return text.ToString();
            ShopOffer offer = hud.Shop[piece.Index];
            if (!offer.MayHold) Line(text, piece.Kind == RegaliaKind.Boots ? "You wear boots already." : "You have it already: one of each finished piece.");
            else if (!offer.HasRoom) Line(text, "No slot is free for it.");
            return text.ToString();
        }

        private static void Line(StringBuilder text, string line)
        {
            if (line.Length == 0) return;
            if (text.Length > 0) text.Append('\n');
            text.Append(line);
        }

        /// <summary>"2 Iron Band, Ruby Heart and Hourglass": those that are the same are counted.</summary>
        private static string Names(IReadOnlyList<RegaliaDefinition> pieces)
        {
            var names = new List<string>();
            for (int i = 0; i < pieces.Count; i++)
            {
                int same = 0, before = 0;
                for (int j = 0; j < pieces.Count; j++)
                {
                    if (pieces[j] != pieces[i]) continue;
                    same++;
                    if (j < i) before++;
                }
                if (before == 0) names.Add(same == 1 ? HudText.Name(pieces[i].Id) : same + " " + HudText.Name(pieces[i].Id));
            }
            var text = new StringBuilder();
            for (int i = 0; i < names.Count; i++) text.Append(i == 0 ? "" : i == names.Count - 1 ? " and " : ", ").Append(names[i]);
            return text.ToString();
        }
    }
}
