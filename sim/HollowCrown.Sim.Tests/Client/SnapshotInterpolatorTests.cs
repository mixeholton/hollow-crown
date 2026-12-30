using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Snapshot interpolation and its clock (docs/BLUEPRINT.md §2 View, §3): what the entity views will draw.</summary>
public class SnapshotInterpolatorTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    private const double Dt = InterpolationClock.TickSeconds;
    private static readonly float AngleStep = (float)(2 * Math.PI / (1 << Quantize.AngleBits));

    /// <summary>A Medium 5v5 of server bots: each call plays one tick.</summary>
    private sealed class Match
    {
        public readonly MatchSession Session;
        private readonly BotDriver _driver;
        private readonly CommandQueue _queue = new CommandQueue(256);

        public Match(ulong seed)
        {
            var (s, bots) = BotMatchTests.Seat(5, seed, BotMatchTests.Utility);
            Session = s;
            _driver = new BotDriver(s.World, bots, _queue);
        }

        public World World => Session.World;

        public void Step()
        {
            _queue.Clear();
            _driver.Think();
            for (int c = 0; c < _queue.Count; c++) World.Commands.Enqueue(in _queue[c]);
            Session.Match.Step();
        }
    }

    /// <summary>The server's snapshot of this tick, sent in full and kept by the client's history.</summary>
    private static void Deliver(SnapshotHistory server, uint tick, SnapshotHistory client, byte[] buffer)
    {
        var writer = new BitWriter(buffer);
        Assert.That(server.Write(writer, tick, tick, out bool delta), Is.True);
        Assert.That(delta, Is.False);
        Assert.That(client.TryReceive(buffer, writer.ByteCount, Wire, out _), Is.True, $"tick {tick}");
    }

    private static float TurnSteps(int from, int to)
    {
        int turn = (to - from) & 255;
        return turn >= 128 ? turn - 256 : turn;
    }

    private static float AngleBetween(float a, float b)
    {
        float d = Math.Abs(a - b) % (float)(2 * Math.PI);
        return Math.Min(d, (float)(2 * Math.PI) - d);
    }

    /// <summary>
    /// Five minutes of a 5v5 with a third of Team 1's snapshots lost at random (gaps of one to several ticks), drawn
    /// at four render times between each pair: every unit in both snapshots lies on the line between its two places,
    /// as far along as the render time is, and faces between its two facings the short way round; recalls and
    /// respawns snap; a unit only in the newer snapshot is not drawn yet; one gone from it stays where it was last.
    /// </summary>
    [Test]
    public void Between_two_snapshots_each_unit_is_drawn_on_its_way_from_one_to_the_other()
    {
        var match = new Match(seed: 4);
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[64 * 1024];
        var interpolator = new SnapshotInterpolator();
        var rng = new Random(11);
        uint latest = 0, previous = 0;
        bool any = false;
        int drawn = 0, moving = 0, snapped = 0, onlyNewer = 0, onlyOlder = 0, wrapped = 0, gaps = 0;
        while (match.World.Tick < 5 * 60 * 30)
        {
            match.Step();
            uint tick = (uint)match.World.Tick;
            server.Capture(match.World, TeamId.Team1, Wire);
            if (tick > 1 && rng.NextDouble() < 1.0 / 3) continue;
            Deliver(server, tick, client, buffer);
            previous = latest;
            latest = tick;
            if (!any) { any = true; continue; }
            if (latest - previous > 1) gaps++;
            for (int k = 0; k < 4; k++)
            {
                double render = previous + (latest - previous) * k / 4.0;
                Assert.That(interpolator.Update(client, latest, render), Is.True);
                Assert.That(interpolator.From!.Tick, Is.EqualTo(previous));
                Assert.That(interpolator.To!.Tick, Is.EqualTo(latest));
                Assert.That(interpolator.Alpha, Is.EqualTo(k / 4f).Within(1e-6f));
                Assert.That(interpolator.Starved, Is.False);
                Snapshot a = interpolator.From, b = interpolator.To;
                Assert.That(interpolator.Count, Is.EqualTo(a.Count), "the older snapshot's units, all of them");
                var inB = new Dictionary<UnitId, int>();
                for (int j = 0; j < b.Count; j++) inB[b[j].Id] = j;
                for (int i = 0; i < interpolator.Count; i++)
                {
                    InterpolatedUnit u = interpolator[i];
                    UnitView from = a[u.Index];
                    Assert.That(u.Id, Is.EqualTo(from.Id));
                    Assert.That(u.Facing, Is.InRange(0f, (float)(2 * Math.PI)));
                    drawn++;
                    if (!inB.TryGetValue(u.Id, out int j))
                    {
                        if (k == 0) onlyOlder++;
                        Assert.That(u.Position, Is.EqualTo(from.Position), "gone from the newer: held where last seen");
                        Assert.That(u.Snapped, Is.False);
                        continue;
                    }
                    UnitView to = b[j];
                    float path = Vec2.Distance(from.Position, to.Position);
                    if (path > SnapshotInterpolator.SnapMetresPerTick * (latest - previous))
                    {
                        Assert.That(u.Snapped, Is.True, $"{u.Id} jumped {path} m");
                        Assert.That(u.Position, Is.EqualTo(from.Position), "drawn at the old place until the new snapshot");
                        if (k == 0) snapped++;
                        continue;
                    }
                    Assert.That(u.Snapped, Is.False);
                    float gone = Vec2.Distance(from.Position, u.Position), left = Vec2.Distance(u.Position, to.Position);
                    Assert.That(gone + left, Is.EqualTo(path).Within(1e-3f), $"{u.Id} on the line between its places");
                    Assert.That(gone, Is.EqualTo(path * k / 4f).Within(1e-3f), $"{u.Id} as far along as the render time");
                    if (k == 0) Assert.That(u.Position, Is.EqualTo(from.Position), "exactly the snapshot at its own tick");
                    if (path > 0 && k == 2) moving++;
                    float turn = TurnSteps(from.Facing, to.Facing);
                    Assert.That(AngleBetween(u.Facing, from.Facing * AngleStep), Is.EqualTo(Math.Abs(turn) * AngleStep * k / 4f).Within(1e-4f),
                        $"{u.Id} turned the short way");
                    if (Math.Abs(to.Facing - from.Facing) > 128 && k == 2) wrapped++;
                }
                if (k == 0)
                    for (int j = 0; j < b.Count; j++)
                        if (!Enumerable.Range(0, a.Count).Any(i => a[i].Id == b[j].Id))
                        {
                            onlyNewer++;
                            Assert.That(Enumerable.Range(0, interpolator.Count).Any(i => interpolator[i].Id == b[j].Id), Is.False,
                                "seen only in the newer snapshot: not drawn yet");
                        }
            }
        }
        TestContext.Out.WriteLine($"{drawn} units drawn, {moving} moving, {snapped} snapped, {onlyNewer} only in the newer, " +
                                  $"{onlyOlder} only in the older, {wrapped} turns across 0, {gaps} gaps");
        Assert.That(moving, Is.GreaterThan(10_000));
        Assert.That(snapped, Is.GreaterThan(5), "recalls and respawns");
        Assert.That(onlyNewer, Is.GreaterThan(100), "spawned or came into sight");
        Assert.That(onlyOlder, Is.GreaterThan(100), "fell or left sight");
        Assert.That(wrapped, Is.GreaterThan(100), "turns across east");
        Assert.That(gaps, Is.GreaterThan(1000));
    }

    [Test]
    public void Past_the_newest_snapshot_everything_holds_there_and_before_the_oldest_there_is_nothing()
    {
        var match = new Match(seed: 4);
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[64 * 1024];
        var interpolator = new SnapshotInterpolator();
        Assert.That(interpolator.Update(client, 0, 0), Is.False, "nothing yet");
        while (match.World.Tick < 600)
        {
            match.Step();
            server.Capture(match.World, TeamId.Team1, Wire);
            Deliver(server, (uint)match.World.Tick, client, buffer);
        }
        uint latest = (uint)match.World.Tick;
        client.TryGet(latest, out Snapshot newest);

        Assert.That(interpolator.Update(client, latest, latest + 2.5), Is.True);
        Assert.That(interpolator.Starved, Is.True);
        Assert.That(interpolator.RenderTick, Is.EqualTo(latest), "no later moment is known");
        Assert.That((interpolator.From, interpolator.To, interpolator.Alpha), Is.EqualTo((newest, (Snapshot?)null, 0f)));
        Assert.That(interpolator.Count, Is.EqualTo(newest.Count));
        for (int i = 0; i < interpolator.Count; i++)
            Assert.That(interpolator[i].Position, Is.EqualTo(newest[interpolator[i].Index].Position), "held, not extrapolated");

        Assert.That(interpolator.Update(client, latest, latest), Is.True);
        Assert.That(interpolator.Starved, Is.False, "at the newest exactly");
        Assert.That(interpolator.From, Is.SameAs(newest));

        double oldest = latest - client.Capacity + 1;
        Assert.That(interpolator.Update(client, latest, oldest), Is.True);
        Assert.That(interpolator.From!.Tick, Is.EqualTo((uint)oldest));
        Assert.That(interpolator.Update(client, latest, oldest - 0.5), Is.False, "fell out of the history");
        Assert.That(interpolator.Count, Is.EqualTo(0));
        Assert.That(interpolator.Update(client, latest + 1, latest), Is.False, "no snapshot of the newest tick given");
        Assert.That(interpolator.RenderTick, Is.Zero, "nothing is drawn");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = interpolator[0]);
    }

    /// <summary>After a gap longer than the history (a lost connection back), or at the start, the first new snapshot is ahead of the render time.</summary>
    [Test]
    public void With_nothing_kept_before_the_render_time_units_hold_at_the_first_snapshot_after_it()
    {
        var match = new Match(seed: 4);
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[64 * 1024];
        var interpolator = new SnapshotInterpolator();
        UnitId recalls = UnitId.None;
        static UnitId Claimant(World world)
        {
            foreach (Unit u in world.Units)
                if (u.Role == UnitRole.Claimant && u.Team == TeamId.Team1) return u.Id;
            return UnitId.None;
        }
        while (match.World.Tick < 300)
        {
            match.Step();
            server.Capture(match.World, TeamId.Team1, Wire);
            uint tick = (uint)match.World.Tick;
            if (tick <= 100 || tick >= 298) Deliver(server, tick, client, buffer);
            if (tick == 296) match.World.Commands.Enqueue(Command.Recall(recalls = Claimant(match.World)));
        }
        client.TryGet(298, out Snapshot first);
        var scene = new UnitScene(new UnitLooks(MatchFactoryTests.Content(), Wire));
        int later = 0;
        foreach (uint latest in new uint[] { 298, 299, 300 })
        {
            Assert.That(interpolator.Update(client, latest, 295.5), Is.True);
            Assert.That((interpolator.From, interpolator.To, interpolator.Alpha, interpolator.Starved), Is.EqualTo((first, (Snapshot?)null, 0f, false)), $"newest {latest}");
            Assert.That(interpolator.Count, Is.EqualTo(first.Count).And.GreaterThan(10));
            scene.Update(interpolator);
            for (int i = 0; i < scene.Count; i++)
            {
                Assert.That(scene[i].ActAge, Is.GreaterThanOrEqualTo(0f), "nobody is seen before the beginning of what it does");
                if (scene[i].Id == recalls && scene[i].Act == ActKind.Recall && first[interpolator[i].Index].ActTick == 297) later++;
            }
            for (int i = 0; i < interpolator.Count; i++)
                Assert.That(interpolator[i].Position, Is.EqualTo(first[interpolator[i].Index].Position), "where the server had it, not on the way from before the gap");
        }
        Assert.That(later, Is.EqualTo(3), "one began to after the moment drawn");
        Assert.That(interpolator.Update(client, 300, 298.5), Is.True);
        Assert.That((interpolator.From!.Tick, interpolator.To!.Tick, interpolator.Alpha), Is.EqualTo((298u, 299u, 0.5f)), "then on from there");
        Assert.That(interpolator.Update(client, 300, 300 - client.Capacity + 0.9), Is.False, "far behind all that is kept: the clock is wrong, not the network");
    }

    [Test]
    public void Interpolating_allocates_nothing()
    {
        var match = new Match(seed: 4);
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[64 * 1024];
        var interpolator = new SnapshotInterpolator();
        while (match.World.Tick < 3000)
        {
            match.Step();
            server.Capture(match.World, TeamId.Team1, Wire);
            if (match.World.Tick % 3 != 0) continue;
            Deliver(server, (uint)match.World.Tick, client, buffer);
        }
        uint latest = (uint)match.World.Tick;
        interpolator.Update(client, latest, latest - 4.5);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) interpolator.Update(client, latest, latest - 6 + i * 0.006);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        Assert.That(interpolator.Count, Is.GreaterThan(50));
    }

    /// <summary>
    /// The whole client path at 60 frames a second: snapshots arrive 50 to 90 ms late in random order of lateness, a
    /// tenth never arrive, and each frame draws at the clock's render time. The render time moves on half a tick each
    /// frame, evenly; it starves on almost no frames; and no unit is ever drawn moving faster than the fastest dash
    /// unless it snapped.
    /// </summary>
    [Test]
    public void At_sixty_frames_a_second_over_a_jittery_lossy_link_the_view_moves_evenly()
    {
        var match = new Match(seed: 5);
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[64 * 1024];
        var interpolator = new SnapshotInterpolator();
        var clock = new InterpolationClock();
        var rng = new Random(3);
        var inFlight = new List<(double At, uint Tick)>();
        var last = new Dictionary<UnitId, Vec2>();
        var now = new Dictionary<UnitId, Vec2>();
        const double frame = 1.0 / 60;
        double time = 0, lastRender = double.NaN;
        uint latest = 0;
        int frames = 0, starved = 0, uneven = 0, fastest = 0, snaps = 0;
        float topSpeed = 0f;
        const int Ticks = 3 * 60 * 30;
        while (match.World.Tick < Ticks)
        {
            match.Step();
            uint tick = (uint)match.World.Tick;
            server.Capture(match.World, TeamId.Team1, Wire);
            if (rng.NextDouble() >= 0.1) inFlight.Add((tick * Dt + 0.05 + rng.NextDouble() * 0.04, tick));
            for (; time < (tick + 1) * Dt; time += frame)
            {
                foreach ((double at, uint t) in inFlight.Where(p => p.At <= time).OrderBy(p => p.At).ToList())
                {
                    inFlight.Remove((at, t));
                    if (t <= latest) continue; // a late one: kept for deltas in the real client, too old to matter here
                    Deliver(server, t, client, buffer);
                    clock.OnSnapshot(t, at);
                    latest = t;
                }
                if (!clock.Started) continue;
                double render = clock.RenderTick(time);
                if (!interpolator.Update(client, latest, render)) continue;
                frames++;
                if (!double.IsNaN(lastRender))
                {
                    Assert.That(render, Is.GreaterThanOrEqualTo(lastRender), "never backwards");
                    double step = render - lastRender;
                    if (tick > 300 && (step < 0.45 || step > 0.55)) uneven++;
                }
                lastRender = render;
                if (interpolator.Starved) starved++;
                now.Clear();
                for (int i = 0; i < interpolator.Count; i++)
                {
                    InterpolatedUnit u = interpolator[i];
                    if (u.Snapped) { snaps++; continue; }
                    now[u.Id] = u.Position;
                    if (!last.TryGetValue(u.Id, out Vec2 before)) continue;
                    float speed = Vec2.Distance(before, u.Position) / (float)frame;
                    topSpeed = Math.Max(topSpeed, speed);
                    if (speed > 22.5f) fastest++; // a dash is 20, and whoever lands beside a Levy is moved aside by it as well
                }
                (last, now) = (now, last);
            }
        }
        TestContext.Out.WriteLine($"{frames} frames, {starved} starved, {uneven} uneven, {snaps} unit-frames snapped, " +
                                  $"top speed {topSpeed:0.0} m/s, {fastest} over 22.5 m/s, clock snaps {clock.Snaps}");
        Assert.That(frames, Is.GreaterThan(Ticks * 2 - 200));
        Assert.That(starved, Is.LessThan(frames / 200), "the 100 ms delay covers the jitter and a lost snapshot");
        Assert.That(uneven, Is.LessThan(frames / 100), "half a tick a frame, evenly");
        Assert.That(clock.Snaps, Is.EqualTo(0));
        Assert.That(snaps, Is.GreaterThan(0));
        Assert.That(fastest, Is.EqualTo(0), "nothing drawn faster than the fastest dash");
    }

    // --- the clock ---

    [Test]
    public void The_clock_draws_a_hundred_milliseconds_behind_the_server_as_the_snapshots_tell_it()
    {
        var clock = new InterpolationClock();
        Assert.That((clock.Started, clock.RenderTick(5)), Is.EqualTo((false, 0d)));
        for (uint t = 100; t < 400; t++) clock.OnSnapshot(t, t * Dt + 0.06); // 60 ms on the way, every time
        double at = 399 * Dt + 0.06;
        Assert.That(clock.Started, Is.True);
        Assert.That(clock.ServerTick(at), Is.EqualTo(399).Within(1e-6), "it reckons by when snapshots arrive");
        Assert.That(clock.RenderTick(at), Is.EqualTo(399 - 3).Within(1e-6), "three ticks behind");
        Assert.That(clock.RenderTick(at + 0.5), Is.EqualTo(399 - 3 + 15).Within(1e-6), "and runs on at the server's pace");
        Assert.That(clock.Snaps, Is.EqualTo(0));
        Assert.That(new InterpolationClock(0.2).DelaySeconds, Is.EqualTo(0.2));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new InterpolationClock(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new InterpolationClock(double.NaN));
    }

    [Test]
    public void Jitter_averages_out_and_one_late_snapshot_cannot_pull_the_view_back()
    {
        var clock = new InterpolationClock();
        var rng = new Random(9);
        double last = double.NegativeInfinity, worst = 0;
        for (uint t = 0; t < 600; t++)
        {
            double arrival = t * Dt + 0.05 + rng.NextDouble() * 0.04;
            if (t == 400) arrival += 0.4; // a 400 ms spike
            clock.OnSnapshot(t, arrival);
            double render = clock.RenderTick(t * Dt + 0.07);
            Assert.That(render, Is.GreaterThanOrEqualTo(last));
            if (t > 100) worst = Math.Max(worst, Math.Abs(render - (t - 3)));
            last = render;
        }
        // Asked twice in one frame, with a late snapshot between: the second answer is not earlier.
        double here = 599 * Dt + 0.07, first = clock.RenderTick(here);
        clock.OnSnapshot(599, here + 0.2);
        Assert.That(clock.ServerTick(here), Is.LessThan(first + 3), "the late one eased the clock back");
        Assert.That(clock.RenderTick(here), Is.EqualTo(first), "but the view holds rather than going back");
        TestContext.Out.WriteLine($"worst drift {worst:0.000} ticks");
        Assert.That(worst, Is.LessThan(0.25), "within a quarter tick of where it should be, spike and all");
        Assert.That(clock.Snaps, Is.EqualTo(0));
    }

    [Test]
    public void A_stalled_client_jumps_forward_and_a_new_match_starts_the_clock_over()
    {
        var clock = new InterpolationClock();
        for (uint t = 0; t < 100; t++) clock.OnSnapshot(t, t * Dt + 0.05);
        double before = clock.RenderTick(99 * Dt + 0.05);
        // The client froze for a second (a hitch): the next snapshots carry ticks a second on from what it expects.
        for (uint t = 130; t < 140; t++) clock.OnSnapshot(t, (t - 30) * Dt + 0.05);
        Assert.That(clock.Snaps, Is.EqualTo(1));
        Assert.That(clock.RenderTick(139 * Dt - 1 + 0.05), Is.EqualTo(139 - 3).Within(1e-6), "it caught up at once");
        Assert.That(before, Is.EqualTo(96).Within(1e-6));

        // The server starts a new match: ticks from 0 again.
        double start = 200;
        for (uint t = 0; t < 10; t++) clock.OnSnapshot(t, start + t * Dt + 0.05);
        Assert.That(clock.Snaps, Is.EqualTo(2));
        Assert.That(clock.RenderTick(start + 9 * Dt + 0.05), Is.EqualTo(9 - 3).Within(0.05), "back to the start, not held at the old match's end");
    }
}
