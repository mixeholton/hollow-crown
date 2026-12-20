using System;
using System.Collections.Generic;

namespace HollowCrown.Sim.Bots.Utility
{
    /// <summary>
    /// Something a bot can choose to do, scored 0..1 by multiplying its considerations (docs/BLUEPRINT.md §6.1).
    /// A targeted action is scored once per candidate in the perception; the best (action, target) pair wins.
    /// </summary>
    public abstract class UtilityAction
    {
        private readonly Consideration[] _considerations;
        private readonly float _compensation;

        public string Name { get; }
        /// <summary>Multiplies the score: how much this kind of action matters against the others.</summary>
        public float Weight { get; }
        public IReadOnlyList<Consideration> Considerations => _considerations;

        protected UtilityAction(string name, float weight, params Consideration[] considerations)
        {
            if (!(weight >= 0f) || float.IsInfinity(weight)) throw new ArgumentOutOfRangeException(nameof(weight), weight, "a weight is 0 or more");
            Name = name;
            Weight = weight;
            _considerations = considerations;
            _compensation = considerations.Length > 0 ? 1f - 1f / considerations.Length : 0f;
        }

        /// <summary>True if this action is aimed at a unit the bot perceives: it is scored once per candidate.</summary>
        public virtual bool IsTargeted => false;

        /// <summary>For a targeted action: whether perception entry <paramref name="index"/> is worth scoring.</summary>
        public virtual bool IsCandidate(BotContext context, int index) => false;

        /// <summary>Issues the commands. <paramref name="target"/> is a perception index, or −1 when untargeted.</summary>
        public abstract void Execute(BotContext context, int target);

        /// <summary>
        /// The product of every consideration's score times <see cref="Weight"/>. So that adding considerations does
        /// not by itself sink a score, each is first lifted by Dave Mark's compensation: s + (1 − s)·(1 − 1/n)·s.
        /// Any zero vetoes the action.
        /// </summary>
        public float Score(BotContext context, int target)
        {
            float total = Weight;
            for (int i = 0; i < _considerations.Length && total > 0f; i++)
            {
                float s = _considerations[i].Score(context, target);
                total *= s + (1f - s) * _compensation * s;
            }
            return total;
        }

        public override string ToString() => Name;
    }
}
