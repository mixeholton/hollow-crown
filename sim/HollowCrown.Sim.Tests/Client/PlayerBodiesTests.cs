using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Server;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Several bodies under one player, as that player and the others see them: Odo and Fen, the Sawyers.</summary>
public class PlayerBodiesTests
{
    private const string Sawyers = "claimant.odo";
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly ClaimantKits Kits = new ClaimantKits(Content, Wire);
    private static readonly UnitId Me = new UnitId(3, 1);
    private static readonly Vec2 Here = new Vec2(10, 10), Ground = new Vec2(14, 12);

    private static PlayerControls Keys(string who, Pointed at = default)
    {
        var keys = new PlayerControls(Kits, Me, TeamId.Team1);
        keys.Frame(Wire.ArchetypeIndex(who), Here, true, Ground, at);
        return keys;
    }

    private static Command Last(PlayerControls keys) => keys.Command(keys.CommandCount - 1);

    // ---------------------------------------------------------------- whom the clicks are for

    [Test]
    public void One_key_goes_from_all_to_the_other_and_on_and_another_back_to_all()
    {
        PlayerControls keys = Keys(Sawyers);
        Assert.That((keys.BodyCount, keys.Led, keys.Leads(0), keys.Leads(1), keys.Leads(2)), Is.EqualTo((2, 0, true, true, false)));
        var led = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            keys.LeadOther();
            led.Add(keys.Led);
        }
        Assert.That(led, Is.EqualTo(new[] { 2, 1, 2, 1 }));
        Assert.That((keys.Leads(0), keys.Leads(1)), Is.EqualTo((true, false)));
        keys.LeadAll();
        Assert.That((keys.Led, keys.CommandCount), Is.EqualTo((0, 0)), "nothing of it is the server's business");
    }

    [Test]
    public void Every_order_says_whom_it_is_for()
    {
        PlayerControls keys = Keys(Sawyers);
        keys.LeadOther();
        keys.Secondary();
        Assert.That((Last(keys).Type, Last(keys).Body), Is.EqualTo((CommandType.Move, 2)));
        keys.Stop();
        Assert.That((Last(keys).Type, Last(keys).Body), Is.EqualTo((CommandType.Stop, 2)));
        keys.MapOrder(Ground);
        Assert.That((Last(keys).Type, Last(keys).Body), Is.EqualTo((CommandType.Move, 2)));
        keys.LeadOther();
        keys.AttackMoveKey();
        keys.Primary();
        Assert.That((Last(keys).Type, Last(keys).Body), Is.EqualTo((CommandType.AttackMove, 1)));
        keys.AttackMoveKey();
        keys.MapConfirm(Ground);
        Assert.That((Last(keys).Type, Last(keys).Body), Is.EqualTo((CommandType.AttackMove, 1)));
        keys.LeadAll();
        keys.Secondary();
        Assert.That((Last(keys).Type, Last(keys).Body), Is.EqualTo((CommandType.Move, 0)));
        keys = Keys(Sawyers, new Pointed(new UnitId(9, 1), TeamId.Team2, Ground));
        keys.LeadOther();
        keys.Secondary();
        Assert.That((Last(keys).Type, Last(keys).Body, Last(keys).Target), Is.EqualTo((CommandType.Attack, 2, new UnitId(9, 1))));
    }

    [Test]
    public void Whoever_has_one_body_leads_it_and_the_keys_do_nothing()
    {
        PlayerControls keys = Keys("claimant.quill");
        keys.LeadOther();
        keys.Secondary();
        Assert.That((keys.BodyCount, keys.Led, keys.Leads(0), Last(keys).Body), Is.EqualTo((1, 0, false, 0)));
        keys = Keys(Sawyers);
        keys.LeadOther();
        keys.Frame(Wire.ArchetypeIndex("claimant.quill"), Here, true, Ground, default);
        Assert.That(keys.Led, Is.Zero, "somebody else now");
    }

    // ---------------------------------------------------------------- what is seen

    /// <summary>A match one against one on open ground, seen from both sides.</summary>
    private sealed class Match
    {
        public readonly MatchSession Session;
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        public readonly Snapshot Seen = new Snapshot();
        public readonly UnitScene Units = new UnitScene(new UnitLooks(Content, Wire));
        public readonly CastScene Casts = new CastScene(new EffectLooks(Content, Wire));
        public readonly MarksScene Marks = new MarksScene();
        public readonly HitScene Hits = new HitScene();
        public readonly SnapshotInterpolator Now = new SnapshotInterpolator();
        private readonly SnapshotHistory _mine = new SnapshotHistory(), _theirs = new SnapshotHistory();
        public readonly Unit Me, Fen, Foe;

        public Match(int level = 6, string foe = "claimant.grael")
        {
            MatchConfig config = MatchConfig.Standard(1, 5);
            (config.Team1, config.Team2) = (new[] { Sawyers }, new[] { foe });
            Session = MatchFactory.Create(Content, config);
            (Me, Foe) = (Session.Team1[0], Session.Team2[0]);
            Fen = Me.BodyAt(1)!;
            EconomySystem.GrantExperience(Me, Progression.TotalExperienceFor(level));
            for (int slot = 0; slot < 4; slot++) Me.Abilities.Learn(slot);
            Me.RestoreFullHealth();
            Me.RestoreFullResource();
            Me.Position = new Vec2(100f, 64f);
            Fen.Position = new Vec2(104f, 64f);
            Foe.Position = new Vec2(102f, 66f);
            Step(3);
        }

        public World World => Session.World;

        public void Step(int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                Session.Match.Step();
                _mine.Capture(World, TeamId.Team1, Wire);
                _theirs.Capture(World, TeamId.Team2, Wire);
            }
            Seen.Capture(World, TeamId.Team1, Wire);
            Assert.That(Hud.Update(Seen, Me.Id), Is.True);
            Draw();
        }

        public void Draw(bool mine = true)
        {
            SnapshotHistory from = mine ? _mine : _theirs;
            Assert.That(Now.Update(from, (uint)World.Tick, World.Tick), Is.True);
            Units.Update(Now);
            from.TryGet((uint)World.Tick, out Snapshot newest);
            Casts.Update(Now, Units, newest);
            Marks.Update(newest, World.Tick);
            Hits.Update(Now, Units, newest, mine ? Me.Id : Foe.Id);
        }

        public ref readonly SceneUnit Drawn(Unit u) => ref Units[Units.Find(u.Id)];
    }

    [Test]
    public void Both_sides_know_whose_the_other_body_is()
    {
        var m = new Match();
        foreach (bool mine in new[] { true, false })
        {
            m.Draw(mine);
            SceneUnit odo = m.Drawn(m.Me), fen = m.Drawn(m.Fen);
            Assert.That((odo.Body, odo.Whole, fen.Body, fen.Whole), Is.EqualTo((0, m.Me.Id, 1, m.Me.Id)));
            Assert.That((fen.IsOf(m.Me.Id), fen.IsOf(m.Foe.Id), fen.IsOf(UnitId.None), m.Drawn(m.Foe).IsOf(m.Me.Id)), Is.EqualTo((true, false, false, false)));
            Assert.That((OtherBodies.Find(m.Units, m.Me.Id, 1), OtherBodies.Find(m.Units, m.Me.Id, 0), OtherBodies.Find(m.Units, m.Me.Id, 2), OtherBodies.Find(m.Units, m.Foe.Id, 1)),
                Is.EqualTo((m.Units.Find(m.Fen.Id), m.Units.Find(m.Me.Id), -1, -1)));
            Assert.That((odo.Kind, fen.Kind, odo.Health == fen.Health, odo.Radius > fen.Radius, odo.Height > fen.Height), Is.EqualTo((UnitKind.Claimant, UnitKind.Claimant, true, true, true)));
        }
    }

    [Test]
    public void Both_have_a_bar_in_the_own_colour_and_only_the_first_says_level_and_mana()
    {
        var m = new Match();
        Assert.That(UnitBar.TryRead(in m.Drawn(m.Me), m.Me.Id, TeamId.Team1, out UnitBar first), Is.True);
        Assert.That(UnitBar.TryRead(in m.Drawn(m.Fen), m.Me.Id, TeamId.Team1, out UnitBar other), Is.True);
        Assert.That((first.Side, first.Level, first.Resource), Is.EqualTo((BarSide.Own, 6, 1f)));
        Assert.That((other.Side, other.Level, other.Resource, other.Health), Is.EqualTo((BarSide.Own, 0, -1f, first.Health)));
        Assert.That(UnitBar.TryRead(in m.Drawn(m.Fen), m.Foe.Id, TeamId.Team2, out UnitBar theirs), Is.True);
        Assert.That(theirs.Side, Is.EqualTo(BarSide.Enemy));
    }

    [Test]
    public void On_the_minimap_both_are_the_player()
    {
        var m = new Match();
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        var map = new MiniMap(Content.Map, m.Units.Looks);
        Assert.That(view.Update(m.Seen), Is.True);
        map.Update(view, m.Me.Id);
        Assert.That(Enumerable.Range(0, map.Count).Where(i => map[i].Side == BarSide.Own).Select(i => map[i].Id), Is.EquivalentTo(new[] { m.Me.Id, m.Fen.Id }));
        map.Update(view, UnitId.None);
        Assert.That(Enumerable.Range(0, map.Count).Any(i => map[i].Side == BarSide.Own), Is.False);
        Assert.That(m.Seen.PrivateCount, Is.EqualTo(1), "one purse and one bag");
    }

    [Test]
    public void On_the_minimap_the_other_sides_Sawyers_are_enemies()
    {
        var m = new Match(foe: Sawyers);
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        var map = new MiniMap(Content.Map, m.Units.Looks);
        view.Update(m.Seen);
        map.Update(view, m.Me.Id);
        Assert.That(Enumerable.Range(0, map.Count).Where(i => map[i].Side == BarSide.Own).Select(i => map[i].Id), Is.EquivalentTo(new[] { m.Me.Id, m.Fen.Id }));
        Assert.That(Enumerable.Range(0, map.Count).Where(i => map[i].Side == BarSide.Enemy).Select(i => map[i].Id), Is.SupersetOf(new[] { m.Foe.Id, m.Foe.BodyAt(1)!.Id }));
    }

    [Test]
    public void The_camera_keeps_to_whoever_is_led()
    {
        var m = new Match();
        var keys = new PlayerControls(Kits, m.Me.Id, TeamId.Team1);
        keys.Frame(m.Units, true, Ground);
        Vec2 At(Unit body) => m.Units[m.Units.Find(body.Id)].Position;
        Assert.That(Vec2.Distance(At(m.Me), At(m.Fen)), Is.GreaterThan(0.5f));
        Assert.That(Vec2.Distance(keys.Followed(m.Units)!.Value, (At(m.Me) + At(m.Fen)) * 0.5f), Is.LessThan(0.001f), "both: the middle, so that both are seen");
        keys.LeadOther();
        Assert.That(keys.Followed(m.Units), Is.EqualTo(At(m.Fen)));
        keys.LeadOther();
        Assert.That(keys.Followed(m.Units), Is.EqualTo(At(m.Me)));
    }

    [Test]
    public void The_camera_has_nobody_to_follow_who_is_not_there()
    {
        var keys = new PlayerControls(Kits, new UnitId(999, 1), TeamId.Team1);
        Assert.That(keys.Followed(new Match().Units), Is.Null);
    }

    /// <summary>The panel shows a health each and reckons with the whole stat; a bot, here or on the server, feels the worse of the two.</summary>
    [TestCase(300f, 0f)]
    [TestCase(300f, 280f)]
    [TestCase(100f, 20f)]
    [TestCase(0f, 100f)]
    public void Each_health_is_told_and_a_bot_feels_the_worse(float odo, float fen)
    {
        var m = new Match();
        m.World.Combat.Deal(null, m.Me, DamageType.True, odo);
        m.World.Combat.Deal(null, m.Fen, DamageType.True, fen);
        m.Step();
        Assert.That((m.Hud.Healths, m.Hud.Body(0).Health, m.Hud.Body(1).Health), Is.EqualTo((2, m.Hud.Health, (int)Math.Ceiling(m.Fen.Health))));
        Assert.That(m.Hud.Stat(Sim.Stats.StatId.MaxHealth), Is.EqualTo(m.Me.Stats.Get(Sim.Stats.StatId.MaxHealth)).Within(1.5f));
        global::HollowCrown.Sim.Bots.BotSelf server = new global::HollowCrown.Sim.Bots.BotSelf(), here = new global::HollowCrown.Sim.Bots.BotSelf();
        server.CopyFrom(m.Me, m.World.Tick);
        Assert.That(new ClientSelf(Content, Wire).Fill(here, m.Seen, m.Me.Id), Is.True);
        float worst = Math.Min(m.Me.Health / m.Me.MaxHealth, m.Fen.Health / m.Fen.MaxHealth);
        Assert.That(new[] { server.Health / server.MaxHealth, here.Health / here.MaxHealth }, Is.All.EqualTo(worst).Within(0.002f));
    }

    [Test]
    public void The_wedge_is_aimed_from_where_Fen_stands_and_waits_for_his_arms()
    {
        var m = new Match();
        var keys = new PlayerControls(Kits, m.Me.Id, TeamId.Team1);
        Vec2 there = m.Fen.Position + new Vec2(3f, 0f);
        keys.Frame(m.Units, true, there);
        keys.AbilityDown(1, false);
        AimPicture aim = keys.Aim(m.Units, m.Hud, true, there);
        Assert.That((aim.State, Vec2.Distance(aim.From, m.Fen.Position) < 0.02f), Is.EqualTo((AimState.Ready, true)), "too far from Odo, near enough for Fen");
        m.Fen.Statuses.Add(StatusKind.Stun, default, m.Foe.Id, m.World.Tick, 30, 0f);
        m.Step();
        Assert.That((m.Hud.Barred, m.Hud.Ability(0).Barred, m.Hud.Ability(1).Barred, m.Hud.Ability(1).State), Is.EqualTo((HudBar.None, HudBar.None, HudBar.Stun, AbilityState.Blocked)));
        m.Step(40);
        m.Me.Statuses.Add(StatusKind.Stun, default, m.Foe.Id, m.World.Tick, 30, 0f);
        m.Step();
        Assert.That((m.Hud.Barred, m.Hud.Ability(0).Barred, m.Hud.Ability(1).State), Is.EqualTo((HudBar.Stun, HudBar.Stun, AbilityState.Ready)));
        m.World.Commands.Enqueue(Command.Cast(m.Me.Id, 1, m.Fen.Position + new Vec2(2f, 0f)));
        m.Step(2);
        Assert.That((m.Hud.Ability(1).Casting, m.Hud.Ability(0).Casting), Is.EqualTo((true, false)));
    }

    [Test]
    public void The_saw_is_seen_between_them_by_both_sides_and_lights_up_as_it_cuts()
    {
        var m = new Match();
        var arcs = new ArcScene(Content, Wire);
        foreach (bool mine in new[] { true, false })
        {
            m.Draw(mine);
            arcs.Update(m.Units, m.Casts, m.Marks);
            Assert.That(arcs.Count, Is.EqualTo(1));
            Assert.That((arcs[0].IsSaw, arcs[0].Team, arcs[0].Width, arcs[0].Strike), Is.EqualTo((true, TeamId.Team1, 1.4f, 0f)));
            Assert.That((Vec2.Distance(arcs[0].From, m.Me.Position), Vec2.Distance(arcs[0].To, m.Fen.Position)), Is.EqualTo((0f, 0f)).Within(0.02f));
        }
        m.World.Commands.Enqueue(Command.Cast(m.Me.Id, 3, m.Me.Position));
        for (int i = 0; i < 25 && arcs[0].Strike == 0f; i++)
        {
            m.Step();
            arcs.Update(m.Units, m.Casts, m.Marks);
        }
        Assert.That((arcs[0].Strike > 0.8f, arcs[0].Width), Is.EqualTo((true, 2.2f)), "as wide as what strikes");
        m.World.Combat.Deal(null, m.Me, DamageType.True, 1e6f);
        m.Step();
        arcs.Update(m.Units, m.Casts, m.Marks);
        Assert.That(arcs.Count, Is.Zero);
    }

    [Test]
    public void A_blow_of_either_is_the_player_s_and_what_befalls_both_is_heard_once()
    {
        var m = new Match();
        var book = new SoundBook(Content, Wire);
        var sounds = new SoundScene(book, new EffectLooks(Content, Wire));
        var events = new EventsHud(Content, Wire);
        List<string> Heard()
        {
            m.Step();
            sounds.Update(m.Now, m.Units, m.Seen, m.Hits, m.Hud, events, m.Me.Position);
            return Enumerable.Range(0, sounds.Count).Select(i => book[sounds[i].Sound]).ToList();
        }
        for (int i = 0; i < 4; i++) Heard();
        m.World.Combat.Deal(m.Foe, m.Fen, DamageType.True, 30f);
        Assert.That(Heard().Count(s => s == "hurt.me"), Is.EqualTo(1));
        m.Foe.Position = m.Fen.Position + new Vec2(1f, 0f);
        m.World.Commands.Enqueue(Command.Attack(m.Me.Id, m.Foe.Id, 2));
        int pops = 0, swings = 0;
        for (int i = 0; i < 30; i++)
        {
            swings += Heard().Count(s => s == "attack.odo");
            pops += Enumerable.Range(0, m.Hits.PopCount).Count(p => m.Hits.Pop(p).Age == 0f && m.Hits.Pop(p).Target == m.Foe.Id);
        }
        Assert.That((pops, swings), Is.EqualTo((1, 1)), "Fen strikes, and the player is told");
        m.World.Combat.Deal(null, m.Me, DamageType.True, 1e6f);
        Assert.That(Heard().Count(s => s == "death"), Is.EqualTo(1));
    }

    [Test]
    public void A_Bulwark_that_shoots_at_Fen_warns_the_player_and_its_ring_goes_by_the_nearer_body()
    {
        var m = new Match();
        Unit tower = Nearest(m);
        Vec2 way = (m.Me.Position - tower.Position).Normalized;
        float reach = tower.Stats.Get(Sim.Stats.StatId.AttackRange) + tower.Radius;
        (m.Me.Position, m.Fen.Position) = (tower.Position + way * (reach + 6f), tower.Position + way * (reach - 1f));
        m.Foe.Position = m.Foe.Position + new Vec2(0f, 6f);
        m.Step(20);
        Assert.That(m.Hud.AimedAtBy, Is.EqualTo(tower.Id));
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        view.Update(m.Seen);
        var towers = new TowerScene(Content, view, m.Units.Looks);
        towers.Update(m.Units, m.Me.Id, m.Hud.AimedAtBy);
        Assert.That(towers.Aiming, Is.GreaterThanOrEqualTo(0));
        Assert.That(Vec2.Distance(towers.Own, m.Drawn(m.Fen).Position), Is.LessThan(0.01f));
    }

    [Test]
    public void The_line_of_fire_runs_to_the_body_it_is_meant_for_whatever_stands_near_the_other()
    {
        var m = new Match();
        var towers = new List<Unit>();
        foreach (Unit u in m.World.Units) if (u.Team == TeamId.Team2 && u.Brain.Kind == BrainKind.Bulwark) towers.Add(u);
        (Unit tower, Unit other) = towers.SelectMany((a, i) => towers.Skip(i + 1).Select(b => (a, b))).OrderBy(p => Vec2.Distance(p.a.Position, p.b.Position)).First();
        Vec2 way = (other.Position - tower.Position).Normalized;
        (m.Fen.Position, m.Me.Position) = (tower.Position + way * 2.5f, other.Position - way * 2.5f);
        other.Statuses.Add(StatusKind.Stun, default, m.Me.Id, m.World.Tick, 3000, 0f);
        m.Foe.Position = m.Foe.RespawnPoint;
        m.Step(20);
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        view.Update(m.Seen);
        var ring = new TowerScene(Content, view, m.Units.Looks);
        ring.Update(m.Units, m.Me.Id, m.Hud.AimedAtBy);
        Assert.That((m.Hud.AimedAtBy, ring.Count > 1), Is.EqualTo((tower.Id, true)));
        Assert.That(Vec2.Distance(ring.Own, m.Drawn(m.Fen).Position), Is.LessThan(0.01f));
    }

    private static Unit Nearest(Match m)
    {
        Unit? best = null;
        foreach (Unit u in m.World.Units)
            if (u.Team == TeamId.Team2 && u.Brain.Kind == BrainKind.Bulwark && (best == null || Vec2.Distance(u.Position, m.Me.Position) < Vec2.Distance(best.Position, m.Me.Position))) best = u;
        return best!;
    }

    [Test]
    public void The_next_blow_is_marked_with_what_one_body_strikes()
    {
        var look = new UnitLook(UnitKind.Monster, 0.5f, "monster.wolf");
        var wolf = new SceneUnit { Kind = UnitKind.Monster, Life = 50 };
        Assert.That((LastHit.Kills(in wolf, in look, _ => 60f), LastHit.Kills(in wolf, in look, _ => 60f, 0.6f), LastHit.Kills(in wolf, in look, _ => 90f, 0.6f)), Is.EqualTo((true, false, true)));
    }

    // ---------------------------------------------------------------- over the line

    [Test]
    public void An_order_says_its_body_over_the_wire_and_only_orders_do()
    {
        var buffer = new byte[256];
        foreach (Command sent in new[] { Command.Move(Me, Ground, 2), Command.AttackMove(Me, Ground, 1), Command.Attack(Me, new UnitId(9, 1), 3), Command.Stop(Me, 2), Command.Move(Me, Ground) })
        {
            var w = new BitWriter(buffer);
            CommandCodec.Write(w, in sent);
            Assert.That(CommandCodec.TryRead(new BitReader(buffer, w.ByteCount), Me, out Command back), Is.True);
            Assert.That((back.Type, back.Body, back.Target), Is.EqualTo((sent.Type, sent.Body, sent.Target)));
        }
    }

    [TestCase(0)]
    [TestCase(60)]
    public void An_order_for_Fen_leaves_the_foreseen_Odo_where_he_is(int delayMs)
    {
        var loop = new Loopback();
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { Sawyers };
        var server = new MatchServer(Content, config, loop, new ServerOptions());
        loop.Server = server;
        server.World.Passages = Array.Empty<Sim.Maps.Passage>();
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(Content, session);
        Unit me = server.Session.Team1[0], fen = me.BodyAt(1)!;
        double time = 0;
        int frame = 0;
        void Step()
        {
            (loop.Now, time) = (time, time + 1.0 / 60);
            loop.Pump();
            link.Frame(loop.Now);
            if (++frame % 2 == 0) server.Tick();
        }
        Step();
        loop.DelaySeconds = delayMs / 1000.0;
        for (int i = 0; i < 300; i++) Step();
        Vec2 home = me.Position, his = fen.Position, to = home + (new Vec2(115f, 64f) - home).Normalized * 5f;
        Assert.That(session.Queue(Command.Move(me.Id, to, 2)), Is.True);
        float strayed = 0f;
        for (int i = 0; i < 150; i++)
        {
            Step();
            strayed = Math.Max(strayed, Vec2.Distance(link.Own.Position, home));
        }
        Assert.That((strayed, me.Position == home, Vec2.Distance(fen.Position, his) > 3f), Is.EqualTo((0f, true, true)).Within(0.02f));
        Assert.That(session.Queue(Command.Move(me.Id, to, 1)), Is.True);
        for (int i = 0; i < 60 + delayMs / 8; i++) Step();
        Assert.That(Vec2.Distance(link.Own.Position, home), Is.GreaterThan(2f), "and one for him is walked at once");
    }

    /// <summary>What a bot on the far side of the wire knows of its bodies is what the server's bot knows.</summary>
    [Test]
    public void A_bot_behind_the_wire_knows_both_its_bodies()
    {
        MatchConfig config = MatchConfig.Standard(3, 9);
        config.Team1 = new[] { Sawyers, "claimant.quill", "claimant.wren" };
        MatchSession s = MatchFactory.Create(Content, config);
        var driver = new BotDriver(s.World, BotMatch.Utilities(s, Content, config));
        var client = new ClientSelf(Content, Wire);
        BotSelf far = new BotSelf(), near = new BotSelf();
        var seen = new Snapshot();
        Unit me = s.Team1[0];
        int apart = 0, busy = 0;
        while (s.World.Tick < 9000 && !s.World.IsOver)
        {
            driver.Think();
            s.Match.Step();
            if (s.World.Tick % 7 != 0) continue;
            seen.Capture(s.World, TeamId.Team1, Wire);
            near.CopyFrom(me, s.World.Tick);
            Assert.That(client.Fill(far, seen, me.Id), Is.True);
            Assert.That((far.OtherCount, far.Others[0].Id, far.Others[0].HasHands), Is.EqualTo((near.OtherCount, near.Others[0].Id, near.Others[0].HasHands)), $"tick {s.World.Tick}");
            Assert.That(Vec2.Distance(far.Others[0].Position, near.Others[0].Position), Is.LessThan(0.02f));
            if (Vec2.Distance(near.Position, near.Others[0].Position) > 2.5f) apart++;
            if (!near.Others[0].HasHands) busy++;
        }
        Assert.That((apart > 10, busy > 0), Is.EqualTo((true, true)), $"apart {apart}, busy {busy}");
    }
}
