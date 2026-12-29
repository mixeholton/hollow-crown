using System;
using System.Collections.Generic;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Net
{
    /// <summary>
    /// The numbers content goes by on the wire. Server and client build this from the same content (same
    /// <see cref="GameContent.Fingerprint"/>), so archetype 7 means the same Claimant on both. Index 0 is "": a unit
    /// made in code, with no content behind it. Built once per match; lookups do not allocate.
    /// </summary>
    public sealed class WireContent
    {
        private readonly string[] _archetypes;
        private readonly Dictionary<string, int> _archetypeIndex;
        private readonly string[] _abilities;
        private readonly Dictionary<string, int> _abilityIndex;
        private readonly Lane[] _lanes;
        private readonly int[] _growsMost, _lasts;
        private readonly int[] _body, _first, _bodies;
        private readonly bool[] _likenesses;
        private readonly Sim.Spells.SpellCatalogue _spells;

        public WireContent(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var ids = new List<string>();
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                ids.Add(content.Claimants[i].Id);
                if (content.Claimants[i].Bodies is Sim.Claimants.Bodies bodies) foreach (Sim.Claimants.BodyDefinition other in bodies.Others) ids.Add(other.Id);
            }
            ids.AddRange(content.Levies.Ids);
            ids.AddRange(content.Structures.Ids);
            ids.AddRange(content.Monsters.MonsterIds);
            for (int i = 0; i < content.Devices.Count; i++) ids.Add(content.Devices[i].Id);
            ids.AddRange(Sim.Summons.SummonKinds.Ids);
            (_archetypes, _archetypeIndex) = Number(ids, "archetype");
            _likenesses = new bool[_archetypes.Length];
            (_body, _first, _bodies) = (new int[_archetypes.Length], new int[_archetypes.Length], new int[_archetypes.Length]);
            NumberBodies(content);
            (_abilities, _abilityIndex) = Number(new List<string>(content.Abilities.Ids), "ability");
            _spells = content.Spells;
            RegaliaCount = content.Regalia.Count;
            _growsMost = new int[RegaliaCount + 1];
            _lasts = new int[RegaliaCount + 1];
            for (int i = 0; i < RegaliaCount; i++)
            {
                _growsMost[i + 1] = content.Regalia[i].GrowsMost;
                _lasts[i + 1] = content.Regalia[i].LastsTicks;
            }
            _lanes = new Lane[content.Map.Lanes.Count];
            for (int i = 0; i < _lanes.Length; i++) _lanes[i] = content.Map.Lanes[i];
            Fingerprint = content.Fingerprint;
        }

        private void NumberBodies(GameContent content)
        {
            for (int a = 0; a < _archetypes.Length; a++) (_first[a], _bodies[a]) = (a, 1);
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                Sim.Claimants.Bodies? bodies = content.Claimants[i].Bodies;
                if (bodies == null) continue;
                int first = _archetypeIndex[content.Claimants[i].Id];
                _bodies[first] = bodies.Others.Length + 1;
                _likenesses[first] = bodies.Likeness != null;
                for (int b = 0; b < bodies.Others.Length; b++)
                {
                    int other = _archetypeIndex[bodies.Others[b].Id];
                    _likenesses[other] = _likenesses[first];
                    (_body[other], _first[other], _bodies[other]) = (b + 1, first, bodies.Others.Length + 1);
                }
            }
        }

        /// <summary>Which body of its Claimant this archetype is: 0 the first, as for all that have only one.</summary>
        public int Body(int archetype) => _body[archetype];
        /// <summary>The archetype of the first body of the Claimant this is a body of; itself for all others.</summary>
        public int FirstBody(int archetype) => _first[archetype];
        /// <summary>How many bodies they are.</summary>
        public int BodyCount(int archetype) => _bodies[archetype];
        /// <summary>Whether the others are only likenesses of the first (<see cref="Likenesses"/>), which its enemies are told as the first.</summary>
        public bool HasLikenesses(int archetype) => _likenesses[archetype];

        public ulong Fingerprint { get; }

        /// <summary>The map's lanes: on the wire as their index + 1, 0 for none.</summary>
        public int LaneCount => _lanes.Length;

        /// <summary>The wire number of <paramref name="lane"/>: its index in the map + 1; 0 for none or a lane not of this map.</summary>
        public int LaneIndex(Lane? lane)
        {
            for (int i = 0; i < _lanes.Length; i++) if (ReferenceEquals(_lanes[i], lane)) return i + 1;
            return 0;
        }

        /// <summary>The lane of wire number <paramref name="index"/>; null for 0.</summary>
        public Lane? LaneAt(int index) => index == 0 ? null : _lanes[index - 1];
        public int ArchetypeCount => _archetypes.Length;
        public int RegaliaCount { get; }
        /// <summary>How often the Regalia of this wire number (its place in the catalogue + 1) can grow; 0 for none.</summary>
        public int GrowsMost(int regalia) => _growsMost[regalia];
        /// <summary>How many ticks the draught of this wire number works; 0 for what is no draught.</summary>
        public int Lasts(int regalia) => _lasts[regalia];

        /// <summary>Spells on the wire: their place in the catalogue + 1, 0 for none.</summary>
        public int SpellCount => _spells.Count;
        public int SpellIndex(Sim.Abilities.AbilityDefinition? spell) => _spells.IndexOf(spell) + 1;

        public string Archetype(int index) => _archetypes[index];

        /// <summary>Abilities on the wire (what launched a projectile or placed an area), 0 for none.</summary>
        public int AbilityCount => _abilities.Length;
        public string Ability(int index) => _abilities[index];
        public int AbilityIndex(string id) => _abilityIndex.TryGetValue(id, out int index) ? index : 0;

        /// <summary>Sorted ids from 1, "" as 0: dictionary order is not part of the contract; sorted order is.</summary>
        private static (string[], Dictionary<string, int>) Number(List<string> ids, string what)
        {
            ids.Sort(StringComparer.Ordinal);
            var names = new string[ids.Count + 1];
            names[0] = "";
            var index = new Dictionary<string, int>(StringComparer.Ordinal) { [""] = 0 };
            for (int i = 0; i < ids.Count; i++)
            {
                if (index.ContainsKey(ids[i])) throw new InvalidOperationException($"{what} id '{ids[i]}' is used twice");
                names[i + 1] = ids[i];
                index[ids[i]] = i + 1;
            }
            return (names, index);
        }

        /// <summary>The wire number of a content id; 0 for "" or an id this content does not have.</summary>
        public int ArchetypeIndex(string id) => _archetypeIndex.TryGetValue(id, out int index) ? index : 0;
    }
}
