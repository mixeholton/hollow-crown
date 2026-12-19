using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Tests.Abilities;

public class AbilityLibraryTests
{
    /// <summary>Stand-in effect so the loader can be tested before real effects exist.</summary>
    private sealed class TestEffect : IEffect
    {
        public string Kind = "";
        public RankedValue Amount;
        public void Apply(in EffectContext context) { }
    }

    private static EffectRegistry Registry()
    {
        var registry = new EffectRegistry();
        registry.Register("Damage", r => new TestEffect { Kind = "Damage", Amount = r.RequireRanked("amount") });
        registry.Register("SpawnWall", r => { r.RequireFloat("length"); r.RequireFloat("duration"); return new TestEffect { Kind = "SpawnWall" }; });
        return registry;
    }

    private static string Library(string abilities) => "{ \"schema\": 1, \"abilities\": [" + abilities + "] }";

    private const string RaiseWall = @"{
        ""id"": ""mason.raise_wall"",
        ""targeting"": { ""type"": ""Point"", ""range"": 7.0 },
        ""castTime"": 0.25,
        ""cooldown"": [14, 13, 12, 11, 10],
        ""cost"": [60, 65, 70, 75, 80],
        ""effects"": [
            { ""type"": ""SpawnWall"", ""length"": 5.0, ""duration"": 4.0 },
            { ""type"": ""Damage"", ""amount"": [80, 120, 160, 200, 240] }
        ]
    }";

    private static ContentException LoadFails(string json) =>
        Assert.Throws<ContentException>(() => AbilityLibrary.Load(json, Registry()))!;

    [Test]
    public void Loads_the_blueprint_example()
    {
        AbilityLibrary library = AbilityLibrary.Load(Library(RaiseWall), Registry());
        AbilityDefinition wall = library.Get("mason.raise_wall");

        Assert.That(wall.Targeting.Type, Is.EqualTo(TargetingType.Point));
        Assert.That(wall.Targeting.Range, Is.EqualTo(7f));
        Assert.That(wall.CastTime, Is.EqualTo(0.25f));
        Assert.That(wall.MaxRank, Is.EqualTo(5));
        Assert.That(wall.Cooldown.At(1), Is.EqualTo(14f));
        Assert.That(wall.Cooldown.At(5), Is.EqualTo(10f));
        Assert.That(wall.Cost.At(3), Is.EqualTo(70f));
        Assert.That(wall.Effects.Count, Is.EqualTo(2));
        Assert.That(((TestEffect)wall.Effects[0]).Kind, Is.EqualTo("SpawnWall"));
        Assert.That(((TestEffect)wall.Effects[1]).Amount.At(2), Is.EqualTo(120f));
    }

    [Test]
    public void A_single_number_applies_to_every_rank()
    {
        string ability = RaiseWall.Replace("\"cost\": [60, 65, 70, 75, 80]", "\"cost\": 50");
        AbilityDefinition wall = AbilityLibrary.Load(Library(ability), Registry()).Get("mason.raise_wall");
        Assert.That(wall.Cost.At(1), Is.EqualTo(50f));
        Assert.That(wall.Cost.At(5), Is.EqualTo(50f));
    }

    [Test]
    public void Optional_fields_have_sensible_defaults()
    {
        const string minimal = @"{ ""id"": ""test.poke"", ""targeting"": { ""type"": ""Self"" }, ""cooldown"": 5, ""effects"": [] }";
        AbilityDefinition poke = AbilityLibrary.Load(Library(minimal), Registry()).Get("test.poke");

        Assert.That(poke.CastTime, Is.Zero);
        Assert.That(poke.Cost.At(1), Is.Zero);
        Assert.That(poke.MaxRank, Is.EqualTo(1));
        Assert.That(poke.Targeting.Filter, Is.EqualTo(TargetFilter.Enemy));
    }

    [Test]
    public void Ranks_outside_the_range_throw()
    {
        AbilityDefinition wall = AbilityLibrary.Load(Library(RaiseWall), Registry()).Get("mason.raise_wall");
        Assert.Throws<ArgumentOutOfRangeException>(() => wall.Cooldown.At(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => wall.Cooldown.At(6));
    }

    [Test]
    public void Missing_required_field_names_the_ability_and_field()
    {
        var ex = LoadFails(Library(RaiseWall.Replace("\"cooldown\": [14, 13, 12, 11, 10],", "")));
        Assert.That(ex.Message, Does.Contain("mason.raise_wall").And.Contain("cooldown"));
    }

    [Test]
    public void Misspelled_property_is_reported()
    {
        var ex = LoadFails(Library(RaiseWall.Replace("\"castTime\"", "\"castTyme\"")));
        Assert.That(ex.Message, Does.Contain("castTyme"));
    }

    [Test]
    public void Unknown_effect_type_is_reported()
    {
        var ex = LoadFails(Library(RaiseWall.Replace("\"SpawnWall\"", "\"SpawnWal\"")));
        Assert.That(ex.Message, Does.Contain("SpawnWal"));
    }

    [Test]
    public void Ranked_arrays_must_match_each_other()
    {
        var ex = LoadFails(Library(RaiseWall.Replace("[60, 65, 70, 75, 80]", "[60, 65, 70]")));
        Assert.That(ex.Message, Does.Contain("cost").And.Contain("3").And.Contain("5"));
    }

    [Test]
    public void Negative_timings_are_rejected()
    {
        var ex = LoadFails(Library(RaiseWall.Replace("\"castTime\": 0.25", "\"castTime\": -1")));
        Assert.That(ex.Message, Does.Contain("castTime"));
    }

    [Test]
    public void Unknown_targeting_type_is_rejected()
    {
        var ex = LoadFails(Library(RaiseWall.Replace("\"Point\"", "\"Pointy\"")));
        Assert.That(ex.Message, Does.Contain("Pointy"));
    }

    [Test]
    public void Duplicate_ids_are_rejected()
    {
        var ex = LoadFails(Library(RaiseWall + "," + RaiseWall));
        Assert.That(ex.Message, Does.Contain("Duplicate").And.Contain("mason.raise_wall"));
    }

    [TestCase("Mason.Wall")]
    [TestCase("wall")]
    [TestCase("mason..wall")]
    [TestCase("mason.wall!")]
    public void Ids_must_be_lowercase_dotted_names(string id)
    {
        var ex = LoadFails(Library(RaiseWall.Replace("mason.raise_wall", id)));
        Assert.That(ex.Message, Does.Contain(id));
    }

    [Test]
    public void Wrong_schema_version_is_rejected()
    {
        var ex = LoadFails("{ \"schema\": 2, \"abilities\": [] }");
        Assert.That(ex.Message, Does.Contain("schema"));
    }

    [Test]
    public void All_problems_are_reported_together()
    {
        string broken = RaiseWall.Replace("\"castTime\"", "\"castTyme\"").Replace("\"SpawnWall\"", "\"Nope\"");
        var ex = LoadFails(Library(broken));
        Assert.That(ex.Errors.Count, Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public void Bad_json_is_reported_as_a_content_error()
    {
        var ex = LoadFails("{ \"schema\": 1, ");
        Assert.That(ex.Message, Does.Contain("line"));
    }
}
