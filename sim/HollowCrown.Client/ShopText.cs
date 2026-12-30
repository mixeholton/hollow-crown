using System;
using System.Collections.Generic;
using System.Text;
using HollowCrown.Sim;
using HollowCrown.Sim.Items;

namespace HollowCrown.Client
{
    /// <summary>What the shop says about a piece besides its name, price and stats.</summary>
    public static class ShopText
    {
        private static readonly string[] Places = { "1st", "2nd", "3rd", "4th", "5th", "6th", "7th" };

        /// <summary>The heading over a shelf.</summary>
        public static string Shelf(RegaliaKind kind) => kind switch
        {
            RegaliaKind.Part => "Parts: cheap, and what the rest is made of",
            RegaliaKind.Blade => "Blades: attack damage and attack speed",
            RegaliaKind.Candle => "Candles: ability power and mana",
            RegaliaKind.Guard => "Guard: health, armor and resist",
            RegaliaKind.Aid => "Aid: haste and regeneration",
            RegaliaKind.Hunt => "The hunt: for the hunter alone, one at a time",
            RegaliaKind.Boots => "Boots: one pair at a time",
            RegaliaKind.Device => "To set down: carried apart, no slot needed",
            _ => "Draughts: drunk at once, no slot needed",
        };

        /// <summary>What a press on the undo button takes back; "" when there is nothing.</summary>
        public static string Undo(OwnShop shop) =>
            shop.Undoes == null ? "" : $"Undo: {(shop.UndoesParts ? "parts of " : "")}{HudText.Name(shop.Undoes.Id)} {(shop.UndoesSale ? "sold" : "bought")}";

        /// <summary>
        /// The word on a piece on the shelf that is more to the player than the rest: "yours", with how many of a part it
        /// holds; "next", what it works towards; "buy now", or "buy 2nd", the part to begin or go on with. Of others, the place in what is
        /// best for it, or nothing.
        /// </summary>
        public static string Badge(OwnHud hud, RegaliaDefinition piece)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            int held = Held(hud, piece), place = PlaceInBuild(hud, piece);
            if (piece.Index == hud.Advice.Next && (place < 0 || place != hud.Advice.Goal)) return held == 0 ? "buy now" : "buy " + (held + 1 < Places.Length ? Places[held] : "more");
            if (held > 0) return held == 1 ? "yours" : $"yours: {held}";
            return place < 0 ? "" : place == hud.Advice.Goal ? "next" : (place + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>How many of it the player holds.</summary>
        public static int Held(OwnHud hud, RegaliaDefinition piece)
        {
            int held = 0;
            foreach (RegaliaDefinition? one in hud.Held) if (one == piece) held++;
            return held;
        }

        /// <summary>The piece's place in what is best for this Claimant in this match, from 0; −1 if it is not in it.</summary>
        public static int PlaceInBuild(OwnHud hud, RegaliaDefinition piece) => hud.Advice.Build.PlaceOf(piece);

        /// <summary>
        /// A line each, those that apply: how it grows, what it goes into, whether it is advised and why,
        /// and why one may not have it now though the gold is there.
        /// </summary>
        /// <param name="slot">The inventory slot that holds it; −1 for one on offer.</param>
        public static string About(OwnHud hud, RegaliaDefinition piece, int slot = -1)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            var text = new StringBuilder();
            Line(text, HudText.Growth(piece, slot < 0 ? -1 : hud.Grown(slot)));
            if (piece.LastsTicks > 0) Line(text, $"Works for {piece.LastsTicks / SimInfo.TicksPerSecond / 60f:0.#} minutes, even if you fall. One at a time.");
            if (piece.Device != null) Line(text, AbilityText.Set(piece.Device) + $"\nYou carry {hud.Carried(piece.Device)} of {piece.Device.Ability.MaxRank}.");
            var into = new List<RegaliaDefinition>();
            for (int i = 0; i < hud.Shop.Count; i++)
                if (Array.IndexOf(hud.Shop[i].Definition.Components, piece) >= 0) into.Add(hud.Shop[i].Definition);
            if (into.Count > 0) Line(text, "Goes into " + Names(into) + ".");
            int place = PlaceInBuild(hud, piece);
            if (place >= 0) Line(text, $"Best for you, {Places[place]} to buy. {AdviceText.Why(hud, place)}");
            if (slot >= 0) return text.ToString();
            Line(text, Terms(hud, hud.Shop[piece.Index]));
            Line(text, Begin(hud, piece));
            return text.ToString();
        }

        /// <summary>What a press buys of a piece the gold does not reach for.</summary>
        private static string Begin(OwnHud hud, RegaliaDefinition piece)
        {
            var parts = new List<RegaliaDefinition>();
            foreach (int part in hud.Shop.PartsOf(piece.Index)) parts.Add(hud.Shop[part].Definition);
            if (parts.Count == 0) return "";
            return $"You are {hud.Shop[piece.Index].Price - hud.Gold} gold short. Press to begin it: {Names(parts)} for {hud.Shop[piece.Index].PartsPrice}.";
        }

        /// <summary>What is handed in for it, or why it is not to be had; empty if neither.</summary>
        private static string Terms(OwnHud hud, in ShopOffer offer)
        {
            switch (offer.Refusal)
            {
                case ShopRefusal.NoRoom: return "No slot is free, and you hold nothing cheaper to hand in.";
                case ShopRefusal.HasIt: return "You have it already: one of each finished piece.";
                case ShopRefusal.WearsBoots: return "You wear boots already.";
                case ShopRefusal.LevelTooLow: return $"Sold from level {offer.Definition.FromLevel}.";
                case ShopRefusal.CarriesEnough: return "You carry as many as you can: set one down first.";
                case ShopRefusal.NotTheHunter: return "Sold to the hunter alone: take that role first, beside your spells.";
                case ShopRefusal.HuntsAlready: return "You hold a piece of the hunt already: one at a time.";
                case ShopRefusal.StillDrunk: return "You are still under a draught: the next in its last minute.";
            }
            if (offer.HandedIn < 0) return "";
            RegaliaDefinition old = hud.Regalia(offer.HandedIn)!;
            string lost = hud.Grown(offer.HandedIn) > 0 ? ", and what it has grown is lost" : "";
            return $"Your {HudText.Name(old.Id)} is handed in for {hud.Shop.SellPrice(offer.HandedIn)} gold{lost}.";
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
