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

/// <summary>Beatrice, the Baker: loaves for whoever comes by first (docs/BLUEPRINT.md §13).</summary>
public class BeatriceTests
{
    private const int Loaf = 0, Coals = 1, Flour = 2, Table = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.beatrice");

    private List<Unit> Loaves()
    {
        var found = new List<Unit>();
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Loaf && !u.IsDead) found.Add(u);
        return found;
    }

    private Unit Somebody(Unit u, float hurt = 1000f)
    {
        u.Role = UnitRole.Claimant;
        if (hurt > 0f) _rig.World.Combat.Deal(null, u, DamageType.True, hurt);
        return u;
    }

    /// <summary>Fen is whole at less than what all of their health is: he takes no bread for that.</summary>
    [TestCase(0f, 1)]
    [TestCase(100f, 0)]
    public void Of_two_bodies_only_a_hurt_one_eats(float hurt, int left)
    {
        Unit odo = global::HollowCrown.Sim.Claimants.ClaimantSetup.Spawn(_rig.World, ClaimantCatalogueTests.Roster().Get("claimant.odo"), TeamId.Team1, V(9f, 9f));
        Unit fen = odo.BodyAt(1)!;
        fen.Position = V(4f);
        if (hurt > 0f) _rig.World.Combat.Deal(null, fen, DamageType.True, hurt);
        Set(V(4f));
        _rig.Run((int)LoafSystem.CoolTicks + 3);
        Assert.That(Loaves(), Has.Count.EqualTo(left));
    }

    private void Set(Vec2 at)
    {
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("beatrice.loaf").Effects) effect.Apply(new EffectContext(_rig.World, _rig.Me, 1, at, null));
    }

    [Test]
    public void The_first_hurt_friend_to_come_by_eats_it_once_it_has_cooled()
    {
        Unit friend = Somebody(_rig.Friend(4f)), other = Somebody(_rig.Friend(6f));
        _rig.Cast(Loaf, V(4f));
        _rig.Run(2);
        Assert.That((Loaves().Count, Loaves()[0].Role), Is.EqualTo((1, UnitRole.Device)));
        _rig.Run((int)LoafSystem.CoolTicks - 3);
        Assert.That((friend.Health, Loaves().Count), Is.EqualTo((4000f, 1)), "too hot yet");
        _rig.Run(3);
        // Level 6: the second rank of what a loaf does.
        Assert.That((friend.Health, other.Health, Loaves().Count), Is.EqualTo((4000f + Mends, 4000f, 0)).Within(0.01f));
        Assert.That(friend.Stats.Get(StatId.MoveSpeed), Is.GreaterThan(3.2f));
    }

    private float Mends => ((HealEffect)_rig.Me.Bread!.Effects[0]).Amount.At(BlowRota.RankAt(_rig.Me.Bread, 6));

    [Test]
    public void A_friend_who_is_whole_leaves_it_and_a_levy_and_who_passes_a_metre_off()
    {
        Somebody(_rig.Friend(4f), hurt: 0f);
        Unit levy = _rig.Friend(4f, 0.3f), passing = Somebody(_rig.Friend(4f, 1f));
        _rig.World.Combat.Deal(null, levy, DamageType.True, 1000f);
        Set(V(4f));
        _rig.Run(40);
        Assert.That((Loaves().Count, levy.Health, passing.Health), Is.EqualTo((1, 4000f, 4000f)));
    }

    [Test]
    public void An_enemy_who_is_nearer_spoils_it()
    {
        Unit foe = Somebody(_rig.Foe(4f, 0.2f)), friend = Somebody(_rig.Friend(4f, -0.5f));
        Set(V(4f));
        _rig.Run(20);
        Assert.That((Loaves().Count, foe.Health, friend.Health), Is.EqualTo((0, 4000f, 4000f)));
        SetUp();
        foe = Somebody(_rig.Foe(4f, 0.5f));
        friend = Somebody(_rig.Friend(4f, -0.2f));
        Set(V(4f));
        _rig.Run(20);
        Assert.That((Loaves().Count, friend.Health > 4000f), Is.EqualTo((0, true)), "the friend was nearer");
    }

    [Test]
    public void She_eats_her_own_and_five_lie_at_most_for_thirty_seconds()
    {
        for (int i = 0; i < 6; i++) Set(V(3f + i));
        Assert.That(Loaves().Select(l => l.Position.X - V(0f).X), Is.EquivalentTo(new[] { 4f, 5f, 6f, 7f, 8f }));
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 300f);
        float health = _rig.Me.Health;
        _rig.Me.Position = V(4f);
        _rig.Run(20);
        Assert.That((_rig.Me.Health > health + 50f, Loaves().Count), Is.EqualTo((true, 4)));
        _rig.Run(30 * 30);
        Assert.That(Loaves(), Is.Empty);
    }

    [Test]
    public void The_long_table_mends_at_once_and_lays_five_in_a_ring()
    {
        Unit friend = Somebody(_rig.Friend(3f, 3f), 2000f), far = Somebody(_rig.Friend(7f), 2000f);
        _rig.Cast(Table, _rig.Me.Position);
        _rig.Run(10);
        Assert.That((friend.Health > 3080f, far.Health), Is.EqualTo((true, 3000f)));
        Assert.That(Loaves().Select(l => Vec2.Distance(l.Position, _rig.Me.Position)), Is.EqualTo(new[] { 2.8f, 2.8f, 2.8f, 2.8f, 2.8f }).Within(1e-3f));
    }

    [Test]
    public void Coals_burn_three_and_flour_hinders()
    {
        Unit[] row = Enumerable.Range(0, 4).Select(i => _rig.Foe(3f + i)).ToArray();
        _rig.Cast(Coals, V(7f));
        _rig.Run(20);
        Assert.That(row.Select(u => _rig.Has(u, StatusKind.DamageOverTime)), Is.EqualTo(new[] { true, true, true, false }));
        _rig.Cast(Flour, V(6f));
        _rig.Run(8);
        Assert.That(row.Select(u => _rig.Has(u, StatusKind.Slow)), Is.EqualTo(new[] { false, true, true, true }));
    }
}
