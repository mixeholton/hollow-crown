using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Two keys in turn, for a Claimant with more abilities than keys (<see cref="Sim.Claimants.ClaimantDefinition.Pairs"/>): the first
    /// of its three basic keys only says what goes in first, the second makes the cast of the two, in either order. All of it is
    /// the client's: the server is told which of the abilities it became, and so nobody waits for an answer in between.
    /// </summary>
    public sealed partial class PlayerControls
    {
        private readonly bool[] _unlearned = new bool[AbilitySlots.Ultimate];
        private int _aimKey = -1;

        /// <summary>
        /// The basic ability whose key was pressed first and waits for a second, or −1. It waits as long as it takes, through
        /// walking and other casts: to go into a fight with the first one ready is part of playing such a Claimant.
        /// </summary>
        public int Begun { get; private set; } = -1;

        private bool HasPairs => _kit != null && _kit[AbilitySlots.FirstPair] != null;

        /// <summary>What the own panel knows of a basic ability: one that is not learned begins nothing.</summary>
        public void Learned(int slot, bool learned) => _unlearned[slot] = !learned;

        /// <summary>The slot this key casts now; −1 when it was the first of two.</summary>
        private int Pair(int key)
        {
            if (!HasPairs || key < 0 || key >= AbilitySlots.Ultimate) return key;
            if (Begun < 0)
            {
                DropAim();
                if (_unlearned[key]) Ask(AskedFor.Cast, key); // and be told so
                else Begun = key;
                return -1;
            }
            int slot = AbilitySlots.PairOf(Begun, key);
            Begun = -1;
            return slot;
        }
    }
}
