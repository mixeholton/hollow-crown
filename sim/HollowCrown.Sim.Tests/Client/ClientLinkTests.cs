using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The client frame by frame (M6 entity views b): what the Unity client runs each frame.</summary>
public class ClientLinkTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private const double Frame = 1.0 / 60;

    private sealed class Rig
    {
        public readonly Loopback Loop = new Loopback();
        public readonly MatchServer Server;
        public readonly ClientSession Session;
        public readonly ClientLink Link;
        public double Time;
        public int Frames, Drawn;

        public Rig(int wait = 0, bool practice = false)
        {
            Server = new MatchServer(Content, MatchConfig.Standard(practice ? 3 : 1, 3), Loop, new ServerOptions { WaitForPlayers = wait, Practice = practice });
            Loop.Server = Server;
            Session = Loop.Join(TeamId.Team1, 0);
            Link = new ClientLink(Content, Session);
        }

        /// <summary>Two frames at 60 a second, then the server's tick: what a 60 fps client against a 30 Hz server sees.</summary>
        public void Tick(bool frames = true)
        {
            for (int f = 0; f < 2; f++)
            {
                Loop.Pump();
                if (frames)
                {
                    Frames++;
                    if (Link.Frame(Time)) Drawn++;
                }
                Time += Frame;
            }
            Server.Tick();
        }

        public Vec2? DrawnAt(UnitId id)
        {
            SnapshotInterpolator i = Link.Interpolator;
            for (int k = 0; k < i.Count; k++)
                if (i[k].Id == id) return i[k].Position;
            return null;
        }
    }

    [Test]
    public void The_tutorial_asks_the_match_for_levies_when_it_comes_to_them()
    {
        var rig = new Rig(practice: true);
        Lessons lessons = rig.Link.Lessons = new Lessons(Content);
        for (int t = 0; t < 30; t++) rig.Tick();
        Assert.That((rig.Link.Practice.IsShown, rig.Link.Practice.HasLevies), Is.EqualTo((true, false)));
        while (lessons.Now != Lesson.Buy) lessons.Skip();
        for (int t = 0; t < 30; t++) rig.Tick();
        Assert.That((rig.Link.Practice.HasLevies, rig.Server.World.Commands.Rejected), Is.EqualTo((true, 0L)));
        rig.Session.Queue(Command.Practise(rig.Session.Claimant, PracticeAsk.LeviesOff));
        for (int t = 0; t < 30; t++) rig.Tick();
        Assert.That(rig.Link.Practice.HasLevies, Is.False, "it asks once: what the player sets stays");
    }

    [Test]
    public void A_client_joins_draws_its_team_a_hundred_milliseconds_behind_and_sends_inputs_at_the_tick_rate()
    {
        var rig = new Rig();
        Assert.That(rig.Link.Frame(0), Is.False, "nothing to draw before joining");
        Assert.That((rig.Link.Snapshots, rig.Link.InputsSent, rig.Link.Drawn), Is.EqualTo((0, 0, false)));
        for (int t = 0; t < 300; t++) rig.Tick();

        Assert.That(rig.Session.State, Is.EqualTo(ClientState.Joined));
        long served = rig.Server.World.Tick - rig.Session.JoinedAtTick;
        Assert.That(rig.Link.Snapshots, Is.InRange(served - 2, served), "every snapshot taken in");
        Assert.That(rig.Link.InputsSent, Is.InRange(rig.Frames / 2 - 2, rig.Frames / 2 + 1), "30 inputs a second at 60 frames");
        Assert.That(rig.Drawn, Is.GreaterThan(rig.Frames - 10));
        Assert.That(rig.Link.View.Tick, Is.EqualTo(rig.Link.LatestTick), "the match view is the newest snapshot's");
        Assert.That(rig.Link.LatestTick, Is.EqualTo(rig.Server.World.Tick - 1), "snapshots of every tick but the one just stepped");
        Assert.That(rig.Link.RenderTick, Is.InRange(rig.Link.LatestTick - 3.6, rig.Link.LatestTick - 2.4), "about three ticks behind");
        Assert.That(rig.DrawnAt(rig.Session.Claimant), Is.Not.Null, "its own Claimant is drawn");
        Assert.That(rig.Link.Clock.Snaps, Is.EqualTo(0));
    }

    [Test]
    public void A_client_that_waited_for_the_other_player_starts_clean_when_the_match_begins()
    {
        var rig = new Rig(wait: 2);
        for (int t = 0; t < 300; t++) rig.Tick();
        Assert.That((rig.Session.State, rig.Link.Snapshots, rig.Drawn), Is.EqualTo((ClientState.Joined, 0, 0)));

        rig.Loop.Join(TeamId.Team2, 0);
        for (int t = 0; t < 60; t++) rig.Tick();
        Assert.That((rig.Link.Clock.Snaps, rig.Session.Unacknowledged), Is.EqualTo((0, 0)));
        Assert.That(rig.Link.Hud.Gold, Is.EqualTo(Content.Economy.StartingGold));
        Assert.That(rig.Link.Hud.SkillPoints, Is.EqualTo(1));
        Assert.That(rig.Session.Queue(Command.Move(rig.Session.Claimant, new Vec2(4, 61))), Is.True);
        for (int t = 0; t < 10; t++) rig.Tick();
        Assert.That(rig.Session.Unacknowledged, Is.Zero, "and orders go as ever");
        Assert.That(rig.Link.Prediction.Lead, Is.LessThan(5), "the wait taught the lead nothing");
    }

    [Test]
    public void A_move_ordered_through_the_link_is_drawn_as_the_server_moves_it()
    {
        var rig = new Rig();
        for (int t = 0; t < 30; t++) rig.Tick();
        UnitId me = rig.Session.Claimant;
        Assert.That(rig.Server.World.Units.TryGet(me, out Unit? unit), Is.True);
        Vec2 start = rig.DrawnAt(me)!.Value;
        Vec2 goal = start + new Vec2(12f, 0f);
        Assert.That(rig.Session.Queue(Command.Move(me, goal)), Is.True);
        float worst = 0f;
        int ticks = 0;
        for (; ticks < 300 && Vec2.Distance(unit!.Position, goal) > 0.1f; ticks++) Step();
        for (int t = 0; t < 6; t++) Step(); // the view's hundred milliseconds
        void Step()
        {
            rig.Tick();
            Vec2 drawn = rig.DrawnAt(me)!.Value;
            // A hundred milliseconds behind the server, at most about half a metre at walking pace.
            worst = Math.Max(worst, Vec2.Distance(drawn, unit!.Position));
        }
        Vec2 end = rig.DrawnAt(me)!.Value;
        TestContext.Out.WriteLine($"drawn from {start} to {end}, the server at {unit!.Position}; worst gap {worst:0.00} m");
        Assert.That(ticks, Is.LessThan(300), "the server walked it there");
        Assert.That(Vec2.Distance(end, goal), Is.LessThan(0.1f), "and the view drew it there");
        Assert.That(worst, Is.LessThan(unit.MoveSpeed(rig.Server.World.Tick) * 0.2f + 0.05f), "never far behind the server");
    }

    [Test]
    public void After_a_hitch_the_client_draws_on_from_the_present_without_a_burst_of_inputs()
    {
        var rig = new Rig();
        for (int t = 0; t < 90; t++) rig.Tick();
        int sent = rig.Link.InputsSent;
        for (int t = 0; t < 30; t++) rig.Tick(frames: false); // a second without frames: the server goes on
        Assert.That(rig.Link.Frame(rig.Time), Is.True);
        Assert.That(rig.Link.InputsSent, Is.EqualTo(sent + 1), "one input, not thirty");
        Assert.That(rig.Link.RenderTick, Is.InRange(rig.Link.LatestTick - 4.0, rig.Link.LatestTick - 2.0), "drawn at the present again, within a tick");
        int after = rig.Link.InputsSent;
        for (int t = 0; t < 30; t++) rig.Tick();
        Assert.That(rig.Link.InputsSent - after, Is.InRange(29, 31), "then 30 a second again");
    }

    [TestCase(20)]
    [TestCase(180)]
    public void Back_after_a_lost_connection_the_units_stay_on_screen_from_frame_to_frame(int ticksAway)
    {
        var rig = new Rig();
        for (int t = 0; t < 90; t++) rig.Tick();
        UnitId mine = rig.Session.Claimant;
        void Play(int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                rig.Tick();
                Assert.That(rig.DrawnAt(mine), Is.Not.Null, $"tick {t} of {ticks}, {rig.Session.State}, drawing {rig.Link.RenderTick:0.0} of {rig.Link.LatestTick}");
            }
        }
        rig.Loop.Leave(rig.Session);
        Play(ticksAway);
        Assert.That(rig.Session.Reconnect(), Is.True);
        Play(60);
        Assert.That(rig.Link.LatestTick, Is.GreaterThan(90 + ticksAway));
        Assert.That(rig.Link.RenderTick, Is.InRange(rig.Link.LatestTick - 4.0, rig.Link.LatestTick - 2.0));
    }

    [Test]
    public void A_delay_longer_than_the_kept_snapshots_draws_nothing_rather_than_something_stale()
    {
        var rig = new Rig();
        var late = new ClientLink(Content, rig.Session, delaySeconds: 3.0); // 90 ticks: the history keeps 64
        for (int t = 0; t < 200; t++)
        {
            rig.Tick();
            bool drawn = late.Frame(rig.Time);
            Assert.That(late.Drawn, Is.EqualTo(drawn));
            if (late.LatestTick >= SnapshotHistory.DefaultCapacity) Assert.That(drawn, Is.False); // until then the first one stands
        }
        Assert.That(late.Snapshots, Is.GreaterThan(150), "it took the snapshots in");
        Assert.That(late.RenderTick, Is.LessThan(late.LatestTick - SnapshotHistory.DefaultCapacity));
        Assert.That(rig.Link.Drawn, Is.True, "the usual delay draws");
    }

    [Test]
    public void A_frame_allocates_nothing()
    {
        var rig = new Rig();
        for (int t = 0; t < 120; t++) rig.Tick();
        long allocated = 0;
        for (int t = 0; t < 60; t++)
        {
            rig.Loop.Pump();
            long before = GC.GetAllocatedBytesForCurrentThread();
            rig.Link.Frame(rig.Time);
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            rig.Time += Frame;
            rig.Loop.Pump();
            rig.Server.Tick();
        }
        Assert.That(allocated, Is.EqualTo(0));
        Assert.Throws<ArgumentNullException>(() => _ = new ClientLink(Content, null!));
    }
}
