using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Claimants
{
    /// <summary>What a Claimant can by nature, read from its <c>passive</c>.</summary>
    public sealed partial class ClaimantCatalogue
    {
        private static void ReadPassive(ObjectReader passive, ClaimantDefinition d, AbilityLibrary abilities)
        {
            string type = passive.RequireString("type");
            switch (type)
            {
                case "Sentence":
                    d.SentenceRatio = passive.RequireFloat("ratio");
                    if (!(d.SentenceRatio > 0f)) passive.Error("ratio must be positive");
                    break;
                case "Tether":
                    float max = passive.RequireFloat("max");
                    d.TetherLimit = (int)max;
                    d.TetherSeconds = passive.RequireFloat("seconds");
                    if (d.TetherLimit < 1 || d.TetherLimit != max || !(d.TetherSeconds > 0f)) passive.Error("max must be a whole number from 1 and seconds positive");
                    break;
                case "Peal":
                    d.PealRatio = passive.RequireFloat("ratio");
                    d.PealCap = passive.RequireFloat("cap");
                    if (!(d.PealRatio > 0f) || !(d.PealCap > 0f)) passive.Error("ratio and cap must be positive");
                    break;
                case "LongShot":
                    d.LongShot = new Combat.LongShot(passive.RequireFloat("from"), passive.RequireFloat("perMetre"), passive.RequireFloat("max"));
                    if (d.LongShot.From < 0f || !(d.LongShot.PerMetre > 0f) || !(d.LongShot.Max > 0f)) passive.Error("from must not be negative, perMetre and max must be positive");
                    break;
                case "Hide":
                    d.Hide = new Combat.Hide(passive.RequireFloat("flat"), passive.RequireFloat("perLevel"), passive.RequireFloat("most"));
                    if (!(d.Hide.Flat > 0f) || d.Hide.PerLevel < 0f || !(d.Hide.Most > 0f && d.Hide.Most < 1f)) passive.Error("flat must be positive, perLevel not negative and most between 0 and 1");
                    break;
                case "Leech":
                    d.Leech = passive.RequireFloat("share");
                    if (!(d.Leech > 0f && d.Leech <= 1f)) passive.Error("share must be above 0 and at most 1");
                    break;
                case "Blows":
                    d.Blows = ReadBlows(passive, abilities);
                    break;
                case "Plates":
                    d.Plates = passive.OptionalInt("most", 0);
                    d.PlateSeconds = passive.RequireFloat("seconds");
                    if (d.Plates < 1 || !(d.PlateSeconds > 0f)) passive.Error("most must be a whole number from 1 and seconds positive");
                    break;
                case "Edge":
                    d.Edge = new Combat.Edge(passive.RequireFloat("bonus"), passive.OptionalInt("blows", 0),
                        SimInfo.SecondsToTicks(passive.RequireFloat("after")), SimInfo.SecondsToTicks(passive.RequireFloat("seconds")));
                    if (!(d.Edge.Bonus > 0f) || d.Edge.Blows < 1 || d.Edge.AfterTicks < 1 || d.Edge.GrindTicks < 1) passive.Error("bonus, after and seconds must be positive and blows a whole number from 1");
                    break;
                case "Heat":
                    d.Heat = new Combat.Heat(passive.OptionalInt("most", 0), SimInfo.SecondsToTicks(passive.RequireFloat("after")));
                    if (d.Heat.Most < 1 || d.Heat.AfterTicks < 1) passive.Error("most must be a whole number from 1 and after positive");
                    break;
                case "Graves":
                    AbilityDefinition? dig = ReadAbility(passive, "dig", abilities), fall = ReadAbility(passive, "fall", abilities);
                    float within = passive.RequireFloat("within"), every = passive.RequireFloat("every");
                    if (!(within > 0f) || !(every > 0f)) passive.Error("within and every must be positive");
                    if (dig != null && fall != null) d.Burial = new Combat.Burial(dig, fall, within, SimInfo.SecondsToTicks(every));
                    break;
                case "Talons":
                    d.Talons = ReadAbility(passive, "blow", abilities);
                    break;
                case "Cask":
                    d.CaskShare = passive.RequireFloat("share");
                    d.CaskSeconds = passive.RequireFloat("seconds");
                    if (!(d.CaskShare > 0f && d.CaskShare < 1f) || !(d.CaskSeconds >= 0.5f)) passive.Error("share must be between 0 and 1 and seconds from 0.5");
                    break;
                case "Spring":
                    d.SpringShare = passive.RequireFloat("share");
                    d.SpringReach = passive.RequireFloat("reach");
                    if (!(d.SpringShare > 0f && d.SpringShare <= 1f) || !(d.SpringReach > 0f)) passive.Error("share must be above 0 and at most 1 and reach positive");
                    break;
                case "Bread":
                    d.Bread = ReadAbility(passive, "eaten", abilities);
                    break;
                case "Pelts":
                    d.Pelts = ReadPelts(passive, abilities);
                    break;
                case "Usury":
                    d.Usury = new Units.Usury(passive.RequireFloat("share"), passive.RequireFloat("interest"),
                        SimInfo.SecondsToTicks(passive.RequireFloat("seconds")), passive.RequireFloat("most"), passive.RequireFloat("perLevel"));
                    if (!(d.Usury.Share > 0f) || !(d.Usury.Interest > 0f) || d.Usury.LapseTicks < 1 || !(d.Usury.Most > 0f) || d.Usury.PerLevel < 0f) passive.Error("share, interest, seconds and most must be positive and perLevel not negative");
                    break;
                case "Roll":
                    d.Roll = new Units.Rolling(passive.RequireFloat("most"), passive.RequireFloat("perMetre"), passive.RequireFloat("speed"));
                    if (!(d.Roll.Most > 0f) || !(d.Roll.PerMetre > 0f) || d.Roll.Speed < 0f) passive.Error("most and perMetre must be positive and speed not negative");
                    break;
                case "Post":
                    d.Post = new Units.Posting(passive.OptionalInt("most", 0), SimInfo.SecondsToTicks(passive.RequireFloat("every")), passive.RequireFloat("each"), passive.RequireFloat("within"));
                    if (d.Post.Most < 1 || d.Post.EveryTicks < 1 || !(d.Post.Each > 0f) || !(d.Post.Within > 0f) || d.Post.Most * d.Post.Each >= 1f)
                        passive.Error("most must be a whole number from 1, every, each and within positive, and most times each below 1");
                    break;
                case "Round":
                    d.RoundTicks = SimInfo.SecondsToTicks(passive.RequireFloat("sooner"));
                    if (d.RoundTicks < 1) passive.Error("sooner must be positive");
                    break;
                case "Tide":
                    d.Tide = new Units.Tides(SimInfo.SecondsToTicks(passive.RequireFloat("seconds")), passive.RequireFloat("range"), passive.RequireFloat("speed"), passive.RequireFloat("perLevel"));
                    if (d.Tide.Ticks < 1 || !(d.Tide.Range > 0f) || !(d.Tide.Speed > 0f) || d.Tide.PerLevel < 0f) passive.Error("seconds, range and speed must be positive and perLevel not negative");
                    break;
                case "Loading":
                case "Beat":
                case "Echo":
                case "Burden":
                case "Gang":
                    ReadTenth(type, passive, d, abilities);
                    break;
                case "Snares":
                    AbilityDefinition? caught = ReadAbility(passive, "caught", abilities);
                    float held = passive.RequireFloat("held");
                    if (!(held > 0f)) passive.Error("held must be positive");
                    if (caught != null) d.Snares = new Units.Snaring(caught, held);
                    break;
                case "Backs":
                    d.Backs = passive.RequireFloat("share");
                    if (!(d.Backs > 0f)) passive.Error("share must be positive");
                    break;
                default:
                    passive.Error($"unknown passive '{type}' (known: Sentence, Tether, Peal, LongShot, Hide, Leech, Blows, Plates, Edge, Heat, Graves, Talons, Cask, Spring, Bread, Pelts, Usury, Roll, Post, Round, Tide, Loading, Beat, Echo, Burden, Gang, Snares, Backs)");
                    break;
            }
            passive.ReportUnknownProperties();
        }

        private static void ReadTenth(string type, ObjectReader passive, ClaimantDefinition d, AbilityLibrary abilities)
        {
            long Ticks(string key) => SimInfo.SecondsToTicks(passive.RequireFloat(key));
            switch (type)
            {
                case "Loading":
                    int shots = passive.OptionalInt("shots", 0);
                    long loads = Ticks("seconds"), idle = Ticks("idle");
                    AbilityDefinition? last = ReadAbility(passive, "last", abilities);
                    if (shots < 2 || loads < 1 || idle < 1) passive.Error("shots must be a whole number from 2 and seconds and idle positive");
                    if (last != null) d.Loading = new Units.Loading(shots, loads, idle, last);
                    break;
                case "Beat":
                    long every = Ticks("every"), within = Ticks("within");
                    int row = passive.OptionalInt("row", 0);
                    float sooner = passive.RequireFloat("sooner");
                    AbilityDefinition? step = ReadAbility(passive, "step", abilities), flourish = ReadAbility(passive, "flourish", abilities);
                    if (within < 1 || every <= 2 * within + 1 || row < 2 || !(sooner >= 0f && sooner < 1f)) passive.Error("within must be positive and less than half of every, row a whole number from 2 and sooner from 0 to below 1");
                    if (step != null && flourish != null) d.Measure = new Units.Measure(every, within, row, sooner, step, flourish);
                    break;
                case "Echo":
                    d.Echo = new Units.Echoing(Ticks("delay"), passive.RequireFloat("share"), passive.RequireFloat("leash"), Ticks("scared"));
                    if (d.Echo.DelayTicks < 1 || d.Echo.ScaredTicks < 1 || !(d.Echo.Share > 0f) || !(d.Echo.Leash > 0f)) passive.Error("delay, share, leash and scared must be positive");
                    break;
                case "Burden":
                    d.Burden = new Units.Bearing(passive.RequireFloat("share"), Ticks("keeps"), Ticks("least"));
                    if (!(d.Burden.Share > 0f && d.Burden.Share <= 1f) || d.Burden.KeepsTicks < 1 || d.Burden.LeastTicks < 1) passive.Error("share must be above 0 and at most 1, keeps and least positive");
                    break;
                default:
                    var gang = new Units.Ganging(passive.RequireFloat("each"), passive.RequireFloat("within"));
                    if (!(gang.Each > 0f) || !(gang.Within > 0f)) passive.Error("each and within must be positive");
                    else d.Gang = gang;
                    break;
            }
        }

        /// <summary>One ability for each pelt, under its name.</summary>
        private static Units.PeltRule? ReadPelts(ObjectReader passive, AbilityLibrary abilities)
        {
            var wears = new AbilityDefinition[Units.PeltRule.Kinds];
            bool all = true;
            for (int p = 0; p < wears.Length; p++)
            {
                AbilityDefinition? found = ReadAbility(passive, ((Units.Pelt)p).ToString().ToLowerInvariant(), abilities);
                if (found == null) all = false;
                else wears[p] = found;
            }
            return all ? new Units.PeltRule(wears) : null;
        }

        private static AbilityDefinition? ReadAbility(ObjectReader passive, string key, AbilityLibrary abilities)
        {
            string id = passive.RequireString(key);
            if (id.Length > 0 && !abilities.TryGet(id, out AbilityDefinition? found)) passive.Error($"unknown ability '{id}'");
            else if (id.Length > 0) return abilities.Get(id);
            return null;
        }

        /// <summary>The ids of the abilities whose effects the blows are, in turn; "" for a blow like any other.</summary>
        private static Combat.BlowRota ReadBlows(ObjectReader passive, AbilityLibrary abilities)
        {
            IReadOnlyList<JsonValue> list = passive.RequireArray("blows");
            var blows = new AbilityDefinition?[list.Count];
            int blank = 0;
            for (int i = 0; i < blows.Length; i++)
            {
                string id = list[i].Kind == JsonKind.String ? list[i].AsString() : "?";
                if (id.Length == 0) blank++;
                else if (!abilities.TryGet(id, out blows[i])) passive.Error($"unknown ability '{id}'");
            }
            if (passive.Has("blows") && blank == blows.Length) passive.Error("blows needs at least one that is an ability");
            bool same = passive.OptionalBool("sameTarget", false);
            float seconds = same ? passive.RequireFloat("seconds") : 0f;
            if (same && !(seconds > 0f)) passive.Error("seconds must be positive");
            return new Combat.BlowRota(blows, same, SimInfo.SecondsToTicks(seconds));
        }
    }
}
