using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>One ability a unit owns: which one, its rank, and when it is ready again.</summary>
    public sealed class AbilitySlot
    {
        public AbilityDefinition? Definition { get; private set; }

        /// <summary>Stable 32-bit fingerprint of the ability id (FNV-1a), for state hashing and replays.</summary>
        public int IdHash { get; private set; }

        /// <summary>0 = not learned yet.</summary>
        public int Rank { get; private set; }

        /// <summary>First tick the ability may be cast again.</summary>
        public long ReadyAtTick { get; internal set; }

        public bool IsLearned => Definition != null && Rank > 0;
        public bool IsReady(long tick) => tick >= ReadyAtTick;

        internal void Assign(AbilityDefinition? definition)
        {
            Definition = definition;
            IdHash = definition == null ? 0 : Core.Fnv1a.Hash(definition.Id);
            Rank = 0;
            ReadyAtTick = 0;
        }

        /// <summary>Another spell in the same slot: the cooldown that runs in it runs on.</summary>
        internal void Replace(AbilityDefinition definition, int rank)
        {
            long ready = ReadyAtTick;
            Assign(definition);
            GrowTo(rank);
            ReadyAtTick = ready;
        }

        /// <summary>Changes what is in the two slots about, cooldowns and all.</summary>
        internal void Exchange(AbilitySlot other)
        {
            (Definition, other.Definition) = (other.Definition, Definition);
            (IdHash, other.IdHash) = (other.IdHash, IdHash);
            (Rank, other.Rank) = (other.Rank, Rank);
            (ReadyAtTick, other.ReadyAtTick) = (other.ReadyAtTick, ReadyAtTick);
        }

        /// <summary>What grows by itself has this rank, or its last.</summary>
        internal void GrowTo(int rank)
        {
            if (Definition != null) Rank = System.Math.Min(rank, Definition.MaxRank);
        }

        internal bool Learn()
        {
            if (Definition == null || Rank >= Definition.MaxRank) return false;
            Rank++;
            return true;
        }

        internal bool Spend()
        {
            if (Definition == null || !Definition.IsCarried || Rank == 0) return false;
            Rank--;
            return true;
        }
    }

    /// <summary>
    /// A unit's abilities: slots 0–3 are a Claimant's four abilities, 4–5 what it carries to set down
    /// (<see cref="Devices.DeviceDefinition"/>), whose rank is how many, 6–7 the spells it chose
    /// (<see cref="Spells.SpellCatalogue"/>), and 8–10 what two different ones of its first three make together
    /// (<see cref="PairOf"/>), for the few who have that. Empty slots are allowed.
    /// </summary>
    public sealed class AbilitySlots
    {
        /// <summary>The slots a snapshot, a command and a panel know.</summary>
        public const int Count = FirstPair + Pairs;

        /// <summary>The ultimate's slot; its ranks unlock at levels 6, 11 and 16. All before it are basic.</summary>
        public const int Ultimate = 3;

        /// <summary>Where the pairs begin, and how many two different ones of three make.</summary>
        public const int FirstPair = 8, Pairs = 3;

        private readonly AbilitySlot[] _slots;

        public AbilitySlots()
        {
            _slots = new AbilitySlot[Count];
            for (int i = 0; i < Count; i++) _slots[i] = new AbilitySlot();
        }

        public AbilitySlot this[int slot] => _slots[slot];

        public static bool IsValidSlot(int slot) => slot >= 0 && slot < Count;

        public static bool IsPair(int slot) => slot >= FirstPair && slot < FirstPair + Pairs;

        /// <summary>One of a Claimant's own: no trap, no spell.</summary>
        public static bool IsOwn(int slot) => slot >= 0 && slot <= Ultimate || IsPair(slot);

        /// <summary>
        /// The slot of what two basic abilities make, whichever comes first: the ability itself for one twice, else 0 and 1
        /// the first of the pairs, 0 and 2 the second, 1 and 2 the third.
        /// </summary>
        public static int PairOf(int one, int other) => one == other ? one : FirstPair + one + other - 1;

        /// <summary>The two a pair is made of, the lower first.</summary>
        public static (int First, int Second) PartsOf(int pair) => pair == FirstPair ? (0, 1) : pair == FirstPair + 1 ? (0, 2) : (1, 2);

        /// <summary>Puts an ability in a slot at rank 0 (not learned), ready at once.</summary>
        public void Assign(int slot, AbilityDefinition? definition) => _slots[slot].Assign(definition);

        /// <summary>
        /// Raises the slot's rank by one, up to the ability's max rank, and the pairs it is part of with it. Returns false
        /// if it cannot; a pair takes no points of its own.
        /// </summary>
        public bool Learn(int slot)
        {
            if (!IsValidSlot(slot) || IsPair(slot) || !_slots[slot].Learn()) return false;
            for (int pair = FirstPair; slot < Ultimate && pair < FirstPair + Pairs; pair++) _slots[pair].GrowTo(PairRank(pair));
            return true;
        }

        /// <summary>Halfway between the ranks of the two it is made of, rounded down; 0 while one of them is not learned.</summary>
        private int PairRank(int pair)
        {
            (int first, int second) = PartsOf(pair);
            int a = _slots[first].Rank, b = _slots[second].Rank;
            return a == 0 || b == 0 ? 0 : (a + b) / 2;
        }

        /// <summary>One fewer of what a slot carries; false if it carries none.</summary>
        internal bool Spend(int slot) => IsValidSlot(slot) && _slots[slot].Spend();

        internal void Clear()
        {
            for (int i = 0; i < Count; i++) _slots[i].Assign(null);
        }
    }
}
