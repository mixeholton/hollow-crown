using System.IO;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

public class ClaimantCatalogueTests
{
    internal static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null);
        return Path.Combine(dir!.FullName, relative);
    }

    internal static AbilityLibrary Abilities()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return AbilityLibrary.Load(File.ReadAllText(ContentPath("content/abilities/claimants.json")), registry);
    }

    internal static ClaimantCatalogue Roster() =>
        ClaimantCatalogue.Load(File.ReadAllText(ContentPath("content/claimants/claimants.json")), Abilities());

    [Test]
    public void The_roster_has_the_blueprint_s_Claimants_as_many_of_every_role()
    {
        ClaimantCatalogue roster = Roster();
        Assert.That(roster.Count, Is.GreaterThanOrEqualTo(50));

        string blueprint = File.ReadAllText(ContentPath("docs/BLUEPRINT.md"));
        for (int i = 0; i < roster.Count; i++)
            Assert.That(blueprint, Does.Contain($"**{roster[i].Name}**"), "every Claimant is the one the blueprint describes");

        // The harder kinds come one at a time (BLUEPRINT §13, steps 3 to 6): until the groups of five no role is more than one ahead.
        foreach (ClaimantRole role in System.Enum.GetValues<ClaimantRole>())
            Assert.That(Enumerable.Range(0, roster.Count).Count(i => roster[i].Role == role), Is.InRange(roster.Count / 5, roster.Count / 5 + 1), role.ToString());
    }

    /// <summary>Whoever looks big is as wide to hit as they look, and nobody who looks small is.</summary>
    [Test]
    public void They_are_of_many_sizes_and_as_easy_to_hit_as_they_look()
    {
        ClaimantCatalogue roster = Roster();
        var all = Enumerable.Range(0, roster.Count).Select(i => roster[i]).ToArray();
        Assert.That(all.Select(c => c.Size).Distinct().Count(), Is.GreaterThan(15));
        Assert.That(all.Max(c => c.Size) / all.Min(c => c.Size), Is.GreaterThan(1.4f));
        Assert.That(all.Where(c => c.Size >= 1.1f && c.Radius < 0.55f).Select(c => c.Name), Is.Empty);
        Assert.That(all.Where(c => c.Size <= 0.9f && c.Radius > 0.5f).Select(c => c.Name), Is.Empty);
    }

    [Test]
    public void Bad_claimant_content_reports_every_error()
    {
        const string json = """
        { "schema": 1, "claimants": [
          { "id": "a", "name": "A", "role": "Bard", "radius": 0, "sight": 10,
            "stats": { "maxHealth": [500], "luck": [1, 1], "armor": [-1, 0] }, "abilities": ["nope", "b", "c", "d", "e"] },
          { "id": "a", "name": "A2", "role": "Mid", "radius": 0.5, "size": 0.5, "sight": 10,
            "stats": { "maxHealth": [500, 1], "attackDamage": [50, 1], "attackSpeed": [0.6, 0], "attackRange": [5, 0], "moveSpeed": [3, 0] },
            "abilities": [], "hat": 1 } ] }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => ClaimantCatalogue.Load(json, Abilities()))!.Errors);

        Assert.That(all, Does.Contain("Bard"));
        Assert.That(all, Does.Contain("radius and sight must be positive"));
        Assert.That(all, Does.Contain("size must be from"));
        Assert.That(all, Does.Contain("maxHealth must be [base, perLevel]"));
        Assert.That(all, Does.Contain("unknown stat \"luck\""));
        Assert.That(all, Does.Contain("armor must not be negative"));
        Assert.That(all, Does.Contain("needs a positive AttackDamage"));
        Assert.That(all, Does.Contain("at most 4 abilities"));
        Assert.That(all, Does.Contain("unknown ability 'nope'"));
        Assert.That(all, Does.Contain("duplicate claimant id 'a'"));
        Assert.That(all, Does.Contain("hat"));
    }

    [TestCase("{\"type\": \"Sentence\", \"ratio\": 0}", "ratio must be positive")]
    [TestCase("{\"type\": \"Tether\", \"max\": 1.5, \"seconds\": 4}", "max must be a whole number")]
    [TestCase("{\"type\": \"Peal\", \"ratio\": 0, \"cap\": 0.2}", "ratio and cap must be positive")]
    [TestCase("{\"type\": \"Peal\", \"ratio\": 0.3, \"cap\": 0}", "ratio and cap must be positive")]
    [TestCase("{\"type\": \"LongShot\", \"from\": -1, \"perMetre\": 0.1, \"max\": 0.3}", "from must not be negative")]
    [TestCase("{\"type\": \"LongShot\", \"from\": 0, \"perMetre\": 0, \"max\": 0.3}", "must be positive")]
    [TestCase("{\"type\": \"LongShot\", \"from\": 0, \"perMetre\": 0.1, \"max\": 0}", "must be positive")]
    [TestCase("{\"type\": \"Hide\", \"flat\": 0, \"perLevel\": 1, \"most\": 0.4}", "flat must be positive")]
    [TestCase("{\"type\": \"Hide\", \"flat\": 5, \"perLevel\": -1, \"most\": 0.4}", "perLevel not negative")]
    [TestCase("{\"type\": \"Hide\", \"flat\": 5, \"perLevel\": 1, \"most\": 0}", "most between 0 and 1")]
    [TestCase("{\"type\": \"Hide\", \"flat\": 5, \"perLevel\": 1, \"most\": 1}", "most between 0 and 1")]
    [TestCase("{\"type\": \"Hum\"}", "unknown passive 'Hum' (known: Sentence, Tether, Peal, LongShot, Hide, Leech, Blows, Plates, Edge, Heat, Graves, Talons, Cask, Spring, Bread, Pelts, Usury, Roll, Post, Round, Tide, Loading, Beat, Echo, Burden, Gang, Snares, Backs)")]
    [TestCase("{\"type\": \"Post\", \"most\": 0, \"every\": 1, \"each\": 0.05, \"within\": 2}", "most must be a whole number from 1")]
    [TestCase("{\"type\": \"Post\", \"most\": 5, \"every\": 0, \"each\": 0.05, \"within\": 2}", "every, each and within positive")]
    [TestCase("{\"type\": \"Post\", \"most\": 5, \"every\": 1, \"each\": 0, \"within\": 2}", "every, each and within positive")]
    [TestCase("{\"type\": \"Post\", \"most\": 5, \"every\": 1, \"each\": 0.05, \"within\": 0}", "every, each and within positive")]
    [TestCase("{\"type\": \"Post\", \"most\": 5, \"every\": 1, \"each\": 0.2, \"within\": 2}", "most times each below 1")]
    [TestCase("{\"type\": \"Round\", \"sooner\": 0}", "sooner must be positive")]
    [TestCase("{\"type\": \"Loading\", \"shots\": 1, \"seconds\": 1.3, \"idle\": 3, \"last\": \"fitch.starburst\"}", "shots must be a whole number from 2 and seconds and idle positive")]
    [TestCase("{\"type\": \"Loading\", \"shots\": 4, \"seconds\": 0, \"idle\": 3, \"last\": \"fitch.starburst\"}", "shots must be a whole number from 2 and seconds and idle positive")]
    [TestCase("{\"type\": \"Loading\", \"shots\": 4, \"seconds\": 1.3, \"idle\": 0, \"last\": \"fitch.starburst\"}", "shots must be a whole number from 2 and seconds and idle positive")]
    [TestCase("{\"type\": \"Loading\", \"shots\": 4, \"seconds\": 1.3, \"idle\": 3, \"last\": \"no.such\"}", "unknown ability 'no.such'")]
    [TestCase("{\"type\": \"Beat\", \"every\": 0.4, \"within\": 0.2, \"row\": 3, \"sooner\": 0.25, \"step\": \"florian.in_step\", \"flourish\": \"florian.flourish\"}", "within must be positive and less than half of every")]
    [TestCase("{\"type\": \"Beat\", \"every\": 1.5, \"within\": 0, \"row\": 3, \"sooner\": 0.25, \"step\": \"florian.in_step\", \"flourish\": \"florian.flourish\"}", "within must be positive and less than half of every")]
    [TestCase("{\"type\": \"Beat\", \"every\": 1.5, \"within\": 0.2, \"row\": 1, \"sooner\": 0.25, \"step\": \"florian.in_step\", \"flourish\": \"florian.flourish\"}", "row a whole number from 2")]
    [TestCase("{\"type\": \"Beat\", \"every\": 1.5, \"within\": 0.2, \"row\": 3, \"sooner\": 1, \"step\": \"florian.in_step\", \"flourish\": \"florian.flourish\"}", "sooner from 0 to below 1")]
    [TestCase("{\"type\": \"Beat\", \"every\": 1.5, \"within\": 0.2, \"row\": 3, \"sooner\": -0.1, \"step\": \"florian.in_step\", \"flourish\": \"florian.flourish\"}", "sooner from 0 to below 1")]
    [TestCase("{\"type\": \"Beat\", \"every\": 1.5, \"within\": 0.2, \"row\": 3, \"sooner\": 0.25, \"step\": \"no.such\", \"flourish\": \"florian.flourish\"}", "unknown ability 'no.such'")]
    [TestCase("{\"type\": \"Beat\", \"every\": 1.5, \"within\": 0.2, \"row\": 3, \"sooner\": 0.25, \"step\": \"florian.in_step\", \"flourish\": \"no.such\"}", "unknown ability 'no.such'")]
    [TestCase("{\"type\": \"Echo\", \"delay\": 0, \"share\": 0.5, \"leash\": 16, \"scared\": 6}", "delay, share, leash and scared must be positive")]
    [TestCase("{\"type\": \"Echo\", \"delay\": 1, \"share\": 0, \"leash\": 16, \"scared\": 6}", "delay, share, leash and scared must be positive")]
    [TestCase("{\"type\": \"Echo\", \"delay\": 1, \"share\": 0.5, \"leash\": 0, \"scared\": 6}", "delay, share, leash and scared must be positive")]
    [TestCase("{\"type\": \"Echo\", \"delay\": 1, \"share\": 0.5, \"leash\": 16, \"scared\": 0}", "delay, share, leash and scared must be positive")]
    [TestCase("{\"type\": \"Burden\", \"share\": 0, \"keeps\": 8, \"least\": 1}", "share must be above 0 and at most 1, keeps and least positive")]
    [TestCase("{\"type\": \"Burden\", \"share\": 1.1, \"keeps\": 8, \"least\": 1}", "share must be above 0 and at most 1, keeps and least positive")]
    [TestCase("{\"type\": \"Burden\", \"share\": 0.5, \"keeps\": 0, \"least\": 1}", "share must be above 0 and at most 1, keeps and least positive")]
    [TestCase("{\"type\": \"Burden\", \"share\": 0.5, \"keeps\": 8, \"least\": 0}", "share must be above 0 and at most 1, keeps and least positive")]
    [TestCase("{\"type\": \"Gang\", \"each\": 0, \"within\": 1.8}", "each and within must be positive")]
    [TestCase("{\"type\": \"Gang\", \"each\": 0.15, \"within\": 0}", "each and within must be positive")]
    [TestCase("{\"type\": \"Gang\", \"each\": 0.15, \"within\": 1.8}", "Gang is for whoever has several bodies")]
    [TestCase("{\"type\": \"Tide\", \"seconds\": 0, \"range\": 1, \"speed\": 0.2, \"perLevel\": 0}", "seconds, range and speed must be positive")]
    [TestCase("{\"type\": \"Tide\", \"seconds\": 6, \"range\": 0, \"speed\": 0.2, \"perLevel\": 0}", "seconds, range and speed must be positive")]
    [TestCase("{\"type\": \"Tide\", \"seconds\": 6, \"range\": 1, \"speed\": 0, \"perLevel\": 0}", "seconds, range and speed must be positive")]
    [TestCase("{\"type\": \"Tide\", \"seconds\": 6, \"range\": 1, \"speed\": 0.2, \"perLevel\": -0.1}", "perLevel not negative")]
    [TestCase("{\"type\": \"Cask\", \"share\": 0, \"seconds\": 5}", "share must be between 0 and 1")]
    [TestCase("{\"type\": \"Cask\", \"share\": 1, \"seconds\": 5}", "share must be between 0 and 1")]
    [TestCase("{\"type\": \"Cask\", \"share\": 0.3, \"seconds\": 0.4}", "seconds from 0.5")]
    [TestCase("{\"type\": \"Spring\", \"share\": 0, \"reach\": 4}", "share must be above 0")]
    [TestCase("{\"type\": \"Spring\", \"share\": 1.1, \"reach\": 4}", "at most 1")]
    [TestCase("{\"type\": \"Spring\", \"share\": 0.4, \"reach\": 0}", "reach positive")]
    [TestCase("{\"type\": \"Bread\", \"eaten\": \"no.such\"}", "unknown ability 'no.such'")]
    [TestCase("{\"type\": \"Pelts\", \"homespun\": \"brakka.no\", \"wolf\": \"\", \"stone\": \"\", \"raven\": \"\", \"boar\": \"\"}", "unknown ability 'brakka.no'")]
    [TestCase("{\"type\": \"Roll\", \"most\": 0, \"perMetre\": 0.05, \"speed\": 0.01}", "most and perMetre must be positive and speed not negative")]
    [TestCase("{\"type\": \"Roll\", \"most\": 10, \"perMetre\": 0, \"speed\": 0.01}", "most and perMetre must be positive and speed not negative")]
    [TestCase("{\"type\": \"Roll\", \"most\": 10, \"perMetre\": 0.05, \"speed\": -1}", "most and perMetre must be positive and speed not negative")]
    [TestCase("{\"type\": \"Snares\", \"caught\": \"brakka.no\", \"held\": 0.2}", "unknown ability 'brakka.no'")]
    [TestCase("{\"type\": \"Backs\", \"share\": 0}", "share must be positive")]
    [TestCase("{\"type\": \"Usury\", \"share\": 0, \"interest\": 0.1, \"seconds\": 6, \"most\": 80, \"perLevel\": 15}", "share, interest, seconds and most must be positive and perLevel not negative")]
    [TestCase("{\"type\": \"Usury\", \"share\": 0.2, \"interest\": 0, \"seconds\": 6, \"most\": 80, \"perLevel\": 15}", "share, interest, seconds and most must be positive and perLevel not negative")]
    [TestCase("{\"type\": \"Usury\", \"share\": 0.2, \"interest\": 0.1, \"seconds\": 0, \"most\": 80, \"perLevel\": 15}", "share, interest, seconds and most must be positive and perLevel not negative")]
    [TestCase("{\"type\": \"Usury\", \"share\": 0.2, \"interest\": 0.1, \"seconds\": 6, \"most\": 0, \"perLevel\": 15}", "share, interest, seconds and most must be positive and perLevel not negative")]
    [TestCase("{\"type\": \"Usury\", \"share\": 0.2, \"interest\": 0.1, \"seconds\": 6, \"most\": 80, \"perLevel\": -1}", "share, interest, seconds and most must be positive and perLevel not negative")]
    [TestCase("{\"type\": \"Heat\", \"most\": 0, \"after\": 5}", "most must be a whole number from 1")]
    [TestCase("{\"type\": \"Heat\", \"most\": 5, \"after\": 0}", "after positive")]
    [TestCase("{\"type\": \"Graves\", \"dig\": \"wilmot.grave\", \"fall\": \"wilmot.fallen_in\", \"within\": 0, \"every\": 10}", "within and every must be positive")]
    [TestCase("{\"type\": \"Graves\", \"dig\": \"wilmot.grave\", \"fall\": \"wilmot.fallen_in\", \"within\": 9, \"every\": 0}", "within and every must be positive")]
    [TestCase("{\"type\": \"Graves\", \"dig\": \"no.such\", \"fall\": \"wilmot.fallen_in\", \"within\": 9, \"every\": 10}", "unknown ability 'no.such'")]
    [TestCase("{\"type\": \"Talons\", \"blow\": \"no.such\"}", "unknown ability 'no.such'")]
    [TestCase("{\"type\": \"Leech\", \"share\": 0}", "share must be above 0")]
    [TestCase("{\"type\": \"Plates\", \"most\": 0, \"seconds\": 14}", "most must be a whole number from 1")]
    [TestCase("{\"type\": \"Plates\", \"most\": 2, \"seconds\": 0}", "seconds positive")]
    [TestCase("{\"type\": \"Edge\", \"bonus\": 0, \"blows\": 8, \"after\": 1.5, \"seconds\": 2.5}", "bonus, after and seconds must be positive")]
    [TestCase("{\"type\": \"Edge\", \"bonus\": 0.3, \"blows\": 0, \"after\": 1.5, \"seconds\": 2.5}", "blows a whole number from 1")]
    [TestCase("{\"type\": \"Edge\", \"bonus\": 0.3, \"blows\": 8, \"after\": 0, \"seconds\": 2.5}", "bonus, after and seconds must be positive")]
    [TestCase("{\"type\": \"Edge\", \"bonus\": 0.3, \"blows\": 8, \"after\": 1.5, \"seconds\": 0}", "bonus, after and seconds must be positive")]
    [TestCase("{\"type\": \"Blows\", \"blows\": [\"\", \"nope\"]}", "unknown ability 'nope'")]
    [TestCase("{\"type\": \"Blows\", \"blows\": [\"\", \"\"]}", "at least one that is an ability")]
    [TestCase("{\"type\": \"Blows\", \"blows\": [\"wat.third_blow\"], \"sameTarget\": true, \"seconds\": 0}", "seconds must be positive")]
    [TestCase("{\"type\": \"Leech\", \"share\": 1.1}", "at most 1")]
    [TestCase("{\"type\": \"Peal\", \"ratio\": 0.3, \"cap\": 0.2, \"tone\": 1}", "tone")]
    public void A_bad_passive_is_refused(string passive, string error)
    {
        string json = $$"""
        { "schema": 1, "claimants": [ { "id": "x", "name": "X", "role": "Mid", "strengths": ["Tank"], "races": ["Human"], "difficulty": "Easy", "radius": 0.5, "sight": 10, "passive": {{passive}},
          "stats": { "maxHealth": [500, 1], "attackDamage": [50, 1], "attackSpeed": [0.6, 0], "attackRange": [5, 0], "moveSpeed": [3, 0] }, "abilities": [] } ] }
        """;
        var errors = Assert.Throws<ContentException>(() => ClaimantCatalogue.Load(json, Abilities()))!.Errors;
        Assert.That(errors, Has.Count.EqualTo(1), string.Join("\n", errors));
        Assert.That(errors[0], Does.Contain(error));
    }

    [TestCase("{\"type\": \"Toll\", \"damageType\": \"Magic\", \"share\": 1, \"onFull\": []}", "a toll needs an area")]
    [TestCase("{\"type\": \"Toll\", \"damageType\": \"Magic\", \"share\": 0, \"area\": {\"shape\": \"Circle\", \"radius\": 2}, \"onFull\": []}", "share must be positive")]
    [TestCase("{\"type\": \"Unseen\", \"seconds\": -1, \"onUnseen\": [{\"type\": \"Heal\", \"amount\": 1}], \"onSeen\": []}", "seconds cannot be negative")]
    [TestCase("{\"type\": \"Unseen\", \"seconds\": 1, \"onUnseen\": [], \"onSeen\": []}", "needs onUnseen effects")]
    [TestCase("{\"type\": \"Foretell\", \"share\": 0, \"duration\": 4, \"onTrue\": [{\"type\": \"Heal\", \"amount\": 1}], \"onFalse\": []}", "share and duration must be positive")]
    [TestCase("{\"type\": \"Foretell\", \"share\": 0.2, \"duration\": 0, \"onTrue\": [{\"type\": \"Heal\", \"amount\": 1}], \"onFalse\": []}", "share and duration must be positive")]
    [TestCase("{\"type\": \"Foretell\", \"share\": 0.2, \"duration\": 4, \"onTrue\": [], \"onFalse\": []}", "a prophecy needs onTrue effects")]
    [TestCase("{\"type\": \"SpawnArea\", \"radius\": 2, \"duration\": 1, \"interval\": 1, \"contested\": 1, \"onPulse\": [{\"type\": \"Heal\", \"amount\": 1}]}", "contested")]
    [TestCase("{\"type\": \"Corrode\", \"share\": 0.1, \"most\": 10, \"seconds\": 3}", "leave some of the armor")]
    [TestCase("{\"type\": \"Corrode\", \"share\": 0, \"most\": 10, \"seconds\": 3}", "must be positive")]
    [TestCase("{\"type\": \"Corrode\", \"share\": 0.1, \"most\": 0, \"seconds\": 3}", "must be positive")]
    [TestCase("{\"type\": \"Corrode\", \"share\": 0.1, \"most\": 3, \"seconds\": 0}", "seconds must be positive")]
    [TestCase("{\"type\": \"Sear\", \"damageType\": \"Magic\", \"amount\": 5, \"perSplash\": 0}", "perSplash must be positive")]
    public void A_bad_effect_of_the_newer_kits_is_refused(string effect, string error)
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        string json = $$"""{ "schema": 1, "abilities": [ {"id": "x.y", "targeting": {"type": "Self"}, "cooldown": 1, "cost": 0, "effects": [{{effect}}]} ] }""";
        var errors = Assert.Throws<ContentException>(() => AbilityLibrary.Load(json, registry))!.Errors;
        Assert.That(errors, Has.Count.EqualTo(1), string.Join("\n", errors));
        Assert.That(errors[0], Does.Contain(error));
    }

    [Test]
    public void A_spawned_Claimant_starts_at_level_one_full_and_grows_per_level()
    {
        ClaimantDefinition brakka = Roster().Get("claimant.brakka");
        ClaimantDefinition ilse = Roster().Get("claimant.ilse");
        var world = new World(8, seed: 1);
        Unit u = ClaimantSetup.Spawn(world, brakka, TeamId.Team1, new Vec2(10, 55));
        Unit archer = ClaimantSetup.Spawn(world, ilse, TeamId.Team2, new Vec2(150, 55));

        Assert.That(u.Role, Is.EqualTo(UnitRole.Claimant));
        Assert.That(u.Stats.Level, Is.EqualTo(1));
        Assert.That(u.Stats.Get(StatId.MaxHealth), Is.EqualTo(650f));
        Assert.That(u.Health, Is.EqualTo(650f));
        Assert.That(u.Resource, Is.EqualTo(u.Stats.Get(StatId.MaxResource)));
        Assert.That(u.SkillPoints, Is.EqualTo(1));
        Assert.That(u.RespawnPoint, Is.EqualTo(new Vec2(10, 55)));
        Assert.That(u.SightRange, Is.EqualTo(brakka.Sight));
        Assert.That(u.AutoAttack.ProjectileSpeed, Is.EqualTo(0f), "melee");
        Assert.That(archer.AutoAttack.ProjectileSpeed, Is.GreaterThan(0f), "ranged");
        Assert.That(archer.Stats.Get(StatId.AttackRange), Is.GreaterThan(u.Stats.Get(StatId.AttackRange)));

        EconomySystem.GrantExperience(u, 280f);
        Assert.That(u.Stats.Level, Is.EqualTo(2));
        Assert.That(u.Stats.Get(StatId.MaxHealth), Is.EqualTo(650f + 110f));
        Assert.That(u.Stats.Get(StatId.Armor), Is.EqualTo(36f + 4.6f).Within(1e-4f));
    }
}
