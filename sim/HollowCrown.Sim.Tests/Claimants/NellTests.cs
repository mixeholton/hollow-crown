using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Nell, the Poacher: wire the enemy does not see, and a harder blow for whoever cannot walk.</summary>
public class NellTests
{
    private const int Snare = 1, Everywhere = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.nell");

    private List<Unit> Snares()
    {
        var found = new List<Unit>();
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Snare && !u.IsDead) found.Add(u);
        return found;
    }

    private Unit Claimant(float east, float north = 0f)
    {
        Unit foe = _rig.Foe(east, north);
        foe.Role = UnitRole.Claimant;
        return foe;
    }

    private Unit Beast(float east)
    {
        Unit beast = _rig.World.Units.Spawn(TeamId.Neutral, V(east), 0.5f);
        beast.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 1000);
        beast.RestoreFullHealth();
        beast.Role = UnitRole.Expendable;
        beast.Brain.GetType().GetProperty("Kind", Any)!.SetValue(beast.Brain, BrainKind.Monster);
        return beast;
    }

    private void Set(float east)
    {
        _rig.Cast(Snare, V(east));
        _rig.Run(6);
        Assert.That(Snares(), Has.Count.EqualTo(1));
    }

    [Test]
    public void The_first_to_tread_in_one_is_held_and_hurt_and_it_is_gone()
    {
        Set(4);
        _rig.Run((int)SnareSystem.SetTicks);
        Unit foe = Claimant(5.5f), other = Claimant(9);
        _rig.World.Commands.Enqueue(Command.Move(foe.Id, V(0.5f)));
        _rig.Run(25);
        Assert.That(Snares(), Is.Empty);
        Assert.That(_rig.Has(foe, StatusKind.Root), Is.True);
        Assert.That(foe.Health, Is.LessThan(5000 - 30));
        Assert.That(foe.LastAttacker, Is.EqualTo(_rig.Me.Id), "it is her doing");
        Assert.That(foe.Position.X, Is.EqualTo(V(4.75f).X).Within(0.2f));
        Assert.That(other.Health, Is.EqualTo(5000));
    }

    [Test]
    public void It_takes_a_moment_to_set()
    {
        Set(4);
        Unit foe = Claimant(4);
        _rig.Run((int)SnareSystem.SetTicks - 8);
        Assert.That((Snares().Count, foe.Health), Is.EqualTo((1, 5000f)));
        _rig.Run(10);
        Assert.That((Snares().Count, _rig.Has(foe, StatusKind.Root)), Is.EqualTo((0, true)));
    }

    [Test]
    public void Beasts_are_caught_and_Levies_and_friends_and_whoever_is_a_step_away_are_not()
    {
        Set(4);
        _rig.Run((int)SnareSystem.SetTicks);
        Unit levy = _rig.Foe(4), friend = _rig.Friend(4), near = Claimant(4 + SnareSystem.Edge + 0.05f);
        levy.Role = UnitRole.Expendable;
        friend.Role = UnitRole.Claimant;
        _rig.Run(10);
        Assert.That((Snares().Count, near.Health), Is.EqualTo((1, 5000f)));
        Unit beast = Beast(4);
        _rig.Run(1);
        Assert.That((Snares().Count, _rig.Has(beast, StatusKind.Root)), Is.EqualTo((0, true)));
    }

    [Test]
    public void The_enemy_sees_one_only_from_close_by()
    {
        Set(4);
        Unit wire = Snares()[0], foe = _rig.Foe(4 + SnareSystem.HiddenBeyond + 0.3f, 0, 11);
        foe.Role = UnitRole.Claimant;
        _rig.Run(6);
        Assert.That((_rig.Seen(_rig.Me), _rig.Seen(wire)), Is.EqualTo((true, false)));
        foe.Position = V(4 + SnareSystem.HiddenBeyond - 0.1f);
        _rig.Run(6);
        Assert.That(_rig.Seen(wire), Is.True);
        foe.Role = UnitRole.Expendable;
        _rig.Run(6);
        Assert.That(_rig.Seen(wire), Is.False, "a Levy does not look where it treads");
    }

    [Test]
    public void Wire_everywhere_sets_five_and_the_oldest_go_over_eight()
    {
        for (int i = 0; i < 4; i++)
        {
            _rig.Land("nell.snare", _rig.Me, _rig.Me);
            _rig.Run(1);
        }
        Unit[] old = Snares().ToArray();
        _rig.Cast(Everywhere, V(6));
        _rig.Run(15);
        List<Unit> now = Snares();
        Assert.That(now, Has.Count.EqualTo(8));
        Assert.That(now.Count(s => Vec2.Distance(s.Position, V(6)) < 2.5f), Is.EqualTo(5));
        Assert.That(old[0].IsAlive && old[0].Position == _rig.Me.Position && old[0].Summon.SinceTick < 1, Is.False, "the first of them made room");
    }

    [Test]
    public void She_strikes_harder_who_cannot_walk()
    {
        float Blow(StatusKind? held)
        {
            var rig = new ClaimantRig("claimant.nell");
            Unit foe = rig.Foe(1.5f);
            if (held != null) foe.ApplyStatus(held.Value, default, rig.Me.Id, 0, 300, 0.5f);
            rig.Strike(foe);
            for (int i = 0; i < 60 && foe.Health == 5000; i++) rig.Run(1);
            return 5000 - foe.Health;
        }

        float plain = Blow(null);
        Assert.That(plain, Is.GreaterThan(50));
        Assert.That(Blow(StatusKind.Root), Is.EqualTo(plain * 1.25f).Within(0.5f));
        Assert.That(Blow(StatusKind.Stun), Is.EqualTo(plain * 1.25f).Within(0.5f));
        Assert.That(Blow(StatusKind.Slow), Is.EqualTo(plain).Within(0.5f));
    }

    [Test]
    public void One_whose_poacher_is_gone_only_springs()
    {
        Set(4);
        _rig.Run((int)SnareSystem.SetTicks);
        _rig.World.Units.Despawn(_rig.Me.Id);
        Unit foe = Claimant(4);
        _rig.Run(2);
        Assert.That((foe.Health, _rig.Has(foe, StatusKind.Root)), Is.EqualTo((5000f, false)));
    }
}
