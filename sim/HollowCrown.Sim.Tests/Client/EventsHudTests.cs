using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the player is told of the match's events: everything here goes over the wire first.</summary>
public class EventsHudTests
{
    private static GameContent? _content;
    /// <summary>The Hound at 70 s, the Gaoler at 80 s, the Crown at 90 s; all back soon.</summary>
    private static GameContent Content => _content ??= GameContent.Load(path =>
    {
        string text = MatchFactoryTests.Read(path);
        if (path == "objectives/crown.json") return text.Replace("\"spawnSeconds\": 1200", "\"spawnSeconds\": 90");
        return path != "monsters/camps.json" ? text
            : text.Replace("\"firstSpawn\": 600, \"respawn\": 210", "\"firstSpawn\": 80, \"respawn\": 120").Replace("\"firstSpawn\": 300, \"respawn\": 150", "\"firstSpawn\": 70, \"respawn\": 10");
    });
    private static readonly WireContent Wire = new WireContent(Content);

    private sealed class Rig
    {
        public readonly MatchSession Session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        public readonly EventsHud[] Hud = { new EventsHud(Content, Wire), new EventsHud(Content, Wire) };
        private readonly ClientMatchView[] _views = { new ClientMatchView(Content, Wire, TeamId.Team1), new ClientMatchView(Content, Wire, TeamId.Team2) };
        private readonly Snapshot _sent = new Snapshot(), _back = new Snapshot();
        private readonly byte[] _buffer = new byte[64 * 1024];
        /// <summary>Everything said to each side, once.</summary>
        public readonly List<Announcement>[] Said = { new List<Announcement>(), new List<Announcement>() };

        public World World => Session.World;

        /// <summary>The Hound of embers first, and the Gaoler of rams.</summary>
        public Rig()
        {
            Make(GreatMonster.Hound, 0);
            Make(GreatMonster.Gaoler, 0);
        }

        /// <summary>Takes the one in that pit, or the next, for one of this kind.</summary>
        public void Make(GreatMonster which, int kind, bool elder = false)
        {
            CampState pit = World.Camps.Single(c => c.Great == which);
            typeof(CampState).GetProperty(nameof(CampState.Kind))!.SetValue(pit, kind);
            typeof(CampState).GetProperty(nameof(CampState.IsElder))!.SetValue(pit, elder);
        }

        public void Tell()
        {
            for (int t = 0; t < 2; t++)
            {
                _sent.Capture(World, (TeamId)(t + 1), Wire);
                var w = new BitWriter(_buffer);
                Assert.That(_sent.Write(w), Is.True);
                Assert.That(_back.TryRead(new BitReader(_buffer, w.ByteCount), Wire), Is.True);
                Assert.That(_views[t].Update(_back), Is.True);
                Announcement was = Hud[t].Now;
                Hud[t].Update(_views[t]);
                Announcement now = Hud[t].Now;
                if (!now.IsNone && (!ReferenceEquals(now.Title, was.Title) || !ReferenceEquals(now.Detail, was.Detail))) Said[t].Add(now);
            }
        }

        public void Again(int side) => Hud[side].Update(_views[side]);

        public void RunTo(double seconds)
        {
            while (World.Tick < SimInfo.SecondsToTicks((float)seconds))
            {
                Session.Match.Step();
                Tell();
            }
        }

        public void Run(double seconds) => RunTo(World.Tick / (double)SimInfo.TicksPerSecond + seconds);

        public Unit Monster(GreatMonster which)
        {
            CampState pit = World.Camps.Single(c => c.Great == which);
            Assert.That(World.Units.TryGet(pit.Members[0], out Unit? u), Is.True);
            return u!;
        }

        public List<Unit> Bulwarks()
        {
            var all = new List<Unit>();
            foreach (Unit u in World.Units)
                if (u.Brain.Kind == BrainKind.Bulwark) all.Add(u);
            return all;
        }

        public void Kill(Unit victim, Unit? by) => World.Combat.Deal(by, victim, DamageType.True, 1e7f);

        /// <summary>Titles said to a side since the last call.</summary>
        public string[] New(int side)
        {
            string[] titles = Said[side].Select(a => a.Title).ToArray();
            Said[side].Clear();
            return titles;
        }
    }

    [Test]
    public void The_clock_counts_down_to_each_and_the_player_is_warned_a_minute_before()
    {
        var rig = new Rig();
        rig.RunTo(1);
        EventsHud hud = rig.Hud[0];
        Assert.That(Enumerable.Range(0, hud.Count).Select(i => (hud[i].Monster, hud[i].Seconds, hud[i].IsUp, hud[i].Holder)), Is.EqualTo(new[]
        {
            (GreatMonster.Gaoler, 79, false, BarSide.Neutral), (GreatMonster.Hound, 69, false, BarSide.Neutral), (GreatMonster.None, 89, false, BarSide.Neutral),
        }));
        Assert.That(hud.Now.IsNone, Is.True, "nothing has happened");
        Assert.That(Enumerable.Range(0, hud.Count).Select(i => hud[i].Name), Is.EqualTo(new[] { "Gaoler of Rams", "Ember Hound", "Crown" }), "and which it will be is no secret");
        rig.RunTo(9.9);
        Assert.That(hud.Now.IsNone, Is.True);
        rig.RunTo(35);
        Assert.That(rig.Said[0].Select(a => (a.Title, a.Detail, a.Side)), Is.EqualTo(new[]
        {
            ("The Ember Hound wakes in a minute", "In its pit by the Orchard: +5% attack damage and +5% ability power", BarSide.Neutral),
            ("The Gaoler of Rams comes in a minute", "In his pit by the Moat: Levies deal 2 times the damage to Bulwarks", BarSide.Neutral),
            ("The Hollow Crown appears in a minute", "In the middle of the court", BarSide.Neutral),
        }));
        rig.New(0);
        rig.RunTo(69.5);
        Assert.That((hud[1].Seconds, hud[1].IsUp), Is.EqualTo((1, false)));
        rig.RunTo(71);
        Assert.That((hud[1].Seconds, hud[1].IsUp), Is.EqualTo((0, true)));
        Assert.That((hud.Now.Title, hud.Now.Detail), Is.EqualTo(("The Ember Hound is awake", "Put it down and it follows your team for good: +5% attack damage and +5% ability power")));
        rig.RunTo(82);
        Assert.That((hud.Now.Title, hud.Now.Detail), Is.EqualTo(("The Gaoler of Rams walks his cells", "Kill him, and for 3 minutes: Levies deal 2 times the damage to Bulwarks")));
    }

    [Test]
    public void The_places_named_are_where_the_pits_are()
    {
        // The Moat runs along the north, the Orchard along the south.
        Vec2[] road = Content.Map.FindLane("kings_road")!.Waypoints;
        Vec2 middle = (road[0] + road[^1]) * 0.5f;
        foreach (ObjectivePlacement o in Content.Map.Objectives)
        {
            string lane = Content.Map.Lanes.OrderBy(l => Geometry.DistanceToPolyline(o.Position, l.Waypoints)).First(l => l.Id != "kings_road").Id;
            if (o.Kind == ObjectiveKind.Hound) Assert.That(lane, Is.EqualTo("orchard"));
            if (o.Kind == ObjectiveKind.Gaoler) Assert.That(lane, Is.EqualTo("moat"));
            if (o.Kind == ObjectiveKind.Crown) Assert.That(Vec2.Distance(o.Position, middle), Is.LessThan(1f));
        }
    }

    [Test]
    public void Both_sides_hear_who_took_the_monsters_and_what_it_gives()
    {
        var rig = new Rig();
        Unit one = rig.Session.Team1[0], two = rig.Session.Team2[0];
        rig.RunTo(96);
        rig.Said[0].Clear();
        rig.Said[1].Clear();
        rig.Kill(rig.Monster(GreatMonster.Hound), one);
        rig.Run(3);
        rig.Kill(rig.Monster(GreatMonster.Gaoler), two);
        rig.Run(6);
        Assert.That(rig.Said[0].Select(a => (a.Title, a.Detail, a.Side)), Is.EqualTo(new[]
        {
            ("The Ember Hound follows your team", "+5% attack damage and +5% ability power for the rest of the match. 1 of 5 for the pack", BarSide.Ally),
            ("The enemy has killed the Gaoler of Rams", "For 3 minutes: Levies deal 2 times the damage to Bulwarks. 1 of 3 for all at once", BarSide.Enemy),
        }));
        Assert.That(rig.Said[1].Select(a => (a.Title, a.Detail, a.Side)), Is.EqualTo(new[]
        {
            ("The Ember Hound follows the enemy", "+5% attack damage and +5% ability power for the rest of the match. 1 of 5 for the pack", BarSide.Enemy),
            ("Your team has killed the Gaoler of Rams", "For 3 minutes: Levies deal 2 times the damage to Bulwarks. 1 of 3 for all at once", BarSide.Ally),
        }));
        Assert.That((rig.Hud[0].OwnHounds, rig.Hud[0].EnemyHounds, rig.Hud[0].OwnBoonSeconds, rig.Hud[0].EnemyBoonSeconds), Is.EqualTo((1, 0, 0, 174)).Or.EqualTo((1, 0, 0, 175)));
        Assert.That((rig.Hud[1].OwnHounds, rig.Hud[1].EnemyHounds, rig.Hud[1].OwnBoonSeconds > 0, rig.Hud[1].EnemyBoonSeconds), Is.EqualTo((0, 1, true, 0)));

        rig.Run(5); // the Hound is back after ten seconds, too soon for a warning
        rig.New(0);
        rig.Make(GreatMonster.Hound, 2, elder: true);
        rig.Run(0.1);
        Assert.That(rig.Hud[0][1].Name, Is.EqualTo("Old Thorn Hound"));
        rig.Kill(rig.Monster(GreatMonster.Hound), one);
        rig.Run(4);
        Assert.That((rig.Said[0].Last().Title, rig.Said[0].Last().Detail), Is.EqualTo(("The Old Thorn Hound follows your team", "2 times +6 armor and +6 resist for the rest of the match. 3 of 5 for the pack")));
        rig.Make(GreatMonster.Hound, 3);
        rig.Run(8);
        rig.New(0);
        rig.Kill(rig.Monster(GreatMonster.Hound), null);
        rig.Run(4);
        Assert.That((rig.Said[0].Last().Title, rig.Said[0].Last().Detail, rig.Said[0].Last().Side), Is.EqualTo(("The Gale Hound is dead", "It follows nobody", BarSide.Neutral)));
        for (int i = 0; i < 3; i++)
        {
            rig.Make(GreatMonster.Hound, 1);
            rig.Run(8);
            rig.New(0);
            rig.New(1);
            rig.Kill(rig.Monster(GreatMonster.Hound), one);
            rig.Run(4);
            foreach (List<Announcement> said in rig.Said) said.RemoveAll(a => a.Title.Contains("Gaoler")); // he comes back meanwhile
            Assert.That(rig.Said[0].Select(a => a.Title), Is.EqualTo(i == 1 ? new[] { "The Barrow Hound follows your team", "The pack runs with your team" } : new[] { "The Barrow Hound follows your team" }));
            if (i == 0) Assert.That(rig.Said[0][0].Detail, Is.EqualTo("+5% max health for the rest of the match. 4 of 5 for the pack"));
            else Assert.That(rig.Said[0][0].Detail, Is.EqualTo("+5% max health for the rest of the match"));
            if (i != 1) continue;
            Assert.That((rig.Said[0][1].Detail, rig.Said[0][1].Side), Is.EqualTo(("5 Hounds: +8% attack damage, +8% ability power, +8% max health and +0.2 move speed on top, for the rest of the match", BarSide.Ally)));
            Assert.That((rig.Said[1][1].Title, rig.Said[1][1].Side), Is.EqualTo(("The pack runs with the enemy", BarSide.Enemy)));
        }
        Assert.That((rig.Hud[0].OwnHounds, rig.Hud[1].EnemyHounds), Is.EqualTo((6, 6)));
    }

    [Test]
    public void An_elder_and_the_third_Gaoler_are_told_for_what_they_are()
    {
        var rig = new Rig();
        var text = new BoonText(Content);
        Assert.That(text.Offer(GreatMonster.Hound, 4, true), Is.EqualTo("Put it down and it follows your team for good: +1.8 health regeneration and +1.4 mana regeneration. An old one counts for 2"));
        Assert.That(text.Offer(GreatMonster.Gaoler, 2, true), Is.EqualTo("Kill him, and for 4.5 minutes: +0.4 move speed and +15 ability haste"));
        Assert.That(text.Taken(GreatMonster.Gaoler, 1, true, 2), Is.EqualTo("For 4.5 minutes: +12% attack damage and +12% ability power. 2 of 3 for all at once"));
        Assert.That(text.Taken(GreatMonster.Gaoler, 1, false, 3), Is.EqualTo("The cells stand empty: what every Gaoler gives, all at once, for 3 minutes"));
        Assert.That((text.Name(GreatMonster.Gaoler, 2, true), text.Name(GreatMonster.Gaoler, 4, false), text.Name(GreatMonster.Hound, 9, true), text.Name(GreatMonster.None, 0, false)),
            Is.EqualTo(("Old Gaoler of Keys", "Gaoler", "Hound", "Crown")), "a kind there is none of has a plain name");
        Assert.That(text.Gain(GreatMonster.Gaoler, 4), Is.Empty);
        rig.RunTo(81);
        rig.Run(6);
        rig.New(0);
        rig.Make(GreatMonster.Gaoler, 1, elder: true);
        rig.Run(0.1);
        rig.Kill(rig.Monster(GreatMonster.Gaoler), rig.Session.Team1[0]);
        rig.Run(3);
        Assert.That(rig.New(0), Does.Contain("Your team has killed the Old Gaoler of Lashes"));
        Assert.That(rig.Hud[0].OwnBoonSeconds, Is.InRange(266, 268));
    }

    [Test]
    public void The_Crown_is_announced_when_it_lies_when_it_is_worn_and_when_it_falls()
    {
        var rig = new Rig();
        Unit one = rig.Session.Team1[0];
        rig.RunTo(91);
        rig.Run(5);
        Assert.That(rig.New(0), Does.Contain("The Hollow Crown lies on the dais"));
        rig.New(1);
        one.Position = rig.World.Crown!.Dais;
        rig.World.Commands.Enqueue(Command.Claim(one.Id));
        rig.Run(5);
        Assert.That(rig.World.Crown.Status, Is.EqualTo(CrownStatus.Carried));
        string name = HudText.ShortName(Content.Claimants.Get(one.Archetype).Name);
        Assert.That((rig.Said[0].Last().Title, rig.Said[0].Last().Detail, rig.Said[0].Last().Side), Is.EqualTo((name + " wears the Hollow Crown", "Keep them alive: your team has 10 % more power and your Levies walk 15 % faster", BarSide.Ally)));
        Assert.That((rig.Said[1].Last().Title, rig.Said[1].Last().Detail, rig.Said[1].Last().Side), Is.EqualTo((name + " wears the Hollow Crown", "Strike them down and it falls: until then their team has 10 % more power and their Levies walk 15 % faster", BarSide.Enemy)));
        Assert.That((rig.Hud[0][2].Holder, rig.Hud[1][2].Holder, rig.Hud[0][2].IsUp, rig.Hud[0][2].Seconds), Is.EqualTo((BarSide.Ally, BarSide.Enemy, false, 0)));
        rig.New(0);
        rig.Kill(one, null);
        rig.Run(4);
        Assert.That(rig.New(0), Is.EqualTo(new[] { "The Hollow Crown has fallen" }));
        Assert.That((rig.Hud[0][2].Holder, rig.Hud[0][2].IsUp), Is.EqualTo((BarSide.Neutral, true)));
    }

    [Test]
    public void A_fallen_Bulwark_is_told_and_an_open_lane_once()
    {
        var rig = new Rig();
        rig.RunTo(1);
        Unit[] lane = rig.Bulwarks().Where(u => u.Team == TeamId.Team2 && u.Brain.Lane?.Id == "moat").OrderBy(u => u.Brain.Tier).ToArray();
        Assert.That(lane, Has.Length.EqualTo(3));
        foreach (Unit bulwark in lane)
        {
            rig.Kill(bulwark, null);
            rig.Run(6);
        }
        Assert.That(rig.Said[0].Where(a => a.Side == BarSide.Ally).Select(a => (a.Title, a.Detail)), Is.EqualTo(new[]
        {
            ("An enemy Bulwark has fallen", ""), ("An enemy Bulwark has fallen", ""), ("An enemy Bulwark has fallen", "The way to their Throne lies open"),
        }));
        Assert.That(rig.Said[1].Last(a => a.Side == BarSide.Enemy), Is.EqualTo(new Announcement("Your Bulwark has fallen", "The way to your Throne lies open", BarSide.Enemy)));
        Assert.That(rig.Said[1].Count(a => a.Side == BarSide.Enemy), Is.EqualTo(3));
        rig.Kill(rig.Bulwarks().First(u => u.Team == TeamId.Team2 && u.Brain.Lane?.Id == "orchard" && u.Brain.Tier == 1), null);
        rig.Run(3);
        Assert.That((rig.Said[0].Count(a => a.Side == BarSide.Ally), rig.Said[0].Last(a => a.Side == BarSide.Ally).Detail), Is.EqualTo((4, "")), "it lay open before");
    }

    [Test]
    public void The_knight_s_fall_is_told_with_what_it_opens_and_that_it_stands_again()
    {
        var rig = new Rig();
        rig.RunTo(1);
        Unit Knight() => rig.World.Units.TryGet(rig.World.Knights[1].Unit, out Unit? u) ? u : throw new AssertionException("gone");
        (string, string, BarSide) Last(int side)
        {
            Announcement a = rig.Said[side].Last(x => x.Side != BarSide.Neutral); // the great beasts have their own
            return (a.Title, a.Detail, a.Side);
        }
        void Down(bool guards)
        {
            foreach (Unit u in rig.Bulwarks().Where(u => u.Team == TeamId.Team2 && (guards ? u.Brain.Lane == null : u.Brain.Lane?.Id == "moat")).OrderBy(u => u.Brain.Tier).ToArray())
            {
                rig.Kill(u, null);
                rig.Run(0.2);
            }
        }
        Down(guards: false);
        rig.Kill(Knight(), null);
        rig.Run(15);
        Assert.That(Last(0), Is.EqualTo(("Their Empty Harness has fallen", "Their Throne still has a Bulwark", BarSide.Ally)));
        Assert.That(Last(1), Is.EqualTo(("Your Empty Harness has fallen", "Your Throne still has a Bulwark", BarSide.Enemy)));
        typeof(HollowCrown.Sim.Structures.KnightState).GetProperty("NextSpawnTick")!.SetValue(rig.World.Knights[1], rig.World.Tick + 5);
        rig.Run(6);
        Assert.That(Last(0), Is.EqualTo(("Their Empty Harness is on its feet", "Strike it down again before the Throne", BarSide.Enemy)));
        Assert.That(Last(1), Is.EqualTo(("Your Empty Harness is on its feet", "Your Throne is safe while it stands", BarSide.Ally)));
        Down(guards: true);
        rig.Kill(Knight(), null);
        rig.Run(12);
        Assert.That(rig.Said[0].Last(a => a.Side == BarSide.Ally).Detail, Is.EqualTo("Their Throne can be struck"));
    }

    [Test]
    public void One_stands_five_seconds_or_two_while_others_wait_and_whoever_joins_late_hears_nothing_old()
    {
        var rig = new Rig();
        rig.RunTo(1);
        Unit[] fall = rig.Bulwarks().Where(u => u.Brain.Tier == 1 && u.Brain.Lane?.Id == "moat").ToArray();
        foreach (Unit u in fall) rig.Kill(u, null); // one of each side: two lines at once
        rig.Run(0.2);
        Assert.That(rig.Hud[0].Now.Title, Is.EqualTo("Your Bulwark has fallen"));
        rig.Run(1.6);
        Assert.That(rig.Hud[0].Now.Title, Is.EqualTo("Your Bulwark has fallen"));
        rig.Run(0.4);
        Assert.That(rig.Hud[0].Now.Title, Is.EqualTo("An enemy Bulwark has fallen"));
        rig.Run(4.6);
        Assert.That(rig.Hud[0].Now.IsNone, Is.False);
        rig.Run(0.6);
        Assert.That(rig.Hud[0].Now.IsNone, Is.True);

        rig.RunTo(100);
        rig.Hud[0] = new EventsHud(Content, Wire);
        rig.New(0);
        rig.Run(1);
        Assert.That(rig.New(0), Is.Empty);
        Assert.That(rig.Hud[0][1].IsUp, Is.True, "but its clock is right");
    }

    [Test]
    public void Updating_without_news_allocates_nothing_and_wrong_use_is_refused()
    {
        var rig = new Rig();
        rig.RunTo(3);
        rig.Again(0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) rig.Again(0);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        Assert.Throws<ArgumentNullException>(() => rig.Hud[0].Update(null!));
        Assert.Throws<ArgumentNullException>(() => new EventsHud(null!, Wire));
        Assert.Throws<ArgumentNullException>(() => new EventsHud(Content, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = rig.Hud[0][3]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = rig.Hud[0][-1]);
    }
}
