using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

public class ClientSelfTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    private readonly byte[] _buffer = new byte[64 * 1024];

    private Snapshot Received(World world, TeamId team, Snapshot sent, Snapshot back)
    {
        sent.Capture(world, team, Wire);
        var writer = new BitWriter(_buffer);
        Assert.That(sent.Write(writer), Is.True);
        Assert.That(back.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
        return back;
    }

    /// <summary>
    /// The server's copy is the reference. Every tick of a Medium 5v5, every Claimant, the self its client fills from
    /// the snapshot off the wire is the server's: exactly, but for the place, health, resource and the order's point,
    /// which the wire carries to the centimetre and the whole point; a ready ability is ready from now.
    /// </summary>
    [TestCase(12_000, 4UL)]
    [TestCase(36_000, 5UL, Category = "FullMatch")]
    public void From_snapshots_alone_a_bot_knows_itself_as_the_server_does(int ticks, ulong seed)
    {
        var match = new LiveMatch(seed);
        // From level 6, so the ultimates (the only abilities with a wind-up) are cast too.
        foreach (Unit u in match.Session.Team1.Concat(match.Session.Team2))
            global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(u, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(6));
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        var client = new ClientSelf(Content, Wire);
        var sent = new Snapshot();
        var backs = new[] { new Snapshot(), new Snapshot() };
        var server = new BotSelf();
        var self = new BotSelf();
        int dead = 0, casting = 0, cannotCast = 0, cooling = 0, regalia = 0, hit = 0, spare = 0;
        var orders = new HashSet<OrderType>();
        long fell = ticks / 2; // one falls then, whatever the bots do
        while (match.World.Tick < ticks && !match.World.IsOver)
        {
            match.Step();
            long tick = match.World.Tick;
            if (tick == fell) match.World.Combat.Deal(null, match.Session.Team1[0], global::HollowCrown.Sim.Combat.DamageType.True, 1e6f);
            for (int t = 0; t < 2; t++)
            {
                Snapshot back = Received(match.World, teams[t], sent, backs[t]);
                foreach (Unit u in match.Session.Team(teams[t]))
                {
                    server.CopyFrom(u, tick);
                    Assert.That(client.Fill(self, back, u.Id), Is.True);
                    string? field = Differs(self, server, tick);
                    if (field != null) Assert.Fail($"tick {tick}, {u.Id}: {field}");
                    if (self.IsDead) dead++;
                    if (self.Casting) casting++;
                    if (!self.CanCast) cannotCast++;
                    if (self.Abilities.Any(a => a.IsLearned && !a.IsReady(tick))) cooling++;
                    if (self.Regalia.Any(r => r != null)) regalia++;
                    if (self.LastAttackedAtTick > 0) hit++;
                    if (self.SkillPoints > 0) spare++;
                    orders.Add(self.Order.Type);
                }
            }
        }
        TestContext.Progress.WriteLine($"dead {dead}, casting {casting}, cannot cast {cannotCast}, cooling {cooling}, regalia {regalia}, hit {hit}, spare {spare}, orders {string.Join(",", orders)}");
        Assert.That(new[] { dead, casting, cannotCast, cooling, regalia, hit, spare }, Has.All.GreaterThan(0), "every state came up");
        Assert.That(orders, Is.SupersetOf(new[] { OrderType.None, OrderType.Move, OrderType.Attack, OrderType.Cast, OrderType.Recall }));
    }

    /// <summary>An attack-move (protocol 7) reaches its own client whole: the order, its point and what it is fighting.</summary>
    [Test]
    public void An_attack_move_reaches_its_own_client_with_its_point_and_target()
    {
        var match = new LiveMatch(4);
        match.Step();
        Unit me = match.Session.Team1[0], ally = match.Session.Team1[1];
        var client = new ClientSelf(Content, Wire);
        var self = new BotSelf();
        Snapshot sent = new Snapshot(), back = new Snapshot();

        me.Order = UnitOrder.AttackMoveTo(new Vec2(80.25f, 54.5f));
        Assert.That(client.Fill(self, Received(match.World, TeamId.Team1, sent, back), me.Id), Is.True);
        Assert.That((self.Order.Type, self.Order.Point, self.Order.Target), Is.EqualTo((OrderType.AttackMove, new Vec2(80.25f, 54.5f), UnitId.None)));

        me.Order = UnitOrder.AttackMoveTo(new Vec2(80.25f, 54.5f), ally.Id); // the wire carries any target; the sim never picks an ally
        Assert.That(client.Fill(self, Received(match.World, TeamId.Team1, sent, back), me.Id), Is.True);
        Assert.That((self.Order.Type, self.Order.Point, self.Order.Target), Is.EqualTo((OrderType.AttackMove, new Vec2(80.25f, 54.5f), ally.Id)));
        Assert.That(self.Order.IsAttack, Is.True);
    }

    private static string? Differs(BotSelf c, BotSelf s, long tick)
    {
        if ((c.Id, c.Team, c.Role, c.IsDead, c.Level, c.SkillPoints, c.Gold) != (s.Id, s.Team, s.Role, s.IsDead, s.Level, s.SkillPoints, s.Gold))
            return "identity, life, level, points or gold";
        if (c.Position != Quantize.Point(s.Position)) return "position";
        if (c.Health != (s.IsDead ? 0 : Quantize.ToWhole(s.Health)) || c.MaxHealth != Quantize.ToWhole(s.MaxHealth) ||
            c.Resource != Quantize.ToWhole(s.Resource)) return "health or resource";
        if (c.DraughtTicks != s.DraughtTicks) return "draught";
        if (MathF.Abs(c.Reach - s.Reach) > 0.0051f) return "reach";
        if (c.Calling != s.Calling) return "role";
        if (c.LastAttackedAtTick != s.LastAttackedAtTick) return "last hit";
        if (c.Order.Type != s.Order.Type || c.Order.Target != s.Order.Target || c.Order.Slot != s.Order.Slot ||
            c.Order.Point != Quantize.Point(s.Order.Point)) return $"order {c.Order} vs {s.Order}";
        if (c.Casting != s.Casting || c.CanCast != s.CanCast || c.CanMove != s.CanMove) return "casting";
        for (int a = 0; a < AbilitySlots.Count; a++)
        {
            BotAbility x = c.Abilities[a], y = s.Abilities[a];
            if (x.Definition != y.Definition || x.Rank != y.Rank || x.IsReady(tick) != y.IsReady(tick) ||
                (!y.IsReady(tick) && x.ReadyAtTick != y.ReadyAtTick)) return $"ability {a}";
        }
        for (int r = 0; r < Inventory.Slots; r++) if (c.Regalia[r] != s.Regalia[r]) return $"Regalia {r}";
        return null;
    }

    /// <summary>A wind-up on the first slot counts as a cast (no first ability winds up today: this content's does).</summary>
    [Test]
    public void A_wind_up_on_any_slot_is_a_cast()
    {
        GameContent content = GameContent.Load(p => p == "abilities/claimants.json"
            ? MatchFactoryTests.Read(p).Replace("{\"id\": \"vesper.wick_bolt\", \"targeting\": {\"type\": \"Direction\", \"range\": 9}, ",
                "{\"id\": \"vesper.wick_bolt\", \"targeting\": {\"type\": \"Direction\", \"range\": 9}, \"castTime\": 0.5, ")
            : MatchFactoryTests.Read(p));
        var wire = new WireContent(content);
        MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
        World world = session.World;
        Unit vesper = session.Team1[0];
        world.Commands.Enqueue(Command.LevelUp(vesper.Id, 0));
        session.Match.Step();
        world.Commands.Enqueue(Command.Cast(vesper.Id, 0, vesper.Position + new Vec2(3f, 0f), UnitId.None));
        session.Match.Step();
        Assert.That((vesper.Casting.IsActive, vesper.Casting.Slot), Is.EqualTo((true, 0)), "winding up its first ability");
        var sent = new Snapshot();
        sent.Capture(world, TeamId.Team1, wire);
        var writer = new BitWriter(_buffer);
        Assert.That(sent.Write(writer), Is.True);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(_buffer, writer.ByteCount), wire), Is.True);
        var self = new BotSelf();
        Assert.That(new ClientSelf(content, wire).Fill(self, back, vesper.Id) && self.Casting, Is.True);
    }

    [Test]
    public void Every_kind_of_order_comes_back_as_given()
    {
        var match = new LiveMatch(4);
        match.To(30);
        var client = new ClientSelf(Content, Wire);
        Unit mine = match.Session.Team1[0], theirs = match.Session.Team2[0];
        var self = new BotSelf();
        var orders = new[]
        {
            UnitOrder.None, UnitOrder.MoveTo(new Vec2(40.25f, 33.5f)), UnitOrder.AttackUnit(theirs.Id),
            UnitOrder.CastAbility(2, new Vec2(41f, 30.75f), theirs.Id), UnitOrder.ClaimCrown(), UnitOrder.RecallHome(),
        };
        foreach (UnitOrder order in orders)
        {
            mine.Order = order;
            Snapshot back = Received(match.World, TeamId.Team1, new Snapshot(), new Snapshot());
            Assert.That(client.Fill(self, back, mine.Id), Is.True);
            Assert.That((self.Order.Type, self.Order.Target, self.Order.Slot, self.Order.Point),
                Is.EqualTo((order.Type, order.Target, order.Slot, order.Point)), order.ToString());
        }
    }

    [Test]
    public void Another_teams_Claimant_is_not_filled_and_filling_allocates_nothing()
    {
        var match = new LiveMatch(4);
        match.To(300);
        var client = new ClientSelf(Content, Wire);
        Snapshot back = Received(match.World, TeamId.Team1, new Snapshot(), new Snapshot());
        var self = new BotSelf();
        Unit mine = match.Session.Team1[0], theirs = match.Session.Team2[0];
        Assert.That(client.Fill(self, back, theirs.Id), Is.False);
        Assert.That(self.Id, Is.EqualTo(default(UnitId)), "changing nothing");
        Assert.That(client.Fill(self, back, mine.Id), Is.True);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) client.Fill(self, back, mine.Id);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        Assert.Throws<ArgumentNullException>(() => client.Fill(null!, back, mine.Id));
        Assert.Throws<ArgumentNullException>(() => client.Fill(self, null!, mine.Id));
        Assert.Throws<ArgumentNullException>(() => new ClientSelf(null!, Wire));
        Assert.Throws<ArgumentNullException>(() => new ClientSelf(Content, null!));
    }
}
