using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots.Utility
{
    /// <summary>What a reasoner chose: the action (null: nothing scored above zero), its target and its score.</summary>
    public readonly struct Decision
    {
        public readonly UtilityAction? Action;
        /// <summary>The target's perception index for this think, or −1.</summary>
        public readonly int Target;
        public readonly UnitId TargetId;
        /// <summary>The winning score, commitment bonus included.</summary>
        public readonly float Score;

        public Decision(UtilityAction? action, int target, UnitId targetId, float score)
        {
            Action = action;
            Target = target;
            TargetId = targetId;
            Score = score;
        }
    }

    /// <summary>
    /// Picks the highest-scoring action each think and runs it (docs/BLUEPRINT.md §6.1). The action it is already
    /// doing, on the same target, scores (1 + <see cref="CommitmentBonus"/>) times its value, so near-equal options
    /// do not make the bot flip every think; a clearly better one still wins. Equal scores go to the action listed
    /// first, then to the earliest candidate. Allocates nothing.
    /// </summary>
    public sealed class UtilityReasoner
    {
        private readonly UtilityAction[] _actions;

        public float CommitmentBonus { get; }
        public UtilityAction? Current { get; private set; }
        public UnitId CurrentTarget { get; private set; } = UnitId.None;

        public UtilityReasoner(float commitmentBonus, params UtilityAction[] actions)
        {
            if (actions.Length == 0) throw new ArgumentException("a reasoner needs at least one action", nameof(actions));
            if (!(commitmentBonus >= 0f) || float.IsInfinity(commitmentBonus))
                throw new ArgumentOutOfRangeException(nameof(commitmentBonus), commitmentBonus, "the bonus is 0 or more");
            CommitmentBonus = commitmentBonus;
            _actions = actions;
        }

        /// <summary>Scores every action, runs the best and remembers it for the next think's bonus.</summary>
        public Decision Think(BotContext context)
        {
            Decision best = Choose(context);
            Current = best.Action;
            CurrentTarget = best.TargetId;
            best.Action?.Execute(context, best.Target);
            return best;
        }

        /// <summary>Forgets what it was doing (after death, say), so nothing carries the bonus.</summary>
        public void Reset()
        {
            Current = null;
            CurrentTarget = UnitId.None;
        }

        private Decision Choose(BotContext context)
        {
            UtilityAction? bestAction = null;
            int bestTarget = -1;
            UnitId bestId = UnitId.None;
            float bestScore = 0f;
            TeamPerception seen = context.Perception;
            for (int a = 0; a < _actions.Length; a++)
            {
                UtilityAction action = _actions[a];
                if (!action.IsTargeted)
                {
                    float score = Committed(action, UnitId.None, action.Score(context, -1));
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestAction = action;
                        bestTarget = -1;
                        bestId = UnitId.None;
                    }
                    continue;
                }
                for (int i = 0; i < seen.Count; i++)
                {
                    if (!action.IsCandidate(context, i)) continue;
                    UnitId id = seen[i].Id;
                    float score = Committed(action, id, action.Score(context, i));
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestAction = action;
                        bestTarget = i;
                        bestId = id;
                    }
                }
            }
            return new Decision(bestAction, bestTarget, bestId, bestScore);
        }

        private float Committed(UtilityAction action, UnitId target, float score) =>
            action == Current && target == CurrentTarget ? score * (1f + CommitmentBonus) : score;
    }
}
