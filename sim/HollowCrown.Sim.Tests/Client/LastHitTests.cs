using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Playtest (10): the mark on a Levy the next basic attack kills, and what makes last hits easier.</summary>
public class LastHitTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly UnitLooks Looks = new UnitLooks(Content, new WireContent(Content));

    private static UnitLook Look(string id)
    {
        for (int i = 1; i < Looks.Count; i++) if (Looks[i].Id == id) return Looks[i];
        throw new KeyNotFoundException(id);
    }

    private static Func<StatId, float> Mine(float attack, float pierce = 0f) => s => s == StatId.AttackDamage ? attack : s == StatId.ArmorPierce ? pierce : 0f;

    private static SceneUnit Unit(int life, UnitKind kind = UnitKind.Levy) => new SceneUnit { Kind = kind, Life = life, Team = TeamId.Team2 };

    [Test]
    public void The_mark_is_there_from_the_blow_that_kills_on()
    {
        Assert.That(LastHit.Kills(Unit(69), Look("levy.footman"), Mine(54)), Is.True, "54 and 15 more on a Levy");
        Assert.That(LastHit.Kills(Unit(70), Look("levy.footman"), Mine(54)), Is.False);
        Assert.That(LastHit.Kills(Unit(53), Look("levy.mangonel"), Mine(54)), Is.True, "69 through 30 armor: 53.1");
        Assert.That(LastHit.Kills(Unit(54), Look("levy.mangonel"), Mine(54)), Is.False);
        Assert.That(LastHit.Kills(Unit(59), Look("levy.mangonel"), Mine(54, pierce: 50)), Is.True, "through 15: 60");
        Assert.That(LastHit.Blow(Look("levy.mangonel"), Mine(54, pierce: 100)), Is.EqualTo(69f * 100 / 112).Within(1e-3f), "nobody pierces it all");
        Assert.That(LastHit.Kills(Unit(49, UnitKind.Monster), Look("monster.wolf"), Mine(54)), Is.True, "no more on a monster");
        Assert.That(LastHit.Kills(Unit(50, UnitKind.Monster), Look("monster.wolf"), Mine(54)), Is.False);
    }

    [Test]
    public void Nobody_else_is_marked()
    {
        foreach (UnitKind kind in new[] { UnitKind.Claimant, UnitKind.Structure, UnitKind.Device, UnitKind.Unknown })
            Assert.That(LastHit.Kills(Unit(1, kind), default, Mine(500)), Is.False, kind.ToString());
        SceneUnit u = Unit(1);
        u.Invulnerable = true;
        Assert.That(LastHit.Kills(u, default, Mine(500)), Is.False);
        u = Unit(1);
        u.Dead = true;
        Assert.That(LastHit.Kills(u, default, Mine(500)), Is.False);
        Assert.That(LastHit.Kills(Unit(0), default, Mine(500)), Is.False);
        Assert.That(() => LastHit.Kills(Unit(1), default, null!), Throws.ArgumentNullException);
    }

    [Test]
    public void An_own_Levy_is_marked_once_the_next_blow_would_deny_it_and_no_other_friend_ever()
    {
        SceneUnit u = Unit(40);
        u.Health = 0.4f;
        Assert.That((Marks(u, TeamId.Team1), Marks(u, TeamId.Team2)), Is.EqualTo((true, true)));
        u.Health = 0.51f; // a small one: the blow would kill it, but nobody may strike it yet
        Assert.That((Marks(u, TeamId.Team1), Marks(u, TeamId.Team2)), Is.EqualTo((true, false)));
        u = Unit(70);
        u.Health = 0.2f;
        Assert.That((Marks(u, TeamId.Team1), Marks(u, TeamId.Team2)), Is.EqualTo((false, false)));
        u = Unit(1, UnitKind.Monster);
        Assert.That((Marks(u, TeamId.Team1), Marks(u, TeamId.Team2)), Is.EqualTo((true, false)));
        static bool Marks(SceneUnit u, TeamId team) => LastHit.Marks(u, Look("levy.footman"), team, Mine(54));
    }

    /// <summary>The mark against the rules themselves: one blow of a Claimant, near and far, on every kind of Levy and monster.</summary>
    [Test]
    public void What_is_marked_dies_and_what_is_not_lives([Values(0f, 14f)] float projectileSpeed, [Values(0f, 25f)] float pierce)
    {
        foreach (string id in new[] { "levy.footman", "levy.bowman", "levy.mangonel", "monster.wolf", "monster.stone_golem" })
        {
            UnitLook look = Look(id);
            int edge = (int)LastHit.Blow(look, Mine(54, pierce));
            foreach (int life in new[] { edge, edge + 1 })
            {
                var world = new World(8, seed: 1);
                Unit me = world.Units.Spawn(TeamId.Team1, new Vec2(10, 10), 0.45f), it = world.Units.Spawn(TeamId.Team2, new Vec2(12, 10), look.Radius);
                me.Role = UnitRole.Claimant;
                foreach ((StatId stat, float value) in new[] { (StatId.MaxHealth, 500f), (StatId.AttackDamage, 54f), (StatId.ArmorPierce, pierce), (StatId.AttackSpeed, 1f), (StatId.AttackRange, 6f) })
                    me.Stats.SetBase(stat, value);
                me.RestoreFullHealth();
                me.AutoAttack.ProjectileSpeed = projectileSpeed;
                it.Stats.SetBase(StatId.MaxHealth, life);
                it.Stats.SetBase(StatId.Armor, look.Armor);
                it.ClaimantAttackBonus = look.AttackBonus;
                it.RestoreFullHealth();
                me.Order = UnitOrder.AttackUnit(it.Id);
                var match = new Match(world, new ISimSystem[] { new AttackSystem(), new ProjectileSystem() });
                bool marked = LastHit.Kills(new SceneUnit { Kind = look.Kind, Life = life }, look, Mine(54, pierce));
                for (int t = 0; t < 29; t++) match.Step(); // one blow a second
                Assert.That(it.Health, Is.LessThan(life), $"{id}: it was hit");
                Assert.That((it.IsDead, marked), Is.EqualTo((life == edge, life == edge)), $"{id} with {life}: {it.Health} left");
            }
        }
    }

    [Test]
    public void Only_a_Claimants_basic_attack_does_more_to_a_Levy()
    {
        float bonus = Content.Levies.Get("levy.footman").ClaimantAttackBonus;
        Assert.That(bonus, Is.EqualTo(15f));
        foreach (string id in Content.Levies.Ids) Assert.That(Content.Levies.Get(id).ClaimantAttackBonus, Is.EqualTo(bonus), id);

        MatchSession session = MatchFactory.Create(Content, new MatchConfig { Seed = 1, Team1 = new[] { "claimant.vesper" }, Team2 = new[] { "claimant.quill" } });
        while (session.World.Tick < 2000) session.Match.Step();
        int levies = 0;
        foreach (Unit u in session.World.Units)
        {
            bool levy = u.Archetype.StartsWith("levy.", StringComparison.Ordinal);
            Assert.That(u.ClaimantAttackBonus, Is.EqualTo(levy ? bonus : 0f), u.Archetype);
            if (levy) levies++;
        }
        Assert.That(levies, Is.GreaterThan(5));

        var world = new World(8, seed: 1);
        Unit it = world.Units.Spawn(TeamId.Team2, new Vec2(12, 10), 0.45f), levyFoe = world.Units.Spawn(TeamId.Team1, new Vec2(10, 10), 0.45f);
        it.ClaimantAttackBonus = bonus;
        it.Stats.SetBase(StatId.MaxHealth, 100);
        it.RestoreFullHealth();
        levyFoe.Stats.SetBase(StatId.MaxHealth, 100);
        levyFoe.Stats.SetBase(StatId.AttackDamage, 10);
        levyFoe.Stats.SetBase(StatId.AttackSpeed, 1);
        levyFoe.Stats.SetBase(StatId.AttackRange, 6);
        levyFoe.RestoreFullHealth();
        levyFoe.Order = UnitOrder.AttackUnit(it.Id);
        var match = new Match(world, new ISimSystem[] { new AttackSystem() });
        for (int t = 0; t < 29; t++) match.Step();
        Assert.That(it.Health, Is.EqualTo(90f), "a Levy's blow is as it was");
    }
}
