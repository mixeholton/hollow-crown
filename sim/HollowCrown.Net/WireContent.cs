using System;
using System.Collections.Generic;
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

        public WireContent(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var ids = new List<string>();
            for (int i = 0; i < content.Claimants.Count; i++) ids.Add(content.Claimants[i].Id);
            ids.AddRange(content.Levies.Ids);
            ids.AddRange(content.Structures.Ids);
            ids.AddRange(content.Monsters.MonsterIds);
            ids.Sort(StringComparer.Ordinal); // dictionary order is not part of the contract; sorted order is
            _archetypes = new string[ids.Count + 1];
            _archetypes[0] = "";
            _archetypeIndex = new Dictionary<string, int>(StringComparer.Ordinal) { [""] = 0 };
            for (int i = 0; i < ids.Count; i++)
            {
                if (_archetypeIndex.ContainsKey(ids[i])) throw new InvalidOperationException($"archetype id '{ids[i]}' is used twice");
                _archetypes[i + 1] = ids[i];
                _archetypeIndex[ids[i]] = i + 1;
            }
            RegaliaCount = content.Regalia.Count;
            Fingerprint = content.Fingerprint;
        }

        public ulong Fingerprint { get; }
        public int ArchetypeCount => _archetypes.Length;
        public int RegaliaCount { get; }

        public string Archetype(int index) => _archetypes[index];

        /// <summary>The wire number of a content id; 0 for "" or an id this content does not have.</summary>
        public int ArchetypeIndex(string id) => _archetypeIndex.TryGetValue(id, out int index) ? index : 0;
    }
}
