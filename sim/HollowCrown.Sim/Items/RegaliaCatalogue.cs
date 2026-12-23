using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// Every piece of Regalia and the shop rules. Strict loading, every error at once. A piece may only be built
    /// from pieces listed above it, so build paths can never loop, and never costs less than its components. It also names
    /// what to buy, piece after piece, for each first strength a Claimant can have (<see cref="BuildFor"/>).
    /// </summary>
    public sealed class RegaliaCatalogue
    {
        public const int SchemaVersion = 2;

        private readonly RegaliaDefinition[] _all;
        private readonly Dictionary<string, RegaliaDefinition> _byId;
        private readonly Dictionary<ClaimantStrength, RegaliaDefinition[]> _builds;

        private RegaliaCatalogue(RegaliaDefinition[] all, Dictionary<string, RegaliaDefinition> byId,
            Dictionary<ClaimantStrength, RegaliaDefinition[]> builds, float shopRange, float sellRefund)
        {
            _builds = builds;
            _all = all;
            _byId = byId;
            ShopRange = shopRange;
            SellRefund = sellRefund;
        }

        /// <summary>A Claimant may shop within this distance of its team's spawn point (and anywhere while dead).</summary>
        public float ShopRange { get; }
        /// <summary>Fraction of the full price paid back on selling.</summary>
        public float SellRefund { get; }
        public int Count => _all.Length;
        public RegaliaDefinition this[int index] => _all[index];

        public RegaliaDefinition Get(string id) =>
            _byId.TryGetValue(id, out RegaliaDefinition? d) ? d : throw new KeyNotFoundException($"no regalia '{id}'");

        /// <summary>
        /// The pieces that suit a Claimant with these strengths, in the order to buy them: by the first of them that has
        /// a build. Empty if none has.
        /// </summary>
        public IReadOnlyList<RegaliaDefinition> BuildFor(IReadOnlyList<ClaimantStrength> strengths)
        {
            for (int i = 0; i < strengths.Count; i++)
                if (_builds.TryGetValue(strengths[i], out RegaliaDefinition[]? build)) return build;
            return Array.Empty<RegaliaDefinition>();
        }

        public static RegaliaCatalogue Load(string json)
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
            var r = new ObjectReader(root, "regalia", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");

            float range = 0f, refund = 0f;
            ObjectReader? shop = r.RequireObject("shop");
            if (shop != null)
            {
                range = shop.RequireFloat("range");
                refund = shop.RequireFloat("sellRefund");
                if (!(range > 0f)) shop.Error("range must be positive");
                if (!(refund >= 0f && refund <= 1f)) shop.Error("sellRefund must be between 0 and 1");
                shop.ReportUnknownProperties();
            }

            var all = new List<RegaliaDefinition>();
            var byId = new Dictionary<string, RegaliaDefinition>();
            IReadOnlyList<JsonValue> list = r.RequireArray("regalia");
            for (int i = 0; i < list.Count; i++)
            {
                ObjectReader e = r.Child(list[i], $"regalia[{i}]");
                float cost = e.RequireFloat("cost");
                var d = new RegaliaDefinition { Id = e.RequireString("id"), Cost = (int)cost, Kind = ReadName<RegaliaKind>(e, "kind") };
                if (!(cost > 0f) || d.Cost != cost) e.Error("cost must be a positive whole number");

                var components = new List<RegaliaDefinition>();
                int componentCost = 0;
                if (e.Has("buildsFrom"))
                {
                    IReadOnlyList<JsonValue> from = e.RequireArray("buildsFrom");
                    for (int k = 0; k < from.Count; k++)
                    {
                        string id = from[k].Kind == JsonKind.String ? from[k].AsString() : "";
                        if (byId.TryGetValue(id, out RegaliaDefinition? c))
                        {
                            components.Add(c);
                            componentCost += c.Cost;
                        }
                        else e.Error($"buildsFrom '{id}' is not a regalia listed above this one");
                    }
                }
                if (componentCost > d.Cost) e.Error($"cost {d.Cost} is less than its components ({componentCost})");
                d.Components = components.ToArray();

                ReadStats(e, "stats", out d.FlatStats, out d.FlatValues);
                ReadStats(e, "percentStats", out d.PercentStats, out d.PercentValues);
                ReadGrowth(e, d);
                e.ReportUnknownProperties();

                if (d.Id.Length == 0) continue;
                if (byId.ContainsKey(d.Id))
                {
                    e.Error($"duplicate regalia id '{d.Id}'");
                    continue;
                }
                d.Index = all.Count;
                all.Add(d);
                byId.Add(d.Id, d);
            }
            Dictionary<ClaimantStrength, RegaliaDefinition[]> builds = ReadBuilds(r, byId);
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return new RegaliaCatalogue(all.ToArray(), byId, builds, range, refund);
        }

        private static void ReadGrowth(ObjectReader e, RegaliaDefinition d)
        {
            ObjectReader? g = e.OptionalObject("grows");
            if (g == null) return;
            d.Grows = ReadName<GrowsWith>(g, "with");
            if (d.Grows == GrowsWith.Nothing) g.Error("with must say what it grows with");
            d.GrowsMost = g.OptionalInt("most", 0);
            if (d.GrowsMost < 1) g.Error("most must be positive");
            ReadStats(g, "stats", out d.GrowthStats, out d.GrowthValues);
            if (d.GrowthStats.Length == 0) g.Error("stats must say what it gains");
            g.ReportUnknownProperties();
        }

        private static Dictionary<ClaimantStrength, RegaliaDefinition[]> ReadBuilds(ObjectReader r, Dictionary<string, RegaliaDefinition> byId)
        {
            var builds = new Dictionary<ClaimantStrength, RegaliaDefinition[]>();
            ObjectReader? block = r.OptionalObject("builds");
            if (block == null) return builds;
            foreach (string name in block.PropertyNames)
            {
                IReadOnlyList<JsonValue> list = block.RequireArray(name);
                if (!TryName(name, out ClaimantStrength strength)) block.Error($"\"{name}\" is no strength");
                var build = new List<RegaliaDefinition>();
                for (int i = 0; i < list.Count; i++)
                {
                    string id = list[i].Kind == JsonKind.String ? list[i].AsString() : "";
                    if (!byId.TryGetValue(id, out RegaliaDefinition? piece)) block.Error($"{name}: no regalia '{id}'");
                    else if (build.Exists(b => piece.Excludes(b))) block.Error($"{name}: '{id}' cannot be held with those before it");
                    else build.Add(piece);
                }
                if (list.Count < 1 || list.Count > Inventory.Slots) block.Error($"{name} needs from 1 to {Inventory.Slots} pieces");
                builds[strength] = build.ToArray();
            }
            return builds;
        }

        private static T ReadName<T>(ObjectReader e, string property) where T : struct, Enum
        {
            string name = e.RequireString(property);
            if (name.Length > 0 && !TryName(name, out T _)) e.Error($"unknown {property} \"{name}\"");
            TryName(name, out T value);
            return value;
        }

        /// <summary>A name as content writes it, its first letter small: not a number, which Enum.TryParse would take.</summary>
        private static bool TryName<T>(string name, out T value) where T : struct, Enum
        {
            foreach (T v in (T[])Enum.GetValues(typeof(T)))
            {
                string known = v.ToString();
                if (name != char.ToLowerInvariant(known[0]) + known.Substring(1)) continue;
                value = v;
                return true;
            }
            value = default;
            return false;
        }

        private static void ReadStats(ObjectReader e, string name, out StatId[] stats, out float[] values)
        {
            stats = System.Array.Empty<StatId>();
            values = System.Array.Empty<float>();
            ObjectReader? block = e.OptionalObject(name);
            if (block == null) return;
            var s = new List<StatId>();
            var v = new List<float>();
            foreach (string key in block.PropertyNames)
            {
                float value = block.RequireFloat(key);
                if (!Scaling.TryStatFromKey(key, out StatId stat)) block.Error($"unknown stat \"{key}\"");
                else if (!(value > 0f)) block.Error($"{key} must be positive");
                else
                {
                    s.Add(stat);
                    v.Add(value);
                }
            }
            stats = s.ToArray();
            values = v.ToArray();
        }
    }
}
