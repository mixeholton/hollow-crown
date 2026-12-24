using System;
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
                case AdviceReason.Physical: return $"{advice.Percent}% of what they deal is physical, most of it {advice.NameOf(build.Loudest)}'s.";
                case AdviceReason.Magic: return $"{100 - advice.Percent}% of what they deal is magic, most of it {advice.NameOf(build.Loudest)}'s.";
                case AdviceReason.Hunts: return "You are the hunter: it makes the camps of the Hollows quicker to clear and worth more.";
                case AdviceReason.Falls: return $"You have fallen {hud.Deaths} times: staying alive comes first.";
                case AdviceReason.Armored: return $"Their armor is {build.Toughness:0} on average, {advice.NameOf(build.Toughest)}'s the highest.";
                case AdviceReason.Warded: return $"Their resist is {build.Toughness:0} on average, {advice.NameOf(build.Toughest)}'s the highest.";
            }
            if (build[place].Kind == RegaliaKind.Draught) return "You hold all you need: drink before a fight.";
            return $"What a {hud.Claimant.Strengths[0]} builds next, whoever the enemy is.";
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
