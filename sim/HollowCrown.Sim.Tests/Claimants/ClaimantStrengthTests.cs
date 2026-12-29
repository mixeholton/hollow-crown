using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What a Claimant is said to be good at is so: every strength has to be borne out by the kit or the numbers.</summary>
public class ClaimantStrengthTests
{
    private static readonly string[] HoldingStatuses = { "Stun", "Root", "KnockUp", "Silence" };
    private static readonly ClaimantCatalogue Roster = ClaimantCatalogueTests.Roster();
    private static readonly Dictionary<string, JsonElement> Kits = JsonDocument
        .Parse(File.ReadAllText(ClaimantCatalogueTests.ContentPath("content/abilities/claimants.json"))).RootElement
        .GetProperty("abilities").EnumerateArray().ToDictionary(a => a.GetProperty("id").GetString()!);

    private static IEnumerable<ClaimantDefinition> All => Enumerable.Range(0, Roster.Count).Select(i => Roster[i]);

    private static float Stat(ClaimantDefinition d, StatId stat, float level = 0f)
    {
        int at = Array.IndexOf(d.Stats, stat);
        return at < 0 ? 0f : d.Base[at] + level * d.PerLevel[at];
    }

    /// <summary>Physical damage it takes to bring them down, halfway through the levels.</summary>
    private static float Toughness(ClaimantDefinition d) => Stat(d, StatId.MaxHealth, 9f) * (1f + Stat(d, StatId.Armor, 9f) / 100f);

    private static bool Melee(ClaimantDefinition d) => d.ProjectileSpeed == 0f;

    /// <summary>Every effect of an ability, those inside other effects too, in no order.</summary>
    private static IEnumerable<JsonElement> Inside(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Array) return e.EnumerateArray().SelectMany(Inside);
        if (e.ValueKind != JsonValueKind.Object) return Enumerable.Empty<JsonElement>();
        return e.EnumerateObject().SelectMany(p => Inside(p.Value)).Append(e);
    }

    private static bool Says(JsonElement e, string name, params string[] values) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String && values.Contains(v.GetString());

    /// <summary>All that can be cast, and what the attacks do besides.</summary>
    private static IEnumerable<global::HollowCrown.Sim.Abilities.AbilityDefinition> Whole(ClaimantDefinition d) =>
        d.Blows == null ? d.Abilities.Concat(d.Pairs) : d.Abilities.Concat(d.Blows.Blows.OfType<global::HollowCrown.Sim.Abilities.AbilityDefinition>());

    private static bool Any(ClaimantDefinition d, Func<JsonElement, bool> what) => Whole(d).Any(a => Inside(Kits[a.Id]).Any(what));

    private static bool OnAllies(JsonElement ability) => Says(ability.GetProperty("targeting"), "filter", "Ally")
        || Inside(ability).Any(e => Says(e, "type", "Shield") && e.TryGetProperty("area", out _));

    private static float Reach(ClaimantDefinition d)
    {
        IEnumerable<float> deployed = d.Abilities.SelectMany(a => Inside(Kits[a.Id])).Where(e => Says(e, "type", "Deploy")).Select(e => e.GetProperty("range")).Select(r => r.ValueKind == JsonValueKind.Array ? r.EnumerateArray().Max(x => x.GetSingle()) : r.GetSingle());
        return Stat(d, StatId.AttackRange) + deployed.DefaultIfEmpty(0f).Max();
    }

    private static float BulwarkRange() => JsonDocument.Parse(File.ReadAllText(ClaimantCatalogueTests.ContentPath("content/structures/structures.json")))
        .RootElement.GetProperty("structures").EnumerateArray().Where(s => s.TryGetProperty("attackRange", out _)).Max(s => s.GetProperty("attackRange").GetSingle());

    private static bool BorneOut(ClaimantDefinition d, ClaimantStrength strength) => strength switch
    {
        ClaimantStrength.Tank => All.Where(o => !o.Strengths.Contains(ClaimantStrength.Tank)).All(o => Toughness(o) < Toughness(d)),
        ClaimantStrength.Fighter => Melee(d) && Toughness(d) > All.Average(Toughness),
        ClaimantStrength.Assassin => Melee(d) && Any(d, e => Says(e, "type", "Dash")) && Stat(d, StatId.MoveSpeed) >= All.Max(o => Stat(o, StatId.MoveSpeed)),
        ClaimantStrength.Marksman => !Melee(d) && Any(d, e => Says(e, "damageType", "Physical")) && !Any(d, e => Says(e, "damageType", "Magic")),
        ClaimantStrength.Mage => !Melee(d) && Whole(d).Count(a => Inside(Kits[a.Id]).Any(e => Says(e, "damageType", "Magic"))) >= 3,
        ClaimantStrength.Healer => Whole(d).Count(a => Inside(Kits[a.Id]).Any(e => Says(e, "type", "Heal", "Taper"))) + (d.Bread != null ? 1 : 0) >= 2,
        ClaimantStrength.Protector => Whole(d).Any(a => OnAllies(Kits[a.Id]) && Inside(Kits[a.Id]).Any(e => Says(e, "type", "Shield"))),
        ClaimantStrength.Control => Any(d, e => Says(e, "status", HoldingStatuses) || Says(e, "type", "Reel", "Knockback")),
        ClaimantStrength.Scout => Any(d, e => Says(e, "type", "Reveal") || Says(e, "status", "Nearsight")),
        ClaimantStrength.Siege => Reach(d) > BulwarkRange(),
        ClaimantStrength.Leech => d.Leech > 0f,
        ClaimantStrength.Sunder => Any(d, e => Says(e, "type", "Corrode")),
        ClaimantStrength.Swarm => Any(d, e => Says(e, "summons", "Rat") || Says(e, "type", "Swarm")) || d.Gang.IsAny,
        ClaimantStrength.Builder => Any(d, e => Says(e, "summons", "Rod", "Glass", "Grave", "Loaf", "Doll") || Says(e, "type", "Plough")),
        ClaimantStrength.Burst => d.Edge.IsAny || d.Heat.Most > 0,
        ClaimantStrength.Sweep => d.SpringShare > 0f || d.Loading != null,
        ClaimantStrength.Binder => Any(d, e => Says(e, "type", "Tie", "Chain")),
        ClaimantStrength.Patience => d.Usury.IsAny,
        ClaimantStrength.Muddle => Any(d, e => Says(e, "status", "Tipsy")),
        ClaimantStrength.Momentum => d.Roll.IsAny,
        ClaimantStrength.Steadfast => d.Post.IsAny,
        ClaimantStrength.Restless => d.RoundTicks > 0,
        ClaimantStrength.Tidal => d.Tide.IsAny,
        ClaimantStrength.Dancer => d.Measure != null,
        ClaimantStrength.Loader => d.Loading != null,
        ClaimantStrength.Echoer => d.Echo.IsAny,
        ClaimantStrength.Bearer => d.Burden.IsAny,
        ClaimantStrength.Carrier => Any(d, e => Says(e, "type", "Ferry")),
        ClaimantStrength.Trapper => Any(d, e => Says(e, "summons", "Snare")),
        ClaimantStrength.Trickster => Any(d, e => Says(e, "type", "Swap", "Shuffle", "Trade")),
        ClaimantStrength.Pursuit => d.Backs > 0f,
        ClaimantStrength.Kindling => Any(d, e => Says(e, "type", "Taper")),
        ClaimantStrength.Trophies => d.Pelts != null,
        ClaimantStrength.Combiner => d.HasPairs,
        ClaimantStrength.Band => d.Bodies != null && d.Bodies.Likeness == null,
        ClaimantStrength.Cleanser => Any(d, e => Says(e, "type", "Wash")),
        ClaimantStrength.Shadow => Any(d, e => new[] { "dark", "cloth" }.Any(p => e.TryGetProperty(p, out JsonElement v) && v.ValueKind == JsonValueKind.True)),
        _ => false,
    };

    [Test]
    public void Every_strength_named_is_borne_out_by_the_kit_or_the_numbers()
    {
        Assert.Multiple(() =>
        {
            foreach (ClaimantDefinition d in All)
                foreach (ClaimantStrength strength in d.Strengths)
                    Assert.That(BorneOut(d, strength), Is.True, $"{d.Name}: {strength}");
        });
    }

    [Test]
    public void Nobody_else_heals_scouts_or_besieges_without_it_being_said()
    {
        foreach (ClaimantStrength rare in new[] { ClaimantStrength.Healer, ClaimantStrength.Scout, ClaimantStrength.Siege, ClaimantStrength.Leech, ClaimantStrength.Sunder, ClaimantStrength.Swarm, ClaimantStrength.Shadow, ClaimantStrength.Builder, ClaimantStrength.Burst, ClaimantStrength.Cleanser, ClaimantStrength.Binder, ClaimantStrength.Sweep, ClaimantStrength.Patience, ClaimantStrength.Muddle, ClaimantStrength.Trophies, ClaimantStrength.Momentum, ClaimantStrength.Trapper, ClaimantStrength.Trickster, ClaimantStrength.Pursuit, ClaimantStrength.Kindling, ClaimantStrength.Combiner, ClaimantStrength.Band, ClaimantStrength.Steadfast, ClaimantStrength.Restless, ClaimantStrength.Tidal, ClaimantStrength.Carrier, ClaimantStrength.Dancer, ClaimantStrength.Loader, ClaimantStrength.Echoer, ClaimantStrength.Bearer })
            foreach (ClaimantDefinition d in All)
                Assert.That(d.Strengths.Contains(rare), Is.EqualTo(BorneOut(d, rare)), $"{d.Name}: {rare}");
    }

    [Test]
    public void The_roster_offers_every_strength_and_no_two_Claimants_the_same()
    {
        Assert.That(All.SelectMany(d => d.Strengths).Distinct(), Is.EquivalentTo(Enum.GetValues<ClaimantStrength>()));
        Assert.That(All.Select(d => string.Join(",", d.Strengths)), Is.Unique);
        Assert.That(Roster.Get("claimant.brakka").Strengths, Is.EqualTo(new[] { ClaimantStrength.Tank, ClaimantStrength.Control }), "in the file's order: the first is the main one");
    }

    private static string[] Errors(string strengths, string rest = "\"races\": [\"Human\"], \"difficulty\": \"Easy\",")
    {
        string json = $$"""
        { "schema": 1, "claimants": [ { "id": "x", "name": "X", "role": "Mid", {{strengths}} {{rest}} "radius": 0.5, "sight": 10,
          "stats": { "maxHealth": [500, 1], "attackDamage": [50, 1], "attackSpeed": [0.6, 0], "attackRange": [5, 0], "moveSpeed": [3, 0] }, "abilities": [] } ] }
        """;
        try
        {
            ClaimantCatalogue.Load(json, ClaimantCatalogueTests.Abilities());
            return Array.Empty<string>();
        }
        catch (ContentException e)
        {
            return e.Errors.ToArray();
        }
    }

    [TestCase("\"strengths\": [\"Tank\"],", null)]
    [TestCase("\"strengths\": [\"Tank\", \"Healer\", \"Siege\"],", null)]
    [TestCase("", "strengths")]
    [TestCase("\"strengths\": [],", "from 1 to 3 strengths")]
    [TestCase("\"strengths\": [\"Tank\", \"Healer\", \"Siege\", \"Mage\"],", "from 1 to 3 strengths")]
    [TestCase("\"strengths\": [\"Tank\", \"Tank\"],", "'Tank' is named twice")]
    [TestCase("\"strengths\": [\"tank\"],", "unknown strength 'tank' (known: Tank, Fighter,")]
    [TestCase("\"strengths\": [\"1\"],", "unknown strength '1'")]
    [TestCase("\"strengths\": [\"Tank, Fighter\"],", "unknown strength 'Tank, Fighter'")]
    [TestCase("\"strengths\": [2],", "a strength must be a name")]
    public void Strengths_are_one_to_three_known_and_different(string strengths, string? error)
    {
        string[] errors = Errors(strengths);
        Assert.That(errors, Has.Length.EqualTo(error == null ? 0 : 1), string.Join("\n", errors));
        if (error != null) Assert.That(errors[0], Does.Contain(error));
    }

    [TestCase("\"races\": [\"Giant\", \"Human\"], \"difficulty\": \"Hard\",", null)]
    [TestCase("\"difficulty\": \"Hard\",", "races")]
    [TestCase("\"races\": [], \"difficulty\": \"Hard\",", "from 1 to 2 races")]
    [TestCase("\"races\": [\"Giant\", \"Human\", \"Made\"], \"difficulty\": \"Hard\",", "from 1 to 2 races")]
    [TestCase("\"races\": [\"Giant\", \"Giant\"], \"difficulty\": \"Hard\",", "race 'Giant' is named twice")]
    [TestCase("\"races\": [\"Beholder\"], \"difficulty\": \"Hard\",", "unknown race 'Beholder' (known: Human,")]
    [TestCase("\"races\": [\"Human\"],", "difficulty")]
    [TestCase("\"races\": [\"Human\"], \"difficulty\": \"Cruel\",", "Cruel")]
    public void Races_are_one_or_two_and_the_difficulty_is_said(string rest, string? error)
    {
        string[] errors = Errors("\"strengths\": [\"Tank\"],", rest);
        Assert.That(errors, Has.Length.EqualTo(error == null ? 0 : 1), string.Join("\n", errors));
        if (error != null) Assert.That(errors[0], Does.Contain(error));
    }

    /// <summary>Whatever may be asked for on the page to choose on, somebody is; and nobody has to begin with a hard one, whatever they play.</summary>
    [Test]
    public void Every_race_is_there_and_every_role_has_easy_ones_and_a_hard_one()
    {
        foreach (ClaimantRace race in Enum.GetValues<ClaimantRace>()) Assert.That(All.Count(d => d.Races[0] == race), Is.GreaterThanOrEqualTo(3), race.ToString());
        foreach (ClaimantRole role in Enum.GetValues<ClaimantRole>())
        {
            Assert.That(All.Count(d => d.Role == role && d.Difficulty == ClaimantDifficulty.Easy), Is.GreaterThanOrEqualTo(2), role.ToString());
            Assert.That(All.Count(d => d.Role == role && d.Difficulty == ClaimantDifficulty.Hard), Is.GreaterThanOrEqualTo(1), role.ToString());
        }
    }

    [Test]
    public void Giants_are_big_and_dwarves_are_small()
    {
        foreach (ClaimantDefinition d in All)
        {
            float[] sizes = (d.Bodies?.Others.Select(o => o.Size) ?? Array.Empty<float>()).Append(d.Size).ToArray(); // of several bodies one is the giant
            if (d.Races.Contains(ClaimantRace.Giant)) Assert.That(sizes.Max(), Is.GreaterThanOrEqualTo(1.15f), d.Name);
            if (d.Races.Contains(ClaimantRace.Dwarf)) Assert.That(sizes.Min(), Is.LessThanOrEqualTo(0.9f), d.Name);
        }
    }
}
