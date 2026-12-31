using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>"Better way to other player can see u are teleporting": both ends of it as they are drawn, heard and lit up (docs/BLUEPRINT.md §13).</summary>
public class JourneySceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly EffectLooks Looks = new EffectLooks(Content, Wire);
    private static readonly SoundBook Book = new SoundBook(Content, Wire);
    private static readonly int Recall = (int)SimInfo.SecondsToTicks(Content.Economy.RecallSeconds), Stair = (int)SimInfo.SecondsToTicks(Content.Economy.PassageSeconds);
    private static readonly Vec2 Road = new Vec2(104, 64);

    /// <summary>A real match, one against one, as either side's client shows it three ticks late.</summary>
    private sealed class Rig
    {
        private const int Behind = 3;
        public readonly MatchSession Session;
        public readonly JourneyScene Scene = new JourneyScene(Content);
        public readonly CastScene Casts = new CastScene(Looks);
        public readonly MoteScene Motes = new MoteScene(Looks);
        public readonly Dictionary<string, SceneSound> Heard = new Dictionary<string, SceneSound>();
        public readonly List<string> All = new List<string>();
        public Vec2 Eye = Road;
        private readonly TeamId _side;
        private readonly SnapshotHistory _history = new SnapshotHistory();
        private readonly SnapshotInterpolator _now = new SnapshotInterpolator();
        private readonly UnitScene _units = new UnitScene(new UnitLooks(Content, Wire));
        private readonly FieldScene _field = new FieldScene(Looks);
        private readonly HitScene _hits = new HitScene();
        private readonly OwnHud _hud = new OwnHud(Content, Wire);
        private readonly EventsHud _events = new EventsHud(Content, Wire);
        private readonly SoundScene _sounds = new SoundScene(Book, Looks);

        /// <param name="mate">The player is another of the first team than he who travels.</param>
        public Rig(TeamId side, bool mate = false)
        {
            _side = side;
            Session = MatchFactory.Create(Content, new MatchConfig
            {
                Team1 = mate ? new[] { "claimant.vesper", "claimant.wren", "claimant.quill" } : new[] { "claimant.vesper" },
                Team2 = mate ? new[] { "claimant.brakka", "claimant.grael", "claimant.kesh" } : new[] { "claimant.brakka" }, Seed = 7,
            });
            Player = mate ? Session.Team1[1] : side == TeamId.Team1 ? Me : Foe;
            Me.Position = Road;
            Foe.Stats.SetBase(StatId.MaxHealth, 1e6f);
            Foe.RestoreFullHealth();
            Foe.Position = Road + new Vec2(6, 0);
            Step(12);
            All.Clear();
        }

        public World World => Session.World;
        /// <summary>He who travels, of the first team.</summary>
        public Unit Me => Session.Team1[0];
        public Unit Foe => Session.Team2[0];
        public Unit Player { get; }
        public long Drawn => World.Tick - Behind;

        /// <param name="asleep">Nobody draws them.</param>
        public void Step(int ticks = 1, bool asleep = false)
        {
            for (int t = 0; t < ticks; t++)
            {
                Session.Match.Step();
                Snapshot newest = _history.Capture(World, _side, Wire);
                _hud.Update(newest, Player.Id);
                if (World.Tick <= Behind || asleep) continue;
                Assert.That(_now.Update(_history, (uint)World.Tick, Drawn), Is.True);
                _units.Update(_now);
                _field.Update(_now, _units, newest);
                Casts.Update(_now, _units, newest);
                _hits.Update(_now, _units, newest, Player.Id);
                Scene.Update(_now, newest, Player.Id);
                Motes.Update(_now, _units, _field, Casts, _hits, Eye, Scene);
                _sounds.Update(_now, _units, newest, _hits, _hud, _events, Eye, journeys: Scene);
                Heard.Clear();
                for (int i = 0; i < _sounds.Count; i++) Heard.Add(Book[_sounds[i].Sound], _sounds[i]);
                All.AddRange(Heard.Keys);
            }
        }

        public void Order(Command command) => World.Commands.Enqueue(command);
        public int Times(string sound) => All.Count(s => s == sound);
        public List<SceneMote> Fresh() => Enumerable.Range(0, Motes.Count).Select(i => Motes[i]).Where(m => m.Age == 0f).ToList();
    }

    [Test]
    public void An_enemy_sees_a_recall_fill_up_burst_and_go()
    {
        var rig = new Rig(TeamId.Team2);
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(3);
        Assert.That(rig.Scene.Count, Is.Zero, "the moment drawn is before it");
        rig.Step(1);
        long began = rig.Drawn;
        float last = -1f;
        while (rig.Drawn < began + Recall - 1)
        {
            Assert.That(rig.Scene.Count, Is.EqualTo(1));
            SceneJourneyEnd e = rig.Scene[0];
            Assert.That((e.Team, e.Way, e.Leaving, e.Mine, e.Age), Is.EqualTo((TeamId.Team1, JourneyWay.Home, true, false, -1f)));
            Assert.That(Vec2.Distance(e.Place, Road), Is.LessThan(0.02f));
            Assert.That(e.Share, Is.EqualTo((rig.Drawn - began) / (Recall - 1f)).Within(0.001f).And.GreaterThan(last));
            Assert.That(e.Waited, Is.EqualTo((rig.Drawn - began) * SimInfo.SecondsPerTick).Within(0.05f));
            last = e.Share;
            Assert.That(rig.Times("home"), Is.Zero);
            rig.Step();
        }
        Assert.That(rig.Times("home"), Is.EqualTo(1), "as it is made and not before");
        Assert.That((rig.Scene[0].Share, rig.Scene[0].Age), Is.EqualTo((1f, 0f)));
        Assert.That(rig.Heard["home"].Rank, Is.EqualTo(SoundRank.EnemyUltimate));
        Assert.That(rig.Fresh(), Has.Count.GreaterThan(25));
        rig.Step(1);
        Assert.That(rig.Fresh(), Is.Empty, "one burst");
        rig.Step((int)(JourneyScene.BurstSeconds * SimInfo.TicksPerSecond) - 2);
        Assert.That(rig.Scene[0].Age, Is.EqualTo(JourneyScene.BurstSeconds).Within(0.05f));
        rig.Step(1);
        Assert.That(rig.Scene.Count, Is.Zero);
        rig.Step(40);
        Assert.That((rig.Times("recall"), rig.Times("home"), rig.Times("knock")), Is.EqualTo((1, 1, 0)));
    }

    [Test]
    public void One_broken_off_is_gone_without_a_burst()
    {
        var rig = new Rig(TeamId.Team2);
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(60);
        Assert.That(rig.Scene.Count, Is.EqualTo(1));
        rig.World.Combat.Deal(rig.Foe, rig.Me, DamageType.True, 1f);
        rig.Step(6);
        Assert.That(rig.Scene.Count, Is.Zero);
        Assert.That(rig.Times("home"), Is.Zero);
    }

    [Test]
    public void The_player_sees_both_ends_of_its_own_and_hears_it_as_before()
    {
        var rig = new Rig(TeamId.Team1);
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(30);
        Assert.That(rig.Scene.Count, Is.EqualTo(2));
        Assert.That((rig.Scene[0].Leaving, rig.Scene[1].Leaving, rig.Scene[0].Mine, rig.Scene[1].Mine), Is.EqualTo((true, false, true, true)));
        Assert.That(Vec2.Distance(rig.Scene[1].Place, rig.Me.RespawnPoint), Is.LessThan(0.02f));
        rig.Eye = rig.Me.RespawnPoint;
        rig.Step(Recall + 30);
        Assert.That((rig.Times("recall"), rig.Times("home"), rig.Times("knock")), Is.EqualTo((1, 1, 0)));
    }

    [Test]
    public void There_is_a_knocking_where_somebody_is_about_to_come_out()
    {
        Passage way = Content.Map.Passages.First(p => p.Team == TeamId.Team1);
        var rig = new Rig(TeamId.Team2) { Eye = way.Exit };
        rig.Foe.Position = way.Exit + new Vec2(3, 0);
        rig.Step(12);
        rig.All.Clear();
        rig.Me.Position = way.Door;
        rig.Step(4);
        Assert.That(rig.Scene.Count, Is.EqualTo(1));
        Assert.That((rig.Scene[0].Leaving, rig.Scene[0].Way), Is.EqualTo((false, JourneyWay.Passage)));
        Assert.That(rig.Heard["knock"].Rank, Is.EqualTo(SoundRank.EnemyUltimate));
        rig.Step(5);
        Assert.That(rig.Scene[0].Share, Is.EqualTo(5f / (Stair - 1)).Within(0.001f));
        List<SceneMote> sinks = rig.Fresh().Where(m => m.Colour == MoteScene.Candle && m.Climb < 0f && Vec2.Distance(m.Position, way.Exit) < 1.5f).ToList();
        for (int i = 0; i < 10 && sinks.Count == 0; i++)
        {
            rig.Step();
            sinks = rig.Fresh().Where(m => m.Climb < 0f && Vec2.Distance(m.Position, way.Exit) < 1.5f).ToList();
        }
        Assert.That(sinks, Is.Not.Empty, "light sinks to where one comes out");
        rig.Step(Stair + 20);
        Assert.That((rig.Times("knock"), rig.Times("home"), rig.Times("recall")), Is.EqualTo((1, 1, 0)));
    }

    [Test]
    public void The_player_hears_its_own_stair_begin()
    {
        Passage way = Content.Map.Passages.First(p => p.Team == TeamId.Team1);
        var rig = new Rig(TeamId.Team1);
        rig.Me.Position = way.Door;
        rig.Step(Stair + 30);
        Assert.That((rig.Times("recall"), rig.Times("home"), rig.Times("knock")), Is.EqualTo((1, 1, 0)));
    }

    [Test]
    public void A_door_is_drawn_as_a_journey_and_not_as_a_cast_where_it_was_aimed()
    {
        var rig = new Rig(TeamId.Team2);
        rig.Me.Position = rig.Me.RespawnPoint; // where the shop is
        rig.Order(Command.Choose(rig.Me.Id, Content.Spells.IndexOf(Content.Abilities.Get("spell.servants_door")), 0));
        rig.Step(2);
        rig.Me.Position = Road;
        rig.Step(12);
        rig.Order(Command.Cast(rig.Me.Id, SpellCatalogue.FirstSlot, new Vec2(70, 90), UnitId.None));
        rig.Step(4);
        int ticks = (int)SimInfo.SecondsToTicks(3);
        for (int i = 0; i < ticks; i++)
        {
            Assert.That(rig.Casts.Count, Is.Zero);
            Assert.That(rig.Scene[0].Share, Is.EqualTo(i / (float)ticks).Within(0.02f));
            Assert.That((rig.Scene.Count, rig.Scene[0].Way, rig.Scene[0].Leaving, rig.Scene[0].Age), Is.EqualTo((1, JourneyWay.Bulwark, true, -1f)));
            rig.Step();
        }
        Assert.That(rig.Scene[0].Age, Is.EqualTo(0f));
        Assert.That(rig.Heard.Keys, Does.Contain("spell.servants_door"));
    }

    [Test]
    public void The_player_hears_its_own_door_begin_and_no_knocking()
    {
        var rig = new Rig(TeamId.Team1);
        rig.Me.Position = rig.Me.RespawnPoint;
        rig.Order(Command.Choose(rig.Me.Id, Content.Spells.IndexOf(Content.Abilities.Get("spell.servants_door")), 0));
        rig.Step(12);
        rig.Eye = Road;
        rig.Me.Position = Road;
        rig.Step(12);
        rig.All.Clear();
        rig.Order(Command.Cast(rig.Me.Id, SpellCatalogue.FirstSlot, Road, UnitId.None));
        rig.Step(10);
        rig.Eye = rig.Scene[1].Place;
        rig.Step((int)SimInfo.SecondsToTicks(3) + 20);
        Assert.That(Vec2.Distance(rig.Me.Position, rig.Eye), Is.LessThan(1f));
        Assert.That((rig.Times("recall"), rig.Times("home"), rig.Times("knock")), Is.EqualTo((1, 0, 0)));
    }

    [Test]
    public void Nobody_knocks_at_home_when_a_mate_comes_back()
    {
        var rig = new Rig(TeamId.Team1, mate: true);
        rig.Eye = rig.Me.RespawnPoint;
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(Recall + 20);
        Assert.That((rig.Times("knock"), rig.Times("home")), Is.EqualTo((0, 1)));
        Assert.That(rig.Times("recall"), Is.Zero, "far from here");
    }

    [Test]
    public void One_begun_while_nobody_looked_is_not_made_up_for()
    {
        var rig = new Rig(TeamId.Team2);
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(60, asleep: true);
        rig.Step(10);
        Assert.That(rig.Scene.Count, Is.EqualTo(1));
        Assert.That(rig.Times("recall"), Is.Zero);
    }

    [Test]
    public void An_enemys_is_nobodys_own_for_one_without_a_Claimant()
    {
        var rig = new Rig(TeamId.Team2);
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(20);
        var history = new SnapshotHistory();
        Snapshot newest = history.Capture(rig.World, TeamId.Team2, Wire);
        var now = new SnapshotInterpolator();
        now.Update(history, (uint)rig.World.Tick, rig.World.Tick);
        rig.Scene.Update(now, newest, UnitId.None);
        Assert.That((rig.Scene.Count, rig.Scene[0].Mine), Is.EqualTo((1, false)));
    }

    [Test]
    public void Light_goes_up_from_where_one_leaves_and_more_of_it_towards_the_end()
    {
        var rig = new Rig(TeamId.Team2);
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(4);
        int Came(int ticks)
        {
            int n = 0;
            for (int i = 0; i < ticks; i++)
            {
                rig.Step();
                List<SceneMote> fresh = rig.Fresh();
                n += fresh.Count;
                foreach (SceneMote m in fresh)
                {
                    Assert.That(m.Climb, Is.GreaterThan(0f));
                    Assert.That(Vec2.Distance(m.Position, Road), Is.LessThan(1.6f));
                }
            }
            return n;
        }
        int first = Came(60);
        Came(Recall - 150);
        int late = Came(60);
        Assert.That(first, Is.InRange(15, 70));
        Assert.That(late, Is.GreaterThan(first + 30));
        rig.Eye = Road + new Vec2(60, 0);
        Assert.That(Came(5), Is.Zero, "not where nobody looks");
    }

    [Test]
    public void Nothing_is_allocated_from_frame_to_frame()
    {
        var rig = new Rig(TeamId.Team1);
        rig.Order(Command.Recall(rig.Me.Id));
        rig.Step(20);
        var history = new SnapshotHistory();
        Snapshot newest = history.Capture(rig.World, TeamId.Team1, Wire);
        rig.Step();
        newest = history.Capture(rig.World, TeamId.Team1, Wire);
        var now = new SnapshotInterpolator();
        now.Update(history, (uint)rig.World.Tick, rig.World.Tick);
        rig.Scene.Update(now, newest, rig.Me.Id);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) rig.Scene.Update(now, newest, rig.Me.Id);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That(rig.Scene.Count, Is.EqualTo(2));
        Assert.That(() => rig.Scene[2], Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}
