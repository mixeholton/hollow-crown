using System;
using System.Collections.Generic;

namespace HollowCrown.Sim.Items
{
    /// <summary>One piece to buy instead of the best, and the way one goes with it.</summary>
    public readonly struct AdviceChoice
    {
        public readonly RegaliaDefinition Piece;
        public readonly AdviceWay Way;

        public AdviceChoice(RegaliaDefinition piece, AdviceWay way) => (Piece, Way) = (piece, way);
    }

    /// <summary>
    /// The other ways to go on beside the best (docs/BLUEPRINT.md, Regalia; the owner, 2026-12-30: "you do not need to tell the
    /// whole build, just advice, which can be in different builds; look at the enemies and tell which one is best"). The best
    /// is the next piece of the <see cref="BuildAdvice"/>, which the enemies have bent; beside it stand the two ways that
    /// this match asks for most of those it does not go, each with the first piece for it that is not held. For the
    /// player's shop alone: bots buy the best. Allocates nothing.
    /// </summary>
    public sealed class ChoiceAdvisor
    {
        public const int Most = 2;
        /// <summary>A way that is less needed than this is not worth telling.</summary>
        private const float NeedFrom = 0.2f;

        private readonly RegaliaCatalogue _catalogue;
        private readonly AdviceChoice[] _choices = new AdviceChoice[Most];

        public ChoiceAdvisor(RegaliaCatalogue catalogue) => _catalogue = catalogue ?? throw new ArgumentNullException(nameof(catalogue));

        public int Count { get; private set; }
        public AdviceChoice this[int index] => index < Count ? _choices[index] : throw new ArgumentOutOfRangeException(nameof(index));

        public void Clear() => Count = 0;

        /// <param name="advice">What is best, already written; <paramref name="goal"/> the place in it of the piece to buy next, −1 for none.</param>
        /// <param name="deaths">How often it has fallen.</param>
        public void Choose(BuildAdvice advice, int goal, int level, int deaths, ReadOnlySpan<RegaliaDefinition?> held)
        {
            if (advice == null) throw new ArgumentNullException(nameof(advice));
            Count = 0;
            if (goal < 0 || advice[goal].Kind == RegaliaKind.Draught) return; // it has all six
            float first = 0f, second = 0f;
            for (int w = 0; w < RegaliaWays.Count; w++)
            {
                var way = (AdviceWay)w;
                if (RegaliaWays.Goes(advice[goal], way)) continue;
                float need = Need(way, advice, level, deaths);
                if (need < NeedFrom || need <= second || IsDone(way, held) || !(PieceFor(way, advice, held) is RegaliaDefinition piece)) continue;
                var choice = new AdviceChoice(piece, way);
                if (need > first) (first, second, _choices[1], _choices[0]) = (need, first, _choices[0], choice);
                else (second, _choices[1]) = (need, choice);
                Count = Math.Min(Most, Count + 1);
            }
        }

        /// <summary>How much this match asks for it: about 0 to 1.</summary>
        internal static float Need(AdviceWay way, BuildAdvice advice, int level, int deaths)
        {
            bool strikes = advice.Buyer == Buyer.Blade || advice.Buyer == Buyer.Candle;
            switch (way)
            {
                case AdviceWay.Strikes: return strikes ? 0.45f : 0.25f;
                case AdviceWay.Guards: return 0.3f + 0.05f * deaths + 0.5f * Math.Abs(advice.PhysicalShare - 0.5f);
                case AdviceWay.Festers: return advice.MateFesters ? 0.15f * advice.Mending : 0.6f * advice.Mending;
                case AdviceWay.Steals: return (strikes ? 0.42f : 0.28f) - (advice.FoeFesters >= 0 ? 0.25f : 0f);
                case AdviceWay.Grows: return 0.55f - 0.04f * level; // it needs the time to
                case AdviceWay.Pierces: return strikes ? (advice.Toughness - 40f) / 50f : 0f;
                case AdviceWay.Bites: return advice.Buyer == Buyer.Aid ? 0f : advice.Bulk / (strikes ? 1000f : 1500f);
                default: return deaths < 2 ? 0f : 0.15f + 0.08f * deaths;
            }
        }

        /// <summary>It holds one already of what is no more for two.</summary>
        private static bool IsDone(AdviceWay way, ReadOnlySpan<RegaliaDefinition?> held)
        {
            if (way == AdviceWay.Strikes || way == AdviceWay.Guards || way == AdviceWay.Grows) return false;
            for (int s = 0; s < held.Length; s++)
                if (held[s] is RegaliaDefinition piece && piece.Cost >= Whole && RegaliaWays.Goes(piece, way)) return true;
            return false;
        }

        /// <summary>A finished piece costs at least this; less is on the way to one.</summary>
        private const int Whole = 2000;

        private RegaliaDefinition? PieceFor(AdviceWay way, BuildAdvice advice, ReadOnlySpan<RegaliaDefinition?> held)
        {
            RegaliaAnswers answers = _catalogue.Answers;
            if (way == AdviceWay.Pierces) return Free(advice.Harm == Stats.StatId.AttackDamage ? answers.ArmorPierce : answers.ResistPierce, held);
            if (way == AdviceWay.Festers) return Free(_catalogue.Ways.Against(advice), held);
            if (way == AdviceWay.Guards)
            {
                bool physical = advice.PhysicalShare >= 0.5f;
                return Free(physical ? answers.Armor : answers.Resist, held) ?? Free(physical ? answers.Resist : answers.Armor, held);
            }
            foreach (RegaliaDefinition piece in _catalogue.Ways.Of(way, advice.Buyer))
                if (Free(piece, held) != null) return piece;
            return null;
        }

        private static RegaliaDefinition? Free(RegaliaDefinition? piece, ReadOnlySpan<RegaliaDefinition?> held)
        {
            for (int s = 0; s < held.Length; s++) if (held[s] == piece) return null;
            return piece;
        }
    }
}
