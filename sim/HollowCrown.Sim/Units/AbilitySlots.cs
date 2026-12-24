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
    /// (<see cref="Devices.DeviceDefinition"/>), whose rank is how many, and 6–7 the spells it chose
    /// (<see cref="Spells.SpellCatalogue"/>). Empty slots are allowed.
    /// </summary>
    public sealed class AbilitySlots
    {
        public const int Count = 8;

        /// <summary>The ultimate's slot; its ranks unlock at levels 6, 11 and 16.</summary>
        public const int Ultimate = 3;

        private readonly AbilitySlot[] _slots;

        public AbilitySlots()
        {
            _slots = new AbilitySlot[Count];
            for (int i = 0; i < Count; i++) _slots[i] = new AbilitySlot();
        }

        public AbilitySlot this[int slot] => _slots[slot];

        public static bool IsValidSlot(int slot) => slot >= 0 && slot < Count;

        /// <summary>Puts an ability in a slot at rank 0 (not learned), ready at once.</summary>
        public void Assign(int slot, AbilityDefinition? definition) => _slots[slot].Assign(definition);

        /// <summary>Raises the slot's rank by one, up to the ability's max rank. Returns false if it cannot.</summary>
        public bool Learn(int slot) => IsValidSlot(slot) && _slots[slot].Learn();

        /// <summary>One fewer of what a slot carries; false if it carries none.</summary>
        internal bool Spend(int slot) => IsValidSlot(slot) && _slots[slot].Spend();

        internal void Clear()
        {
            for (int i = 0; i < Count; i++) _slots[i].Assign(null);
        }
    }
}
