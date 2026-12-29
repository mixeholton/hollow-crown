using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What the effects of Florian, the Duke, Fitch and Capel do; "" for any other.</summary>
    internal sealed partial class EffectWords
    {
        private string OfTheTenth(IEffect effect, in Place at)
        {
            switch (effect)
            {
                case LoadEffect _: return "all your tubes are full again at once, also while you load";
                case FireworksEffect e: return $"your tubes are full, and for {Plain(e.Duration, "lasts", " s")} you need not load and every shot bursts as your last one does";
                case MusicEffect e: return $"there is music for {Plain(e.Duration, "lasts", " s")}: every ability you begin is on the beat";
                case EachBodyEffect e: return $"each of your bodies does this where it stands: {All(e.Do, new Place("it", true, ""))}";
                case SurroundEffect e:
                    return $"your first body runs through between the legs of {at.Who} and comes out behind it, the others that are within {Number(e.Reach)} m run to either side, and all of them strike at it";
                case CoatEffect e:
                    return $"your other bodies climb back into the coat for {Plain(e.Duration, "lasts", " s")}: you are one, and strike with the whole of your attack damage. Then they tumble out again";
                default: return "";
            }
        }

        private bool ClauseOfTheTenth(IEffect effect, in Place at, out string who, out string clause)
        {
            switch (effect)
            {
                case TakeOnEffect e:
                    who = Who(e.Area, Affects.Allies, at, out bool many);
                    clause = $"{Are(many)} rid of what enemies have laid on {(many ? "them" : "it")}, but for stuns and throws, and you bear it for a share of the time (up to {BurdenState.Room} burdens)";
                    return true;
                case PassOnEffect e:
                    who = Who(e.Area, Affects.Enemies, at, out many);
                    clause = $"{(many ? "get" : "gets")} every burden you bear, for as long as was left of it, and you are rid of them";
                    return true;
                default:
                    who = clause = "";
                    return false;
            }
        }
    }
}
