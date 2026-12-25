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

/// <summary>Rafe, the Knife-grinder: an edge that dulls with every blow (docs/BLUEPRINT.md §13).</summary>
public class RafeTests
{
    private const int Blade = 0, Stone = 1, Sparks = 2, Wheel = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.rafe");

    private float Share => _rig.Me.Blade.Share;

    private float[] Blows(Unit foe, int count)
    {
        var drops = new List<float>();
        for (int t = 0; t < 1500 && drops.Count < count; t++)
        {
            float before = foe.Health;
            _rig.Run(1);
            if (foe.Health < before) drops.Add(before - foe.Health);
        }
        return drops.ToArray();
    }

    [Test]
    public void Each_blow_is_a_little_blunter_until_there_is_no_edge()
    {
        Unit foe = _rig.Foe(3f);
        float plain = _rig.Me.Stats.Get(StatId.AttackDamage);
        _rig.Strike(foe);
        float[] drops = Blows(foe, 10);
        for (int i = 0; i < 10; i++) Assert.That(drops[i], Is.EqualTo(plain * (1f + 0.3f * Math.Max(0f, 1f - i / 8f))).Within(0.05f), $"blow {i + 1}");
        Assert.That(Share, Is.Zero);
    }

    [Test]
    public void Left_alone_it_is_ground_again()
    {
        Unit foe = _rig.Foe(3f);
        _rig.Strike(foe);
        Blows(foe, 9);
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Stop(_rig.Me.Id));
        long last = _rig.Me.Blade.LastBlowAt;
        while (_rig.World.Tick < last + 44) _rig.Run(1);
        Assert.That(Share, Is.Zero, "a second and a half first");
        while (_rig.World.Tick < last + 45 + 37) _rig.Run(1);
        Assert.That(Share, Is.EqualTo(0.5f).Within(0.03f));
        _rig.Run(60);
        Assert.That(Share, Is.EqualTo(1f));
    }

    [Test]
    public void The_whetstone_grinds_it_at_once_and_the_great_wheel_keeps_it_so()
    {
        Unit foe = _rig.Foe(3f);
        foe.Stats.SetBase(StatId.MaxHealth, 50000);
        foe.RestoreFullHealth();
        _rig.Strike(foe);
        Blows(foe, 8);
        Assume.That(Share, Is.LessThan(0.2f));
        _rig.Cast(Stone, _rig.Me.Position);
        _rig.Run(1);
        Assert.That(Share, Is.EqualTo(1f));
        _rig.Strike(foe);
        Blows(foe, 4);
        Assume.That(Share, Is.LessThan(0.7f));
        _rig.Cast(Wheel, _rig.Me.Position);
        _rig.Run(1);
        long until = _rig.Me.Blade.HeldUntil;
        Assert.That((Share, until - _rig.World.Tick), Is.EqualTo((1f, 150L)));
        _rig.Strike(foe);
        while (_rig.World.Tick < until) _rig.Run(1);
        Assert.That((Share, _rig.Me.Blade.LastBlowAt > until - 60), Is.EqualTo((1f, true)));
        Blows(foe, 3);
        Assert.That(Share, Is.LessThan(1f));
        _rig.Land("rafe.whetstone", _rig.Me, _rig.Me);
        Assert.That(_rig.Me.Blade.HeldUntil, Is.EqualTo(until), "that holds nothing");
    }

    [Test]
    public void The_thrown_blade_goes_through_four_and_the_sparks_blind()
    {
        Unit[] row = Enumerable.Range(0, 5).Select(i => _rig.Foe(3f + i)).ToArray();
        _rig.Cast(Blade, V(9f));
        _rig.Run(20);
        Assert.That(row.Select(u => u.Health < 5000f), Is.EqualTo(new[] { true, true, true, true, false }));
        _rig.Cast(Sparks, V(3f));
        _rig.Run(8);
        Assert.That((_rig.Has(row[0], StatusKind.Blind), _rig.Has(row[0], StatusKind.Slow), _rig.Has(row[2], StatusKind.Blind)), Is.EqualTo((true, true, false)));
        Assert.That(Share, Is.EqualTo(1f), "abilities dull nothing");
    }

    [Test]
    public void The_grinding_starts_on_the_tick_it_should_and_death_leaves_it_sharp()
    {
        Unit foe = _rig.Foe(3f);
        _rig.Strike(foe);
        Blows(foe, 9);
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Stop(_rig.Me.Id));
        while (_rig.World.Tick < _rig.Me.Blade.LastBlowAt + 45) _rig.Run(1);
        Assert.That(Share, Is.InRange(0.001f, 0.02f));
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That((_rig.Me.IsDead, Share, _rig.Me.Blade.LastBlowAt), Is.EqualTo((true, 1f, 0L)));
    }
}
