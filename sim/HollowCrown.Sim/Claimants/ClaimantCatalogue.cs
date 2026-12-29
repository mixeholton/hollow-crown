using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Claimants
{
    /// <summary>Where a Claimant is meant to play; team coordinators (M4) fill one of each.</summary>
    public enum ClaimantRole : byte { Solo, Jungle, Mid, Carry, Support }

    /// <summary>What a Claimant is good at, for a player choosing one. Says nothing to the sim; ClaimantStrengthTests holds it to the kit.</summary>
    public enum ClaimantStrength : byte
    {
        /// <summary>Hard to bring down.</summary>
        Tank,
        /// <summary>Lasts and hurts at arm's length.</summary>
        Fighter,
        /// <summary>Gets to one target and ends them.</summary>
        Assassin,
        /// <summary>Hurts from afar with their attacks.</summary>
        Marksman,
        /// <summary>Hurts from afar with their abilities.</summary>
        Mage,
        Healer,
        /// <summary>Shields allies.</summary>
        Protector,
        /// <summary>Holds, moves or silences enemies.</summary>
        Control,
        /// <summary>Sees what others do not, or takes their sight.</summary>
        Scout,
        /// <summary>Outranges a Bulwark.</summary>
        Siege,
        /// <summary>Wins health back from what they strike.</summary>
        Leech,
        /// <summary>Strips armor or resist.</summary>
        Sunder,
        /// <summary>Brings small creatures.</summary>
        Swarm,
        /// <summary>Makes a place enemies cannot see into.</summary>
        Shadow,
        /// <summary>Fights from what they have set up.</summary>
        Builder,
        /// <summary>Hurts most with the first blows.</summary>
        Burst,
        /// <summary>Takes off their friends what the enemy has put on them.</summary>
        Cleanser,
        /// <summary>Ties enemies to each other, or to himself.</summary>
        Binder,
        /// <summary>Strikes those beside whom they strike.</summary>
        Sweep,
        /// <summary>Hurts the more the longer they wait.</summary>
        Patience,
        /// <summary>Sends what enemies aim astray.</summary>
        Muddle,
        /// <summary>Turns into what the hunt has brought them.</summary>
        Trophies,
        /// <summary>Hits the harder the further they have run.</summary>
        Momentum,
        /// <summary>Harder to hurt the longer they hold their ground.</summary>
        Steadfast,
        /// <summary>Ready again the sooner the more of them they strike in turn.</summary>
        Restless,
        /// <summary>By turns reaches further and strikes quicker.</summary>
        Tidal,
        /// <summary>Takes a friend along.</summary>
        Carrier,
        /// <summary>Is worth the more the better they keep time.</summary>
        Dancer,
        /// <summary>Has so many shots, and then has to load.</summary>
        Loader,
        /// <summary>Does everything twice, the second time from elsewhere.</summary>
        Echoer,
        /// <summary>Takes upon themselves what others suffer, and hands it on.</summary>
        Bearer,
        /// <summary>Lays what the enemy does not see.</summary>
        Trapper,
        /// <summary>Changes who stands where.</summary>
        Trickster,
        /// <summary>Hurts whoever turns their back.</summary>
        Pursuit,
        /// <summary>Mends the more the longer they are left alone.</summary>
        Kindling,
        /// <summary>Has more abilities than keys: two in turn make a third.</summary>
        Combiner,
        /// <summary>Is more than one body.</summary>
        Band,
    }

    /// <summary>What a Claimant is by birth, or by whoever made them (docs/BLUEPRINT.md §13). For a player choosing one; says nothing to the sim.</summary>
    public enum ClaimantRace : byte
    {
        Human,
        Dwarf,
        Giant,
        /// <summary>Put together by somebody's hands: a doll, a door with a candle behind it.</summary>
        Made,
        /// <summary>Out of the margins of old books: a hare with a satchel, an otter with a pole.</summary>
        Beastfolk,
        /// <summary>Lived behind the skirting boards all along, and moved up when the palace emptied.</summary>
        Goblin,
    }

    /// <summary>How much a player has to keep in mind. A judgement by hand; says nothing to the sim, nor to the bots.</summary>
    public enum ClaimantDifficulty : byte { Easy, Medium, Hard }

    /// <summary>One playable character, from content/claimants/claimants.json (docs/BLUEPRINT.md §13).</summary>
    public sealed class ClaimantDefinition
    {
        public string Id = "";
        public string Name = "";
        public ClaimantRole Role;
        /// <summary>One to three, the main one first.</summary>
        public ClaimantStrength[] Strengths = System.Array.Empty<ClaimantStrength>();
        /// <summary>One or two, the one that shows first.</summary>
        public ClaimantRace[] Races = System.Array.Empty<ClaimantRace>();
        public ClaimantDifficulty Difficulty;
        public float Radius;
        /// <summary>How big they are drawn, 1 for most people. The rules go by <see cref="Radius"/>.</summary>
        public float Size = 1f;
        public float Sight;
        /// <summary>0 for melee: the hit lands at the end of the wind-up.</summary>
        public float ProjectileSpeed;
        public StatId[] Stats = System.Array.Empty<StatId>();
        public float[] Base = System.Array.Empty<float>();
        public float[] PerLevel = System.Array.Empty<float>();
        /// <summary>Abilities in slot order (0 to 3, slot 3 the ultimate). May be shorter while a kit is unwritten.</summary>
        public AbilityDefinition[] Abilities = System.Array.Empty<AbilityDefinition>();
        /// <summary>
        /// What two different ones of the first three abilities make together: the first with the second, the first with the
        /// third, the second with the third (<see cref="Units.AbilitySlots.PairOf"/>). Empty for most.
        /// </summary>
        public AbilityDefinition[] Pairs = System.Array.Empty<AbilityDefinition>();
        /// <summary>Mordaunt's passive: the share of health he takes that becomes Sentence. 0 for the others.</summary>
        public float SentenceRatio;
        /// <summary>Ilse's passive: most tethers on one target (0: none) and how long they last.</summary>
        public int TetherLimit;
        public float TetherSeconds;
        /// <summary>Tobias's passive: the share of a blow his bell stores (0: no bell), and the most it holds as a share of max health.</summary>
        public float PealRatio;
        public float PealCap;
        /// <summary>Gawen's passive: more damage from further away.</summary>
        public Combat.LongShot LongShot;
        /// <summary>Bram's passive: every physical blow loses a few points.</summary>
        public Combat.Hide Hide;
        /// <summary>Lenore's passive: the share of the health she takes from enemies that becomes hers.</summary>
        public float Leech;
        /// <summary>Wat's and Piers's passive: what their attacks do, blow after blow.</summary>
        public Combat.BlowRota? Blows;
        /// <summary>Hob's passive: the most plates he wears (0: none) and the seconds until a lost one is fired anew.</summary>
        public int Plates;
        public float PlateSeconds;
        /// <summary>Rafe's passive: a blade that dulls with every attack.</summary>
        public Combat.Edge Edge;
        /// <summary>Osric's passive: iron that grows hot with his blows.</summary>
        public Combat.Heat Heat;
        /// <summary>Wilmot's passive: graves where someone dies near him, and what they do. Null for the others.</summary>
        public Combat.Burial? Burial;
        /// <summary>Fulk's passive: what his hawk does with each of his attacks on the one it sits on. Null for the others.</summary>
        public AbilityDefinition? Talons;
        /// <summary>Cuthbert's passive: the share of every blow that runs into his cask, and the seconds it takes to drip out.</summary>
        public float CaskShare, CaskSeconds;
        /// <summary>Tamsin's passive: the share of an attack that springs on, and how far, in metres.</summary>
        public float SpringShare, SpringReach;
        /// <summary>Beatrice's passive: what a loaf does to the friend who eats it. Null for the others.</summary>
        public AbilityDefinition? Bread;
        /// <summary>Hedda's passive: what each beast's skin does when she puts it on. Null for the others.</summary>
        public Units.PeltRule? Pelts;
        /// <summary>Ambrose's passive: the terms on which he lends.</summary>
        public Units.Usury Usury;
        /// <summary>Hugh's passive: what running straight on is worth; the default is none.</summary>
        public Units.Rolling Roll;
        /// <summary>Ingram's passive: what holding his ground is worth; the default is none.</summary>
        public Units.Posting Post;
        /// <summary>Tibb's passive: by how much a blow on another than the last brings his basic abilities nearer; 0 for the others.</summary>
        public long RoundTicks;
        /// <summary>Alard's passive: how his tides go; the default is none.</summary>
        public Units.Tides Tide;
        /// <summary>Fitch's passive and Florian's; null for the others.</summary>
        public Units.Loading? Loading;
        public Units.Measure? Measure;
        /// <summary>Mags's passive, Capel's and the Duke's; the default is none.</summary>
        public Units.Echoing Echo;
        public Units.Bearing Burden;
        public Units.Ganging Gang;
        /// <summary>Nell's passive; null for the others.</summary>
        public Units.Snaring? Snares;
        /// <summary>Osmund's passive: so much more, as a share, to one whose back is to him; 0 for the others.</summary>
        public float Backs;

        /// <summary>That it has more bodies than one; null for nearly everybody.</summary>
        public Bodies? Bodies;

        /// <summary>Whether each basic ability takes two presses.</summary>
        public bool HasPairs => Pairs.Length > 0;
        /// <summary>All that can be cast: how many, and each, the pairs last.</summary>
        public int KitCount => Abilities.Length + Pairs.Length;
        public AbilityDefinition Kit(int index) => index < Abilities.Length ? Abilities[index] : Pairs[index - Abilities.Length];
    }

    /// <summary>All Claimants. Strict loading against an ability library; every error at once.</summary>
    public sealed partial class ClaimantCatalogue
    {
        /// <summary>How many roles there are.</summary>
        public const int Roles = (int)ClaimantRole.Support + 1;
        public const int SchemaVersion = 1;
        /// <summary>Smaller and nobody finds them to click on, larger and they hide who is beside them.</summary>
        public const float SmallestSize = 0.6f, LargestSize = 1.6f;
        public const int MaxAbilities = 4;
        public const int MaxStrengths = 3;
        public const int MaxRaces = 2;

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
                    Difficulty = c.RequireEnum<ClaimantDifficulty>("difficulty"),
                    Radius = c.RequireFloat("radius"),
                    Size = c.OptionalFloat("size", 1f),
                    Sight = c.RequireFloat("sight"),
                    ProjectileSpeed = c.OptionalFloat("projectileSpeed", 0f),
                };
                if (!(d.Radius > 0f) || !(d.Sight > 0f)) c.Error("radius and sight must be positive");
                if (!(d.Size >= SmallestSize && d.Size <= LargestSize)) c.Error($"size must be from {SmallestSize} to {LargestSize}");
                if (d.ProjectileSpeed < 0f) c.Error("projectileSpeed must not be negative");
                d.Strengths = ReadNames<ClaimantStrength>(c, "strengths", "strength", MaxStrengths);
                d.Races = ReadNames<ClaimantRace>(c, "races", "race", MaxRaces);
                ReadStats(c, d);
                ReadAbilities(c, d, abilities);
                ObjectReader? passive = c.OptionalObject("passive");
                if (passive != null) ReadPassive(passive, d, abilities);
                ReadBodies(c, d, ids);
                c.ReportUnknownProperties();
                if (d.Id.Length == 0) continue;
                if (!ids.Add(d.Id)) c.Error($"duplicate claimant id '{d.Id}'");
                else all.Add(d);
            }
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return new ClaimantCatalogue(all.ToArray());
        }

        private static void ReadBodies(ObjectReader c, ClaimantDefinition d, HashSet<string> ids)
        {
            ObjectReader? block = c.OptionalObject("bodies");
            if (block == null && d.Gang.IsAny) c.Error("Gang is for whoever has several bodies");
            if (block != null)
            {
                d.Bodies = Bodies.Read(block);
                if (c.Has("passive") && !d.Gang.IsAny) c.Error("whoever has several bodies has no passive beside them but Gang"); // it would work in the first alone
                if (d.Bodies.Likeness != null)
                    foreach (BodyDefinition other in d.Bodies.Others) if (other.Radius != d.Radius || other.Size != d.Size) c.Error($"{other.Id} must be as large as whom it is a likeness of");
                foreach (BodyDefinition other in d.Bodies.Others) if (!ids.Add(other.Id)) c.Error($"duplicate body id '{other.Id}'");
            }
            int most = d.Bodies?.Others.Length ?? 0;
            for (int i = 0; i < d.KitCount; i++)
            {
                int body = d.Kit(i).Body;
                if (body > most) c.Error($"{d.Kit(i).Id} is cast by body {body}, and there is none");
                else if (body > 0 && d.Bodies!.Likeness != null) c.Error($"{d.Kit(i).Id} is cast by a likeness, which does what its original does and no more");
                else if (body > 0) d.Kit(i).BodyName = d.Bodies!.Others[body - 1].Name;
            }
        }

        /// <summary>From one to <paramref name="most"/> different names of <typeparamref name="T"/>.</summary>
        private static T[] ReadNames<T>(ObjectReader c, string key, string one, int most) where T : struct, System.Enum
        {
            string[] names = System.Enum.GetNames(typeof(T));
            var values = (T[])System.Enum.GetValues(typeof(T)); // in the same order
            IReadOnlyList<JsonValue> list = c.RequireArray(key);
            if (c.Has(key) && (list.Count < 1 || list.Count > most)) c.Error($"needs from 1 to {most} {key}");
            var found = new List<T>();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Kind != JsonKind.String)
                {
                    c.Error($"a {one} must be a name");
                    continue;
                }
                string name = list[i].AsString();
                int at = System.Array.IndexOf(names, name);
                if (at < 0) c.Error($"unknown {one} '{name}' (known: {string.Join(", ", names)})");
                else if (found.Contains(values[at])) c.Error($"{one} '{name}' is named twice");
                else found.Add(values[at]);
            }
            return found.ToArray();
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
            d.Abilities = Named(c, list, MaxAbilities, library);
            if (!c.Has("pairs")) return;
            list = c.RequireArray("pairs");
            if (list.Count != Units.AbilitySlots.Pairs || d.Abilities.Length < MaxAbilities)
                c.Error($"pairs must be {Units.AbilitySlots.Pairs} abilities, beside {MaxAbilities} others: what the first and second, the first and third, and the second and third make");
            d.Pairs = Named(c, list, Units.AbilitySlots.Pairs, library);
        }

        private static AbilityDefinition[] Named(ObjectReader c, IReadOnlyList<JsonValue> list, int most, AbilityLibrary library)
        {
            var found = new List<AbilityDefinition>();
            for (int k = 0; k < list.Count && k < most; k++)
            {
                string id = list[k].Kind == JsonKind.String ? list[k].AsString() : "";
                if (library.TryGet(id, out AbilityDefinition? a)) found.Add(a!);
                else c.Error($"unknown ability '{id}'");
            }
            return found.ToArray();
        }
    }
}
