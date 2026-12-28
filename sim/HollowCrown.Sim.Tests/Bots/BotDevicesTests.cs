using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>What bots do with candles and traps: buy them, set them down where they serve, and break the enemy's.</summary>
public class BotDevicesTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly DeviceDefinition Candle = Content.Devices[0], Shackle = Content.Devices[1];
    /// <summary>One in the crossing between the lanes, with open ground to the north of it.</summary>
    private static Vec2 Bush => BotDevices.Hideouts(Content.Map).OrderBy(p => Vec2.Distance(p, new Vec2(107f, 17f))).First();

    private World _world = null!;
    private MatchSession _s = null!;
    private Unit _me = null!;
    private BotDriver _driver = null!;

    [SetUp]
    public void SetUp()
    {
        var (s, bots) = BotMatchTests.Seat(1, seed: 4, (u, seat, phase) => new UtilityBot(u, seat, phase, UtilityBotTests.Instant));
        (_s, _world, _me) = (s, s.World, s.Team1[0]);
        _driver = new BotDriver(_world, new[] { bots.First(b => b.Unit == _me.Id) });
        _me.SkillPoints = 0;
        _me.Position = Bush + new Vec2(0f, 3.5f);
    }

    private void Play(float seconds)
    {
        for (int i = 0; i < seconds * 30; i++)
        {
            _driver.Think();
            _s.Match.Step();
        }
    }

    private List<Unit> Standing(DeviceDefinition device)
    {
        var found = new List<Unit>();
        foreach (Unit u in _world.Units) if (u.Device.Definition == device) found.Add(u);
        return found;
    }

    private Unit Foe(Vec2 offset)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, _me.Position + offset, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 3000f);
        u.RestoreFullHealth();
        return u;
    }

    [Test]
    public void The_middle_of_every_bush_is_inside_it_and_can_be_stood_on()
    {
        Vec2[] spots = BotDevices.Hideouts(Content.Map);
        Assert.That(spots, Has.Length.EqualTo(Content.Map.Brush.Count).And.Contains(Bush));
        Assert.That(spots.Select(s => _world.Vision!.BrushAt(s)), Is.EqualTo(Enumerable.Range(0, spots.Length)));
        Assert.That(spots.All(s => _world.Navigation!.IsOpen(s)), Is.True);
    }

    [Test]
    public void Passing_a_bush_it_sets_one_of_each_down_in_it_and_keeps_the_rest()
    {
        for (int i = 0; i < 2; i++) foreach (DeviceDefinition d in new[] { Candle, Shackle }) _me.Abilities.Learn(d.Slot);
        Unit foe = _s.Team2[0];
        foe.Abilities.Learn(Candle.Slot);
        foe.Position = Bush + new Vec2(0f, 6f);
        _world.Commands.Enqueue(Command.Cast(foe.Id, Candle.Slot, Bush + new Vec2(0f, 3f)));
        for (int i = 0; i < 2; i++) _s.Match.Step();
        foe.Position = foe.RespawnPoint;
        for (int i = 0; i < 5; i++) _s.Match.Step();
        Assert.That(_world.CanSee(TeamId.Team1, Standing(Candle).Single()), Is.True, "one of the enemy's, which is no reason not to");
        for (int i = 0; i < 60; i++) // it would walk on
        {
            _me.Position = Bush + new Vec2(0f, 3.5f);
            Play(1f / 30f);
        }
        foreach (DeviceDefinition d in new[] { Candle, Shackle })
        {
            Assert.That(Standing(d).Where(u => u.Team == TeamId.Team1).Select(u => (u.Position, u.Team)), Is.EqualTo(new[] { (Bush, TeamId.Team1) }), d.Id);
            Assert.That(_me.Abilities[d.Slot].Rank, Is.EqualTo(1), $"{d.Id}: a second one there would be wasted");
        }
    }

    [Test]
    public void With_an_enemy_Claimant_near_it_has_no_time_for_that()
    {
        _me.Abilities.Learn(Candle.Slot);
        _me.Abilities.Learn(Shackle.Slot);
        Foe(new Vec2(4f, 0f));
        for (int i = 0; i < 5; i++) _s.Match.Step(); // until it is seen
        Play(0.3f);
        Assert.That(Standing(Candle).Count + Standing(Shackle).Count, Is.Zero);
    }

    [TestCase(2f, 1)]
    [TestCase(9f, 0)]
    public void Chased_it_drops_a_trap_at_its_feet(float behind, int traps)
    {
        _me.Position = Content.Map.Centre; // no bush in reach
        _me.Abilities.Learn(Candle.Slot);
        _me.Abilities.Learn(Shackle.Slot);
        _me.Abilities.Learn(Shackle.Slot);
        Unit foe = Foe(new Vec2(0f, behind));
        _world.Combat.Deal(null, _me, DamageType.True, _me.Health * 0.9f);
        for (int t = 0; t < 45; t++) // time enough for a second, but not way enough
        {
            foe.Position = _me.Position + new Vec2(0f, behind);
            Play(1f / 30f);
        }
        Assert.That((Standing(Shackle).Count, Standing(Candle).Count), Is.EqualTo((traps, 0)));
        if (traps > 0) Assert.That(Vec2.Distance(Standing(Shackle)[0].Position, Content.Map.Centre), Is.LessThan(1f));
    }

    [Test]
    public void It_buys_one_candle_with_what_is_left_and_only_a_supporter_a_trap()
    {
        var self = new BotSelf();
        int candle = Content.Regalia.Get("regalia.watch_candle").Index, shackle = Content.Regalia.Get("regalia.rusty_shackle").Index;
        self.CopyFrom(_me, _world.Tick);
        int ToBuy(int purse)
        {
            self.Gold = purse;
            return BotDevices.ToBuy(Content.Regalia, self);
        }
        foreach (global::HollowCrown.Sim.Claimants.ClaimantRole role in Enum.GetValues<global::HollowCrown.Sim.Claimants.ClaimantRole>())
        {
            self.Abilities[Candle.Slot].Rank = self.Abilities[Shackle.Slot].Rank = 0;
            self.Calling = role;
            Assert.That((ToBuy(59), ToBuy(60)), Is.EqualTo((-1, candle)), $"{role}");
            self.Abilities[Candle.Slot].Rank = 1; // it could carry two, but saves for its Regalia
            Assert.That((ToBuy(79), ToBuy(80)), Is.EqualTo((-1, role == global::HollowCrown.Sim.Claimants.ClaimantRole.Support ? shackle : -1)), $"{role}");
            self.Abilities[Shackle.Slot].Rank = 1;
            Assert.That(ToBuy(9999), Is.EqualTo(-1), $"{role}");
        }
    }

    /// <summary>Ten minutes of a Medium 5v5: both teams use both, traps are sprung, and some of what is found is broken. (Not in every match: of four tried, 4 to 7, no trap was sprung in the first.)</summary>
    [Test]
    public void In_a_match_both_teams_use_them()
    {
        var match = new LiveMatch(6);
        var known = new Dictionary<UnitId, (DeviceDefinition Device, TeamId Team, long Since)>();
        var set = new Dictionary<(string, TeamId), int>();
        int early = 0;
        while (match.World.Tick < 10 * 1800 && !match.World.IsOver)
        {
            match.Step();
            foreach (Unit u in match.World.Units)
                if (u.Device.Definition != null && known.TryAdd(u.Id, (u.Device.Definition, u.Team, match.World.Tick)))
                    set[(u.Device.Definition.Id, u.Team)] = set.GetValueOrDefault((u.Device.Definition.Id, u.Team)) + 1;
            foreach (UnitId gone in known.Keys.Where(id => !match.World.Units.TryGet(id, out _)).ToArray())
            {
                if (known[gone].Device == Shackle && match.World.Tick - known[gone].Since < Shackle.LastsTicks - 1) early++;
                known.Remove(gone);
            }
        }
        string all = string.Join(", ", set) + $"; traps gone before their time {early}";
        TestContext.Out.WriteLine(all);
        Assert.That(set, Has.Count.EqualTo(4), all);
        Assert.That(set.Values, Has.All.InRange(2, 60), all);
        Assert.That(early, Is.GreaterThan(0), all);
    }
}
