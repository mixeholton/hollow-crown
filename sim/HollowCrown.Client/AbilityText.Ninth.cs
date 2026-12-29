using HollowCrown.Sim.Abilities;

namespace HollowCrown.Client
{
    /// <summary>What the effects of Ingram, Tibb, Alard and Barnaby do; "" for any other.</summary>
    internal sealed partial class EffectWords
    {
        private string OfTheNinth(IEffect effect)
        {
            switch (effect)
            {
                case TakePostEffect _: return "you take post where you stand, as if you had kept every watch there";
                case ExpressEffect e: return $"for {Plain(e.Duration, "lasts", " s")} each of your attacks brings your abilities nearer, whomever it hits";
                case TurnTideEffect _: return "your tide turns at once, and lasts as long as any";
                case FerryEffect e:
                    string who = e.Most == 1 ? "the nearest allied Claimant" : e.Most == FerryEffect.MostAboard ? "every allied Claimant" : $"the nearest {e.Most} allied Claimants";
                    return $"you cross {Plain(e.Distance, "crossing", " m")} and take along {who} within {Number(e.Within)} m, {(e.Most == 1 ? "unless it is" : "but for those who are")} casting or cannot move" +
                           (e.Aboard.Length == 0 ? "" : $"; {All(e.Aboard, new Place("everybody aboard", false, ""))}");
                default: return "";
            }
        }
    }
}
