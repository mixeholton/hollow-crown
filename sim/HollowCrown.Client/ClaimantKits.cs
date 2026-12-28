using System;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Each Claimant's abilities by wire archetype, slot by slot (<see cref="AbilitySlots.Count"/> long; what is set
    /// down after its own), from content: what a snapshot's archetype number means for casting. Null for every other archetype.
    /// </summary>
    public sealed class ClaimantKits
    {
        private readonly AbilityDefinition?[]?[] _kits;
        private readonly ClaimantDefinition?[] _claimants;
        private readonly SpellCatalogue _spells;

        public ClaimantKits(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _spells = content.Spells;
            _kits = new AbilityDefinition?[wire.ArchetypeCount][];
            _claimants = new ClaimantDefinition?[wire.ArchetypeCount];
            for (int a = 1; a < wire.ArchetypeCount; a++)
            {
                string id = wire.Archetype(a);
                for (int c = 0; c < content.Claimants.Count; c++)
                {
                    if (content.Claimants[c].Id != id) continue;
                    var kit = new AbilityDefinition?[AbilitySlots.Count];
                    AbilityDefinition[] abilities = content.Claimants[c].Abilities;
                    for (int s = 0; s < kit.Length && s < abilities.Length; s++) kit[s] = abilities[s];
                    for (int p = 0; p < content.Claimants[c].Pairs.Length; p++) kit[AbilitySlots.FirstPair + p] = content.Claimants[c].Pairs[p];
                    for (int d = 0; d < content.Devices.Count; d++) kit[content.Devices[d].Slot] = content.Devices[d].Ability;
                    _kits[a] = kit;
                    _claimants[a] = content.Claimants[c];
                }
            }
        }

        /// <summary>The kit of a Claimant archetype, or null (another kind, unknown, out of range).</summary>
        public AbilityDefinition?[]? this[int archetype] => (uint)archetype < (uint)_kits.Length ? _kits[archetype] : null;

        /// <summary>
        /// What is in this slot of an own Claimant: its kit's, or in the two for them the spells it has chosen
        /// (<see cref="ClaimantPrivate.Spells"/>). Null for an empty slot.
        /// </summary>
        public AbilityDefinition? At(int archetype, int slot, ClaimantPrivate own)
        {
            if (!SpellCatalogue.IsSlot(slot)) return this[archetype]?[slot];
            int spell = own.Spells[slot - SpellCatalogue.FirstSlot];
            return spell == 0 ? null : _spells[spell - 1];
        }

        /// <summary>Who a Claimant archetype is, or null as above.</summary>
        public ClaimantDefinition? Claimant(int archetype) => (uint)archetype < (uint)_claimants.Length ? _claimants[archetype] : null;
    }
}
