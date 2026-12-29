using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 prediction (c): where the player's own Claimant is drawn.</summary>
public class OwnMotionTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private const double Frame = 1.0 / 60;

    /// <summary>A 60 fps client of a 30 Hz server over a loopback that delays, jitters and loses.</summary>
    private sealed class Rig
    {
        public readonly Loopback Loop;
        public readonly MatchServer Server;
        public readonly ClientSession Session;
        public readonly ClientLink Link;
        public readonly Unit Me;
        /// <summary>By tick: where the server has the Claimant after it.</summary>
        public readonly List<Vec2> Truth = new List<Vec2>();
        public double Time;
        private int _frame;

        public Rig(int delayMs = 0, int jitterMs = 0, int lossPercent = 0, string? pick = null)
        {
            Loop = new Loopback();
            MatchConfig config = MatchConfig.Standard(1, 3);
            if (pick != null) config.Team1 = new[] { pick };
            Server = new MatchServer(Content, config, Loop, new ServerOptions());
            Loop.Server = Server;
            Server.World.Passages = Array.Empty<Sim.Maps.Passage>(); // these walk about at home, and a door would take them away
            Session = Loop.Join(TeamId.Team1, 0);
            Link = new ClientLink(Content, Session);
            Me = Server.Session.Team1[0];
            Truth.Add(Me.Position);
            Step(); // joined at once, so no bot plays the seat meanwhile and sends the Claimant off
            Loop.DelaySeconds = delayMs / 1000.0;
            Loop.JitterSeconds = jitterMs / 1000.0;
            Loop.LossPercent = lossPercent;
            for (int f = 0; f < 600; f++) Step(); // the clock settles on the delay
            Assert.That(Link.Own.Id, Is.EqualTo(Me.Id));
        }

        /// <summary>One client frame, and the server's tick after every second one.</summary>
        public void Step()
        {
            Loop.Now = Time;
            Loop.Pump();
            Link.Frame(Time);
            Time += Frame;
            if (++_frame % 2 != 0) return;
            Loop.Now = Time;
            Loop.Pump();
            Server.Tick();
            Truth.Add(Me.Position);
        }

        /// <summary>Where the server has it at a fractional tick.</summary>
        public Vec2 TruthAt(double tick)
        {
            int whole = (int)Math.Floor(tick);
            return Truth[whole] + (Truth[whole + 1] - Truth[whole]) * (float)(tick - whole);
        }

        public void Move(Vec2 to) => Assert.That(Session.Queue(Command.Move(Me.Id, to)), Is.True);
        public float StepLength => Me.MoveSpeed(Server.World.Tick) * (float)Frame;
    }

    // ---------------------------------------------------------------- against the server

    /// <summary>
    /// Casting on the way: Quill walks to and fro and writes glyphs, which cost no step, and his Final Edict, which he
    /// stands 0.6 s for with the next click waiting; Rafe throws his blade, for which he goes slower. Every frame they are drawn
    /// where the server turns out to have them.
    /// </summary>
    [TestCase(0, "claimant.quill")]
    [TestCase(50, "claimant.quill")]
    [TestCase(120, "claimant.quill")]
    [TestCase(0, "claimant.rafe")]
    [TestCase(50, "claimant.rafe")]
    [TestCase(120, "claimant.rafe")]
    public void Casts_on_the_way_are_drawn_as_the_server_has_them(int delayMs, string who)
    {
        bool edict = who == "claimant.quill";
        var rig = new Rig(delayMs, pick: who);
        EconomySystem.GrantExperience(rig.Me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) rig.Me.Abilities.Learn(slot);
        rig.Me.Stats.SetBase(Sim.Stats.StatId.AbilityHaste, 1e6f);
        rig.Me.Stats.SetBase(Sim.Stats.StatId.MaxResource, 100000);
        rig.Me.RestoreFullResource();
        for (int f = 0; f < 60; f++) rig.Step();
        var random = new Random(8);
        var drawn = new List<(double Tick, Vec2 At)>();
        Vec2 home = rig.Me.Position;
        int stood = 0, moved = 0;
        for (int f = 0; f < 60 * 40; f++)
        {
            if (f % 40 == 0) rig.Move(home + new Vec2((float)random.NextDouble() * 4 - 1, (float)random.NextDouble() * 12));
            if (f % 55 == 0) rig.Session.Queue(Command.Cast(rig.Me.Id, 0, rig.Link.Own.Position + new Vec2(1, 1)));
            if (edict && f % 230 == 30) rig.Session.Queue(Command.Cast(rig.Me.Id, 3, rig.Link.Own.Position + new Vec2(2, 0)));
            double at = rig.Time;
            Vec2 before = rig.Me.Position;
            rig.Step();
            if (rig.Me.Casting.IsActive) stood++;
            else if (rig.Me.Position != before) moved++;
            drawn.Add((rig.Link.Prediction.PredictTick(at), rig.Link.Own.Position));
            Assert.That(rig.Link.Own.Snapped, Is.False);
        }
        for (int f = 0; f < 60; f++) rig.Step();
        Assert.That(stood, Is.GreaterThan(8 * (edict ? 30 : 20)), "it was wound up again and again");
        Assert.That(moved, Is.GreaterThan(600), "and he walked between");
        var errors = new List<float>();
        foreach (var d in drawn) errors.Add(Vec2.Distance(rig.TruthAt(d.Tick), d.At));
        errors.Sort();
        TestContext.Progress.WriteLine($"{delayMs} ms: median {errors[errors.Count / 2] * 100:0.0} cm, p95 {errors[errors.Count * 95 / 100] * 100:0.0} cm, worst {errors[^1] * 100:0} cm; stood {stood}, moved {moved}");
        Assert.That(errors[errors.Count / 2], Is.LessThan(0.01f));
        Assert.That(errors[errors.Count * 95 / 100], Is.LessThan(0.15f), "a frame or two drawn before the order was given");
        Assert.That(errors[^1], Is.LessThan(0.5f), "the first click, before the clock has learnt the line");
    }

    /// <summary>A wall is raised across the way, and a second later the click goes to its other side: drawn walking round it at once.</summary>
    [Test]
    public void A_raised_wall_is_walked_round_as_the_server_does()
    {
        var rig = new Rig(80);
        Vec2 home = rig.Me.Position, goal = home + new Vec2(0f, 8f);
        rig.Me.RestoreFullHealth();
        Assert.That(rig.Server.World.Terrain.Raise(rig.Server.World.Navigation, home + new Vec2(0f, 4f), new Vec2(0f, 1f), 6f, 1f, rig.Server.World.Tick + 600, TeamId.Team1), Is.True);
        for (int f = 0; f < 60; f++) rig.Step();
        Assert.That(rig.Link.Own.Navigation.Grid.IsOpen(home + new Vec2(0f, 4f)), Is.False);
        rig.Move(goal);
        var drawn = new List<(double Tick, Vec2 At)>();
        float aside = 0f;
        for (int f = 0; f < 60 * 12; f++)
        {
            double at = rig.Time;
            rig.Step();
            drawn.Add((rig.Link.Prediction.PredictTick(at), rig.Link.Own.Position));
            aside = Math.Max(aside, Math.Abs(rig.Link.Own.Position.X - home.X));
        }
        for (int f = 0; f < 30; f++) rig.Step();
        float worst = 0f;
        int late = 0;
        for (int i = 6; i < drawn.Count; i++)
        {
            float off = Vec2.Distance(rig.TruthAt(drawn[i].Tick), drawn[i].At);
            if (off > 0.05f) late = i;
            worst = Math.Max(worst, off);
        }
        TestContext.Progress.WriteLine($"ROUND worst {worst * 100:0.0} cm, {aside:0.0} m aside; last over 5 cm in frame {late}");
        Assert.That(aside, Is.GreaterThan(2.5f), "round its end");
        Assert.That(Vec2.Distance(rig.Me.Position, goal), Is.LessThan(0.1f));
        Assert.That(worst, Is.LessThan(0.15f));
        Assert.That(late, Is.LessThan(60), "only while the clock learns when the click arrived");
    }

    /// <summary>
    /// A minute of clicks, more than one a second, over a line with delay, jitter and loss: each frame the Claimant is
    /// drawn where the server turns out to have it when what is sent in that frame arrives.
    /// </summary>
    [TestCase(0, 0, 0)]
    [TestCase(50, 0, 0)]
    [TestCase(75, 20, 0)]
    [TestCase(120, 40, 5)]
    public void It_is_drawn_ahead_where_the_server_will_have_it(int delayMs, int jitterMs, int lossPercent)
    {
        var rig = new Rig(delayMs, jitterMs, lossPercent);
        var random = new Random(5);
        var drawn = new List<(double Tick, Vec2 At)>();
        Vec2 home = rig.Me.Position, last = rig.Link.Own.Position;
        float longest = 0;
        double ahead = 0;
        for (int f = 0; f < 60 * 60; f++)
        {
            if (f % 50 == 0) rig.Move(home + new Vec2((float)random.NextDouble() * 4 - 1, (float)random.NextDouble() * 12));
            double at = rig.Time;
            rig.Step();
            Vec2 now = rig.Link.Own.Position;
            double tick = rig.Link.Prediction.PredictTick(at);
            drawn.Add((tick, now));
            ahead += tick - rig.Link.LatestTick;
            longest = Math.Max(longest, Vec2.Distance(now, last) / rig.StepLength);
            Assert.That(rig.Link.Own.Snapped, Is.False);
            last = now;
        }
        for (int f = 0; f < 60; f++) rig.Step();
        var errors = new List<float>();
        foreach (var d in drawn) errors.Add(Vec2.Distance(rig.TruthAt(d.Tick), d.At));
        errors.Sort();
        float median = errors[errors.Count / 2], p99 = errors[errors.Count * 99 / 100];
        TestContext.Progress.WriteLine($"{delayMs} ms each way, {jitterMs} ms jitter, {lossPercent} % lost: off by {median * 100:0.0} cm at the median, {p99 * 100:0} cm at p99, {errors[^1] * 100:0} cm at worst; {ahead / drawn.Count:0.0} ticks past the newest snapshot; longest step {longest:0.00} of a walk's");
        Assert.That(median, Is.LessThan(0.01f));
        Assert.That(p99, Is.LessThan(0.3f));
        Assert.That(errors[^1], Is.LessThan(0.6f));
        Assert.That(longest, Is.LessThan(2.2f), "corrections hurry it, never throw it");
        Assert.That(ahead / drawn.Count, Is.GreaterThan(2 * delayMs / 1000.0 * 30 - 1), "a round trip past what the server has said");
        Assert.That(Vec2.Distance(rig.Link.Own.Position, rig.Me.Position), Is.LessThan(0.01f), "and at rest it is where the server has it");
    }

    /// <summary>
    /// The first click of a match, the line's length not known yet: it walks within three frames (the input goes out on
    /// the tick grid), long before the server has the order, and goes on walking until the server answers.
    /// </summary>
    [TestCase(0, 0)]
    [TestCase(75, 0)]
    [TestCase(150, 0)]
    [TestCase(120, 40)]
    public void The_first_click_walks_at_once_and_never_stalls(int delayMs, int jitterMs)
    {
        var rig = new Rig(delayMs, jitterMs);
        Assert.That(rig.Link.Prediction.SampleCount, Is.Zero, "nothing sent yet");
        Vec2 start = rig.Link.Own.Position, last = start;
        rig.Move(start + new Vec2(0, 6));
        for (int f = 0; f < 60; f++)
        {
            rig.Step();
            Vec2 now = rig.Link.Own.Position;
            float step = Vec2.Distance(now, last) / rig.StepLength;
            if (f >= 2) Assert.That(step, Is.InRange(0.9f, 1.4f), $"frame {f}");
            if (f == 2)
            {
                Assert.That(rig.Link.Own.Facing, Is.EqualTo(MathF.PI / 2).Within(0.2f), "turned to where it walks");
                if (delayMs > 0) Assert.That(rig.Me.Order.Type, Is.Not.EqualTo(OrderType.Move), "the server does not know yet");
            }
            last = now;
        }
    }

    /// <summary>A knockback is not predicted: drawn on the snapshots, their even jumps as an even slide.</summary>
    [Test]
    public void A_knockback_slides_evenly_and_ends_where_the_server_ends_it()
    {
        var rig = new Rig(50);
        Vec2 last = rig.Link.Own.Position, start = last;
        Assert.That(rig.Me.Displacement.Start(DisplacementKind.Knockback, new Vec2(0f, 1f), 10f, 4f), Is.True); // 12 ticks at 1/3 m
        var steps = new List<float>();
        for (int f = 0; f < 60; f++)
        {
            rig.Step();
            Assert.That(rig.Link.Own.Snapped, Is.False);
            Vec2 now = rig.Link.Own.Position;
            if (now != last) steps.Add(Vec2.Distance(now, last));
            last = now;
        }
        Assert.That(Vec2.Distance(rig.Me.Position, start), Is.EqualTo(4f).Within(0.1f));
        Assert.That(Vec2.Distance(last, rig.Me.Position), Is.LessThan(0.01f));
        steps.Sort();
        TestContext.Progress.WriteLine($"{steps.Count} frames, longest {steps[^1]:0.000} m, median {steps[steps.Count / 2]:0.000} m");
        Assert.That(steps[^1], Is.LessThan(10f / 60 * 1.25f), "never much faster than the knockback itself, though a snapshot moves it two frames' worth");
        Assert.That(steps.Count, Is.InRange(24, 34), "12 ticks and the hundred milliseconds a correction takes");
    }

    [Test]
    public void A_jump_too_far_to_walk_is_drawn_at_once()
    {
        var rig = new Rig(50);
        Vec2 to = rig.Me.Position + new Vec2(0f, 9f);
        rig.Me.Position = to;
        int snaps = 0;
        for (int f = 0; f < 30; f++)
        {
            Vec2 before = rig.Link.Own.Position;
            rig.Step();
            if (!rig.Link.Own.Snapped)
            {
                Assert.That(Vec2.Distance(before, rig.Link.Own.Position), Is.LessThan(0.02f), "nowhere between");
                continue;
            }
            snaps++;
            Assert.That(Vec2.Distance(rig.Link.Own.Position, to), Is.LessThan(0.02f));
            Assert.That(rig.Link.Own.Blending, Is.Zero);
        }
        Assert.That(snaps, Is.EqualTo(1));
    }

    [Test]
    public void With_the_server_silent_it_walks_on_for_two_seconds_and_stands()
    {
        var rig = new Rig(50);
        rig.Move(new Vec2(80f, 52f)); // the middle of the map
        for (int f = 0; f < 60; f++) rig.Step();
        long heard = rig.Link.Own.Predictor.BaseTick;
        for (int f = 0; f < 240; f++, rig.Time += Frame) rig.Link.Frame(rig.Time); // 4 s of frames alone
        Assert.That(rig.Link.Own.Predictor.BaseTick, Is.EqualTo(heard));
        Assert.That(rig.Link.Own.Predictor.Tick, Is.EqualTo(heard + OwnMotion.MaxAheadTicks + 1));
        Vec2 stood = rig.Link.Own.Position;
        rig.Link.Frame(rig.Time + 0.2);
        Assert.That(rig.Link.Own.Position, Is.EqualTo(stood));
    }

    [Test]
    public void After_a_drop_it_starts_over_from_the_server_and_predicts_again()
    {
        var rig = new Rig(50);
        rig.Move(rig.Me.Position + new Vec2(0f, 6f));
        for (int f = 0; f < 20; f++) rig.Step();
        Assert.That(rig.Link.Prediction.SampleCount, Is.GreaterThan(0));
        rig.Move(rig.Me.Position); // this frame is on its way when the line drops
        rig.Step();
        rig.Step();
        Assert.That(rig.Link.Own.Predictor.PendingCount, Is.GreaterThan(0));
        rig.Loop.Leave(rig.Session);
        for (int f = 0; f < 30; f++) rig.Step();
        Assert.That(rig.Session.Reconnect(), Is.True);
        while (rig.Session.State != ClientState.Joined) rig.Step();
        rig.Link.Frame(rig.Time);
        Assert.That(rig.Link.Prediction.SampleCount, Is.Zero, "the line may be another now");
        Assert.That(rig.Link.Own.Predictor.PendingCount, Is.Zero);
        for (int f = 0; f < 120; f++)
        {
            rig.Step();
            if (f > 10) Assert.That(rig.Link.Own.Id, Is.EqualTo(rig.Me.Id), $"it starts over once, not again on frame {f}");
        }
        Assert.That(Vec2.Distance(rig.Link.Own.Position, rig.Me.Position), Is.LessThan(0.02f));
        Vec2 last = rig.Link.Own.Position;
        rig.Move(last + new Vec2(0f, -3f));
        for (int f = 0; f < 3; f++) rig.Step();
        Assert.That(Vec2.Distance(rig.Link.Own.Position, last), Is.GreaterThan(0.5f * rig.StepLength), "a click moves it at once again");
        Assert.That(rig.Link.Own.Facing, Is.EqualTo(1.5f * MathF.PI).Within(0.2f), "south, and never a negative angle");
    }

    [Test]
    public void The_scene_draws_the_own_Claimant_there_and_everyone_else_from_the_snapshots()
    {
        var rig = new Rig(75);
        var scene = new UnitScene(new UnitLooks(Content, rig.Session.Wire));
        rig.Move(rig.Me.Position + new Vec2(0f, 6f));
        for (int f = 0; f < 30; f++) rig.Step();
        SnapshotInterpolator units = rig.Link.Interpolator;
        scene.Update(units, rig.Link.Own);
        int others = 0;
        for (int i = 0; i < scene.Count; i++)
        {
            if (scene[i].Id == rig.Me.Id)
            {
                Assert.That(scene[i].Position, Is.EqualTo(rig.Link.Own.Position));
                Assert.That(scene[i].Facing, Is.EqualTo(rig.Link.Own.Facing));
                Assert.That(Vec2.Distance(scene[i].Position, units[i].Position), Is.GreaterThan(0.7f), "well ahead of the snapshots drawn");
                continue;
            }
            others++;
            Assert.That(scene[i].Position, Is.EqualTo(units[i].Position));
        }
        Assert.That(others, Is.GreaterThan(5));

        rig.Move(rig.Me.Position + new Vec2(0f, -6f));
        for (int f = 0; f < 3; f++) rig.Step();
        scene.Update(units, rig.Link.Own);
        SceneUnit own = scene[scene.Find(rig.Me.Id)];
        Assert.That(own.Facing, Is.EqualTo(rig.Link.Own.Facing));
        Assert.That(MathF.Abs(own.Facing - units[scene.Find(rig.Me.Id)].Facing), Is.GreaterThan(3f), "turned already");
        rig.Me.Position += new Vec2(0f, 9f);
        for (int f = 0; f < 30 && !rig.Link.Own.Snapped; f++) rig.Step();
        scene.Update(units, rig.Link.Own);
        Assert.That(scene[scene.Find(rig.Me.Id)].Snapped, Is.True, "a jump is told in the frame it is drawn");

        scene.Update(units);
        int mine = scene.Find(rig.Me.Id);
        Assert.That(scene[mine].Position, Is.EqualTo(units[mine].Position), "without it, as everyone else");
        rig.Link.Own.Reset();
        scene.Update(units, rig.Link.Own);
        Assert.That(scene[mine].Position, Is.EqualTo(units[mine].Position), "and before a snapshot has shown it");
    }

    [Test]
    public void A_reset_or_another_Claimant_leaves_nothing_of_the_last()
    {
        var rig = new Rig(75);
        rig.Move(rig.Me.Position + new Vec2(0f, 6f));
        for (int f = 0; f < 30; f++) rig.Step();
        rig.Move(rig.Me.Position + new Vec2(4f, 0f));
        for (int f = 0; f < 200 && rig.Link.Own.Blending < 0.05f; f++) rig.Step();
        Assert.That(rig.Link.Own.Blending, Is.GreaterThanOrEqualTo(0.05f), "in the middle of a correction");
        rig.Link.Own.Reset();
        Assert.That(rig.Link.Own.Id.IsNone, Is.True);
        while (rig.Link.Own.Id.IsNone) rig.Step();
        Assert.That(rig.Link.Own.Blending, Is.Zero);

        rig.Move(rig.Me.Position);
        rig.Step();
        rig.Step();
        Assert.That(rig.Link.Own.Predictor.PendingCount, Is.EqualTo(1));
        rig.Link.Own.OnSnapshot(rig.Session.Latest!, rig.Link.View, new UnitId(200, 9)); // not in the snapshot
        Assert.That(rig.Link.Own.Id.IsNone, Is.True);
        Assert.That(rig.Link.Own.Predictor.PendingCount, Is.Zero);
    }

    [Test]
    public void A_fallen_Bulwarks_ground_opens_to_the_prediction()
    {
        var rig = new Rig(50);
        World world = rig.Server.World;
        Unit? bulwark = null;
        int index = -1, structures = 0;
        foreach (Unit u in world.Units)
        {
            if (u.Role != UnitRole.Structure) continue;
            if (bulwark == null && u.Team == TeamId.Team1 && !u.IsInvulnerable)
            {
                bulwark = u;
                index = structures;
            }
            structures++;
        }
        Assert.That(rig.Link.Own.Navigation.IsOpened(index), Is.False);
        world.Combat.Deal(null, bulwark!, DamageType.True, 1e7f);
        for (int f = 0; f < 20; f++) rig.Step();
        Assert.That(rig.Link.Own.Navigation.IsOpened(index), Is.True);
    }

    [Test]
    public void The_session_tells_the_newest_frames_commands_while_it_waits()
    {
        var rig = new Rig(120);
        Assert.That(rig.Session.LastFrame.Length, Is.Zero);
        var first = new Vec2(5f, 60f);
        var second = new Vec2(4f, 58f);
        rig.Move(first);
        rig.Step();
        rig.Step();
        rig.Move(second);
        rig.Session.Queue(Command.LevelUp(rig.Me.Id, 0));
        rig.Step();
        rig.Step();
        Assert.That(rig.Session.Unacknowledged, Is.EqualTo(2));
        Assert.That(rig.Session.LastFrame.Length, Is.EqualTo(2));
        Assert.That(rig.Session.LastFrame[0].Point, Is.EqualTo(second));
        Assert.That(rig.Session.LastFrame[1].Type, Is.EqualTo(CommandType.LevelUp));
        for (int f = 0; f < 40; f++) rig.Step();
        Assert.That(rig.Session.LastFrame.Length, Is.Zero, "acknowledged");
    }

    [Test]
    public void Ordering_and_drawing_allocate_nothing()
    {
        var rig = new Rig(50);
        Vec2 a = rig.Me.Position, b = a + new Vec2(0f, 6f);
        long allocated = 0;
        for (int f = 0; f < 600; f++)
        {
            if (f % 20 == 0) rig.Move(f % 40 == 0 ? b : a);
            rig.Loop.Now = rig.Time;
            rig.Loop.Pump();
            long before = GC.GetAllocatedBytesForCurrentThread();
            rig.Link.Frame(rig.Time);
            if (f >= 300) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            rig.Time += Frame;
            if (f % 2 == 1) rig.Server.Tick();
        }
        Assert.That(allocated, Is.Zero);
    }
}

/// <summary>M6 prediction (c): how a correction is hidden.</summary>
public class CorrectionBlendTests
{
    [Test]
    public void A_jump_is_carried_off_in_a_straight_line_over_a_hundred_milliseconds()
    {
        var blend = new CorrectionBlend();
        Assert.That(blend.Offset(1.0), Is.EqualTo(Vec2.Zero));
        Assert.That(blend.Add(new Vec2(1f, -0.5f), 1.0), Is.False);
        Assert.That(blend.Offset(1.0), Is.EqualTo(new Vec2(1f, -0.5f)), "drawn where it was");
        Assert.That(blend.Offset(1.025).X, Is.EqualTo(0.75f).Within(1e-5));
        Assert.That(blend.Offset(1.05).Y, Is.EqualTo(-0.25f).Within(1e-5));
        Assert.That(blend.Offset(1.1001), Is.EqualTo(Vec2.Zero));
    }

    [Test]
    public void Jumps_as_even_as_ticks_draw_as_an_even_speed()
    {
        var blend = new CorrectionBlend();
        const double Tick = 1.0 / 30;
        float place = 0f, last = 0f;
        for (int f = 0; f < 120; f++)
        {
            double now = f / 120.0 + 1e-9; // four frames a tick
            if (f % 4 == 0)
            {
                place += 0.4f;
                blend.Add(new Vec2(-0.4f, 0f), f / 4 * Tick + 1e-9);
            }
            float drawn = place + blend.Offset(now).X;
            if (f > 16) Assert.That(drawn - last, Is.EqualTo(0.1f).Within(1e-3), $"frame {f}");
            last = drawn;
        }
    }

    [Test]
    public void A_jump_past_a_metre_and_a_half_is_shown_at_once_with_what_was_left()
    {
        var blend = new CorrectionBlend();
        Assert.That(blend.Add(new Vec2(1.5f, 0f), 0.0), Is.False, "a metre and a half still blends");
        Assert.That(blend.Add(new Vec2(0f, 1.501f), 0.01), Is.True);
        Assert.That(blend.Offset(0.01), Is.EqualTo(Vec2.Zero));
    }

    [Test]
    public void More_jumps_than_it_holds_drop_the_oldest()
    {
        var blend = new CorrectionBlend();
        blend.Add(new Vec2(0f, 1f), 0.0);
        for (int i = 0; i < CorrectionBlend.MaxRamps; i++) blend.Add(new Vec2(0.01f, 0f), 0.0);
        Assert.That(blend.Offset(0.0).Y, Is.Zero);
        Assert.That(blend.Offset(0.0).X, Is.EqualTo(0.01f * CorrectionBlend.MaxRamps).Within(1e-4));
        blend.Clear();
        Assert.That(blend.Offset(0.0), Is.EqualTo(Vec2.Zero));
    }
}
