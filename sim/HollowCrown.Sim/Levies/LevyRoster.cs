using System;
using System.Collections.Generic;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Levies
{
    /// <summary>One kind of Levy, from content/levies/levies.json. Values marked per minute grow with match time.</summary>
    public sealed class LevyDefinition
    {
        public string Id = "";
        public float Radius;
        public float MaxHealth;
        public float HealthPerMinute;
        public float Armor;
        public float Resist;
        public float AttackDamage;
        public float DamagePerMinute;
        /// <summary>Attacks per second.</summary>
        public float AttackSpeed;
        /// <summary>Edge-to-edge reach in metres.</summary>
        public float AttackRange;
        public float WindupFraction;
        /// <summary>0 for melee; otherwise the speed of its homing arrow or stone.</summary>
        public float ProjectileSpeed;
        public float MoveSpeed;
        public float Gold;
        public float GoldPerMinute;
        public float Experience;
        /// <summary>Multiplier on damage dealt to structures.</summary>
        public float StructureDamage = 1f;
        /// <summary>Fog-of-war sight range in metres.</summary>
        public float Sight;
        /// <summary>What a Claimant's basic attack does more to it, before armor: the roster's, the same for every kind.</summary>
        public float ClaimantAttackBonus;
    }

    /// <summary>When waves leave each base and what is in them.</summary>
    public sealed class WaveSchedule
    {
        public float FirstWaveSeconds;
        public float IntervalSeconds;
        /// <summary>Time between two Levies of one wave leaving the base, which spaces them out along the lane.</summary>
        public float SpacingSeconds;
        /// <summary>Every n-th wave (counting from 1) brings the siege Levy.</summary>
        public int SiegeEvery;
        /// <summary>From this match time on, every wave brings it.</summary>
        public float SiegeEveryWaveFromSeconds;
        /// <summary>Spawn order of an ordinary wave: front line first.</summary>
        public LevyDefinition[] Wave = Array.Empty<LevyDefinition>();
        /// <summary>Spawn order of a wave with the siege Levy (after the front line).</summary>
        public LevyDefinition[] SiegeWave = Array.Empty<LevyDefinition>();
    }

    /// <summary>All Levy content: the kinds and the wave schedule. Strict loading; every error reported at once.</summary>
    public sealed class LevyRoster
    {
        public const int SchemaVersion = 1;

        private readonly Dictionary<string, LevyDefinition> _levies;

        private LevyRoster(Dictionary<string, LevyDefinition> levies, WaveSchedule waves)
        {
            _levies = levies;
            Waves = waves;
        }

        public WaveSchedule Waves { get; }

        public LevyDefinition Get(string id) =>
            _levies.TryGetValue(id, out LevyDefinition? d) ? d : throw new KeyNotFoundException($"no Levy '{id}'");

        /// <summary>Every Levy id, in no set order.</summary>
        public IReadOnlyCollection<string> Ids => _levies.Keys;

        public static LevyRoster Load(string json)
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
            var r = new ObjectReader(root, "levies", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");

            float bonus = r.OptionalFloat("claimantAttackBonus", 0f);
            if (!(bonus >= 0f)) r.Error("claimantAttackBonus must not be negative");

            var levies = new Dictionary<string, LevyDefinition>();
            IReadOnlyList<JsonValue> list = r.RequireArray("levies");
            for (int i = 0; i < list.Count; i++)
            {
                LevyDefinition d = ReadLevy(r.Child(list[i], $"levies[{i}]"));
                d.ClaimantAttackBonus = bonus;
                if (d.Id.Length == 0) continue;
                if (levies.ContainsKey(d.Id)) r.Error($"duplicate Levy id '{d.Id}'");
                else levies.Add(d.Id, d);
            }

            var waves = new WaveSchedule();
            ObjectReader? w = r.RequireObject("waves");
            if (w != null) ReadWaves(w, levies, waves);
            r.ReportUnknownProperties();

            if (errors.Count > 0) throw new ContentException(errors);
            return new LevyRoster(levies, waves);
        }

        private static LevyDefinition ReadLevy(ObjectReader r)
        {
            var d = new LevyDefinition
            {
                Id = r.RequireString("id"),
                Radius = Positive(r, "radius"),
                MaxHealth = Positive(r, "health"),
                HealthPerMinute = NonNegative(r, "healthPerMinute"),
                Armor = r.OptionalFloat("armor", 0f),
                Resist = r.OptionalFloat("resist", 0f),
                AttackDamage = Positive(r, "damage"),
                DamagePerMinute = NonNegative(r, "damagePerMinute"),
                AttackSpeed = Positive(r, "attackSpeed"),
                AttackRange = Positive(r, "attackRange"),
                WindupFraction = r.OptionalFloat("windup", 0.25f),
                ProjectileSpeed = r.OptionalFloat("projectileSpeed", 0f),
                MoveSpeed = Positive(r, "moveSpeed"),
                Gold = NonNegative(r, "gold"),
                GoldPerMinute = NonNegative(r, "goldPerMinute"),
                Experience = NonNegative(r, "experience"),
                StructureDamage = r.OptionalFloat("structureDamage", 1f),
                Sight = NonNegative(r, "sight"),
            };
            if (!(d.StructureDamage >= 0f)) r.Error("structureDamage must not be negative");
            if (!(d.WindupFraction > 0f) || d.WindupFraction >= 1f) r.Error("windup must be between 0 and 1");
            if (d.ProjectileSpeed < 0f) r.Error("projectileSpeed must not be negative");
            r.ReportUnknownProperties();
            return d;
        }

        private static void ReadWaves(ObjectReader r, Dictionary<string, LevyDefinition> levies, WaveSchedule waves)
        {
            waves.FirstWaveSeconds = NonNegative(r, "firstWave");
            waves.IntervalSeconds = Positive(r, "interval");
            waves.SpacingSeconds = Positive(r, "spacing");
            waves.SiegeEvery = r.OptionalInt("siegeEvery", 0);
            waves.SiegeEveryWaveFromSeconds = r.OptionalFloat("siegeEveryWaveFrom", float.MaxValue);
            LevyDefinition[] front = ReadIds(r, "front", levies);
            LevyDefinition[] back = ReadIds(r, "back", levies);
            string siegeId = r.OptionalString("siege", "");
            LevyDefinition? siege = null;
            if (siegeId.Length > 0 && !levies.TryGetValue(siegeId, out siege)) r.Error($"siege: unknown Levy '{siegeId}'");
            if (siege != null && waves.SiegeEvery < 1) r.Error("siegeEvery must be at least 1 when a siege Levy is set");
            r.ReportUnknownProperties();

            waves.Wave = Concat(front, null, back);
            waves.SiegeWave = siege == null ? waves.Wave : Concat(front, siege, back);
            if (waves.Wave.Length == 0) r.Error("a wave needs at least one Levy");
            float spread = waves.SpacingSeconds * (waves.SiegeWave.Length - 1);
            if (spread >= waves.IntervalSeconds)
                r.Error($"a wave takes {spread:0.##} s to leave the base, longer than the {waves.IntervalSeconds:0.##} s interval");
        }

        private static LevyDefinition[] ReadIds(ObjectReader r, string name, Dictionary<string, LevyDefinition> levies)
        {
            IReadOnlyList<JsonValue> items = r.RequireArray(name);
            var result = new List<LevyDefinition>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind != JsonKind.String) { r.Error($"{name}[{i}] must be a Levy id"); continue; }
                string id = items[i].AsString();
                if (levies.TryGetValue(id, out LevyDefinition? d)) result.Add(d);
                else r.Error($"{name}[{i}]: unknown Levy '{id}'");
            }
            return result.ToArray();
        }

        private static LevyDefinition[] Concat(LevyDefinition[] front, LevyDefinition? middle, LevyDefinition[] back)
        {
            var all = new List<LevyDefinition>(front);
            if (middle != null) all.Add(middle);
            all.AddRange(back);
            return all.ToArray();
        }

        private static float Positive(ObjectReader r, string name)
        {
            float v = r.RequireFloat(name);
            if (!(v > 0f)) r.Error($"{name} must be positive");
            return v;
        }

        private static float NonNegative(ObjectReader r, string name)
        {
            float v = r.RequireFloat(name);
            if (!(v >= 0f)) r.Error($"{name} must not be negative");
            return v;
        }
    }
}
