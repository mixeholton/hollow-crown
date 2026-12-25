using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Perrin, the Glazier: a beam that leaps on from his looking-glass, and light in the eyes (docs/BLUEPRINT.md §13).</summary>
public class PerrinTests
{
    private const int Shaft = 0, Glass = 1, Dazzle = 2, Burning = 3;
    private World _world = null!;
    private Match _match = null!;
    private Unit _perrin = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(64, seed: 7);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new SummonSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(),
            new AreaSystem(), new VisionSystem(), new DeathSystem(),
        });
        _perrin = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.perrin"), TeamId.Team1, new Vec2(20, 20));
        EconomySystem.GrantExperience(_perrin, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) _perrin.Abilities.Learn(slot);
        _perrin.RestoreFullResource();
    }

    private Unit Spawn(TeamId team, Vec2 at, float health = 5000)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.RestoreFullHealth();
        if (health < 5000) _world.Combat.Deal(null, u, DamageType.True, 5000 - health);
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private void Cast(int slot, Vec2 at) => _world.Commands.Enqueue(Command.Cast(_perrin.Id, slot, at, UnitId.None));

    private Unit? TheGlass()
    {
        foreach (Unit u in _world.Units) if (u.Summon.Kind == SummonKind.Glass && !u.IsDead) return u;
        return null;
    }

    [Test]
    public void The_beam_hurts_enemies_and_mends_friends_on_its_way_and_without_a_glass_goes_straight()
    {
        Unit foe = Spawn(TeamId.Team2, new Vec2(23, 20)), friend = Spawn(TeamId.Team1, new Vec2(25, 20), 1000), aside = Spawn(TeamId.Team2, new Vec2(25, 25));
        Run(8);
        Cast(Shaft, new Vec2(29, 20));
        Run(20);
        Assert.That((foe.Health < 5000f, friend.Health > 1000f, aside.Health), Is.EqualTo((true, true, 5000f)));
    }

    [Test]
    public void From_his_glass_it_leaps_at_the_nearest_enemy_it_has_not_struck()
    {
        Unit struck = Spawn(TeamId.Team2, new Vec2(23, 20)), aside = Spawn(TeamId.Team2, new Vec2(25, 25)), further = Spawn(TeamId.Team2, new Vec2(25, 13.5f));
        Unit between = Spawn(TeamId.Team1, new Vec2(25, 22.5f), 1000), beyond = Spawn(TeamId.Team2, new Vec2(28, 20));
        Cast(Glass, new Vec2(25, 20));
        Run(10);
        Assume.That(TheGlass(), Is.Not.Null);
        beyond.Position = new Vec2(28, 14); // nobody stands nearer to the glass than the one aside
        Cast(Shaft, new Vec2(29, 20));
        Run(30);
        Assert.That((struck.Health < 5000f, aside.Health < 5000f, further.Health, beyond.Health), Is.EqualTo((true, true, 5000f, 5000f)));
        Assert.That(between.Health, Is.GreaterThan(1000f), "the friend on its second way is mended too");
    }

    /// <summary>Whether one far to the side of the glass is struck by a beam at (29, 20) from (20, 20), and how soon.</summary>
    private (bool Struck, int Ticks) Turned(Vec2 glass, Vec2 side, System.Action<Unit>? change = null)
    {
        SetUp();
        Unit aside = Spawn(TeamId.Team2, side);
        change?.Invoke(aside);
        Cast(Glass, glass);
        Run(10);
        Assume.That(TheGlass(), Is.Not.Null);
        Cast(Shaft, new Vec2(29, 20));
        for (int t = 1; t <= 30; t++)
        {
            Run(1);
            if (aside.Health < 5000f) return (true, t);
        }
        return (false, 0);
    }

    [Test]
    public void The_beam_turns_at_the_glass_it_grazes_before_it_and_not_sooner()
    {
        Assert.That(Turned(new Vec2(20, 20.3f), new Vec2(20, 26)).Struck, Is.True, "at his feet");
        Assert.That(Turned(new Vec2(19, 20), new Vec2(19, 26)).Struck, Is.False, "behind him");
        Assert.That(Turned(new Vec2(25, 20.7f), new Vec2(25, 26)).Struck, Is.True, "its rim is enough");
        Assert.That(Turned(new Vec2(25, 21.2f), new Vec2(25, 26)).Struck, Is.False, "past it");
        (bool near, int soon) = Turned(new Vec2(21.5f, 20), new Vec2(21.5f, 24));
        (bool far, int late) = Turned(new Vec2(26.5f, 20), new Vec2(26.5f, 24));
        Assert.That((near, far), Is.EqualTo((true, true)));
        Assert.That(late - soon, Is.InRange(4, 6), "five metres more at 32 m/s");
    }

    [Test]
    public void From_the_glass_itself_it_goes_on()
    {
        // Along y = 20 the glass is grazed at its rim. From its middle the way up to the one aside is clear of the friend.
        Unit? friend = null;
        (bool struck, _) = Turned(new Vec2(25, 20.7f), new Vec2(30.5f, 20.7f), _ => friend = Spawn(TeamId.Team1, new Vec2(27, 19.6f), 1000));
        Assert.That((struck, friend!.Health), Is.EqualTo((true, 1000f)).Within(1e-3f));
    }

    [Test]
    public void It_leaps_neither_at_stone_nor_at_whom_nobody_sees()
    {
        var side = new Vec2(25, 25);
        Assert.That(Turned(new Vec2(25, 20), side).Struck, Is.True);
        Assert.That(Turned(new Vec2(25, 20), side, u => u.Role = UnitRole.Structure).Struck, Is.False);
        var rig = new ClaimantRig("claimant.perrin"); // with fog: he sees not far
        Unit unseen = rig.Foe(5f, 6.5f);
        rig.Me.SightRange = 5.5f;
        rig.Cast(Glass, ClaimantRig.V(5f));
        rig.Run(12);
        foreach (Unit u in rig.World.Units) if (u.Summon.Kind == SummonKind.Glass) u.SightRange = 0f;
        rig.Run(4);
        Assert.That(rig.World.CanSee(TeamId.Team1, unseen), Is.False);
        rig.Cast(Shaft, ClaimantRig.V(9f));
        rig.Run(30);
        Assert.That(unseen.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void Another_s_glass_turns_nothing()
    {
        Unit aside = Spawn(TeamId.Team2, new Vec2(25, 25));
        Cast(Glass, new Vec2(25, 20));
        Run(10);
        Unit other = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.perrin"), TeamId.Team1, new Vec2(20, 20));
        other.Abilities.Learn(Shaft);
        _world.Commands.Enqueue(Command.Cast(other.Id, Shaft, new Vec2(29, 20), UnitId.None));
        Run(30);
        Assert.That(aside.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void The_glass_stands_until_struck_three_times_or_its_time_is_up_and_there_is_one()
    {
        Cast(Glass, new Vec2(25, 20));
        Run(3);
        Unit glass = TheGlass()!;
        Assert.That((glass.Role, glass.Health, glass.Position), Is.EqualTo((UnitRole.Device, 3f, new Vec2(25, 20))));
        Unit foe = Spawn(TeamId.Team2, new Vec2(26.2f, 20));
        foe.Stats.SetBase(StatId.AttackDamage, 500);
        foe.Stats.SetBase(StatId.AttackSpeed, 1);
        foe.Stats.SetBase(StatId.AttackRange, 1);
        _world.Commands.Enqueue(Command.Attack(foe.Id, glass.Id));
        Run(50);
        Assert.That(TheGlass(), Is.Not.Null, "however hard, a blow is a blow");
        Run(50);
        Assert.That(TheGlass(), Is.Null);

        SetUp();
        Cast(Glass, new Vec2(25, 20));
        Run(14 * 30 + 3);
        Assert.That(TheGlass(), Is.Null, "its time is up");
    }

    [Test]
    public void The_dazzled_strike_beside_it_near_and_far_but_only_so_long()
    {
        Unit foe = Spawn(TeamId.Team2, new Vec2(24, 20)), archer = Spawn(TeamId.Team2, new Vec2(24, 21)), friend = Spawn(TeamId.Team1, new Vec2(24, 18.8f));
        foreach (Unit u in new[] { foe, archer })
        {
            u.Stats.SetBase(StatId.AttackDamage, 50);
            u.Stats.SetBase(StatId.AttackSpeed, 2);
            u.Stats.SetBase(StatId.AttackRange, 3);
        }
        archer.AutoAttack.ProjectileSpeed = 20;
        Cast(Dazzle, new Vec2(24, 20));
        Run(2);
        Assert.That(foe.Statuses.Has(StatusKind.Blind, _world.Tick), Is.True);
        Assert.That(friend.Statuses.Has(StatusKind.Blind, _world.Tick), Is.False);
        _world.Commands.Enqueue(Command.Attack(foe.Id, friend.Id));
        _world.Commands.Enqueue(Command.Attack(archer.Id, friend.Id));
        Run(30);
        Assert.That(friend.Health, Is.EqualTo(5000f));
        Run(60);
        Assert.That(friend.Health, Is.LessThan(4800f));
    }

    [Test]
    public void The_burning_glass_lights_the_place_and_stuns_after_a_moment()
    {
        Unit foe = Spawn(TeamId.Team2, new Vec2(26, 20));
        Cast(Burning, foe.Position);
        Run(14);
        Assert.That(foe.Health, Is.EqualTo(5000f), "time to walk out");
        Run(25);
        Assert.That((foe.Health < 5000f, foe.Statuses.Has(StatusKind.Stun, _world.Tick)), Is.EqualTo((true, true)));
    }
}
