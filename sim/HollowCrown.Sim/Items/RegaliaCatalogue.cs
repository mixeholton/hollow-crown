using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Items
{
    /// <summary>One piece of Regalia (an item), from content/regalia/regalia.json.</summary>
    public sealed class RegaliaDefinition
    {
        public string Id = "";
        /// <summary>Position in the catalogue: what <c>Command.Buy</c> carries and the state hash records.</summary>
        public int Index;
        /// <summary>Full price. Owned components count toward it and are used up.</summary>
        public int Cost;
        public RegaliaDefinition[] Components = System.Array.Empty<RegaliaDefinition>();
        public StatId[] FlatStats = System.Array.Empty<StatId>();
        public float[] FlatValues = System.Array.Empty<float>();
        public StatId[] PercentStats = System.Array.Empty<StatId>();
        public float[] PercentValues = System.Array.Empty<float>();
    }

    /// <summary>
    /// Every piece of Regalia and the shop rules. Strict loading, every error at once. A piece may only be built
    /// from pieces listed above it, so build paths can never loop, and never costs less than its components.
    /// </summary>
    public sealed class RegaliaCatalogue
    {
        public const int SchemaVersion = 1;

        private readonly RegaliaDefinition[] _all;
        private readonly Dictionary<string, RegaliaDefinition> _byId;

        private RegaliaCatalogue(RegaliaDefinition[] all, Dictionary<string, RegaliaDefinition> byId, float shopRange, float sellRefund)
        {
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
                var d = new RegaliaDefinition { Id = e.RequireString("id"), Cost = (int)cost };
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
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return new RegaliaCatalogue(all.ToArray(), byId, range, refund);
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
