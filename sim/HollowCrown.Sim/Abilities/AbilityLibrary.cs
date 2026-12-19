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
                if (abilities.ContainsKey(ability.Id))
                    errors.Add($"abilities[{i}]: Duplicate ability id \"{ability.Id}\"");
                else
                    abilities.Add(ability.Id, ability);
            }

            if (errors.Count > 0) throw new ContentException(errors);
            return new AbilityLibrary(abilities);
        }

        private static AbilityDefinition? ReadAbility(ObjectReader r, EffectRegistry registry)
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

            var effects = new List<IEffect>();
            IReadOnlyList<JsonValue> effectList = r.RequireArray("effects");
            for (int i = 0; i < effectList.Count; i++)
            {
                IEffect? effect = registry.Parse(r.Child(effectList[i], $"{r.Path}.effects[{i}]"));
                if (effect != null) effects.Add(effect);
            }

            r.ReportUnknownProperties();

            int maxRank = declaredMaxRank >= 1 ? declaredMaxRank : 1;
            if (declaredMaxRank < 1)
                foreach (var (_, length) in r.RankedValuesRead) maxRank = Math.Max(maxRank, length);

            foreach (var (path, length) in r.RankedValuesRead)
                if (length != 1 && length != maxRank)
                    r.Error($"{path} has {length} values but the ability has {maxRank} ranks");

            return new AbilityDefinition(id, targeting, castTime, maxRank, cooldown, cost, effects);
        }

        private static Targeting ReadTargeting(ObjectReader? r)
        {
            if (r == null || !r.IsObject) return default;

            string typeName = r.RequireString("type");
            TargetingType type = TargetingType.Self;
            if (typeName.Length > 0 && !TryParseEnum(typeName, out type))
                r.Error($"unknown targeting type \"{typeName}\" (use {string.Join(", ", Enum.GetNames(typeof(TargetingType)))})");

            float range = type == TargetingType.Self ? r.OptionalFloat("range", 0f) : r.RequireFloat("range");
            if (range < 0f) r.Error("range cannot be negative");

            string filterName = r.OptionalString("filter", nameof(TargetFilter.Enemy));
            if (!TryParseEnum(filterName, out TargetFilter filter))
                r.Error($"unknown filter \"{filterName}\" (use {string.Join(", ", Enum.GetNames(typeof(TargetFilter)))})");

            r.ReportUnknownProperties();
            return new Targeting(type, range, filter);
        }

        /// <summary>Exact, case-sensitive enum name match (no numbers, no lowercase surprises).</summary>
        private static bool TryParseEnum<T>(string name, out T value) where T : struct, Enum
        {
            foreach (string candidate in Enum.GetNames(typeof(T)))
            {
                if (candidate == name)
                {
                    value = (T)Enum.Parse(typeof(T), name);
                    return true;
                }
            }
            value = default;
            return false;
        }
    }
}
