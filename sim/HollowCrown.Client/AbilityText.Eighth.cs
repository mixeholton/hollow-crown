using HollowCrown.Sim.Abilities;

namespace HollowCrown.Client
{
    /// <summary>What the last five Claimants' own effects do.</summary>
    internal sealed partial class EffectWords
    {
        private bool ClauseOfTheEighth(IEffect effect, in Place at, out string who, out string clause)
        {
            bool many;
            switch (effect)
            {
                case CrashEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "take" : "takes")} {Plain(e.PerMetre, "each metre", "")} {Kind(e.DamageType)} damage more for each metre of your run, which is spent" +
                             (e.OnFull.Length == 0 ? "" : ". From a full run, " + All(e.OnFull, many ? new Place("they", true, " of them") : new Place("it", false, " of it")));
                    return true;
                case SwapEffect _:
                    who = at.Who;
                    clause = "changes places with you, unless it is a beast";
                    return true;
                case TaperEffect e:
                    who = Who(e.Area, Affects.Allies, at, out many);
                    clause = $"{(many ? "have" : "has")} a candle lit for {(many ? "them" : "it")} that heals {Amount(e.Amount, e.Scaling, "mending", at)} every 0.5 s, each time {Number(e.Grow * 100f)}% more, for {Plain(e.Duration, "lasts", " s")}" +
                             (e.Windproof ? ". Nothing puts it out" : ". Any hit by an enemy Claimant puts it out");
                    return true;
                default:
                    return ClauseOfTheTenth(effect, at, out who, out clause);
            }
        }
    }
}
