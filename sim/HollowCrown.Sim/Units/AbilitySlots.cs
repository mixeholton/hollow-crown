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
            IdHash = definition == null ? 0 : Fnv1a(definition.Id);
            Rank = 0;
            ReadyAtTick = 0;
        }

        internal bool Learn()
        {
            if (Definition == null || Rank >= Definition.MaxRank) return false;
            Rank++;
            return true;
        }

        private static int Fnv1a(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619;
                }
                return (int)hash;
            }
        }
    }

    /// <summary>
    /// A unit's abilities: slots 0–3 are a Claimant's four abilities, 4–5 spare (summoner-style spells, item
    /// actives). Empty slots are allowed.
    /// </summary>
    public sealed class AbilitySlots
    {
        public const int Count = 6;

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

        internal void Clear()
        {
            for (int i = 0; i < Count; i++) _slots[i].Assign(null);
        }
    }
}
