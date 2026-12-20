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
    public void The_roster_has_the_ten_blueprint_Claimants_two_per_role()
    {
        ClaimantCatalogue roster = Roster();
        Assert.That(roster.Count, Is.EqualTo(10));

        string blueprint = File.ReadAllText(ContentPath("docs/BLUEPRINT.md"));
        for (int i = 0; i < roster.Count; i++)
            Assert.That(blueprint, Does.Contain($"**{roster[i].Name}**"), "every Claimant is the one the blueprint describes");

        foreach (ClaimantRole role in System.Enum.GetValues<ClaimantRole>())
            Assert.That(Enumerable.Range(0, roster.Count).Count(i => roster[i].Role == role), Is.EqualTo(2), role.ToString());
    }

    [Test]
    public void Bad_claimant_content_reports_every_error()
    {
        const string json = """
        { "schema": 1, "claimants": [
          { "id": "a", "name": "A", "role": "Bard", "radius": 0, "sight": 10,
            "stats": { "maxHealth": [500], "luck": [1, 1], "armor": [-1, 0] }, "abilities": ["nope", "b", "c", "d", "e"] },
          { "id": "a", "name": "A2", "role": "Mid", "radius": 0.5, "sight": 10,
            "stats": { "maxHealth": [500, 1], "attackDamage": [50, 1], "attackSpeed": [0.6, 0], "attackRange": [5, 0], "moveSpeed": [3, 0] },
            "abilities": [], "hat": 1 } ] }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => ClaimantCatalogue.Load(json, Abilities()))!.Errors);

        Assert.That(all, Does.Contain("Bard"));
        Assert.That(all, Does.Contain("radius and sight must be positive"));
        Assert.That(all, Does.Contain("maxHealth must be [base, perLevel]"));
        Assert.That(all, Does.Contain("unknown stat \"luck\""));
        Assert.That(all, Does.Contain("armor must not be negative"));
        Assert.That(all, Does.Contain("needs a positive AttackDamage"));
        Assert.That(all, Does.Contain("at most 4 abilities"));
        Assert.That(all, Does.Contain("unknown ability 'nope'"));
        Assert.That(all, Does.Contain("duplicate claimant id 'a'"));
        Assert.That(all, Does.Contain("hat"));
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
