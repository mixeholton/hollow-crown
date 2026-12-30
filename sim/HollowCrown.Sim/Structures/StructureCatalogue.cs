using System.Collections.Generic;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Structures
{
    /// <summary>One kind of structure, from content/structures/structures.json. A structure without damage never attacks.</summary>
    public sealed class StructureDefinition
    {
        public string Id = "";
        public float Radius;
        public float MaxHealth;
        public float Armor;
        public float Resist;
        public float AttackDamage;
        public float DamagePerMinute;
        public float AttackSpeed;
        public float AttackRange;
        public float ProjectileSpeed;
        public int Gold;
        /// <summary>Fog-of-war sight range in metres.</summary>
        public float Sight;
        /// <summary>For the knight alone, who walks, grows and gets up again.</summary>
        public float HealthPerMinute, MoveSpeed, Experience, RespawnSeconds;

        public bool Attacks => AttackDamage > 0f;
    }

    /// <summary>
    /// Structure stats by id: "bulwark.tier1" … "bulwark.tier4" (which guards the Throne) and "throne". Strict loading; every error at once.
    /// </summary>
    public sealed class StructureCatalogue
    {
        public const int SchemaVersion = 1;

        private readonly Dictionary<string, StructureDefinition> _byId;

        private StructureCatalogue(Dictionary<string, StructureDefinition> byId) => _byId = byId;

        public StructureDefinition Get(string id) =>
            _byId.TryGetValue(id, out StructureDefinition? d) ? d : throw new KeyNotFoundException($"no structure '{id}'");

        public bool TryGet(string id, out StructureDefinition? definition) => _byId.TryGetValue(id, out definition);

        /// <summary>Every structure id, in no set order.</summary>
        public IReadOnlyCollection<string> Ids => _byId.Keys;

        public static StructureCatalogue Load(string json)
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
            var r = new ObjectReader(root, "structures", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");

            var byId = new Dictionary<string, StructureDefinition>();
            IReadOnlyList<JsonValue> list = r.RequireArray("structures");
            for (int i = 0; i < list.Count; i++)
            {
                ObjectReader s = r.Child(list[i], $"structures[{i}]");
                var d = new StructureDefinition
                {
                    Id = s.RequireString("id"),
                    Radius = s.RequireFloat("radius"),
                    MaxHealth = s.RequireFloat("health"),
                    Armor = s.OptionalFloat("armor", 0f),
                    Resist = s.OptionalFloat("resist", 0f),
                    AttackDamage = s.OptionalFloat("damage", 0f),
                    DamagePerMinute = s.OptionalFloat("damagePerMinute", 0f),
                    AttackSpeed = s.OptionalFloat("attackSpeed", 0f),
                    AttackRange = s.OptionalFloat("attackRange", 0f),
                    ProjectileSpeed = s.OptionalFloat("projectileSpeed", 0f),
                    Gold = s.OptionalInt("gold", 0),
                    Sight = s.OptionalFloat("sight", 0f),
                    HealthPerMinute = s.OptionalFloat("healthPerMinute", 0f),
                    MoveSpeed = s.OptionalFloat("moveSpeed", 0f),
                    Experience = s.OptionalFloat("experience", 0f),
                    RespawnSeconds = s.OptionalFloat("respawn", 0f),
                };
                if (!(d.Radius > 0f)) s.Error("radius must be positive");
                if (!(d.MaxHealth > 0f)) s.Error("health must be positive");
                if (d.AttackDamage < 0f || d.DamagePerMinute < 0f || d.Gold < 0) s.Error("damage, damagePerMinute and gold must not be negative");
                if (d.Attacks && (!(d.AttackSpeed > 0f) || !(d.AttackRange > 0f)))
                    s.Error("a structure that deals damage needs a positive attackSpeed and attackRange");
                if (d.ProjectileSpeed < 0f) s.Error("projectileSpeed must not be negative");
                bool knight = d.Id == KnightSystem.Id;
                if (knight && (!d.Attacks || !(d.MoveSpeed > 0f) || !(d.RespawnSeconds > 0f) || d.HealthPerMinute < 0f || d.Experience < 0f))
                    s.Error("the knight needs damage, moveSpeed and respawn, and healthPerMinute and experience not negative");
                if (!knight && (d.HealthPerMinute != 0f || d.MoveSpeed != 0f || d.Experience != 0f || d.RespawnSeconds != 0f))
                    s.Error("only the knight has healthPerMinute, moveSpeed, experience and respawn");
                s.ReportUnknownProperties();

                if (d.Id.Length == 0) continue;
                if (byId.ContainsKey(d.Id)) s.Error($"duplicate structure id '{d.Id}'");
                else byId.Add(d.Id, d);
            }
            r.ReportUnknownProperties();
            if (!byId.ContainsKey("throne")) r.Error("a 'throne' structure is required");
            if (errors.Count > 0) throw new ContentException(errors);
            return new StructureCatalogue(byId);
        }
    }
}
