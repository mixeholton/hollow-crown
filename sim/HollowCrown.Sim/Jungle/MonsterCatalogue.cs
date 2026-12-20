using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>One neutral monster, from content/monsters/camps.json. Per-minute values grow with match time.</summary>
    public sealed class MonsterDefinition
    {
        public string Id = "";
        public float Radius;
        public float MaxHealth;
        public float HealthPerMinute;
        public float Armor;
        public float Resist;
        public float AttackDamage;
        public float DamagePerMinute;
        public float AttackSpeed;
        public float AttackRange;
        public float ProjectileSpeed;
        public float MoveSpeed;
        public int Gold;
        public float Experience;
        /// <summary>Seconds of siege the killer's team earns (docs/BLUEPRINT.md §13, the Gaoler); 0 for ordinary monsters.</summary>
        public float SiegeSeconds;
    }

    public readonly struct CampMember
    {
        public readonly MonsterDefinition Monster;
        /// <summary>Offset from the camp's position, as placed on the west half of the map (mirrored on the east).</summary>
        public readonly Vec2 Offset;

        public CampMember(MonsterDefinition monster, Vec2 offset)
        {
            Monster = monster;
            Offset = offset;
        }
    }

    /// <summary>A kind of camp: the monsters that spawn together and fight together. Maps name it in "monster".</summary>
    public sealed class CampDefinition
    {
        public string Id = "";
        public CampMember[] Members = System.Array.Empty<CampMember>();
    }

    /// <summary>What spawns in the map's Gaoler pits, and when (seconds).</summary>
    public sealed class GaolerRules
    {
        public string Camp = "";
        public float FirstSpawnSeconds;
        public float RespawnSeconds;
    }

    /// <summary>All monsters and camp kinds. Strict loading; every error reported at once.</summary>
    public sealed class MonsterCatalogue
    {
        public const int SchemaVersion = 1;

        private readonly Dictionary<string, MonsterDefinition> _monsters;
        private readonly Dictionary<string, CampDefinition> _camps;

        private MonsterCatalogue(Dictionary<string, MonsterDefinition> monsters, Dictionary<string, CampDefinition> camps, GaolerRules gaoler)
        {
            _monsters = monsters;
            _camps = camps;
            Gaoler = gaoler;
        }

        /// <summary>The camp kind and timing used for every Gaoler objective on a map.</summary>
        public GaolerRules Gaoler { get; }

        public MonsterDefinition Monster(string id) =>
            _monsters.TryGetValue(id, out MonsterDefinition? d) ? d : throw new KeyNotFoundException($"no monster '{id}'");

        /// <summary>Every monster id, in no set order.</summary>
        public IReadOnlyCollection<string> MonsterIds => _monsters.Keys;

        public bool TryGetCamp(string id, out CampDefinition? camp) => _camps.TryGetValue(id, out camp);

        public static MonsterCatalogue Load(string json)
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
            var r = new ObjectReader(root, "monsters", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");

            var monsters = new Dictionary<string, MonsterDefinition>();
            IReadOnlyList<JsonValue> list = r.RequireArray("monsters");
            for (int i = 0; i < list.Count; i++)
            {
                ObjectReader m = r.Child(list[i], $"monsters[{i}]");
                var d = new MonsterDefinition
                {
                    Id = m.RequireString("id"),
                    Radius = m.RequireFloat("radius"),
                    MaxHealth = m.RequireFloat("health"),
                    HealthPerMinute = m.OptionalFloat("healthPerMinute", 0f),
                    Armor = m.OptionalFloat("armor", 0f),
                    Resist = m.OptionalFloat("resist", 0f),
                    AttackDamage = m.RequireFloat("damage"),
                    DamagePerMinute = m.OptionalFloat("damagePerMinute", 0f),
                    AttackSpeed = m.RequireFloat("attackSpeed"),
                    AttackRange = m.RequireFloat("attackRange"),
                    ProjectileSpeed = m.OptionalFloat("projectileSpeed", 0f),
                    MoveSpeed = m.RequireFloat("moveSpeed"),
                    Gold = m.OptionalInt("gold", 0),
                    Experience = m.OptionalFloat("experience", 0f),
                    SiegeSeconds = m.OptionalFloat("siegeSeconds", 0f),
                };
                if (!(d.Radius > 0f) || !(d.MaxHealth > 0f) || !(d.AttackDamage > 0f) || !(d.AttackSpeed > 0f) || !(d.AttackRange > 0f) || !(d.MoveSpeed > 0f))
                    m.Error("radius, health, damage, attackSpeed, attackRange and moveSpeed must be positive");
                if (d.HealthPerMinute < 0f || d.DamagePerMinute < 0f || d.ProjectileSpeed < 0f || d.Gold < 0 || d.Experience < 0f || d.SiegeSeconds < 0f)
                    m.Error("growth, projectileSpeed, gold, experience and siegeSeconds must not be negative");
                m.ReportUnknownProperties();
                if (d.Id.Length == 0) continue;
                if (monsters.ContainsKey(d.Id)) m.Error($"duplicate monster id '{d.Id}'");
                else monsters.Add(d.Id, d);
            }

            var camps = new Dictionary<string, CampDefinition>();
            IReadOnlyList<JsonValue> campList = r.RequireArray("camps");
            for (int i = 0; i < campList.Count; i++)
            {
                ObjectReader c = r.Child(campList[i], $"camps[{i}]");
                var camp = new CampDefinition { Id = c.RequireString("id") };
                IReadOnlyList<JsonValue> memberList = c.RequireArray("members");
                var members = new List<CampMember>();
                for (int k = 0; k < memberList.Count; k++)
                {
                    ObjectReader mem = c.Child(memberList[k], $"camps[{i}].members[{k}]");
                    string monsterId = mem.RequireString("monster");
                    IReadOnlyList<JsonValue> off = mem.RequireArray("offset");
                    Vec2 offset = Vec2.Zero;
                    if (off.Count == 2 && off[0].Kind == JsonKind.Number && off[1].Kind == JsonKind.Number)
                        offset = new Vec2((float)off[0].AsNumber(), (float)off[1].AsNumber());
                    else mem.Error("offset must be [x, y]");
                    mem.ReportUnknownProperties();
                    if (monsters.TryGetValue(monsterId, out MonsterDefinition? md)) members.Add(new CampMember(md, offset));
                    else if (monsterId.Length > 0) mem.Error($"unknown monster '{monsterId}'");
                }
                if (memberList.Count == 0) c.Error("a camp needs at least one member");
                camp.Members = members.ToArray();
                c.ReportUnknownProperties();
                if (camp.Id.Length == 0) continue;
                if (camps.ContainsKey(camp.Id)) c.Error($"duplicate camp id '{camp.Id}'");
                else camps.Add(camp.Id, camp);
            }
            var gaoler = new GaolerRules();
            ObjectReader? g = r.OptionalObject("gaoler");
            if (g != null)
            {
                gaoler.Camp = g.RequireString("camp");
                gaoler.FirstSpawnSeconds = g.RequireFloat("firstSpawn");
                gaoler.RespawnSeconds = g.RequireFloat("respawn");
                if (!(gaoler.FirstSpawnSeconds >= 0f) || !(gaoler.RespawnSeconds > 0f)) g.Error("firstSpawn must not be negative and respawn must be positive");
                if (gaoler.Camp.Length > 0 && !camps.ContainsKey(gaoler.Camp)) g.Error($"unknown camp '{gaoler.Camp}'");
                g.ReportUnknownProperties();
            }
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return new MonsterCatalogue(monsters, camps, gaoler);
        }
    }
}
