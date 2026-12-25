using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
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

/// <summary>Applies the sack once more, cooldown or not.</summary>
internal sealed class SummonEffectProbe
{
    private readonly World _world;
    private readonly Unit _maud;

    public SummonEffectProbe(World world, Unit maud) => (_world, _maud) = (world, maud);

    public void Bring() => _maud.Abilities[0].Definition!.Effects[0].Apply(new EffectContext(_world, _maud, 1, _maud.Position, null));
}

/// <summary>Maud, the Ratcatcher: rats out of a sack that run at what she strikes (docs/BLUEPRINT.md §13).</summary>
public class MaudTests
{
    private const int Sack = 0, Knife = 1, Scurry = 2, Reckoning = 3;
    private World _world = null!;
    private Match _match = null!;
    private Unit _maud = null!, _foe = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(64, seed: 7);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new SummonSystem(), new CastingSystem(), new MovementSystem(), new CrowdSystem(), new AttackSystem(),
            new ProjectileSystem(), new VisionSystem(), new DeathSystem(),
        });
        _maud = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.maud"), TeamId.Team1, new Vec2(20, 20));
        EconomySystem.GrantExperience(_maud, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) _maud.Abilities.Learn(slot);
        _maud.RestoreFullResource();
        _foe = Spawn(TeamId.Team2, new Vec2(24, 20));
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private void Cast(int slot, Unit? target = null) => _world.Commands.Enqueue(Command.Cast(_maud.Id, slot, (target ?? _foe).Position, target?.Id ?? UnitId.None));

    private List<Unit> Rats()
    {
        var rats = new List<Unit>();
        foreach (Unit u in _world.Units) if (u.Summon.Kind == SummonKind.Rat && !u.IsDead) rats.Add(u);
        return rats;
    }

    [Test]
    public void Rats_come_out_of_the_sack_run_at_the_target_and_gnaw_it_in_her_name()
    {
        Cast(Sack, _foe);
        Run(2);
        Assert.That(Rats(), Has.Count.EqualTo(2));
        Assert.That(_foe.Health, Is.EqualTo(5000f), "the sack itself does no harm");
        Run(60);
        Assert.That(_foe.Health, Is.LessThan(5000f));
        Assert.That(_foe.LastAttacker, Is.EqualTo(_maud.Id), "the gold and the quarrel are hers");
        foreach (Unit rat in Rats()) Assert.That(rat.EdgeDistanceTo(_foe), Is.LessThan(1f));
    }

    [Test]
    public void They_turn_to_what_she_attacks_and_come_to_heel_when_there_is_nothing()
    {
        Unit other = Spawn(TeamId.Team2, new Vec2(20, 24));
        Cast(Sack, _foe);
        Run(40);
        _world.Commands.Enqueue(Command.Attack(_maud.Id, other.Id));
        Run(45);
        foreach (Unit rat in Rats()) Assert.That(rat.Order.Target, Is.EqualTo(other.Id));
        _world.Combat.Deal(null, other, DamageType.True, 1e6f);
        _world.Combat.Deal(null, _foe, DamageType.True, 1e6f);
        _world.Commands.Enqueue(Command.Move(_maud.Id, new Vec2(20, 12)));
        Run(75);
        Assert.That(Rats(), Has.Count.EqualTo(2));
        foreach (Unit rat in Rats()) Assert.That(rat.EdgeDistanceTo(_maud), Is.LessThan(4f));
    }

    [Test]
    public void They_go_no_further_from_her_than_their_leash_and_leave_stone_and_strangers_beasts_alone()
    {
        Cast(Sack, _foe);
        Run(10);
        _foe.Position = new Vec2(20 + SummonSystem.Leash + 1f, 20);
        Unit tower = Spawn(TeamId.Team2, new Vec2(22, 22)), beast = Spawn(TeamId.Neutral, new Vec2(22, 18));
        tower.Role = UnitRole.Structure;
        Run(60);
        foreach (Unit rat in Rats()) Assert.That(rat.Order.Type, Is.Not.EqualTo(OrderType.Attack));
        Assert.That((tower.Health, beast.Health), Is.EqualTo((5000f, 5000f)));
        _world.Commands.Enqueue(Command.Attack(_maud.Id, beast.Id));
        Run(45);
        foreach (Unit rat in Rats()) Assert.That(rat.Order.Target, Is.EqualTo(beast.Id), "until she strikes it");
    }

    [Test]
    public void Let_out_at_a_beast_or_at_the_farther_one_that_is_whom_they_go_for()
    {
        Unit beast = Spawn(TeamId.Neutral, new Vec2(20, 24)), near = Spawn(TeamId.Team2, new Vec2(20, 17));
        Cast(Sack, beast);
        Run(20);
        Assert.That(Rats(), Has.Count.EqualTo(2));
        foreach (Unit rat in Rats()) Assert.That(rat.Order.Target, Is.EqualTo(beast.Id), "no beast is anybody's else");
        _world.Combat.Deal(null, beast, DamageType.True, 1e6f);
        Run(8);
        foreach (Unit rat in Rats()) Assert.That(rat.Order.Target, Is.Not.EqualTo(beast.Id));
        Assert.That(near.IsDead, Is.False);
    }

    /// <summary>Three stand about, and whichever comes first or last in the list, it is the nearest that is bitten.</summary>
    [Test]
    public void Left_to_themselves_they_take_the_nearest([Values(0, 1, 2)] int nearest)
    {
        _foe.Position = new Vec2(24, 20);
        var all = new[] { _foe, Spawn(TeamId.Team2, new Vec2(24, 21.5f)), Spawn(TeamId.Team2, new Vec2(24, 18.5f)) };
        all[nearest].Position = new Vec2(22.5f, 20);
        new SummonEffectProbe(_world, _maud).Bring(); // at nobody
        Run(8);
        Assert.That(Rats(), Has.Count.EqualTo(2));
        foreach (Unit rat in Rats()) Assert.That(rat.Order.Target, Is.EqualTo(all[nearest].Id));
    }

    [Test]
    public void At_her_heels_with_nothing_to_do_they_stand()
    {
        _foe.Position = new Vec2(50, 50);
        new SummonEffectProbe(_world, _maud).Bring();
        _maud.Position = new Vec2(28, 20);
        Run(12);
        foreach (Unit rat in Rats()) Assert.That(rat.Order.Type, Is.EqualTo(OrderType.Move));
        Run(60);
        Assert.That(Rats(), Has.Count.EqualTo(2));
        foreach (Unit rat in Rats())
        {
            Assert.That(rat.Order.Type, Is.EqualTo(OrderType.None));
            Assert.That(rat.EdgeDistanceTo(_maud), Is.InRange(1f, 2.1f), "not under her feet");
        }
    }

    [Test]
    public void A_rat_bites_as_hard_as_the_sack_says_and_pays_a_little_and_the_other_s_are_not_counted()
    {
        Unit other = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.maud"), TeamId.Team2, new Vec2(40, 40));
        other.Abilities.Learn(Sack);
        new SummonEffectProbe(_world, other).Bring();
        new SummonEffectProbe(_world, other).Bring();
        new SummonEffectProbe(_world, other).Bring();
        new SummonEffectProbe(_world, _maud).Bring();
        Assert.That(Rats(), Has.Count.EqualTo(8), "six of one and two of the other");
        Unit rat = Rats().Find(r => r.Summon.Owner == _maud.Id)!;
        Assert.That(rat.Stats.Get(StatId.AttackDamage), Is.EqualTo(11f + 0.15f * _maud.Stats.Get(StatId.AttackDamage)).Within(1e-3f));
        Assert.That(rat.GoldBounty, Is.EqualTo(6f));
    }

    /// <summary>What an attack of her own would leave on somebody, a rat's bite does not.</summary>
    [Test]
    public void A_bite_is_her_doing_but_not_her_attack()
    {
        _maud.TetherLimit = 3;
        _maud.TetherTicks = 90;
        Cast(Sack, _foe);
        Run(60);
        Assert.That((_foe.Health < 5000f, _foe.Tethers), Is.EqualTo((true, 0)));
    }

    [Test]
    public void They_are_gone_when_their_time_is_up_and_die_like_any_small_thing()
    {
        Cast(Sack, _foe);
        Run(3);
        Unit rat = Rats()[0];
        Assert.That((rat.Role, rat.Team), Is.EqualTo((UnitRole.Expendable, TeamId.Team1)));
        _world.Combat.Deal(_foe, rat, DamageType.True, 1000);
        Run(1);
        Assert.That(Rats(), Has.Count.EqualTo(1));
        Run(7 * 30);
        Assert.That(Rats(), Is.Empty);
    }

    [Test]
    public void The_oldest_make_room_when_there_would_be_more_than_six()
    {
        Cast(Sack, _foe);
        Run(3);
        UnitId first = Rats()[0].Id;
        Cast(Reckoning);
        Run(12);
        Assert.That(Rats(), Has.Count.EqualTo(6));
        Assert.That(_world.Units.TryGet(first, out _), Is.True, "two and four are six");
        Run(SimInfo.TicksPerSecond * 7 - 20); // the first two have a moment left; the sack is not ready again before they go
        Assert.That(Rats(), Has.Count.EqualTo(6));
        var more = new SummonEffectProbe(_world, _maud);
        more.Bring();
        Assert.That(Rats(), Has.Count.EqualTo(6));
        Assert.That(_world.Units.TryGet(first, out _), Is.False);
    }

    [Test]
    public void The_knife_cuts_all_before_her_and_poisons_them()
    {
        _foe.Position = new Vec2(22, 20);
        Unit beside = Spawn(TeamId.Team2, new Vec2(22, 21)), behind = Spawn(TeamId.Team2, new Vec2(18, 20));
        Cast(Knife);
        Run(8);
        Assert.That((_foe.Health < 5000f, beside.Health < 5000f, behind.Health), Is.EqualTo((true, true, 5000f)));
        float cut = _foe.Health;
        Run(60);
        Assert.That(_foe.Health, Is.LessThan(cut), "the poison works on");
    }

    [Test]
    public void She_scurries_and_strikes_faster()
    {
        float speed = _maud.Stats.Get(StatId.AttackSpeed);
        Cast(Scurry);
        Run(12);
        Assert.That(_maud.Position.X, Is.GreaterThan(23f));
        Assert.That(_maud.Stats.Get(StatId.AttackSpeed), Is.GreaterThan(speed));
    }
}
