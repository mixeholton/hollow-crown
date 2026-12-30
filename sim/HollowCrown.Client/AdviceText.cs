using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Items;

namespace HollowCrown.Client
{
    /// <summary>The advice in words: why this piece, and what to do for it now.</summary>
    public static class AdviceText
    {
        /// <summary>Why the piece at this place of the advice stands there.</summary>
        public static string Why(OwnHud hud, int place)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            OwnAdvice advice = hud.Advice;
            BuildAdvice build = advice.Build;
            if (hud.Claimant == null || (uint)place >= (uint)build.Count) return "";
            switch (build.Reason(place))
            {
                case AdviceReason.Heals: return $"{Healers(advice)}, and nobody of yours stops it: {Less(build[place])}.";
                case AdviceReason.Chosen: return "You have begun it: end it before you begin another.";
                case AdviceReason.Physical: return $"{advice.Percent}% of what they deal is physical, most of it {advice.NameOf(build.Loudest)}'s.";
                case AdviceReason.Magic: return $"{100 - advice.Percent}% of what they deal is magic, most of it {advice.NameOf(build.Loudest)}'s.";
                case AdviceReason.Bulky: return Bulk(advice, build[place]);
                case AdviceReason.Hunts: return "You are the hunter: it makes the camps of the Hollows quicker to clear and worth more.";
                case AdviceReason.Falls: return $"You have fallen {hud.Deaths} times: staying alive comes first.";
                case AdviceReason.Armored: return $"Their armor is {build.Toughness:0} on average, {advice.NameOf(build.Toughest)}'s the highest.";
                case AdviceReason.Warded: return $"Their resist is {build.Toughness:0} on average, {advice.NameOf(build.Toughest)}'s the highest.";
            }
            if (build[place].Kind == RegaliaKind.Draught) return "You hold all you need: drink before a fight.";
            bool strikes = build.Buyer == Buyer.Blade || build.Buyer == Buyer.Candle;
            if (strikes && build.Toughest >= 0 && build.Toughness < BuildAdvisor.ToughFrom && build[place].Kind != RegaliaKind.Boots && !RegaliaWays.Goes(build[place], AdviceWay.Guards))
                return $"Their {Defence(build)} is only {build.Toughness:0} on average{(build.Mending < BuildAdvisor.MendingFrom ? " and nobody of theirs lives by healing" : "")}: {(RegaliaWays.Goes(build[place], AdviceWay.Grows) ? "there is time for one that grows" : "hitting harder does most now")}.";
            return $"What a {hud.Claimant.Strengths[0]} builds next, whoever the enemy is.";
        }

        private static string Defence(BuildAdvice build) => build.Harm == Sim.Stats.StatId.AttackDamage ? "armor" : "resist";

        /// <summary>"Wren heals", "Wren and Sorrel heal": those of them who live by healing most.</summary>
        private static string Healers(OwnAdvice advice)
        {
            BuildAdvice build = advice.Build;
            if (build.Mender < 0) return "They heal";
            return build.SecondMender < 0 ? $"{advice.NameOf(build.Mender)} heals" : $"{advice.NameOf(build.Mender)} and {advice.NameOf(build.SecondMender)} heal";
        }

        private static string Bulk(OwnAdvice advice, RegaliaDefinition piece)
        {
            string blow = piece.Bites == BitesWith.Abilities ? "ability" : "attack";
            string when = piece.BiteEveryTicks == 0 ? $"with each {blow}" : $"with an {blow}, once in {HudText.Number(piece.BiteEveryTicks / (float)SimInfo.TicksPerSecond, "0.#")} s";
            return $"They have bought {advice.Build.Bulk:0} health each, {advice.NameOf(advice.Build.Thickest)} the most: {HudText.Number(piece.BiteShare * 100f, "0.#")}% of the whole bar goes {when}.";
        }

        private static string Less(RegaliaDefinition piece) =>
            $"{HudText.Number(Math.Max(piece.Festers, piece.FestersBack) * 100f, "0")}% less for whoever {(piece.Festers > 0f ? "you harm" : "strikes you")}";

        /// <summary>A way in two or three words.</summary>
        public static string Way(OwnHud hud, AdviceWay way) => way switch
        {
            AdviceWay.Strikes => "Hit harder",
            AdviceWay.Guards => "Take less",
            AdviceWay.Festers => "Against healing",
            AdviceWay.Steals => "Life steal",
            AdviceWay.Grows => "Stronger later",
            AdviceWay.Bites => "Against big health",
            AdviceWay.Pierces => "Through their " + Defence((hud ?? throw new ArgumentNullException(nameof(hud))).Advice.Build),
            _ => "Stay alive",
        };

        /// <summary>What speaks for one of the other ways in this match.</summary>
        public static string Why(OwnHud hud, AdviceChoice choice)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            OwnAdvice advice = hud.Advice;
            BuildAdvice build = advice.Build;
            RegaliaDefinition piece = choice.Piece;
            switch (choice.Way)
            {
                case AdviceWay.Strikes: return "It works at once and waits for nothing.";
                case AdviceWay.Guards:
                    bool armor = Array.IndexOf(piece.FlatStats, Sim.Stats.StatId.Armor) >= 0 && build.PhysicalShare >= 0.5f;
                    return $"{(armor ? advice.Percent : 100 - advice.Percent)}% of what they deal is {(armor ? "physical" : "magic")}{(build.Loudest >= 0 && armor == build.PhysicalShare >= 0.5f ? $", most of it {advice.NameOf(build.Loudest)}'s" : "")}.";
                case AdviceWay.Festers: return $"{Healers(advice)}: {Less(piece)}.";
                case AdviceWay.Steals: return build.FoeFesters < 0 ? "You live by what you take, and none of them makes healing less." : $"You live by what you take, though {advice.NameOf(build.FoeFesters)} makes healing less.";
                case AdviceWay.Grows: return "The sooner you hold it, the more it comes to.";
                case AdviceWay.Bites: return Bulk(advice, piece);
                case AdviceWay.Pierces: return $"It is {build.Toughness:0} on average, {advice.NameOf(build.Toughest)}'s the highest.";
            }
            return $"You have fallen {hud.Deaths} times: it heals you when you are nearly down.";
        }

        /// <summary>What to do now: what to buy for how much, or how much is wanting.</summary>
        public static string Step(OwnHud hud)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            OwnAdvice advice = hud.Advice;
            if (advice.Goal < 0) return "";
            if (advice.Next >= 0)
            {
                ref readonly ShopOffer next = ref hud.Shop[advice.Next];
                return $"Buy {HudText.Name(next.Definition.Id)}: {next.Price} gold";
            }
            ref readonly ShopOffer goal = ref hud.Shop[advice.Build[advice.Goal].Index];
            switch (goal.Refusal)
            {
                case ShopRefusal.StillDrunk: return "Still at work: nothing to buy";
                case ShopRefusal.LevelTooLow: return $"Sold from level {goal.Definition.FromLevel}";
                case ShopRefusal.NoRoom: return "No slot is free: sell something";
            }
            return goal.Price > hud.Gold ? $"Save up: {goal.Price - hud.Gold} gold more" : "No slot is free: sell something";
        }
    }
}
