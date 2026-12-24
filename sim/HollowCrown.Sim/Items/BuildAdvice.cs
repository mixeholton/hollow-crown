using System;
using System.Collections;
using System.Collections.Generic;

namespace HollowCrown.Sim.Items
{
    /// <summary>Why a piece stands where it does in the advice.</summary>
    public enum AdviceReason : byte
    {
        /// <summary>It is what a Claimant of this strength builds.</summary>
        Suits,
        /// <summary>Most of what the enemies deal is physical.</summary>
        Physical,
        /// <summary>Most of what they deal is magic.</summary>
        Magic,
        /// <summary>It has fallen often: staying alive comes sooner.</summary>
        Falls,
        /// <summary>Their armor is high.</summary>
        Armored,
        /// <summary>Their resist is high.</summary>
        Warded,
        /// <summary>It is the hunter: this makes the camps worth clearing.</summary>
        Hunts,
    }

    /// <summary>What to buy in this match, in order, and why: written by <see cref="BuildAdvisor"/>, over and over into the same one.</summary>
    public sealed class BuildAdvice : IReadOnlyList<RegaliaDefinition>
    {
        /// <summary>Six to hold and one to drink.</summary>
        public const int Most = Inventory.Slots + 1;

        private readonly RegaliaDefinition[] _pieces = new RegaliaDefinition[Most];
        private readonly AdviceReason[] _reasons = new AdviceReason[Most];

        public int Count { get; private set; }
        public RegaliaDefinition this[int index] => _pieces[index];
        public AdviceReason Reason(int index) => _reasons[index];

        /// <summary>How much of what the enemies deal is physical, 0 to 1; the rest is magic. A half with nobody to judge by.</summary>
        public float PhysicalShare { get; internal set; }
        /// <summary>The enemies' armor or resist on average, whichever this Claimant's blows meet.</summary>
        public float Toughness { get; internal set; }
        /// <summary>The seats (<see cref="Muster"/>) of who deals most of the kind that is most, and of the toughest; −1 for none.</summary>
        public int Loudest { get; internal set; }
        public int Toughest { get; internal set; }

        /// <summary>The place of <paramref name="piece"/> in it; −1 if it is not.</summary>
        public int PlaceOf(RegaliaDefinition piece)
        {
            for (int i = 0; i < Count; i++) if (_pieces[i] == piece) return i;
            return -1;
        }

        internal void Clear() => Count = 0;
        /// <summary>Nobody to advise.</summary>
        public void Reset()
        {
            Count = 0;
            Loudest = Toughest = -1;
            PhysicalShare = 0.5f;
            Toughness = 0f;
        }

        internal void Add(RegaliaDefinition piece)
        {
            _pieces[Count] = piece;
            _reasons[Count++] = AdviceReason.Suits;
        }

        internal void Set(int index, RegaliaDefinition piece) => _pieces[index] = piece;
        internal void Because(int index, AdviceReason reason) => _reasons[index] = reason;

        /// <summary>Takes the piece at <paramref name="from"/> forward to <paramref name="to"/>; those between move back one.</summary>
        internal void Forward(int from, int to)
        {
            RegaliaDefinition piece = _pieces[from];
            AdviceReason reason = _reasons[from];
            for (int i = from; i > to; i--)
            {
                _pieces[i] = _pieces[i - 1];
                _reasons[i] = _reasons[i - 1];
            }
            _pieces[to] = piece;
            _reasons[to] = reason;
        }

        public IEnumerator<RegaliaDefinition> GetEnumerator()
        {
            for (int i = 0; i < Count; i++) yield return _pieces[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
