using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Claimants
{
    /// <summary>Where a Claimant is meant to play; team coordinators (M4) fill one of each.</summary>
    public enum ClaimantRole : byte { Solo, Jungle, Mid, Carry, Support }

    /// <summary>One playable character, from content/claimants/claimants.json (docs/BLUEPRINT.md §13).</summary>
    public sealed class ClaimantDefinition
    {
        public string Id = "";
        public string Name = "";
        public ClaimantRole Role;
        public float Radius;
        public float Sight;
        /// <summary>0 for melee: the hit lands at the end of the wind-up.</summary>
        public float ProjectileSpeed;
        public StatId[] Stats = System.Array.Empty<StatId>();
        public float[] Base = System.Array.Empty<float>();
        public float[] PerLevel = System.Array.Empty<float>();
        /// <summary>Abilities in slot order (0 to 3, slot 3 the ultimate). May be shorter while a kit is unwritten.</summary>
        public AbilityDefinition[] Abilities = System.Array.Empty<AbilityDefinition>();
        /// <summary>Mordaunt's passive: the share of health he takes that becomes Sentence. 0 for the others.</summary>
        public float SentenceRatio;
        /// <summary>Ilse's passive: most tethers on one target (0: none) and how long they last.</summary>
        public int TetherLimit;
        public float TetherSeconds;
    }

    /// <summary>All Claimants. Strict loading against an ability library; every error at once.</summary>
    public sealed class ClaimantCatalogue
    {
        public const int SchemaVersion = 1;
        public const int MaxAbilities = 4;

        /// <summary>Stats every Claimant must give, so none is left at 0 by accident.</summary>
        private static readonly StatId[] Required =
        {
            StatId.MaxHealth, StatId.AttackDamage, StatId.AttackSpeed, StatId.AttackRange, StatId.MoveSpeed,
        };

        private readonly ClaimantDefinition[] _all;

        private ClaimantCatalogue(ClaimantDefinition[] all) => _all = all;

        public int Count => _all.Length;
        public ClaimantDefinition this[int index] => _all[index];

        public ClaimantDefinition Get(string id)
        {
            for (int i = 0; i < _all.Length; i++) if (_all[i].Id == id) return _all[i];
            throw new KeyNotFoundException($"no claimant '{id}'");
        }

        public static ClaimantCatalogue Load(string json, AbilityLibrary abilities)
        {
            JsonValue root;
            try
            {
                root = JsonReader.Parse(json);
            }
            catch (JsonException e)
            {
                throw new ContentException(new[] { e.Message });
            }

            var errors = new List<string>();
            var r = new ObjectReader(root, "claimants", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");

            var all = new List<ClaimantDefinition>();
            var ids = new HashSet<string>();
            IReadOnlyList<JsonValue> list = r.RequireArray("claimants");
            for (int i = 0; i < list.Count; i++)
            {
                ObjectReader c = r.Child(list[i], $"claimants[{i}]");
                var d = new ClaimantDefinition
                {
                    Id = c.RequireString("id"),
                    Name = c.RequireString("name"),
                    Role = c.RequireEnum<ClaimantRole>("role"),
                    Radius = c.RequireFloat("radius"),
                    Sight = c.RequireFloat("sight"),
                    ProjectileSpeed = c.OptionalFloat("projectileSpeed", 0f),
                };
                if (!(d.Radius > 0f) || !(d.Sight > 0f)) c.Error("radius and sight must be positive");
                if (d.ProjectileSpeed < 0f) c.Error("projectileSpeed must not be negative");
                ReadStats(c, d);
                ReadAbilities(c, d, abilities);
                ObjectReader? passive = c.OptionalObject("passive");
                if (passive != null)
                {
                    string type = passive.RequireString("type");
                    if (type == "Sentence")
                    {
                        d.SentenceRatio = passive.RequireFloat("ratio");
                        if (!(d.SentenceRatio > 0f)) passive.Error("ratio must be positive");
                    }
                    else if (type == "Tether")
                    {
                        float max = passive.RequireFloat("max");
                        d.TetherLimit = (int)max;
                        d.TetherSeconds = passive.RequireFloat("seconds");
                        if (d.TetherLimit < 1 || d.TetherLimit != max || !(d.TetherSeconds > 0f)) passive.Error("max must be a whole number from 1 and seconds positive");
                    }
                    else passive.Error($"unknown passive '{type}' (known: Sentence, Tether)");
                    passive.ReportUnknownProperties();
                }
                c.ReportUnknownProperties();
                if (d.Id.Length == 0) continue;
                if (!ids.Add(d.Id)) c.Error($"duplicate claimant id '{d.Id}'");
                else all.Add(d);
            }
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return new ClaimantCatalogue(all.ToArray());
        }

        private static void ReadStats(ObjectReader c, ClaimantDefinition d)
        {
            ObjectReader? block = c.RequireObject("stats");
            if (block == null) return;
            var stats = new List<StatId>();
            var bases = new List<float>();
            var growth = new List<float>();
            foreach (string key in block.PropertyNames)
            {
                IReadOnlyList<JsonValue> pair = block.RequireArray(key);
                if (!Scaling.TryStatFromKey(key, out StatId stat))
                {
                    block.Error($"unknown stat \"{key}\"");
                    continue;
                }
                if (pair.Count != 2 || pair[0].Kind != JsonKind.Number || pair[1].Kind != JsonKind.Number)
                {
                    block.Error($"{key} must be [base, perLevel]");
                    continue;
                }
                float b = (float)pair[0].AsNumber(), g = (float)pair[1].AsNumber();
                if (b < 0f || g < 0f) block.Error($"{key} must not be negative");
                stats.Add(stat);
                bases.Add(b);
                growth.Add(g);
            }
            for (int i = 0; i < Required.Length; i++)
            {
                int at = stats.IndexOf(Required[i]);
                if (at < 0 || !(bases[at] > 0f)) block.Error($"needs a positive {Required[i]}");
            }
            d.Stats = stats.ToArray();
            d.Base = bases.ToArray();
            d.PerLevel = growth.ToArray();
        }

        private static void ReadAbilities(ObjectReader c, ClaimantDefinition d, AbilityLibrary library)
        {
            IReadOnlyList<JsonValue> list = c.RequireArray("abilities");
            if (list.Count > MaxAbilities) c.Error($"at most {MaxAbilities} abilities (slot 3 is the ultimate)");
            var found = new List<AbilityDefinition>();
            for (int k = 0; k < list.Count && k < MaxAbilities; k++)
            {
                string id = list[k].Kind == JsonKind.String ? list[k].AsString() : "";
                if (library.TryGet(id, out AbilityDefinition? a)) found.Add(a!);
                else c.Error($"unknown ability '{id}'");
            }
            d.Abilities = found.ToArray();
        }
    }
}
