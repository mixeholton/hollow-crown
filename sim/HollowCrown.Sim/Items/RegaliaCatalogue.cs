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
        private readonly Dictionary<ClaimantStrength, RegaliaDefinition> _hunts;

        /// <summary>The pieces to buy against what the enemies do.</summary>
        public RegaliaAnswers Answers { get; }
        /// <summary>The ways there are to go on, and with what (<see cref="ChoiceAdvisor"/>).</summary>
        public RegaliaWays Ways { get; }

        private RegaliaCatalogue(RegaliaDefinition[] all, Dictionary<string, RegaliaDefinition> byId,
            Dictionary<ClaimantStrength, RegaliaDefinition[]> builds, Dictionary<ClaimantStrength, RegaliaDefinition> hunts, RegaliaAnswers answers, RegaliaWays ways, float shopRange, float sellRefund)
        {
            _hunts = hunts;
            Answers = answers;
            Ways = ways;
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
        /// a build. That of Control is for those with no other: a mage who also holds people buys as a mage. Empty if none has.
        /// </summary>
        public IReadOnlyList<RegaliaDefinition> BuildFor(IReadOnlyList<ClaimantStrength> strengths)
        {
            RegaliaDefinition[]? last = null;
            for (int i = 0; i < strengths.Count; i++)
            {
                if (!_builds.TryGetValue(strengths[i], out RegaliaDefinition[]? build)) continue;
                if (strengths[i] != ClaimantStrength.Control) return build;
                last = build;
            }
            return last ?? Array.Empty<RegaliaDefinition>();
        }

        /// <summary>The piece of the hunt that suits a hunter with these strengths, by the first that has one; null if none has.</summary>
        public RegaliaDefinition? HuntFor(IReadOnlyList<ClaimantStrength> strengths)
        {
            for (int i = 0; i < strengths.Count; i++)
                if (_hunts.TryGetValue(strengths[i], out RegaliaDefinition? piece)) return piece;
            return null;
        }

        /// <summary>
        /// The gold paid back for <paramref name="regalia"/>. The cast to float is needed: Unity's Mono multiplies wider
        /// and would show 209 for the 210 the server pays (300 at 0.7).
        /// </summary>
        public int SellPriceOf(RegaliaDefinition regalia) => (int)(float)(regalia.Cost * SellRefund);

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
                ReadDraught(e, d);
                ReadDevice(e, d);
                d.MonsterBounty = e.OptionalFloat("monsterBounty", 0f);
                if (d.MonsterBounty < 0f || (d.MonsterBounty > 0f && d.Kind != RegaliaKind.Hunt)) e.Error("monsterBounty is a share, and only for a piece of the hunt");
                d.Rests = e.OptionalFloat("rests", 0f);
                d.Rallies = e.OptionalFloat("rallies", 0f);
                if (!(d.Rests >= 0f && d.Rests <= 0.1f)) e.Error("rests is a share of max health a second, up to 0.1");
                if (!(d.Rallies >= 0f && d.Rallies <= 0.5f)) e.Error("rallies is a share of max health, up to 0.5");
                d.Festers = e.OptionalFloat("festers", 0f);
                d.FestersBack = e.OptionalFloat("festersBack", 0f);
                if (!(d.Festers >= 0f && d.Festers <= 0.6f && d.FestersBack >= 0f && d.FestersBack <= 0.6f)) e.Error("festers and festersBack are shares of all healing, up to 0.6");
                d.Brawn = e.OptionalFloat("brawn", 0f);
                if (!(d.Brawn >= 0f && d.Brawn <= 0.05f)) e.Error("brawn is a share of max health, up to 0.05");
                ReadBite(e, d);
                if (d.Rests + d.Rallies + d.Festers + d.FestersBack + d.Brawn + d.BiteShare > 0f && (d.Kind == RegaliaKind.Draught || d.Kind == RegaliaKind.Device)) e.Error("only what is held in a slot rests, rallies, festers, bites or has brawn");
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
            Dictionary<ClaimantStrength, RegaliaDefinition> hunts = ReadHunts(r, byId);
            RegaliaAnswers answers = ReadAnswers(r, byId);
            RegaliaWays ways = ReadWays(r, byId);
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return new RegaliaCatalogue(all.ToArray(), byId, builds, hunts, answers, ways, range, refund);
        }

        private static void ReadBite(ObjectReader e, RegaliaDefinition d)
        {
            ObjectReader? b = e.OptionalObject("bites");
            if (b == null) return;
            d.Bites = ReadName<BitesWith>(b, "with");
            if (d.Bites == BitesWith.Nothing) b.Error("with must say what it bites with");
            d.BiteShare = b.RequireFloat("share");
            if (!(d.BiteShare > 0f && d.BiteShare <= 0.1f)) b.Error("share is one of max health, up to 0.1");
            float every = b.OptionalFloat("everySeconds", 0f);
            if (!(every >= 0f && every <= 60f)) b.Error("everySeconds must be from 0 to 60");
            else d.BiteEveryTicks = SimInfo.SecondsToTicks(every);
            b.ReportUnknownProperties();
        }

        private static void ReadDraught(ObjectReader e, RegaliaDefinition d)
        {
            d.FromLevel = e.OptionalInt("fromLevel", 0);
            if (d.FromLevel < 0 || d.FromLevel > Economy.Progression.MaxLevel) e.Error($"fromLevel must be from 0 to {Economy.Progression.MaxLevel}");
            int seconds = e.OptionalInt("lastsSeconds", 0);
            d.LastsTicks = seconds * SimInfo.TicksPerSecond;
            if (d.Kind != RegaliaKind.Draught) { if (seconds != 0) e.Error("only a draught has lastsSeconds"); }
            else if (seconds < 1 || seconds > 3600) e.Error("a draught needs lastsSeconds, from 1 to 3600");
            else if (d.Components.Length > 0 || d.Grows != GrowsWith.Nothing) e.Error("a draught has no parts and does not grow");
        }

        private static void ReadDevice(ObjectReader e, RegaliaDefinition d)
        {
            d.DeviceId = e.OptionalString("device", "");
            if (d.Kind == RegaliaKind.Device != d.DeviceId.Length > 0) e.Error("kind \"device\" and the device it is go together");
            if (d.Kind == RegaliaKind.Device && (d.Components.Length > 0 || d.Grows != GrowsWith.Nothing || d.FlatStats.Length + d.PercentStats.Length > 0))
                e.Error("a device has no parts and no stats and does not grow");
        }

        /// <summary>Says which device each piece of that kind is; one that is none is an error.</summary>
        internal void Know(Devices.DeviceCatalogue devices, List<string> errors, string file)
        {
            foreach (RegaliaDefinition d in _all)
            {
                if (d.Kind != RegaliaKind.Device) continue;
                d.Device = devices.Find(d.DeviceId);
                if (d.Device == null) errors.Add($"{file}{d.Id}: no device '{d.DeviceId}'");
            }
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
                    else if (build.Exists(b => piece.Excludes(b) || b.Kind == RegaliaKind.Draught) || piece.Kind == RegaliaKind.Device || piece.Kind == RegaliaKind.Hunt) block.Error($"{name}: '{id}' cannot be held with those before it");
                    else build.Add(piece);
                }
                int holds = build.FindAll(b => b.Kind != RegaliaKind.Draught).Count;
                if (list.Count < 1 || holds > Inventory.Slots) block.Error($"{name} needs from 1 to {Inventory.Slots} pieces, and a draught after them if any");
                builds[strength] = build.ToArray();
            }
            return builds;
        }

        private static Dictionary<ClaimantStrength, RegaliaDefinition> ReadHunts(ObjectReader r, Dictionary<string, RegaliaDefinition> byId)
        {
            var hunts = new Dictionary<ClaimantStrength, RegaliaDefinition>();
            ObjectReader? block = r.OptionalObject("hunts");
            if (block == null) return hunts;
            foreach (string name in block.PropertyNames)
            {
                string id = block.RequireString(name);
                if (!TryName(name, out ClaimantStrength strength)) block.Error($"\"{name}\" is no strength");
                if (!byId.TryGetValue(id, out RegaliaDefinition? piece) || piece.Kind != RegaliaKind.Hunt) block.Error($"{name}: '{id}' is no piece of the hunt");
                else hunts[strength] = piece;
            }
            return hunts;
        }

        private static RegaliaWays ReadWays(ObjectReader r, Dictionary<string, RegaliaDefinition> byId)
        {
            var ways = new RegaliaWays();
            ObjectReader? block = r.OptionalObject("ways");
            if (block == null) return ways;
            foreach (string name in block.PropertyNames)
            {
                ObjectReader? buyers = block.RequireObject(name);
                if (!TryName(name, out AdviceWay way) || way == AdviceWay.Guards || way == AdviceWay.Pierces) block.Error($"\"{name}\" is no way with pieces of its own");
                if (buyers == null) continue;
                foreach (string who in buyers.PropertyNames)
                {
                    IReadOnlyList<JsonValue> list = buyers.RequireArray(who);
                    if (!TryName(who, out Buyer buyer)) buyers.Error($"\"{who}\" is no buyer");
                    var pieces = new List<RegaliaDefinition>();
                    for (int i = 0; i < list.Count; i++)
                    {
                        string id = list[i].Kind == JsonKind.String ? list[i].AsString() : "";
                        if (!byId.TryGetValue(id, out RegaliaDefinition? piece)) buyers.Error($"{who}: no regalia '{id}'");
                        else if (piece.Components.Length == 0 || piece.IsOneOfItsKind || !RegaliaWays.Goes(piece, way)) buyers.Error($"{who}: '{id}' does not go that way");
                        else pieces.Add(piece);
                    }
                    ways.Set(way, buyer, pieces.ToArray());
                }
            }
            return ways;
        }

        private static RegaliaAnswers ReadAnswers(ObjectReader r, Dictionary<string, RegaliaDefinition> byId)
        {
            var answers = new RegaliaAnswers();
            ObjectReader? block = r.OptionalObject("answers");
            if (block == null) return answers;
            RegaliaDefinition? Piece(string name, StatId gives, bool boots)
            {
                string id = block.RequireString(name);
                if (id.Length == 0) return null;
                if (!byId.TryGetValue(id, out RegaliaDefinition? piece)) block.Error($"{name}: no regalia '{id}'");
                else if (Array.IndexOf(piece.FlatStats, gives) < 0 || (piece.Kind == RegaliaKind.Boots) != boots) block.Error($"{name}: '{id}' is no answer of that kind");
                return piece;
            }
            RegaliaDefinition? Saves(string name, StatId gives)
            {
                RegaliaDefinition? piece = Piece(name, gives, false);
                if (piece != null && !(piece.Rallies > 0f)) block.Error($"{name}: '{piece.Id}' saves nobody");
                return piece;
            }
            answers.Armor = Piece("armor", StatId.Armor, false);
            answers.Resist = Piece("resist", StatId.Resist, false);
            answers.ArmorBoots = Piece("armorBoots", StatId.Armor, true);
            answers.ResistBoots = Piece("resistBoots", StatId.Resist, true);
            answers.ArmorPierce = Piece("armorPierce", StatId.ArmorPierce, false);
            answers.ResistPierce = Piece("resistPierce", StatId.ResistPierce, false);
            answers.SavesBlade = Saves("savesBlade", StatId.AttackDamage);
            answers.SavesCandle = Saves("savesCandle", StatId.AbilityPower);
            block.ReportUnknownProperties();
            return answers;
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

        internal static void ReadStats(ObjectReader e, string name, out StatId[] stats, out float[] values)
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
