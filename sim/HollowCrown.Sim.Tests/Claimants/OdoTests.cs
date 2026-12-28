using System.Linq;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Odo and Fen, the Sawyers: what stands between them is sawn.</summary>
public class OdoTests
{
    private const int Crosscut = 0, Wedge = 1, ChangeEnds = 2, Timber = 3;
    private ClaimantRig _rig = null!;
    private Unit _fen = null!;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.odo");
        _fen = _rig.Me.BodyAt(1)!;
        _fen.Position = V(8);
        _rig.Run(1);
    }

    [Test]
    public void The_saw_cuts_whom_they_have_between_them_and_nobody_else()
    {
        Unit between = _rig.Foe(4), too = _rig.Foe(6, 0.9f), aside = _rig.Foe(4, 2), behind = _rig.Foe(10), friend = _rig.Friend(5);
        _rig.Cast(Crosscut, V(0));
        _rig.Run(15);
        Assert.That(new[] { between, too, aside, behind, friend }.Select(u => u.Health < 5000f), Is.EqualTo(new[] { true, true, false, false, false }));
        Assert.That(_fen.Act.Kind, Is.EqualTo(UnitActKind.Cast), "he pulls too");
    }

    [Test]
    public void Side_by_side_they_saw_only_who_stands_there()
    {
        _fen.Position = V(1);
        Unit foe = _rig.Foe(4);
        _rig.Cast(Crosscut, V(0));
        _rig.Run(15);
        Assert.That(foe.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void The_wedge_is_Fen_s_and_slows()
    {
        Unit foe = _rig.Foe(11);
        _rig.Cast(Wedge, V(11));
        _rig.Run(10);
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.Slow), _rig.Me.Position), Is.EqualTo((true, true, V(0))));
    }

    /// <summary>What others lay on them goes by the body it lies on: a taper for each, a prophecy by what that one has.</summary>
    [Test]
    public void What_mends_or_threatens_a_health_goes_to_the_body_that_has_it()
    {
        Unit fen = _rig.Me.BodyAt(1)!, friend = _rig.Friend(3f), foe = _rig.Foe(4f);
        var both = new System.Collections.Generic.List<Unit> { _rig.Me, fen, friend };
        global::HollowCrown.Sim.Abilities.EffectTargets.Once(both, health: true);
        Assert.That(both, Is.EqualTo(new[] { _rig.Me, fen, friend }));
        global::HollowCrown.Sim.Abilities.EffectTargets.Once(both);
        Assert.That(both, Is.EqualTo(new[] { _rig.Me, friend }));
        _rig.Land("ysolt.foretell", foe, _rig.Me);
        _rig.Land("ysolt.foretell", foe, fen);
        Assert.That(fen.Prophecy.Owed / _rig.Me.Prophecy.Owed, Is.EqualTo(fen.HealthShare / _rig.Me.HealthShare).Within(0.001f));
        _rig.Land("mabel.every_candle", friend, friend);
        Assert.That((_rig.Me.Taper.IsLit, fen.Taper.IsLit), Is.EqualTo((true, true)));
    }

    [Test]
    public void They_change_ends_and_each_is_shielded_once()
    {
        _rig.Cast(ChangeEnds, V(0));
        _rig.Run(1);
        Assert.That((_rig.Me.Position, _fen.Position), Is.EqualTo((V(8), V(0))));
        float once = _rig.Me.Shields.Total;
        Assert.That((once > 60f, once < 150f, _fen.Shields.Total), Is.EqualTo((true, true, once)));
    }

    [Test]
    public void Rooted_Odo_cannot_change_ends_but_a_rooted_Fen_is_pulled_along()
    {
        _rig.Land("wilmot.fallen_in", _rig.Foe(0, 30), _fen);
        Assume.That((_fen.CanMove(_rig.World.Tick), _rig.Me.CanMove(_rig.World.Tick)), Is.EqualTo((false, true)));
        _rig.Cast(ChangeEnds, V(0));
        _rig.Run(1);
        Assert.That(_rig.Me.Position, Is.EqualTo(V(8)));
        var other = new ClaimantRig("claimant.odo");
        other.Me.BodyAt(1)!.Position = V(8);
        other.Land("wilmot.fallen_in", other.Foe(0, 30), other.Me);
        Assume.That(other.Me.CanMove(other.World.Tick), Is.False);
        other.Cast(ChangeEnds, V(0));
        other.Run(1);
        Assert.That(other.Me.Position, Is.EqualTo(V(0)));
    }

    [Test]
    public void The_trunk_falls_between_them_throws_whom_it_meets_and_lies_there_a_while()
    {
        Unit foe = _rig.Foe(4), aside = _rig.Foe(4, 3);
        _rig.Cast(Timber, V(0));
        _rig.Run(17);
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.KnockUp), aside.Health), Is.EqualTo((true, true, 5000f)));
        Assert.That(_rig.World.Terrain.Count, Is.EqualTo(1));
        Assert.That((_rig.World.Navigation!.IsOpen(V(4)), _rig.World.Navigation.IsOpen(V(0)), _rig.World.Navigation.IsOpen(V(8)), _rig.World.Navigation.IsOpen(V(4, 2))), Is.EqualTo((false, true, true, true)));
        _rig.Run(100);
        Assert.That(_rig.World.Terrain.Count, Is.Zero);
    }

    [Test]
    public void Side_by_side_no_trunk_stays()
    {
        _fen.Position = V(1.5f);
        _rig.Cast(Timber, V(0));
        _rig.Run(20);
        Assert.That(_rig.World.Terrain.Count, Is.Zero);
    }
}
