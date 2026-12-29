using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// All abilities of the game, loaded from one JSON document:
    /// <c>{ "schema": 1, "abilities": [ … ] }</c>. Loading validates everything and throws a
    /// <see cref="ContentException"/> listing every problem; a library that loaded is safe to use.
    /// </summary>
    public sealed class AbilityLibrary
    {
        public const int SchemaVersion = 1;
        public const int MaxAllowedRank = 10;

        private static readonly Regex IdPattern = new Regex(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$");

        private readonly Dictionary<string, AbilityDefinition> _abilities;

        private AbilityLibrary(Dictionary<string, AbilityDefinition> abilities) => _abilities = abilities;

        public int Count => _abilities.Count;

        public AbilityDefinition Get(string id) =>
            _abilities.TryGetValue(id, out AbilityDefinition? a) ? a : throw new KeyNotFoundException($"No ability \"{id}\".");

        public bool TryGet(string id, out AbilityDefinition? ability) => _abilities.TryGetValue(id, out ability);

        /// <summary>Every ability id, in no set order.</summary>
        public IReadOnlyCollection<string> Ids => _abilities.Keys;

        /// <summary>One that is not from the abilities' own file: what sets a device down, a spell.</summary>
        internal void Add(AbilityDefinition ability) => _abilities.Add(ability.Id, ability);

        public static AbilityLibrary Load(string json, EffectRegistry effects)
        {
            var errors = new List<string>();
            JsonValue root;
            try
            {
                root = JsonReader.Parse(json);
            }
            catch (JsonException e)
            {
                throw new ContentException(new[] { e.Message });
            }

            var abilities = new Dictionary<string, AbilityDefinition>(StringComparer.Ordinal);
            var file = new ObjectReader(root, "abilities file", errors);
            int schema = file.OptionalInt("schema", -1);
            if (schema != SchemaVersion)
                file.Error($"schema must be {SchemaVersion} (found {schema})");

            IReadOnlyList<JsonValue> list = file.RequireArray("abilities");
            file.ReportUnknownProperties();

            for (int i = 0; i < list.Count; i++)
            {
                AbilityDefinition? ability = ReadAbility(new ObjectReader(list[i], $"abilities[{i}]", errors), effects);
                if (ability == null) continue;
                (ability.PhysicalHits, ability.MagicHits) = (Hits(list[i], "Physical"), Hits(list[i], "Magic"));
                if (abilities.ContainsKey(ability.Id))
                    errors.Add($"abilities[{i}]: Duplicate ability id \"{ability.Id}\"");
                else
                    abilities.Add(ability.Id, ability);
            }

            if (errors.Count > 0) throw new ContentException(errors);
            return new AbilityLibrary(abilities);
        }

        /// <summary>How often this damage type is named in it, however deep.</summary>
        private static int Hits(JsonValue value, string type)
        {
            int hits = 0;
            for (int i = 0; i < value.Items.Count; i++) hits += Hits(value.Items[i], type);
            for (int i = 0; i < value.PropertyNames.Count; i++)
            {
                string name = value.PropertyNames[i];
                JsonValue inner = value[name];
                hits += name == "damageType" ? (inner.Kind == JsonKind.String && inner.AsString() == type ? 1 : 0) : Hits(inner, type);
            }
            return hits;
        }

        internal static AbilityDefinition? ReadAbility(ObjectReader r, EffectRegistry registry)
        {
            if (!r.IsObject) return null;

            string id = r.RequireString("id");
            if (id.Length > 0)
            {
                if (IdPattern.IsMatch(id)) r.Path = id;
                else r.Error($"id \"{id}\" must be lowercase words joined by dots, e.g. \"mason.raise_wall\"");
            }

            Targeting targeting = ReadTargeting(r.RequireObject("targeting"));

            float castTime = r.OptionalFloat("castTime", 0f);
            if (castTime < 0f) r.Error("castTime cannot be negative");

            int declaredMaxRank = r.OptionalInt("maxRank", 0);
            if (r.Has("maxRank") && (declaredMaxRank < 1 || declaredMaxRank > MaxAllowedRank))
                r.Error($"maxRank must be 1–{MaxAllowedRank}");

            RankedValue cooldown = r.RequireRanked("cooldown");
            if (cooldown.Min < 0f) r.Error("cooldown cannot be negative");
            RankedValue cost = r.OptionalRanked("cost", 0f);
            if (cost.Min < 0f) r.Error("cost cannot be negative");

            bool costsHealth = r.OptionalEnum("paidIn", Payment.Resource) == Payment.Health;

            int body = r.OptionalInt("body", 0);
            if (body < 0 || body >= Units.Unit.MaxBodies) r.Error($"body must be 0 to {Units.Unit.MaxBodies - 1}");
            bool together = r.OptionalBool("together", false);

            bool secret = r.OptionalBool("secret", false);
            if (secret && (castTime > 0f || cost.Max > 0f)) r.Error("what is secret takes no time and costs nothing: either would show");

            IEffect[] effects = registry.ParseList(r, "effects");

            r.ReportUnknownProperties();

            int maxRank = declaredMaxRank >= 1 ? declaredMaxRank : 1;
            if (declaredMaxRank < 1)
                foreach (var (_, length) in r.RankedValuesRead) maxRank = Math.Max(maxRank, length);

            foreach (var (path, length) in r.RankedValuesRead)
                if (length != 1 && length != maxRank)
                    r.Error($"{path} has {length} values but the ability has {maxRank} ranks");

            return new AbilityDefinition(id, targeting, castTime, maxRank, cooldown, cost, effects) { CostsHealth = costsHealth, Body = body, Together = together, Secret = secret };
        }

        /// <summary>What a cost is taken from.</summary>
        private enum Payment
        {
            Resource,
            Health,
        }

        private static Targeting ReadTargeting(ObjectReader? r)
        {
            if (r == null || !r.IsObject) return default;

            TargetingType type = r.RequireEnum<TargetingType>("type");
            float range = type == TargetingType.Self ? r.OptionalFloat("range", 0f) : r.RequireFloat("range");
            if (range < 0f) r.Error("range cannot be negative");
            TargetFilter filter = r.OptionalEnum("filter", TargetFilter.Enemy);

            r.ReportUnknownProperties();
            return new Targeting(type, range, filter);
        }
    }
}
