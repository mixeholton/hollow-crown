using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Rolf, the Butcher: his wounds open with every metre walked (docs/BLUEPRINT.md §13).</summary>
public class RolfTests
{
    private const int Cleaver = 0, Apron = 1, After = 2, Hook = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.rolf");

    private void Walk(Unit u, Vec2 to, int ticks)
    {
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Move(u.Id, to));
        _rig.Run(ticks);
    }

    private float PerMetre => 7f + 0.08f * _rig.Me.Stats.Get(StatId.AttackDamage);

    [Test]
    public void Who_walks_bleeds_by_the_metre_and_who_stands_does_not()
    {
        Unit walks = _rig.Foe(2f), stands = _rig.Foe(2f, 1f);
        walks.Radius.ToString();
        _rig.Cast(Cleaver, V(3f));
        _rig.Run(10);
        Assume.That((walks.Wound.IsOpen, stands.Wound.IsOpen), Is.EqualTo((true, true)));
        float cut = walks.Health, still = stands.Health;
        Walk(walks, V(12f), 90); // 3 m/s: nearly nine metres
        float metres = Vec2.Distance(walks.Position, V(2f));
        Assert.That(metres, Is.InRange(8.5f, 9.2f));
        Assert.That((cut - walks.Health) / PerMetre, Is.EqualTo((int)metres).Within(0.01f), "whole metres");
        Assert.That(stands.Health, Is.EqualTo(still));
        Assert.That(walks.LastAttacker, Is.EqualTo(_rig.Me.Id));
        _rig.Run(40);
        Assert.That(walks.Wound.IsOpen, Is.False, "closed after four seconds");
        float closed = walks.Health;
        Walk(walks, V(2f), 60);
        Assert.That(walks.Health, Is.EqualTo(closed));
    }

    [Test]
    public void To_be_thrown_or_set_down_elsewhere_is_no_walking()
    {
        Unit foe = _rig.Foe(2f);
        _rig.Land("rolf.cleaver", _rig.Me, foe);
        _rig.Run(2);
        float health = foe.Health;
        foe.Displacement.Start(DisplacementKind.Knockback, new Vec2(1f, 0f), 12f, 4f);
        _rig.Run(15);
        Assert.That(Vec2.Distance(foe.Position, V(6f)), Is.LessThan(0.1f));
        foe.Position = V(2f, 5f);
        _rig.Run(2);
        Assert.That(foe.Health, Is.EqualTo(health));
        Assert.That(foe.Wound.Walked, Is.LessThan(0.5f));
    }

    [Test]
    public void A_new_cut_renews_the_old_and_only_a_deeper_one_takes_another_s_place()
    {
        Unit foe = _rig.Foe(2f), other = _rig.Friend(2f, 2f);
        other.Stats.SetBase(StatId.AttackDamage, 10f);
        _rig.Land("rolf.on_the_hook", _rig.Me, foe);
        float deep = foe.Wound.PerMetre;
        long closes = foe.Wound.ClosesAt;
        Assert.That(closes - _rig.World.Tick, Is.EqualTo(180));
        Walk(foe, V(10f), 5);
        _rig.Land("rolf.on_the_hook", other, foe);
        Assert.That((foe.Wound.By, foe.Wound.PerMetre, foe.Wound.ClosesAt), Is.EqualTo((_rig.Me.Id, deep, closes)));
        _rig.Run(10);
        _rig.Land("rolf.cleaver", _rig.Me, foe);
        Assert.That((foe.Wound.By, foe.Wound.PerMetre), Is.EqualTo((_rig.Me.Id, PerMetre)), "his own newest, whatever it is");
        _rig.Land("rolf.on_the_hook", other, foe);
        Assert.That(foe.Wound.By, Is.EqualTo(other.Id));
    }

    [Test]
    public void The_hook_holds_and_then_running_costs_most()
    {
        Unit foe = _rig.Foe(2f);
        _rig.Cast(Hook, foe);
        _rig.Run(14);
        Assert.That((_rig.Has(foe, StatusKind.Root), foe.Wound.PerMetre > 24f), Is.EqualTo((true, true)));
        Walk(foe, V(12f), 5);
        Assert.That(foe.Position, Is.EqualTo(V(2f)));
    }

    [Test]
    public void Structures_do_not_bleed_and_death_closes_the_wound()
    {
        Unit tower = _rig.Foe(2f), foe = _rig.Foe(2f, 1f);
        tower.Role = UnitRole.Structure;
        _rig.Land("rolf.cleaver", _rig.Me, tower);
        _rig.Land("rolf.cleaver", _rig.Me, foe);
        Assert.That((tower.Wound.IsOpen, foe.Wound.IsOpen), Is.EqualTo((false, true)));
        foe.Role = UnitRole.Claimant;
        _rig.World.Combat.Deal(null, foe, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That(foe.Wound.IsOpen, Is.False);
    }

    [Test]
    public void The_apron_guards_and_quickens_and_he_is_soon_after_them()
    {
        float speed = _rig.Me.Stats.Get(StatId.AttackSpeed);
        _rig.Cast(Apron, _rig.Me.Position);
        _rig.Run(2);
        Assert.That((_rig.Me.Shields.Total > 60f, _rig.Me.Stats.Get(StatId.AttackSpeed) > speed), Is.EqualTo((true, true)));
        _rig.Cast(After, V(4f));
        _rig.Run(12);
        Assert.That(Vec2.Distance(_rig.Me.Position, V(4.5f)), Is.LessThan(0.6f));
    }

    [Test]
    public void Nothing_of_the_way_is_lost_and_armor_helps_against_it()
    {
        Unit foe = _rig.Foe(2f);
        foe.Stats.SetBase(StatId.MoveSpeed, 4);
        foe.Stats.SetBase(StatId.Armor, 100);
        _rig.Land("rolf.cleaver", _rig.Me, foe);
        float cut = foe.Health;
        Walk(foe, V(25f), 95);
        float metres = Vec2.Distance(foe.Position, V(2f));
        Assume.That(metres, Is.InRange(12.1f, 12.9f));
        Assert.That((cut - foe.Health) / (PerMetre * 0.5f), Is.EqualTo(12f).Within(0.02f));
    }

    [Test]
    public void A_new_cut_does_not_forget_the_way_already_gone()
    {
        Unit foe = _rig.Foe(2f);
        _rig.Land("rolf.cleaver", _rig.Me, foe);
        Walk(foe, V(12f), 8);
        float walked = foe.Wound.Walked;
        Assume.That(walked, Is.InRange(0.5f, 0.95f));
        _rig.Land("rolf.cleaver", _rig.Me, foe);
        Assert.That(foe.Wound.Walked, Is.EqualTo(walked));
    }

    [Test]
    public void Carried_in_a_levy_nobody_bleeds()
    {
        Unit foe = _rig.Foe(2f), levy = _rig.Foe(2f, 1f);
        _rig.Land("rolf.cleaver", _rig.Me, foe);
        var hide = (HideInLevyEffect)ClaimantCatalogueTests.Abilities().Get("kesh.turncloak").Effects[0];
        typeof(HiddenState).GetMethod("Enter", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(foe.Hidden, new object[] { levy.Id, hide, 1, 10_000L });
        float health = foe.Health;
        for (int i = 0; i < 30; i++)
        {
            foe.Position += new Vec2(0.1f, 0f);
            _rig.Run(1);
        }
        Assert.That((foe.Hidden.IsActive, foe.Health, foe.Wound.Walked), Is.EqualTo((true, health, 0f)));
    }

    [Test]
    public void Who_only_opened_the_wound_has_helped_with_the_kill()
    {
        var content = Setup.MatchFactoryTests.Content();
        var session = global::HollowCrown.Sim.Setup.MatchFactory.Create(content, new global::HollowCrown.Sim.Setup.MatchConfig
            { Team1 = new[] { "claimant.rolf", "claimant.quill", "claimant.sorrel" }, Team2 = new[] { "claimant.brakka", "claimant.rook", "claimant.wren" } });
        for (int i = 0; i < 3; i++) session.Match.Step();
        Unit rolf = session.Team1[0], quill = session.Team1[1], foe = session.Team2[0];
        foreach (IEffect effect in content.Abilities.Get("rolf.cleaver").Effects.OfType<WoundEffect>()) effect.Apply(new EffectContext(session.World, rolf, 1, foe.Position, foe));
        if (!foe.Wound.IsOpen) foreach (IEffect effect in content.Abilities.Get("rolf.on_the_hook").Effects.OfType<WoundEffect>()) effect.Apply(new EffectContext(session.World, rolf, 1, foe.Position, foe));
        Assume.That(foe.Wound.IsOpen, Is.True);
        session.World.Combat.Deal(quill, foe, DamageType.True, 1e6f);
        for (int i = 0; i < 2; i++) session.Match.Step();
        Assert.That((session.World.Score.Kills(quill.Seat), session.World.Score.Assists(rolf.Seat), session.World.Score.Assists(session.Team1[2].Seat)), Is.EqualTo((1, 1, 0)));
    }
}
