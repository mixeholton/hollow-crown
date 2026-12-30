using System;

namespace HollowCrown.Sim.Items
{
    /// <summary>What a player holds already bends the advice: whoever goes another way is advised on that way.</summary>
    public sealed partial class BuildAdvisor
    {
        /// <summary>
        /// What it holds that the advice has not in it stands in the place of the last it does not hold, and what it has begun
        /// so is ended: a player who goes another way is advised on that way, not told to go back. First what is finished, before
        /// anything is put in for the enemies' sake: with six in its slots there is nothing more to want.
        /// </summary>
        private void Keep(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into, bool finished)
        {
            for (int s = 0; s < held.Length; s++)
            {
                if (!(held[s] is RegaliaDefinition piece) || piece.Components.Length == 0 || IsWanted(into, piece)) continue;
                RegaliaDefinition? whole = GoesInto(piece, into.Buyer);
                if (whole == null || into.PlaceOf(whole) >= 0 || (finished && whole != piece)) continue;
                int last = LastToGive(held, into, false);
                if (last < 0) last = LastNotHeld(held, into);
                if (last < 0) return;
                into.Set(last, whole);
                into.Because(last, AdviceReason.Chosen);
                into.Forward(last, Math.Min(last, FirstNotHeld(held, into)));
            }
        }

        /// <summary>The place of the last piece it neither holds nor is told to buy for a reason: of its own sort, or whichever.</summary>
        private static int LastToGive(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into, bool ofItsSort)
        {
            for (int i = into.Count - 1; i >= 0; i--)
            {
                RegaliaDefinition piece = into[i];
                if (piece.IsOneOfItsKind || piece.Kind == RegaliaKind.Draught || Holds(held, piece) || into.Reason(i) != AdviceReason.Suits) continue;
                bool own = into.Buyer == Buyer.Guard ? piece.Kind == RegaliaKind.Guard : into.Buyer == Buyer.Aid || Gives(piece, into.Harm);
                if (own || !ofItsSort) return i;
            }
            return -1;
        }

        /// <summary>The last of all it does not hold, whatever it stands there for, but its boots only when there is nothing else.</summary>
        private static int LastNotHeld(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into)
        {
            int feet = -1;
            for (int i = into.Count - 1; i >= 0; i--)
            {
                if (into[i].Kind == RegaliaKind.Draught || Holds(held, into[i])) continue;
                if (!into[i].IsOneOfItsKind) return i;
                feet = i;
            }
            return feet;
        }

        private static int FirstNotHeld(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into)
        {
            for (int i = 0; i < into.Count; i++) if (!Holds(held, into[i])) return i;
            return into.Count - 1;
        }

        /// <summary>It is in the advice, or a part of something that is.</summary>
        private static bool IsWanted(BuildAdvice into, RegaliaDefinition piece)
        {
            for (int i = 0; i < into.Count; i++) if (into[i] == piece || IsPartOf(piece, into[i])) return true;
            return false;
        }

        private static bool IsPartOf(RegaliaDefinition part, RegaliaDefinition whole)
        {
            for (int c = 0; c < whole.Components.Length; c++)
                if (whole.Components[c] == part || IsPartOf(part, whole.Components[c])) return true;
            return false;
        }

        /// <summary>The piece itself if it is a finished one, or the first for such a buyer that is made of it; null for none.</summary>
        private RegaliaDefinition? GoesInto(RegaliaDefinition piece, Buyer buyer)
        {
            bool part = false;
            for (int i = 0; i < _catalogue.Count && !part; i++) part = IsPartOf(piece, _catalogue[i]);
            if (!part) return piece;
            for (int w = 0; w < RegaliaWays.Count; w++)
                foreach (RegaliaDefinition whole in _catalogue.Ways.Of((AdviceWay)w, buyer))
                    if (IsPartOf(piece, whole)) return whole;
            return null;
        }
    }
}
