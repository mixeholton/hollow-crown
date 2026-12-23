using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Devices;

/// <summary>What a Claimant carries and sets down: the Watch Candle, which sees, and the Rusty Shackle, a trap.</summary>
public class DeviceTests
{
    private const string Field = """
        { "schema": 1, "id": "field", "size": [80, 30], "symmetry": "Point",
          "boundary": [[0, 0], [80, 0], [80, 30], [0, 30]],
          "walls": [ [[38, 4], [42, 4], [42, 8], [38, 8]], [[38, 22], [42, 22], [42, 26], [38, 26]] ],
          "brush": [ [[28, 22], [32, 22], [32, 26], [28, 26]], [[48, 4], [52, 4], [52, 8], [48, 8]] ],
          "lanes": [ { "id": "road", "waypoints": [[5, 15], [75, 15]] } ],
          "spawns": [ { "team": "Team1", "position": [2, 15], "radius": 1 }, { "team": "Team2", "position": [78, 15], "radius": 1 } ],
          "structures": [ { "kind": "Throne", "team": "Team1", "position": [2, 15] }, { "kind": "Throne", "team": "Team2", "position": [78, 15] } ],
          "camps": [], "objectives": [] }
        """;

    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly DeviceDefinition Candle = Content.Devices.Find("device.watch_candle")!, Shackle = Content.Devices.Find("device.rusty_shackle")!;

    private World _world = null!;
    private Match _match = null!;
    private Unit _me = null!, _foe = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        MapDefinition map = MapLoader.Load(Field);
        _world = new World(64, seed: 5) { Vision = VisionGrid.Build(map), Navigation = NavGrid.Build(map), Shop = new Shop(map, Content.Regalia) };
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new BulwarkSystem(), new AttackMoveSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new ProjectileSystem(), new AreaSystem(), new DeviceSystem(), new EconomySystem(Content.Economy), new VisionSystem(), new DeathSystem(),
        });
        _me = Claimant("claimant.vesper", TeamId.Team1, V(20, 15));
        _foe = Claimant("claimant.vesper", TeamId.Team2, V(60, 15));
    }

    private Unit Claimant(string id, TeamId team, Vec2 at)
    {
        Unit u = ClaimantSetup.Spawn(_world, Content.Claimants.Get(id), team, at);
        Content.Devices.Equip(u);
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private static void Give(Unit unit, DeviceDefinition device, int count = 1)
    {
        for (int i = 0; i < count; i++) Assert.That(unit.Abilities.Learn(device.Slot), Is.True);
    }

    /// <summary>Has <paramref name="by"/> carry one and set it down from where it stands.</summary>
    private Unit Set(Unit by, DeviceDefinition device, Vec2 at)
    {
        Give(by, device);
        while (!by.Abilities[device.Slot].IsReady(_world.Tick + 1)) Run(1);
        _world.Commands.Enqueue(Command.Cast(by.Id, device.Slot, at));
        Run(VisionSystem.UpdateTicks + 1);
        return Standing(device).OrderBy(u => Vec2.Distance(u.Position, at)).First();
    }

    /// <summary>Gold as it is earned: by a kill.</summary>
    private void Pay(Unit unit, int gold)
    {
        Unit purse = _world.Units.Spawn(unit.Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1, unit.Position + V(0, 1), 0.3f);
        purse.Stats.SetBase(StatId.MaxHealth, 10f);
        purse.RestoreFullHealth();
        purse.GoldBounty = gold - unit.Gold;
        _world.Combat.Deal(unit, purse, DamageType.True, 1e5f);
        Run(1);
        Assert.That(unit.Gold, Is.EqualTo(gold));
    }

    private List<Unit> Standing(DeviceDefinition device)
    {
        var all = new List<Unit>();
        foreach (Unit u in _world.Units) if (u.Device.Definition == device) all.Add(u);
        return all;
    }

    // ---------------------------------------------------------------- setting down

    [Test]
    public void It_is_set_down_where_aimed_and_one_fewer_is_carried()
    {
        Give(_me, Candle, 2);
        _world.Commands.Enqueue(Command.Cast(_me.Id, Candle.Slot, V(23, 16)));
        Run(1);
        Unit candle = Standing(Candle).Single();
        Assert.That((candle.Position, candle.Team, candle.Role, candle.Archetype), Is.EqualTo((V(23, 16), TeamId.Team1, UnitRole.Device, "device.watch_candle")));
        Assert.That((candle.Device.Owner, candle.Health), Is.EqualTo((_me.Id, (float)Candle.Blows)));
        Assert.That(_me.Abilities[Candle.Slot].Rank, Is.EqualTo(1));
        Assert.That(_me.Resource, Is.EqualTo(_me.Stats.Get(StatId.MaxResource)), "it costs no mana");
    }

    [Test]
    public void With_none_carried_nothing_happens_and_no_skill_point_makes_one()
    {
        _world.Commands.Enqueue(Command.LevelUp(_me.Id, Candle.Slot));
        _world.Commands.Enqueue(Command.Cast(_me.Id, Candle.Slot, V(23, 16)));
        Run(10);
        Assert.That((Standing(Candle).Count, _me.Abilities[Candle.Slot].Rank, _me.SkillPoints), Is.EqualTo((0, 0, 1)));
    }

    [Test]
    public void Aimed_at_a_wall_it_stands_beside_it()
    {
        _me.Position = V(36, 6);
        Unit candle = Set(_me, Candle, V(39, 6));
        Assert.That(_world.Navigation!.IsOpen(candle.Position), Is.True);
        Assert.That(Vec2.Distance(candle.Position, V(39, 6)), Is.LessThan(2f));
    }

    [Test]
    public void Of_more_than_may_stand_the_oldest_goes_each_kind_and_owner_by_itself()
    {
        Unit friend = Claimant("claimant.vesper", TeamId.Team1, V(20, 13));
        Unit first = Set(_me, Candle, V(17, 15)), theirs = Set(friend, Candle, V(17, 12)), trap = Set(_me, Shackle, V(17, 17));
        UnitId oldest = first.Id;
        Set(_me, Candle, V(18, 18));
        Set(_me, Candle, V(20, 18));
        Assert.That(Standing(Candle).Count(u => u.Device.Owner == _me.Id), Is.EqualTo(Content.Devices.Standing));
        Assert.That(_world.Units.TryGet(oldest, out _), Is.True);
        Set(_me, Candle, V(22, 18));
        Assert.That(Standing(Candle).Count(u => u.Device.Owner == _me.Id), Is.EqualTo(Content.Devices.Standing));
        Assert.That((_world.Units.TryGet(oldest, out _), theirs.IsAlive, trap.IsAlive), Is.EqualTo((false, true, true)));
    }

    [Test]
    public void It_goes_when_its_time_is_up_to_the_tick()
    {
        Give(_me, Candle);
        _world.Commands.Enqueue(Command.Cast(_me.Id, Candle.Slot, V(23, 16)));
        Run(1);
        Run((int)Candle.LastsTicks - 1);
        Assert.That(Standing(Candle).Count, Is.EqualTo(1));
        Run(1);
        Assert.That(Standing(Candle), Is.Empty);
    }

    [Test]
    public void It_outlives_its_owner()
    {
        Unit candle = Set(_me, Candle, V(23, 16));
        _world.Combat.Deal(null, _me, DamageType.True, 1e6f);
        Run(5);
        Assert.That((_me.IsDead, candle.IsAlive), Is.EqualTo((true, true)));
    }

    // ---------------------------------------------------------------- breaking

    [Test]
    public void So_many_blows_break_it_however_hard_they_are_and_pay_a_little()
    {
        Unit candle = Set(_me, Candle, V(23, 15));
        _foe.Position = V(25, 15);
        _foe.Stats.SetBase(StatId.AttackDamage, 5000f);
        Run(VisionSystem.UpdateTicks);
        int gold = _foe.Gold, landed = 0;
        float health = candle.Health;
        _world.Commands.Enqueue(Command.Attack(_foe.Id, candle.Id));
        for (int t = 0; t < 300 && candle.IsAlive; t++)
        {
            Run(1);
            if (!candle.IsAlive || candle.Health < health)
            {
                landed++;
                if (candle.IsAlive) Assert.That(candle.Health, Is.EqualTo(health - 1f));
                health = candle.IsAlive ? candle.Health : 0f;
            }
        }
        Assert.That((landed, candle.IsAlive), Is.EqualTo((Candle.Blows, false)));
        Assert.That(_foe.Gold - gold, Is.EqualTo(Content.Devices.Bounty));
    }

    [Test]
    public void No_ability_reaches_it()
    {
        Unit candle = Set(_me, Candle, V(23, 15));
        _foe.Position = V(27, 15);
        _foe.Abilities.Learn(0);
        _foe.Abilities.Learn(3);
        _world.Commands.Enqueue(Command.Cast(_foe.Id, 0, V(20, 15)));
        Run(20);
        _world.Commands.Enqueue(Command.Cast(_foe.Id, 3, _foe.Position));
        Run(10);
        Assert.That(candle.Health, Is.EqualTo((float)Candle.Blows));
        Assert.That(_me.Health, Is.LessThan(_me.Stats.Get(StatId.MaxHealth) - 100f), "both went past it to her");
    }

    [Test]
    public void An_ability_that_needs_a_target_does_not_take_it_for_one()
    {
        Unit brakka = Claimant("claimant.brakka", TeamId.Team2, V(24, 15));
        Unit candle = Set(_me, Candle, V(23, 15));
        brakka.Abilities.Learn(0);
        _world.Commands.Enqueue(Command.Cast(brakka.Id, 0, candle.Position, candle.Id));
        Run(30);
        Assert.That((candle.Health, brakka.Resource), Is.EqualTo(((float)Candle.Blows, brakka.Stats.Get(StatId.MaxResource))));
        _me.Position = V(23, 14);
        _world.Commands.Enqueue(Command.Cast(brakka.Id, 0, _me.Position, _me.Id));
        Run(10);
        Assert.That(brakka.Resource, Is.LessThan(brakka.Stats.Get(StatId.MaxResource)), "her it does");
    }

    [Test]
    public void An_attack_move_passes_it_by()
    {
        Unit candle = Set(_me, Candle, V(23, 15));
        _me.Position = V(5, 5);
        _foe.Position = V(27, 15);
        Run(VisionSystem.UpdateTicks);
        _world.Commands.Enqueue(Command.AttackMove(_foe.Id, V(23, 17)));
        Run(90);
        Assert.That((candle.Health, _foe.Position), Is.EqualTo(((float)Candle.Blows, V(23, 17))));
    }

    // ---------------------------------------------------------------- the candle

    [Test]
    public void A_candle_sees_for_its_side_and_is_hidden_only_by_a_bush()
    {
        _me.Position = V(26, 24);
        Unit open = Set(_me, Candle, V(24, 21)), hidden = Set(_me, Candle, V(30, 24));
        _me.Position = V(5, 5);
        _foe.Position = V(34, 20); // 5.7 m from the one in the bush, 10 m from the other: it sees the open one only
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team1, _foe), Is.True);
        Assert.That((_world.CanSee(TeamId.Team2, open), _world.CanSee(TeamId.Team2, hidden)), Is.EqualTo((true, false)));
        _foe.Position = V(45, 15);
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team1, _foe), Is.False);
    }

    // ---------------------------------------------------------------- the trap

    [Test]
    public void The_first_enemy_Claimant_to_step_on_it_is_held_hurt_and_shown()
    {
        Unit trap = Set(_me, Shackle, V(23, 15));
        _me.Position = V(5, 5);
        _foe.Position = V(28, 15);
        Run((int)Shackle.ArmTicks);
        _world.Commands.Enqueue(Command.Move(_foe.Id, V(18, 15)));
        for (int t = 0; t < 120 && trap.IsAlive; t++) Run(1);
        Vec2 at = _foe.Position;
        Assert.That(Vec2.Distance(at, V(23, 15)), Is.LessThanOrEqualTo(Shackle.TrapReach + _foe.Radius + 1e-3f));
        Assert.That(_foe.Stats.Get(StatId.MaxHealth) - _foe.Health, Is.InRange(20f, 50f));
        Assert.That(_foe.LastAttacker, Is.EqualTo(_me.Id));
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team1, _foe), Is.True);
        Run(SimInfo.TicksPerSecond - VisionSystem.UpdateTicks - 1);
        Assert.That(_foe.Position, Is.EqualTo(at), "held for a second");
        Run(10);
        Assert.That(_foe.Position, Is.Not.EqualTo(at));
    }

    [Test]
    public void It_waits_until_it_is_armed_and_only_for_enemy_Claimants()
    {
        Unit levy = _world.Units.Spawn(TeamId.Team2, V(23, 15), 0.4f);
        levy.Stats.SetBase(StatId.MaxHealth, 300f);
        levy.RestoreFullHealth();
        Give(_me, Shackle);
        _me.Position = V(23, 14);
        _foe.Position = V(60, 15);
        _world.Commands.Enqueue(Command.Cast(_me.Id, Shackle.Slot, V(23, 15)));
        Run(60);
        Unit trap = Standing(Shackle).Single();
        Assert.That((trap.IsAlive, levy.Health), Is.EqualTo((true, 300f)), "a Levy and its own side walk over it");

        Give(_me, Shackle);
        _me.Position = V(30, 15);
        _foe.Position = V(32, 15);
        _world.Commands.Enqueue(Command.Cast(_me.Id, Shackle.Slot, V(32, 15)));
        Run((int)Shackle.ArmTicks);
        Assert.That(Standing(Shackle).Count, Is.EqualTo(2), "not armed yet");
        Run(1);
        Assert.That(Standing(Shackle).Count, Is.EqualTo(1));
    }

    [TestCase(0.7f, 0.5f)]
    [TestCase(0.5f, 0.7f)]
    public void Of_two_who_step_on_it_at_once_the_nearer_springs_it(float one, float other)
    {
        Unit second = Claimant("claimant.vesper", TeamId.Team2, V(60, 13));
        Set(_me, Shackle, V(23, 15));
        Run((int)Shackle.ArmTicks);
        _foe.Position = V(23 + one, 15);
        second.Position = V(23 - other, 15);
        Run(1);
        Assert.That((_foe.Health < _foe.Stats.Get(StatId.MaxHealth), second.Health < second.Stats.Get(StatId.MaxHealth)), Is.EqualTo((one < other, other < one)));
    }

    [Test]
    public void It_is_found_only_from_near_or_in_a_light()
    {
        Unit trap = Set(_me, Shackle, V(23, 15));
        _me.Position = V(5, 5);
        _foe.Position = V(23 + Shackle.HiddenBeyond + 0.1f, 15);
        Run(VisionSystem.UpdateTicks);
        Assert.That((_world.CanSee(TeamId.Team2, trap), _world.CanSee(TeamId.Team1, trap)), Is.EqualTo((false, true)));
        _foe.Position = V(23 + Shackle.HiddenBeyond - 0.1f, 15);
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, trap), Is.True);
        _foe.Position = V(30, 15);
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, trap), Is.False);
        Unit levy = _world.Units.Spawn(TeamId.Team2, V(22, 15), 0.4f), fallen = Claimant("claimant.quill", TeamId.Team2, V(24, 15));
        levy.SightRange = 8f;
        _world.Combat.Deal(null, fallen, DamageType.True, 1e6f);
        Run(VisionSystem.UpdateTicks + 1);
        Assert.That((fallen.IsDead, _world.CanSee(TeamId.Team2, trap)), Is.EqualTo((true, false)), "neither a Levy nor the fallen find it");
        Unit candle = Set(_foe, Candle, V(27, 15));
        Assert.That(_world.CanSee(TeamId.Team2, trap), Is.True, "in the light of a candle of theirs");
        _world.Units.Despawn(candle.Id);
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, trap), Is.False);
        _world.Lanterns.Add(TeamId.Team1, V(23, 15), 5f, _world.Tick + 60);
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, trap), Is.False, "our own lantern does not give it away");
        _world.Lanterns.Add(TeamId.Team2, V(24, 15), 5f, _world.Tick + 60);
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, trap), Is.True, "a lantern of theirs");
    }

    [Test]
    public void A_kill_by_it_is_its_owners_even_fallen()
    {
        Set(_me, Shackle, V(23, 15));
        Run((int)Shackle.ArmTicks);
        _world.Combat.Deal(null, _me, DamageType.True, 1e6f);
        Run(2);
        _world.Combat.Deal(null, _foe, DamageType.True, _foe.Health - 5f);
        int gold = _me.Gold;
        _foe.Position = V(23, 15);
        Run(1);
        Assert.That((_foe.IsDead, _foe.Killer), Is.EqualTo((true, _me.Id)));
        Assert.That(_me.Gold, Is.GreaterThan(gold));
    }

    // ---------------------------------------------------------------- Vesper's lantern

    [Test]
    public void Vespers_lantern_puts_out_what_enemies_have_set_down_and_slows_them()
    {
        Unit trap = Set(_foe, Shackle, V(60, 13)), far = Set(_foe, Candle, V(63, 15));
        _me.Position = V(52, 15);
        Unit own = Set(_me, Candle, V(54, 15));
        _me.Abilities.Learn(1);
        _world.Commands.Enqueue(Command.Cast(_me.Id, 1, V(55.5f, 15)));
        Run(2);
        Assert.That((trap.IsAlive, far.IsAlive, own.IsAlive), Is.EqualTo((false, true, true)), "7 m from the spot, and only the enemy's");
        Assert.That(_foe.Statuses.StrongestSlow(_world.Tick), Is.EqualTo(0.2f));
        Assert.That(_me.Statuses.StrongestSlow(_world.Tick), Is.Zero);
        Run(38);
        Assert.That(_foe.Statuses.StrongestSlow(_world.Tick), Is.Zero);
    }

    // ---------------------------------------------------------------- the shop

    [Test]
    public void The_shop_sells_as_many_as_can_be_carried_and_they_take_no_slot()
    {
        RegaliaDefinition piece = Content.Regalia.Get("regalia.watch_candle");
        _me.Position = V(2, 15);
        Pay(_me, 1000);
        for (int i = 1; i <= Content.Devices.Carry; i++)
        {
            Assert.That(_world.Shop!.TryBuy(_world, _me, piece.Index), Is.True);
            Assert.That((_me.Gold, _me.Abilities[Candle.Slot].Rank, _me.Regalia.Count), Is.EqualTo((1000 - i * piece.Cost, i, 0)));
        }
        Assert.That(_world.Shop!.DealFor(_me, piece, _world.Tick).Refusal, Is.EqualTo(ShopRefusal.CarriesEnough));
        Assert.That(_world.Shop.TryBuy(_world, _me, piece.Index), Is.False);
        Assert.That((_me.Gold, _me.Abilities[Shackle.Slot].Rank), Is.EqualTo((1000 - Content.Devices.Carry * piece.Cost, 0)));

        Unit bare = ClaimantSetup.Spawn(_world, Content.Claimants.Get("claimant.quill"), TeamId.Team1, V(2, 15));
        Pay(bare, 1000);
        Assert.That((_world.Shop.TryBuy(_world, bare, piece.Index), bare.Gold), Is.EqualTo((false, 1000)), "one without a slot for it pays nothing");
    }

    // ---------------------------------------------------------------- content

    [TestCase("\"carry\": 2", "\"carry\": 0", "carry must be")]
    [TestCase("\"standing\": 3", "\"standing\": 0", "standing must be")]
    [TestCase("\"reach\": 4", "\"reach\": 0", "reach must be positive and cooldown")]
    [TestCase("\"blows\": 3", "\"blows\": 0", "must be positive")]
    [TestCase("\"sight\": 7.5", "\"sight\": -1", "cannot be negative")]
    [TestCase("device.watch_candle", "watch_candle", "must begin with")]
    [TestCase("device.watch_candle", "device.rusty_shackle", "duplicate device id")]
    [TestCase("\"armSeconds\": 0.5", "\"armSeconds\": -1", "armSeconds not negative")]
    [TestCase("\"amount\": 50", "\"amount\": [50, 60]", "a device has no ranks")]
    [TestCase("\"lights\": true", "\"glows\": true", "glows")]
    [TestCase("\"schema\": 1", "\"schema\": 2", "schema must be 1")]
    public void Wrong_content_is_refused_by_name(string was, string now, string says)
    {
        string json = MatchFactoryTests.Read("devices/devices.json");
        Assert.That(json, Does.Contain(was));
        var e = Assert.Throws<ContentException>(() => DeviceCatalogue.Load(json.Replace(was, now), Content.Effects))!;
        Assert.That(string.Join("\n", e.Errors), Does.Contain(says));
    }

    [TestCase("\"device\": \"device.watch_candle\"", "\"device\": \"device.lamp\"", "no device 'device.lamp'")]
    [TestCase(", \"device\": \"device.watch_candle\"", "", "go together")]
    [TestCase("\"kind\": \"device\", \"cost\": 60,", "\"kind\": \"device\", \"cost\": 60, \"stats\": { \"armor\": 1 },", "no stats")]
    public void The_shop_sells_only_devices_there_are(string was, string now, string says)
    {
        var e = Assert.Throws<ContentException>(() => GameContent.Load(p => p == "regalia/regalia.json" ? MatchFactoryTests.Read(p).Replace(was, now) : MatchFactoryTests.Read(p)))!;
        Assert.That(string.Join("\n", e.Errors), Does.Contain(says).And.Contain("regalia/regalia.json: "));
    }
}
