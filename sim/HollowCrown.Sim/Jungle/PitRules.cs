using System;
using System.Collections.Generic;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>What a great monster's fall gives every Claimant of the team that felled it (docs/BLUEPRINT.md §13).</summary>
    public sealed class BoonDefinition
    {
        public StatId[] FlatStats = Array.Empty<StatId>();
        public float[] FlatValues = Array.Empty<float>();
        public StatId[] PercentStats = Array.Empty<StatId>();
        /// <summary>Shares: 0.08 is 8 %.</summary>
        public float[] PercentValues = Array.Empty<float>();
        /// <summary>The team's Levies are a siege while it lasts.</summary>
        public bool Siege;
        public bool IsEmpty => FlatStats.Length == 0 && PercentStats.Length == 0 && !Siege;
    }

    /// <summary>
    /// What spawns in the map's pits of one great monster, and when (seconds): one of several kinds, each with a boon of
    /// its own. From <see cref="ElderFromSeconds"/> on an elder comes, harder to kill and worth more; and a team that has
    /// felled <see cref="ManyFrom"/> gets <see cref="Many"/> on top, or, where that is none, every kind's boon at once.
    /// </summary>
    public sealed class PitRules
    {
        /// <summary>The camp of each kind.</summary>
        public string[] Camps = Array.Empty<string>();
        /// <summary>What each kind gives.</summary>
        public BoonDefinition[] Boons = Array.Empty<BoonDefinition>();
        public float FirstSpawnSeconds;
        public float RespawnSeconds;
        /// <summary>How long a boon lasts; 0: for the rest of the match.</summary>
        public float LastsSeconds;
        /// <summary>From when on it comes as an elder; 0: never.</summary>
        public float ElderFromSeconds;
        /// <summary>How many times the health and the damage an elder has.</summary>
        public float ElderHealth = 1f, ElderDamage = 1f;
        /// <summary>For how many of its kind an elder counts, and how long its boon lasts.</summary>
        public int ElderGifts = 1;
        public float ElderLastsSeconds;
        /// <summary>How many make a team <see cref="Many"/>; 0: no number does.</summary>
        public int ManyFrom;
        public BoonDefinition? Many;

        public bool IsForGood => LastsSeconds <= 0f;

        internal static PitRules Read(ObjectReader r, string name, Dictionary<string, CampDefinition> camps)
        {
            var pit = new PitRules();
            ObjectReader? g = r.OptionalObject(name);
            if (g == null) return pit;
            pit.FirstSpawnSeconds = g.RequireFloat("firstSpawn");
            pit.RespawnSeconds = g.RequireFloat("respawn");
            pit.LastsSeconds = g.OptionalFloat("lasts", 0f);
            if (!(pit.FirstSpawnSeconds >= 0f) || !(pit.RespawnSeconds > 0f) || pit.LastsSeconds < 0f)
                g.Error("firstSpawn and lasts must not be negative and respawn must be positive");
            IReadOnlyList<JsonValue> kinds = g.RequireArray("kinds");
            if (kinds.Count < 1 || kinds.Count > Jungle.Boons.MostKinds) g.Error($"kinds must be 1 to {Jungle.Boons.MostKinds}");
            pit.Camps = new string[kinds.Count];
            pit.Boons = new BoonDefinition[kinds.Count];
            for (int i = 0; i < kinds.Count; i++)
            {
                ObjectReader k = g.Child(kinds[i], $"{name}.kinds[{i}]");
                pit.Camps[i] = k.RequireString("camp");
                if (!camps.TryGetValue(pit.Camps[i], out CampDefinition? camp)) k.Error($"unknown camp '{pit.Camps[i]}'");
                else if (camp.Members.Length != 1) k.Error($"'{pit.Camps[i]}' must be one monster alone");
                pit.Boons[i] = ReadBoon(k, pit.IsForGood);
                if (pit.Boons[i].IsEmpty) k.Error("a kind must give something");
                k.ReportUnknownProperties();
            }
            pit.ReadElder(g);
            pit.ReadMany(g);
            g.ReportUnknownProperties();
            return pit;
        }

        private void ReadElder(ObjectReader g)
        {
            ElderLastsSeconds = LastsSeconds;
            ObjectReader? e = g.OptionalObject("elder");
            if (e == null) return;
            ElderFromSeconds = e.RequireFloat("from");
            ElderHealth = e.OptionalFloat("health", 1f);
            ElderDamage = e.OptionalFloat("damage", 1f);
            ElderGifts = e.OptionalInt("gifts", 1);
            ElderLastsSeconds = e.OptionalFloat("lasts", LastsSeconds);
            if (!(ElderFromSeconds > 0f) || !(ElderHealth >= 1f) || !(ElderDamage >= 1f) || ElderGifts < 1 || ElderLastsSeconds < LastsSeconds)
                e.Error("from must be positive, and an elder no weaker and worth no less than the others");
            if (IsForGood && ElderLastsSeconds > 0f) e.Error("lasts is for a pit whose boons end");
            e.ReportUnknownProperties();
        }

        private void ReadMany(ObjectReader g)
        {
            ObjectReader? m = g.OptionalObject("many");
            if (m == null) return;
            ManyFrom = m.OptionalInt("from", 0);
            if (ManyFrom < 2 || ManyFrom > Jungle.Boons.MostCounted) m.Error($"from must be 2 to {Jungle.Boons.MostCounted}");
            BoonDefinition boon = ReadBoon(m, IsForGood);
            if (!boon.IsEmpty) Many = boon;
            if (IsForGood == boon.IsEmpty) m.Error(IsForGood ? "says what many give for good" : "many give every kind's boon at once, and no other");
            m.ReportUnknownProperties();
        }

        private static BoonDefinition ReadBoon(ObjectReader r, bool forGood)
        {
            var boon = new BoonDefinition { Siege = r.OptionalBool("siege", false) };
            if (boon.Siege && forGood) r.Error("a siege must end: say how long it lasts");
            RegaliaCatalogue.ReadStats(r, "stats", out boon.FlatStats, out boon.FlatValues);
            RegaliaCatalogue.ReadStats(r, "percentStats", out boon.PercentStats, out boon.PercentValues);
            return boon;
        }
    }
}
