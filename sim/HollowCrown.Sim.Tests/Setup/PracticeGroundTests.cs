using System;
using System.Linq;
using HollowCrown.Server;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Setup;

/// <summary>M10: a match to try a Claimant in, alone, against dummies.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PracticeGroundTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private const float Hair = 0.001f;

    private readonly MatchSession _session = PracticeGround.Create(Content, MatchConfig.Standard(3, 1));
    private World World => _session.World;
    private PracticeGround Ground => World.Practice!;
    private Unit Me => _session.Team1[0];
    private Unit Friend => _session.Team1[1];
    private Unit Foe => _session.Team2[1];

    private void Steps(int ticks)
    {
        for (int i = 0; i < ticks; i++) _session.Match.Step();
    }

    /// <summary>Whether the match grants it.</summary>
    private bool Asks(Command command)
    {
        long before = World.Commands.Rejected;
        World.Commands.Enqueue(command);
        Steps(1);
        return World.Commands.Rejected == before;
    }

    private bool Asks(PracticeAsk ask, Unit? who = null) => Asks(Command.Practise((who ?? Me).Id, ask));

    private static float Most(Unit u) => u.Stats.Get(StatId.MaxHealth);

    [Test]
    public void All_stand_face_to_face_in_the_middle_and_nothing_happens()
    {
        Vec2 middle = Content.Map.Lanes[0].Waypoints[1];
        Unit[] all = _session.Team1.Concat(_session.Team2).ToArray();
        Vec2[] at = all.Select(u => u.Position).ToArray();
        for (int i = 0; i < 3; i++)
        {
            Assert.That(Vec2.Distance(at[i], middle + new Vec2(-5f, 2.5f * (i - 1))), Is.LessThan(Hair));
            Assert.That(Vec2.Distance(at[3 + i], middle + new Vec2(5f, 2.5f * (i - 1))), Is.LessThan(Hair));
            Assert.That((all[i].Facing, all[3 + i].Facing), Is.EqualTo((new Vec2(1f, 0f), new Vec2(-1f, 0f))));
        }
        while (World.TimeSeconds < 100) Steps(1);
        Assert.That(all.Select(u => u.Position), Is.EqualTo(at));
        Assert.That(all.All(u => Ground.IsDummy(u) && u.Health == Most(u) && u.Stats.Level == 1), Is.True);
        foreach (Unit u in World.Units) Assert.That(u.Brain.Kind, Is.Not.EqualTo(BrainKind.Levy), "unasked");
        Assert.That(World.CanSee(TeamId.Team1, Foe), Is.True);
    }

    [Test]
    public void Whoever_gives_an_order_is_a_player_and_comes_back_at_its_fountain()
    {
        Vec2 spot = Me.Position;
        Assert.That(Me.RespawnPoint, Is.EqualTo(spot));
        Assert.That(Asks(Command.Cast(Me.Id, 99, spot)), Is.False);
        Assert.That(Ground.IsDummy(Me), Is.True, "nothing came of it");
        Assert.That(Asks(Command.Move(Me.Id, spot + new Vec2(3f, 0f))), Is.True);
        Assert.That((Ground.IsDummy(Me), Ground.IsDummy(Friend), Ground.IsDummy(Foe)), Is.EqualTo((false, true, true)));
        Steps(200);
        Assert.That(Vec2.Distance(Me.Position, spot + new Vec2(3f, 0f)), Is.LessThan(0.3f), "and is never put back");
        World.Combat.Deal(null, Me, DamageType.True, 1e6f);
        Steps(PracticeGround.FallenTicks);
        Assert.That(Me.IsDead, Is.True);
        Steps(2);
        Assert.That((Me.IsDead, Vec2.Distance(Me.Position, Content.Map.Spawns.Single(s => s.Team == TeamId.Team1).Position) < 4f), Is.EqualTo((false, true)));
    }

    [Test]
    public void A_dummy_left_alone_is_whole_again_in_its_place()
    {
        Vec2 spot = Foe.Position;
        Steps(5);
        World.Combat.Deal(null, Foe, DamageType.True, 200f);
        Steps(PracticeGround.CalmTicks / 2);
        World.Combat.Deal(null, Foe, DamageType.True, 100f);
        Foe.Position = spot + new Vec2(3f, 0f); // pushed
        Foe.Order = UnitOrder.AttackUnit(Me.Id); // whatever could make it
        Steps(PracticeGround.CalmTicks - 2);
        Assert.That(Foe.Health, Is.LessThan(Most(Foe) - 200f), "not while it is being hit");
        Steps(3);
        Assert.That((Foe.Health, Foe.Position, Foe.Order.Type), Is.EqualTo((Most(Foe), spot, OrderType.None)));
    }

    [Test]
    public void A_dummy_of_two_bodies_is_whole_again_in_both()
    {
        MatchConfig config = MatchConfig.Standard(3, 1);
        config.Team2 = new[] { "claimant.odo", config.Team2[1], config.Team2[2] };
        MatchSession session = PracticeGround.Create(Content, config);
        Unit odo = session.Team2[0], fen = odo.BodyAt(1)!;
        void Wait(int ticks) { for (int i = 0; i < ticks; i++) session.Match.Step(); }
        Wait(5);
        session.World.Combat.Deal(null, fen, DamageType.True, 200f);
        Wait(PracticeGround.CalmTicks - 2);
        Assert.That(fen.Health, Is.LessThan(fen.MaxHealth - 150f));
        Wait(4);
        Assert.That((odo.Health, fen.Health), Is.EqualTo((odo.MaxHealth, fen.MaxHealth)));
    }

    [Test]
    public void One_that_falls_stands_up_where_it_stood()
    {
        Vec2 spot = Foe.Position;
        Steps(5);
        World.Combat.Deal(null, Foe, DamageType.True, 1e6f);
        Steps(PracticeGround.FallenTicks);
        Assert.That(Foe.IsDead, Is.True);
        Steps(2);
        Assert.That((Foe.IsDead, Foe.Position, Foe.Health), Is.EqualTo((false, spot, Most(Foe))));
    }

    [Test]
    public void Beside_a_player_they_are_half_whole_so_there_is_somebody_to_heal()
    {
        Assert.That(Asks(Command.Stop(Me.Id)), Is.True);
        Steps(2);
        Assert.That((Friend.Health, Foe.Health, Me.Health), Is.EqualTo((0.5f * Most(Friend), Most(Foe), Most(Me))).Within(1f));
        World.Combat.Heal(null, Friend, 150f);
        Steps(PracticeGround.CalmTicks - 2);
        Assert.That(Friend.Health, Is.GreaterThan(0.5f * Most(Friend) + 149f), "to be seen");
        Steps(3);
        Assert.That(Friend.Health, Is.EqualTo(0.5f * Most(Friend)).Within(1f));
    }

    [Test]
    public void Levels_and_gold_are_for_the_asking_and_the_dummies_rise_too()
    {
        Assert.That(Asks(PracticeAsk.Level), Is.True);
        Steps(1);
        Assert.That((Me.Stats.Level, Friend.Stats.Level, Foe.Stats.Level, Me.SkillPoints), Is.EqualTo((2, 2, 2, 2)));
        Assert.That(Asks(PracticeAsk.LastLevel), Is.True);
        Steps(PracticeGround.CalmTicks + 2);
        Assert.That((Me.Stats.Level, Friend.Stats.Level, Foe.Stats.Level, Foe.Health), Is.EqualTo((18, 18, 18, Most(Foe))));
        Assert.That((Asks(PracticeAsk.Level), Asks(PracticeAsk.LastLevel)), Is.EqualTo((false, false)));
        int had = Me.Gold;
        Assert.That(Asks(PracticeAsk.Gold), Is.True);
        Assert.That(Me.Gold - had, Is.InRange(PracticeGround.Gold, PracticeGround.Gold + 5));
        int times = 0;
        while (times < 50 && Asks(PracticeAsk.Gold)) times++;
        Assert.That((times, Me.Gold), Is.EqualTo((19, times * PracticeGround.Gold + had + PracticeGround.Gold)).Within(200), "more than anybody can spend, and no end of it");
    }

    [Test]
    public void Health_and_mana_come_back_but_nobody_from_the_dead()
    {
        Steps(1);
        World.Combat.Deal(null, Me, DamageType.True, 300f);
        Me.AddResource(-100f);
        Assert.That(Asks(PracticeAsk.Health), Is.True);
        Assert.That((Me.Health, Me.Resource), Is.EqualTo((Most(Me), Me.Stats.Get(StatId.MaxResource))));
        World.Combat.Deal(null, Me, DamageType.True, 1e6f);
        Steps(1);
        Assert.That((Asks(PracticeAsk.Health), Asks(PracticeAsk.Gather), Asks(PracticeAsk.Gold)), Is.EqualTo((false, false, true)));
    }

    [Test]
    public void Without_cooldowns_all_is_ready_at_once_and_costs_nothing()
    {
        Unit ilse = _session.Team1.Single(u => u.Archetype == "claimant.ilse");
        Assert.That(Asks(PracticeAsk.LastLevel, ilse), Is.True);
        for (int i = 0; i < 5; i++) World.Commands.Enqueue(Command.LevelUp(ilse.Id, 0));
        Steps(1);
        int Casts()
        {
            int casts = 0;
            for (int t = 0; t < 90; t++)
            {
                if (ilse.Abilities[0].IsReady(World.Tick + 1) && !ilse.Casting.IsActive && ++casts > 0)
                    World.Commands.Enqueue(Command.Cast(ilse.Id, 0, Foe.Position, Foe.Id));
                Steps(1);
            }
            return casts;
        }
        int few = Casts();
        Assert.That(Asks(PracticeAsk.CooldownsOff, ilse), Is.True);
        Steps(1);
        Assert.That(Casts(), Is.GreaterThan(3 * few));
        Steps(30);
        Assert.That((ilse.Resource, ilse.Abilities[0].IsReady(World.Tick)), Is.EqualTo((ilse.Stats.Get(StatId.MaxResource), true)));
        Assert.That(Asks(PracticeAsk.CooldownsOn, ilse), Is.True);
        Assert.That(Casts(), Is.LessThanOrEqualTo(few + 1));
    }

    [Test]
    public void Levies_come_when_asked_for_and_go_when_not()
    {
        int Levies()
        {
            int levies = 0;
            foreach (Unit u in World.Units) if (u.Brain.Kind == BrainKind.Levy) levies++;
            return levies;
        }
        while (World.TimeSeconds < 60) Steps(1);
        Assert.That((Ground.HasLevies, Levies()), Is.EqualTo((false, 0)));
        Assert.That(Asks(PracticeAsk.LeviesOn), Is.True);
        Steps(35 * SimInfo.TicksPerSecond);
        Assert.That((Ground.HasLevies, Levies() > 10), Is.EqualTo((true, true)));
        Assert.That(Asks(PracticeAsk.LeviesOff), Is.True);
        Assert.That((Ground.HasLevies, Levies()), Is.EqualTo((false, 0)));
        Steps(35 * SimInfo.TicksPerSecond);
        Assert.That(Levies(), Is.Zero);
    }

    [Test]
    public void Levies_go_past_the_dummies()
    {
        Assert.That(Asks(PracticeAsk.LeviesOn), Is.True);
        Steps(60 * SimInfo.TicksPerSecond);
        Me.Position = new Vec2(20f, 64f);
        float least = 1f, far = 0f;
        for (int t = 0; t < 60 * SimInfo.TicksPerSecond; t++)
        {
            Steps(1);
            foreach (Unit u in _session.Team2) least = Math.Min(least, u.Health / Most(u));
            foreach (Unit u in World.Units) if (u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team1) far = Math.Max(far, u.Position.X);
        }
        Assert.That((least, far > 105f), Is.EqualTo((1f, true)));
    }

    /// <summary>How far one comes that way, of the seven metres they gather at.</summary>
    private Vec2 Ahead(Vec2 from, Vec2 facing)
    {
        World.Navigation!.TryMoveStraight(from, facing * PracticeGround.Ahead, out Vec2 reached);
        return reached;
    }

    /// <summary>In the open, in a corner of the base, in the jungle, close to a wall: wherever a player may stand and however look.</summary>
    [Test]
    public void They_gather_where_the_player_looks_and_never_behind_a_wall()
    {
        var random = new Pcg32(5, 5);
        int full = 0, turned = 0, places = 0;
        while (places < 200)
        {
            var at = new Vec2(random.NextFloat() * Content.Map.Width, random.NextFloat() * Content.Map.Height);
            if (!World.Navigation!.IsOpen(at)) continue;
            places++;
            float turn = random.NextFloat() * 6.28f;
            Me.Position = at;
            Me.Facing = new Vec2(MathF.Cos(turn), MathF.Sin(turn));
            Assert.That(Ground.Grant(World, Me, (int)PracticeAsk.Gather), Is.True);
            Assert.That(Me.Position, Is.EqualTo(at), "who asks stays");
            float least = _session.Team2.Min(u => Vec2.Distance(u.Position, at)), most = _session.Team2.Max(u => Vec2.Distance(u.Position, at));
            if (least > 6.4f && most < 7.6f) full++;
            if (Vec2.Distance(Ahead(at, Me.Facing), at) < 5f && least > 6.4f) turned++;
            foreach (Unit u in _session.Team2.Append(Friend))
            {
                Assert.That(World.Navigation.IsOpen(u.Position), Is.True, $"{at}: {u.Archetype}");
                Assert.That(Vec2.Distance(u.Position, at), Is.LessThan(8f));
            }
        }
        Assert.That(full, Is.GreaterThan(190), "nearly always there is room for the three of them");
        Assert.That(turned, Is.GreaterThan(20), "where there is none ahead they stand to a side");
        TestContext.Out.WriteLine($"of {places}: {full} with room for all, {turned} beside a wall");
    }

    [Test]
    public void In_the_open_they_stand_before_the_player_and_its_own_behind()
    {
        Assert.That(Asks(PracticeAsk.LastLevel), Is.True);
        Me.Position = new Vec2(100f, 64f);
        Me.Facing = new Vec2(-1f, 0f);
        World.Combat.Deal(null, Foe, DamageType.True, 100f);
        Assert.That(Asks(PracticeAsk.Gather), Is.True);
        Assert.That(_session.Team2.Select(u => Vec2.Distance(u.Position, new Vec2(93f, u.Position.Y))), Is.All.LessThan(Hair));
        Assert.That(_session.Team2.Select(u => MathF.Round(u.Position.Y, 2)).OrderBy(y => y), Is.EqualTo(new[] { 61.5f, 64f, 66.5f }));
        Assert.That(_session.Team2.Select(u => u.Facing.X), Is.All.EqualTo(1f).Within(Hair), "looking back at it");
        Assert.That(_session.Team1.Skip(1).Select(u => u.Position.X), Is.All.EqualTo(103f).Within(Hair));
        Steps(2);
        Assert.That((Foe.Health, Foe.RespawnPoint), Is.EqualTo((Most(Foe), Foe.Position)), "whole at once, and this is its place now");
    }

    [Test]
    public void No_Bulwark_shoots_at_a_dummy_but_it_does_at_a_player()
    {
        Unit bulwark = null!;
        foreach (Unit u in World.Units) if (u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team1 && Vec2.Distance(u.Position, new Vec2(81f, 64f)) < 0.1f) bulwark = u;
        Me.Position = bulwark.Position + new Vec2(-4f, 3f);
        Me.Facing = new Vec2(1f, 0f);
        Assert.That(Asks(PracticeAsk.Gather), Is.True);
        Assert.That(bulwark.EdgeDistanceTo(Foe), Is.LessThan(bulwark.Stats.Get(StatId.AttackRange)));
        Steps(90);
        Assert.That((bulwark.Order.Type, Foe.Health), Is.EqualTo((OrderType.None, Most(Foe))));
        Assert.That(Asks(Command.Stop(Foe.Id)), Is.True);
        Steps(BulwarkSystem.ScanTicks);
        Assert.That(bulwark.Order.Target, Is.EqualTo(Foe.Id));
        Steps(60);
        Assert.That(Foe.Health, Is.LessThan(Most(Foe)));
    }

    [Test]
    public void The_shop_sells_wherever_one_stands()
    {
        int boots = Content.Regalia.Get("regalia.pilgrim_boots").Index;
        Assert.That(Asks(PracticeAsk.Gold), Is.True);
        Assert.That((Asks(Command.Buy(Me.Id, boots)), Me.Regalia[0]?.Index), Is.EqualTo((true, boots)));
        MatchSession match = MatchFactory.Create(Content, MatchConfig.Standard(3, 1));
        Unit one = match.Team1[0];
        one.Position = Me.Position;
        match.World.Commands.Enqueue(Command.Buy(one.Id, boots));
        match.Match.Step();
        Assert.That(one.Regalia[0], Is.Null);
    }

    [Test]
    public void In_any_other_match_and_for_nonsense_there_is_nothing_to_ask()
    {
        Assert.That(Asks(Command.Practise(Me.Id, PracticeAsk.Last + 1)), Is.False);
        Assert.That(Asks(Command.FromParts(CommandType.Practise, Me.Id, Vec2.Zero, UnitId.None, -1)), Is.False);
        MatchSession match = MatchFactory.Create(Content, MatchConfig.Standard(3, 1));
        Assert.That(match.World.Practice, Is.Null);
        match.World.Commands.Enqueue(Command.Practise(match.Team1[0].Id, PracticeAsk.LastLevel));
        match.Match.Step();
        Assert.That((match.World.Commands.Rejected, match.Team1[0].Stats.Level), Is.EqualTo((1L, 1)));
        Assert.Throws<ArgumentException>(() => PracticeGround.Create(Content, MatchConfig.Standard(1, 1)));
    }

    [Test]
    public void How_it_is_set_and_where_its_dummies_belong_is_state_like_any_other()
    {
        var hasher = new StateHasher();
        ulong before = hasher.Hash(World);
        Assert.That(hasher.Hash(PracticeGround.Create(Content, MatchConfig.Standard(3, 1)).World), Is.EqualTo(before));
        foreach (PracticeAsk ask in new[] { PracticeAsk.CooldownsOff, PracticeAsk.LeviesOn, PracticeAsk.Gather })
        {
            Assert.That(Ground.Grant(World, Me, (int)ask), Is.True);
            ulong after = hasher.Hash(World);
            Assert.That(after, Is.Not.EqualTo(before), ask.ToString());
            before = after;
        }
    }

    [Test]
    public void It_allocates_nothing_while_it_goes_on()
    {
        Assert.That(Asks(PracticeAsk.CooldownsOff), Is.True);
        Steps(200);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int t = 0; t < 600; t++)
        {
            if (t % 60 == 0) World.Commands.Enqueue(Command.Practise(Me.Id, PracticeAsk.Gather));
            if (t % 60 == 30) World.Combat.Deal(null, Foe, DamageType.True, 50f);
            _session.Match.Step();
        }
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void The_server_plays_it_when_asked_with_the_players_where_they_look_for_themselves()
    {
        Program.Options o = Program.Parse(new[] { "--practice", "--pick", "nell,quill,wren" });
        Assert.That((o.Size, Program.MatchOptions(o).Practice, Program.MatchOptions(Program.Parse(Array.Empty<string>())).Practice), Is.EqualTo((3, true, false)));
        MatchConfig config = Program.Practising(Content, o);
        Assert.That((config.Team1[0], config.Team2[0], config.Team1[1], config.Team1.Count, config.Team2.Count), Is.EqualTo(("claimant.nell", "claimant.quill", "claimant.wren", 3, 3)));
        Assert.That(config.Team1.Concat(config.Team2), Is.Unique);
        Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--practice", "--fight" }));
        Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--practice", "--replay", "a.hcr" }));
        Assert.Throws<ArgumentException>(() => Program.Practising(Content, Program.Parse(new[] { "--practice", "--pick", "nell,quill,wren,rook,kesh,ilse,hugh" })));
        var server = new MatchServer(Content, config, new global::HollowCrown.Sim.Tests.Server.MatchServerTests.MemoryTransport(), Program.MatchOptions(o));
        server.Tick();
        Assert.That((server.World.Practice != null, server.Driver == null, server.Recording == null), Is.EqualTo((true, true, true)));
    }
}
