using System.Linq;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Wat, the Miller: every third blow on the same enemy is heavy, and his mill draws all in (docs/BLUEPRINT.md §13).</summary>
public class WatTests
{
    private const int Stone = 0, Sack = 1, Grind = 2, Mill = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.wat");

    /// <summary>Lets blows fall on <paramref name="foe"/> until its health has dropped so many times; the drops.</summary>
    private float[] Blows(Unit foe, int count)
    {
        var drops = new float[count];
        int n = 0;
        for (int t = 0; t < 600 && n < count; t++)
        {
            float before = foe.Health;
            _rig.Run(1);
            if (foe.Health < before) drops[n++] = before - foe.Health;
        }
        Assert.That(n, Is.EqualTo(count));
        return drops;
    }

    [Test]
    public void Every_third_blow_on_the_same_enemy_is_heavy_and_stuns()
    {
        Unit foe = _rig.Foe(1.8f);
        _rig.Strike(foe);
        float[] first = Blows(foe, 2);
        Assert.That(first[1], Is.EqualTo(first[0]).Within(0.01f));
        Assert.That(_rig.Has(foe, StatusKind.Stun), Is.False);
        float third = Blows(foe, 1)[0];
        Assert.That(third, Is.EqualTo(first[0] + 20f + 0.025f * _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.MaxHealth)).Within(0.1f), "level 6 is its second rank");
        Assert.That(_rig.Has(foe, StatusKind.Stun), Is.True);
        Assert.That(Blows(foe, 3), Is.EqualTo(new[] { first[0], first[0], third }).Within(0.1f), "and round again");
    }

    [Test]
    public void Another_enemy_or_a_long_pause_starts_the_count_over()
    {
        Unit foe = _rig.Foe(1.8f), other = _rig.Foe(-1.8f);
        _rig.Strike(foe);
        Blows(foe, 2);
        _rig.Strike(other);
        Blows(other, 1);
        Assert.That(_rig.Has(other, StatusKind.Stun), Is.False, "it is the first on him");
        _rig.Strike(foe);
        Blows(foe, 1);
        Assert.That(_rig.Has(foe, StatusKind.Stun), Is.False);
        Blows(foe, 1);
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Stop(_rig.Me.Id));
        _rig.Run(125);
        _rig.Strike(foe);
        Blows(foe, 1);
        Assert.That(_rig.Has(foe, StatusKind.Stun), Is.False, "over 4 s since the second");
    }

    /// <summary>Level 1 to 5 the first rank, 6 to 10 the second, and none beyond the last.</summary>
    [Test]
    public void The_blows_grow_every_five_levels_to_their_last_rank()
    {
        global::HollowCrown.Sim.Abilities.AbilityDefinition blow = Setup.MatchFactoryTests.Content().Abilities.Get("wat.third_blow");
        Assert.That(new[] { 1, 5, 6, 10, 11, 16, 18, 40 }.Select(level => global::HollowCrown.Sim.Combat.BlowRota.RankAt(blow, level)), Is.EqualTo(new[] { 1, 1, 2, 2, 3, 4, 4, 4 }));
    }

    [Test]
    public void Stone_does_not_count_the_blows_it_takes()
    {
        Unit foe = _rig.Foe(1.8f);
        foe.Role = UnitRole.Structure;
        _rig.Strike(foe);
        float[] all = Blows(foe, 4);
        Assert.That(all, Is.EqualTo(new[] { all[0], all[0], all[0], all[0] }).Within(0.01f));
        Assert.That((_rig.Me.Blows.Next, _rig.Has(foe, StatusKind.Stun)), Is.EqualTo((0, false)));
    }

    [Test]
    public void Whoever_comes_after_him_does_not_take_over_his_blows()
    {
        Unit next = new global::HollowCrown.Sim.World(1, seed: 1).Units.Spawn(TeamId.Team1, V(0), 0.5f);
        Assert.That(next.Blows.Rota, Is.Null);
        var world = new global::HollowCrown.Sim.World(1, seed: 1);
        Unit wat = global::HollowCrown.Sim.Claimants.ClaimantSetup.Spawn(world, ClaimantCatalogueTests.Roster().Get("claimant.wat"), TeamId.Team1, V(0));
        Assert.That(wat.Blows.Rota, Is.Not.Null);
        world.Units.Despawn(wat.Id);
        Assert.That(world.Units.Spawn(TeamId.Team2, V(0), 0.5f).Blows.Rota, Is.Null);
    }

    [Test]
    public void A_shorter_pause_does_not()
    {
        Unit foe = _rig.Foe(1.8f);
        _rig.Strike(foe);
        Blows(foe, 2);
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Stop(_rig.Me.Id));
        _rig.Run(80);
        _rig.Strike(foe);
        Blows(foe, 1);
        Assert.That(_rig.Has(foe, StatusKind.Stun), Is.True);
    }

    [Test]
    public void The_stone_rolls_through_and_slows()
    {
        Unit near = _rig.Foe(3), far = _rig.Foe(6), aside = _rig.Foe(3, 3);
        _rig.Cast(Stone, V(7));
        _rig.Run(25);
        Assert.That((near.Health < 5000f, far.Health < 5000f, aside.Health), Is.EqualTo((true, true, 5000f)));
        Assert.That(_rig.Has(far, StatusKind.Slow), Is.True);
    }

    [Test]
    public void The_sack_shields_him_and_grinding_quickens_him()
    {
        float speed = _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.AttackSpeed);
        _rig.Cast(Sack, V(0));
        _rig.Run(2);
        _rig.Cast(Grind, V(0));
        _rig.Run(2);
        Assert.That(_rig.Me.Shields.Total, Is.EqualTo(70f + 0.05f * _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.MaxHealth)).Within(0.1f));
        Assert.That(_rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.AttackSpeed), Is.EqualTo(speed * 1.25f).Within(0.01f));
    }

    [Test]
    public void The_mill_draws_everyone_in_with_each_turn_and_never_past_the_middle()
    {
        Unit far = _rig.Foe(4.6f), near = _rig.Foe(0, 1.2f), outside = _rig.Foe(-6);
        _rig.Cast(Mill, V(0));
        _rig.Run(22);
        Assert.That(far.Position.X - 20.5f, Is.EqualTo(3f).Within(0.05f), "1.6 m a turn");
        _rig.Run(60);
        Assert.That(far.Position.X, Is.InRange(20.4f, 20.6f), "4.8 m in three, but no further than the middle");
        Assert.That(near.Position.Y, Is.InRange(20.4f, 20.6f));
        Assert.That((outside.Position, outside.Health), Is.EqualTo((V(-6), 5000f)));
        Assert.That(5000f - far.Health, Is.EqualTo(5000f - near.Health).Within(0.1f));
    }
}
