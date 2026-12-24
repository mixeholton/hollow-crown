using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

public class MovePredictorTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    /// <summary>Positions travel at 1 cm (half a centimetre off on each axis at worst) and speed at 1 mm/s.</summary>
    private const float Exact = 0.012f;

    // ---------------------------------------------------------------- the client's grid

    private static void AssertSameGrid(NavGrid server, NavGrid client, string when)
    {
        Assert.That(client.Columns, Is.EqualTo(server.Columns));
        Assert.That(client.Rows, Is.EqualTo(server.Rows));
        for (int row = 0; row < server.Rows; row++)
        for (int col = 0; col < server.Columns; col++)
        {
            Vec2 c = server.CellCentre(col, row);
            if (client.IsOpen(c) != server.IsOpen(c)) Assert.Fail($"{when}: cell ({col}, {row}) at {c} is open {client.IsOpen(c)} here, {server.IsOpen(c)} on the server");
        }
    }

    [Test]
    public void The_clients_grid_is_the_servers_cell_for_cell_and_opens_where_a_Bulwark_falls()
    {
        MatchSession s = MatchFactory.Create(Content, MatchConfig.Standard(1, 4));
        World world = s.World;
        var client = new ClientNavigation(Content);
        AssertSameGrid(world.Navigation!, client.Grid, "at the start");

        // The first of Team 1's structures in map order that may be killed now: an outer Bulwark.
        var structures = new List<Unit>();
        foreach (Unit u in world.Units)
            if (u.Role == UnitRole.Structure) structures.Add(u);
        Assert.That(structures.Count, Is.EqualTo(client.StructureCount));
        int index = structures.FindIndex(u => u.Team == TeamId.Team1 && !u.IsInvulnerable);
        Unit bulwark = structures[index];
        Vec2 inside = bulwark.Position + new Vec2(bulwark.Radius, 0f);
        Assert.That(client.Grid.IsOpen(inside), Is.False, "its footprint is shut");

        world.Combat.Deal(null, bulwark, DamageType.True, 1e7f);
        s.Match.Step();
        Assert.That(world.Navigation!.IsOpen(inside), Is.True, "the server opened it");

        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        Assert.That(client.Update(view), Is.False, "nothing has fallen in a view with no snapshot");
        Assert.That(view.HasFallen(index), Is.False);
        view.Update(Received(world, TeamId.Team1));
        Assert.That(view.HasFallen(index), Is.True, "seen as rubble");
        int revision = client.Grid.Revision;
        Assert.That(client.Update(view), Is.True);
        Assert.That(client.IsOpened(index), Is.True);
        Assert.That(client.Grid.Revision, Is.GreaterThan(revision), "routes planned before are stale");
        Assert.That(client.Update(view), Is.False, "a footprint opens once");
        AssertSameGrid(world.Navigation!, client.Grid, "after the Bulwark fell");
        Assert.That(Enumerable.Range(0, client.StructureCount).Count(client.IsOpened), Is.EqualTo(1));

        // An enemy Bulwark falls in the fog: the news tells of it, and the grid opens all the same.
        int enemy = structures.FindIndex(u => u.Team == TeamId.Team2 && !u.IsInvulnerable && u.Brain.Kind == BrainKind.Bulwark);
        Unit theirs = structures[enemy];
        Assert.That(world.CanSee(TeamId.Team1, theirs), Is.False, "out of sight");
        world.Combat.Deal(null, theirs, DamageType.True, 1e7f);
        s.Match.Step();
        view.Update(Received(world, TeamId.Team1));
        Assert.That(view.HasFallen(enemy), Is.True);
        Assert.That(client.Update(view), Is.True);
        AssertSameGrid(world.Navigation!, client.Grid, "after the enemy Bulwark fell");
        Assert.That(Enumerable.Range(0, client.StructureCount).Count(view.HasFallen), Is.EqualTo(2));
    }

    private static readonly byte[] Buffer = new byte[64 * 1024];

    private static Snapshot Received(World world, TeamId team, ushort ack = 0)
    {
        var sent = new Snapshot();
        sent.Capture(world, team, Wire);
        sent.InputAck = ack;
        var writer = new BitWriter(Buffer);
        Assert.That(sent.Write(writer), Is.True);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(Buffer, writer.ByteCount), Wire), Is.True);
        return back;
    }

    // ---------------------------------------------------------------- the rig

    /// <summary>
    /// A 5v5 of utility bots in which one Team 1 Claimant has no bot: the test is its player. Every tick is one input
    /// frame; the snapshots go through the wire's bytes and reach the predictor <c>delay</c> ticks late, plus up to
    /// <c>jitter</c> more (so they may arrive out of order), and a share of them never arrive.
    /// </summary>
    private sealed class Rig
    {
        private readonly MatchSession _s;
        private readonly BotDriver _driver;
        private readonly Random _random;
        private readonly int _delay, _jitter;
        private readonly double _loss;
        private readonly List<(long Arrives, long Tick, byte[] Bytes)> _inFlight = new();
        private readonly Snapshot _sent = new Snapshot(), _back = new Snapshot();
        private readonly byte[] _buffer = new byte[64 * 1024];
        /// <summary>By tick: could the server's Claimant's steps have been predicted on that tick?</summary>
        private readonly Dictionary<long, bool> _free = new();

        public Rig(ulong seed, int delay, int jitter = 0, double loss = 0)
        {
            var (session, bots) = BotMatchTests.Seat(5, seed, BotMatchTests.Utility);
            _s = session;
            Me = session.Team1[0];
            _driver = new BotDriver(session.World, bots.Where(b => b.Unit != Me.Id).ToArray());
            Navigation = new ClientNavigation(Content);
            Predictor = new MovePredictor(Navigation.Grid);
            _random = new Random((int)seed);
            _delay = delay;
            _jitter = jitter;
            _loss = loss;
            _free[0] = true;
        }

        public World World => _s.World;
        public Unit Me { get; }
        public ClientNavigation Navigation { get; }
        public MovePredictor Predictor { get; }
        public Random Random => _random;
        public ushort Frame { get; private set; }
        public bool KnowsWalls = true;

        /// <summary>
        /// Sends <paramref name="command"/> in the next frame. The server applies it <paramref name="late"/> ticks after
        /// the tick the predictor is told.
        /// </summary>
        public readonly List<(long Tick, ushort Frame, Command Command)> Held = new();

        public void Send(Command command, int late = 0)
        {
            var q = Command.FromParts(command.Type, command.Unit, command.Point.IsFinite ? Quantize.Point(command.Point) : command.Point, command.Target, command.Slot);
            long applies = World.Tick + 1;
            Predictor.Issue((ushort)(Frame + 1), applies, in q);
            Held.Add((applies + late, (ushort)(Frame + 1), q));
        }

        /// <summary>One server tick: this frame's commands that are due, the bots, the step, a snapshot sent, those due delivered.</summary>
        public void Tick()
        {
            Frame++;
            long next = World.Tick + 1;
            for (int i = 0; i < Held.Count; i++)
            {
                if (Held[i].Tick != next) continue;
                World.Commands.Enqueue(Held[i].Command);
            }
            Held.RemoveAll(h => h.Tick == next);
            // The server applies frames in order: the acknowledgement stops before the oldest frame still held.
            ushort ack = Held.Count == 0 ? Frame : (ushort)(Held.Min(h => h.Frame) - 1);
            _driver.Think();
            _s.Match.Step();
            long t = World.Tick;
            _free[t] = !Me.IsDead && Me.CanMove(t) && !Me.Displacement.IsActive &&
                (Me.Order.Type == OrderType.Move || Me.Order.Type == OrderType.None || Me.Order.Type == OrderType.Recall ||
                 (Me.Order.Type == OrderType.AttackMove && Me.Order.Target == UnitId.None));

            _sent.Capture(World, TeamId.Team1, Wire);
            _sent.InputAck = ack;
            var writer = new BitWriter(_buffer);
            Assert.That(_sent.Write(writer), Is.True);
            if (_random.NextDouble() >= _loss)
                _inFlight.Add((t + _delay + _random.Next(_jitter + 1), t, _buffer.AsSpan(0, writer.ByteCount).ToArray()));

            foreach (var m in _inFlight.Where(m => m.Arrives <= t).OrderBy(m => m.Arrives).ToArray())
            {
                Assert.That(_back.TryRead(new BitReader(m.Bytes, m.Bytes.Length), Wire), Is.True);
                if (KnowsWalls && _back.Tick > Predictor.BaseTick) Navigation.UpdateWalls(_back);
                Predictor.Reconcile(_back, Me.Id);
            }
            _inFlight.RemoveAll(m => m.Arrives <= t);
            Predictor.Predict(t);
        }

        /// <summary>True if the server's Claimant could be predicted on every tick since the predictor's base.</summary>
        public bool FreeSinceBase()
        {
            if (!Predictor.HasBase) return false;
            for (long k = Predictor.BaseTick; k <= World.Tick; k++)
                if (!_free.TryGetValue(k, out bool f) || !f) return false;
            return true;
        }

        public float Error => Vec2.Distance(Predictor.Position, Me.Position);

        private readonly List<Vec2> _route = new();

        /// <summary>A random point within <paramref name="radius"/> whose route bends round a wall, if one turns up in a few tries.</summary>
        public Vec2 Around(float radius)
        {
            Vec2 goal = Near(radius);
            for (int i = 0; i < 20; i++)
            {
                if (Navigation.Grid.TryFindPath(Me.Position, goal, _route) && _route.Count >= 3) return goal;
                goal = Near(radius);
            }
            return goal;
        }

        /// <summary>A random point within <paramref name="radius"/> of the Claimant, on the map.</summary>
        public Vec2 Near(float radius)
        {
            float x = Me.Position.X + (float)(_random.NextDouble() * 2 - 1) * radius;
            float y = Me.Position.Y + (float)(_random.NextDouble() * 2 - 1) * radius;
            NavGrid g = Navigation.Grid;
            return new Vec2(Math.Clamp(x, 1f, g.Columns * g.CellSize - 1f), Math.Clamp(y, 1f, g.Rows * g.CellSize - 1f));
        }
    }

    // ---------------------------------------------------------------- against the server

    /// <summary>
    /// The server is the reference. Its Claimant's player clicks somewhere every second or so (now and then a stop)
    /// for 150 s of a bot match; on every tick its client predicts where the Claimant stands now from late snapshots
    /// and the frames since. Wherever the server's Claimant could be predicted since that snapshot (not stunned,
    /// knocked about, dead or fighting), the prediction is where the server put it, to the wire's centimetre, but for
    /// the rare route that starts at a cell's edge.
    /// </summary>
    [TestCase(4UL, 0, 0, 0.0)]
    [TestCase(5UL, 3, 0, 0.0)]
    [TestCase(6UL, 6, 4, 0.0)]
    [TestCase(7UL, 9, 0, 0.3)]
    [TestCase(8UL, 4, 6, 0.2)]
    public void Under_latency_jitter_and_loss_the_prediction_is_where_the_server_walks(ulong seed, int delay, int jitter, double loss)
    {
        var rig = new Rig(seed, delay, jitter, loss);
        int compared = 0, moving = 0, held = 0, corners = 0, orders = 0, misses = 0, streak = 0, longest = 0;
        long orderedAt = 0;
        float worst = 0f;
        Vec2 lastFacing = rig.Me.Facing;
        while (rig.World.Tick < 150 * 30)
        {
            double roll = rig.Random.NextDouble();
            if (roll < 0.011) rig.Send(Command.Move(rig.Me.Id, rig.Around(40f)));
            else if (roll < 0.012) rig.Send(Command.Stop(rig.Me.Id));
            if (roll < 0.012)
            {
                orders++;
                orderedAt = rig.World.Tick + 1;
            }
            Vec2 before = rig.Me.Position;
            rig.Tick();
            // A turn of more than 8° not on an order's first ticks is a corner.
            if (rig.Me.Facing.X * lastFacing.X + rig.Me.Facing.Y * lastFacing.Y < 0.99f && rig.World.Tick - orderedAt > 2) corners++;
            lastFacing = rig.Me.Facing;
            if (!rig.FreeSinceBase()) { held++; continue; }
            Assert.That(rig.Predictor.Predicting, Is.True, $"tick {rig.World.Tick}: the server's Claimant walks a plain order");
            compared++;
            if (rig.Me.Position != before) moving++;
            worst = Math.Max(worst, rig.Error);
            if (rig.Error <= Exact)
            {
                streak = 0;
                continue;
            }
            misses++;
            if (rig.Error > 0.03f) longest = Math.Max(longest, ++streak); // less is beside the way it took, not another way
            TestContext.Progress.WriteLine($"tick {rig.World.Tick}: predicted {rig.Predictor.Position} from the snapshot of tick {rig.Predictor.BaseTick}, the server has {rig.Me.Position} ({rig.Error:0.###} m off, {rig.Predictor.PendingCount} frames pending)");
        }
        TestContext.Progress.WriteLine($"compared {compared}, moving {moving}, held {held}, orders {orders}, corners {corners}, misses {misses} (longest {longest} ticks), worst {worst * 100:0.##} cm");
        // A route is searched from a cell, so one that starts within the wire's half centimetre of a cell's edge may
        // start in the next cell and take another way. Rare; once the server's snapshot shows the way it took, the
        // prediction follows it again.
        Assert.That(misses, Is.LessThanOrEqualTo(compared / 200), "off the server's walk on 1 tick in 200 at most");
        Assert.That(longest, Is.LessThanOrEqualTo(delay + jitter + 3), "until the snapshot after the order arrives");
        Assert.That(worst, Is.LessThan(1f), "by under a metre: a correction the client blends, never one it snaps");
        Assert.That(compared, Is.GreaterThan(4000), "most ticks are compared");
        Assert.That(moving, Is.GreaterThan(compared / 2), "mostly while walking");
        Assert.That(corners, Is.GreaterThanOrEqualTo(15), "round corners, not only straight at where it was sent");
    }

    /// <summary>
    /// Walls rise across the way it walks, every three seconds for two minutes. A client that knows them walks round them
    /// as the server does, but for the ticks until the news of each has come; one that does not walks into them.
    /// </summary>
    [Test]
    public void Round_a_raised_wall_the_prediction_goes_as_the_server_does()
    {
        (int Compared, int Misses, float Worst, int Walls) Walk(bool knows)
        {
            const int delay = 4;
            var rig = new Rig(12, delay) { KnowsWalls = knows };
            int compared = 0, misses = 0, walls = 0;
            float worst = 0f;
            while (rig.World.Tick < 120 * 30)
            {
                if (rig.World.Tick % 45 == 0) rig.Send(Command.Move(rig.Me.Id, rig.Around(30f)));
                if (rig.World.Tick % 90 == 30 && rig.Me.Order.Type == OrderType.Move)
                {
                    Vec2 way = rig.Me.Facing;
                    if (rig.World.Terrain.Raise(rig.World.Navigation, rig.Me.Position + way * 3f, way, 7f, 1f, rig.World.Tick + 60, TeamId.Team1)) walls++;
                }
                rig.Tick();
                if (!rig.FreeSinceBase()) continue;
                compared++;
                worst = Math.Max(worst, rig.Error);
                if (rig.Error > 0.05f) misses++;
            }
            return (compared, misses, worst, walls);
        }
        var with = Walk(true);
        var without = Walk(false);
        TestContext.Progress.WriteLine($"WALLWALK knowing them: {with}; not: {without}");
        Assert.That(with.Walls, Is.GreaterThan(15));
        Assert.That(with.Compared, Is.GreaterThan(1500));
        Assert.That(without.Misses, Is.GreaterThan(3 * with.Misses), "it is worth telling");
    }

    /// <summary>
    /// A frame the server applies later than the client expected puts the prediction ahead by the steps between; once a
    /// snapshot acknowledges the frame, the prediction is the server's again.
    /// </summary>
    [Test]
    public void A_frame_applied_late_is_corrected_once_the_server_acknowledges_it()
    {
        var rig = new Rig(9, delay: 3);
        while (rig.World.Tick < 30) rig.Tick();
        Vec2 goal = rig.Me.Position + new Vec2(0f, 6f); // north of the fountain is open (4, 61)
        rig.Send(Command.Move(rig.Me.Id, goal), late: 4);
        long sentAt = rig.World.Tick;
        float speed = rig.Me.MoveSpeed(rig.World.Tick) * (float)SimInfo.SecondsPerTick;
        float worstEarly = 0f;
        while (rig.World.Tick < sentAt + 4 + 3) // until a snapshot from after the late tick has arrived
        {
            rig.Tick();
            worstEarly = Math.Max(worstEarly, rig.Error);
        }
        Assert.That(worstEarly, Is.GreaterThan(3 * speed - Exact), "it walked before the server did");
        Assert.That(worstEarly, Is.LessThanOrEqualTo(4 * speed + Exact), "by no more than the ticks it was late");
        for (int i = 0; i < 20; i++)
        {
            rig.Tick();
            Assert.That(rig.Error, Is.LessThanOrEqualTo(Exact), $"tick {rig.World.Tick}");
        }
        Assert.That(rig.Predictor.PendingCount, Is.Zero);
    }

    /// <summary>A stunned Claimant keeps its order but stands; the client stands it too and predicts again once free.</summary>
    [Test]
    public void A_stun_holds_the_prediction_still_and_a_knockback_holds_it_on_the_snapshot()
    {
        var rig = new Rig(10, delay: 3);
        while (rig.World.Tick < 30) rig.Tick();
        rig.Send(Command.Move(rig.Me.Id, rig.Me.Position + new Vec2(0f, 6f)));
        for (int i = 0; i < 10; i++) rig.Tick();

        rig.Me.ApplyStatus(StatusKind.Stun, rig.World.NewModifierSource(), rig.Me.Id, rig.World.Tick, 15);
        for (int i = 0; i < 4; i++) rig.Tick(); // the stun's snapshot has arrived
        Vec2 stood = rig.Predictor.Position;
        for (int i = 0; i < 8; i++)
        {
            rig.Tick();
            Assert.That(rig.Predictor.Predicting, Is.True);
            Assert.That(rig.Predictor.Position, Is.EqualTo(stood), "stands while the snapshots say it cannot move");
            Assert.That(rig.Error, Is.LessThanOrEqualTo(Exact));
        }
        for (int i = 0; i < 10; i++) rig.Tick();
        Assert.That(rig.Predictor.Position, Is.Not.EqualTo(stood), "walks on once free");
        Assert.That(rig.Error, Is.LessThanOrEqualTo(Exact));

        Assert.That(rig.Me.Displacement.Start(DisplacementKind.Knockback, new Vec2(1f, 0f), 10f, 2f), Is.True);
        for (int i = 0; i < 4; i++) rig.Tick();
        Assert.That(rig.Predictor.Predicting, Is.False, "a knockback is the server's to say");
        Assert.That(rig.Error, Is.GreaterThan(Exact), "the snapshot is 3 ticks old while it flies");
    }

    /// <summary>
    /// A route of more corners than a path holds (a serpentine of 19 walls) is walked to its 32nd corner, planned again
    /// from there, and walked on, by the server and the predictor alike.
    /// </summary>
    [Test]
    public void A_route_longer_than_a_path_holds_is_planned_again_where_it_runs_out_on_both_sides()
    {
        static Vec2[] Rect(float x0, float y0, float x1, float y1) => new[] { new Vec2(x0, y0), new Vec2(x1, y0), new Vec2(x1, y1), new Vec2(x0, y1) };
        static NavGrid Maze()
        {
            var walls = new List<Vec2[]>();
            for (int i = 1; i <= 19; i++)
                walls.Add(i % 2 == 1 ? Rect(i * 3 - 0.25f, 0f, i * 3 + 0.25f, 25f) : Rect(i * 3 - 0.25f, 5f, i * 3 + 0.25f, 30f));
            return NavGrid.Build(60, 30, Rect(0, 0, 60, 30), walls);
        }
        var world = new World(unitCapacity: 8, seed: 1) { Navigation = Maze() };
        var match = new Match(world, new ISimSystem[] { new CommandSystem(), new global::HollowCrown.Sim.Movement.MovementSystem() });
        Unit me = world.Units.Spawn(TeamId.Team1, new Vec2(1.5f, 15f), 0.5f);
        me.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MoveSpeed, 3.45f);
        var goal = new Vec2(58.5f, 15f);
        var predictor = new MovePredictor(Maze());
        const int delay = 3;
        var history = new List<(Vec2 Position, Vec2 Facing, OrderType Order)>();

        history.Add((me.Position, me.Facing, OrderType.None)); // tick 0, before the order: the first base
        world.Commands.Enqueue(Command.Move(me.Id, goal));
        predictor.Issue(1, 1, Command.Move(me.Id, goal));
        bool replanned = false;
        float worst = 0f;
        while (world.Tick == 0 || (world.Tick < 30 * 240 && me.Order.Type == OrderType.Move))
        {
            match.Step();
            if (world.Tick == 1) Assert.That(me.Path.IsComplete, Is.False, $"{UnitPath.Capacity} corners are not enough");
            else if (me.Path.IsComplete) replanned = true;
            history.Add((Quantize.Point(me.Position), me.Facing, me.Order.Type));
            long seen = Math.Max(0, world.Tick - delay);
            var (position, facing, order) = history[(int)seen];
            var p = new ClaimantPrivate { Order = order, OrderPoint = goal, MoveSpeedMm = 3_450, CanMove = true };
            predictor.Reconcile(seen, seen == 0 ? (ushort)0 : (ushort)1, position, facing, p, dead: false);
            predictor.Predict(world.Tick);
            float error = Vec2.Distance(predictor.Position, me.Position);
            worst = Math.Max(worst, error);
            Assert.That(error, Is.LessThanOrEqualTo(Exact), $"tick {world.Tick}: predicted {predictor.Position}, the server has {me.Position}");
        }
        Assert.That(replanned, Is.True, "the server planned the rest of the way");
        Assert.That(me.Position, Is.EqualTo(goal), "and got there");
        TestContext.Progress.WriteLine($"arrived at tick {world.Tick}, worst {worst * 100:0.##} cm");
    }

    [Test]
    public void Issuing_reconciling_and_predicting_allocate_nothing()
    {
        var predictor = new MovePredictor(new ClientNavigation(Content).Grid);
        var me = new UnitId(3, 1);
        var p = new ClaimantPrivate { Order = OrderType.Move, OrderPoint = new Vec2(40f, 40f), MoveSpeedMm = 3_450, CanMove = true };
        Vec2[] goals = { new Vec2(40f, 40f), new Vec2(4f, 61f), new Vec2(20f, 70f), new Vec2(60f, 20f) };
        void Run(int from, int count)
        {
            for (int t = from; t < from + count; t++)
            {
                predictor.Issue((ushort)t, t + 3, Command.Move(me, goals[t / 20 % goals.Length]));
                predictor.Reconcile(t, (ushort)(t - 3), new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false);
                predictor.Predict(t + 3);
            }
        }
        Run(10, 200); // warm: the search's list has grown to its longest route
        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(210, 400);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    /// <summary>The server walks to the point as the wire carries it, to the centimetre, and so does the prediction.</summary>
    [Test]
    public void A_frames_point_is_taken_at_the_wires_centimetre()
    {
        var predictor = new MovePredictor(new ClientNavigation(Content).Grid);
        var p = new ClaimantPrivate { Order = OrderType.None, MoveSpeedMm = 3_000, CanMove = true };
        predictor.Reconcile(100, 0, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false);
        var clicked = new Vec2(4.0041f, 60.9962f);
        predictor.Issue(1, 101, Command.Move(new UnitId(3, 1), clicked));
        predictor.Predict(100 + 30 * 3);
        Assert.That(predictor.Position, Is.EqualTo(Quantize.Point(clicked)));
        Assert.That(predictor.Position, Is.Not.EqualTo(clicked));
    }

    /// <summary>A snapshot's point inside shut ground (a Bulwark's footprint, say): moved to the nearest open point first, as the server moves it.</summary>
    [Test]
    public void On_shut_ground_the_Claimant_is_put_on_the_nearest_open_point()
    {
        var navigation = new ClientNavigation(Content);
        var predictor = new MovePredictor(navigation.Grid);
        Vec2 bulwark = Content.Map.Structures[0].Position;
        Assert.That(navigation.Grid.IsOpen(bulwark), Is.False);
        Assert.That(navigation.Grid.TryNearestOpen(bulwark, out Vec2 open), Is.True);
        var p = new ClaimantPrivate { Order = OrderType.None, MoveSpeedMm = 3_000, CanMove = false };
        predictor.Reconcile(100, 0, bulwark, new Vec2(1f, 0f), p, dead: false);
        predictor.Predict(101);
        Assert.That(predictor.Position, Is.EqualTo(open), "stunned and standing still, all the same");
    }

    // ---------------------------------------------------------------- frames

    [Test]
    public void Only_orders_are_recorded_a_frame_keeps_its_last_and_acknowledged_frames_are_dropped()
    {
        var predictor = new MovePredictor(new ClientNavigation(Content).Grid);
        var me = new UnitId(3, 1);
        Assert.That(predictor.Issue(1, 10, Command.Buy(me, 0)), Is.False);
        Assert.That(predictor.Issue(1, 10, Command.LevelUp(me, 0)), Is.False);
        Assert.That(predictor.Issue(1, 10, Command.Move(me, new Vec2(float.NaN, 1f))), Is.False, "the server refuses it");
        Assert.That(predictor.Issue(1, 10, Command.Move(me, new Vec2(10f, 61f))), Is.True);
        Assert.That(predictor.Issue(1, 10, Command.Move(me, new Vec2(4f, 61f))), Is.True);
        Assert.That(predictor.PendingCount, Is.EqualTo(1), "the second replaced the first");
        Assert.That(predictor.Issue(0, 10, Command.Stop(me)), Is.False, "older than the newest");
        Assert.That(predictor.Issue(2, 11, Command.Stop(me)), Is.True);
        Assert.That(predictor.Issue(ushort.MaxValue, 12, Command.Stop(me)), Is.False, "frame numbers wrap: 65535 is before 2");

        var p = new ClaimantPrivate { Order = OrderType.Move, OrderPoint = new Vec2(4f, 61f), MoveSpeedMm = 3_450, CanMove = true };
        Assert.That(predictor.Reconcile(10, 1, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false), Is.True);
        Assert.That(predictor.PendingCount, Is.EqualTo(1), "frame 1 is acknowledged");
        Assert.That(predictor.Reconcile(10, 2, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false), Is.False, "not newer");
        Assert.That(predictor.Reconcile(9, 2, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false), Is.False, "older");
        Assert.That(predictor.PendingCount, Is.EqualTo(1), "an old snapshot changes nothing");
        Assert.That(predictor.Issue(1, 12, Command.Stop(me)), Is.False, "already acknowledged");

        var later = new MovePredictor(new ClientNavigation(Content).Grid);
        later.Reconcile(10, 5, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false);
        Assert.That(later.Issue(5, 11, Command.Stop(me)), Is.False, "acknowledged, with nothing pending");
        Assert.That(later.Issue(6, 11, Command.Stop(me)), Is.True);

        for (int f = 3; f < 3 + MovePredictor.MaxPending; f++) predictor.Issue((ushort)f, 20 + f, Command.Stop(me));
        Assert.That(predictor.PendingCount, Is.EqualTo(MovePredictor.MaxPending), "the oldest are given up");
        predictor.Reset();
        Assert.That(predictor.PendingCount, Is.Zero);
        Assert.That(predictor.HasBase, Is.False);
        predictor.Predict(30);
        Assert.That(predictor.Predicting, Is.False);
    }

    /// <summary>From one base and no frames, a move to an open point is the straight walk at the snapshot's speed, ending on it.</summary>
    [Test]
    public void A_straight_walk_is_speed_times_ticks_and_ends_on_the_point()
    {
        var predictor = new MovePredictor(new ClientNavigation(Content).Grid);
        var p = new ClaimantPrivate { Order = OrderType.Move, OrderPoint = new Vec2(4f, 61f), MoveSpeedMm = 3_000, CanMove = true };
        predictor.Reconcile(100, 0, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false);
        predictor.Predict(110);
        Assert.That(predictor.Position.X, Is.EqualTo(4f).Within(1e-4));
        Assert.That(predictor.Position.Y, Is.EqualTo(56f).Within(1e-4), "3 m/s for a third of a second");
        Assert.That(predictor.Facing.Y, Is.EqualTo(1f).Within(1e-5));
        predictor.Predict(100 + 30 * 3);
        Assert.That(predictor.Position, Is.EqualTo(new Vec2(4f, 61f)), "stops exactly on it");
        Assert.That(predictor.Predicting, Is.True);

        p.CanMove = false;
        predictor.Reconcile(101, 0, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false);
        predictor.Predict(130);
        Assert.That(predictor.Position, Is.EqualTo(new Vec2(4f, 55f)), "stunned");
        Assert.That(predictor.Predicting, Is.True);

        p.CanMove = true;
        p.Order = OrderType.Attack;
        predictor.Reconcile(102, 0, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false);
        predictor.Predict(130);
        Assert.That(predictor.Position, Is.EqualTo(new Vec2(4f, 55f)));
        Assert.That(predictor.Predicting, Is.False, "a chase is the server's");

        p.Order = OrderType.Recall;
        predictor.Reconcile(103, 0, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: false);
        predictor.Predict(130);
        Assert.That(predictor.Position, Is.EqualTo(new Vec2(4f, 55f)));
        Assert.That(predictor.Predicting, Is.True, "a recall stands still");

        p.Order = OrderType.Move;
        predictor.Reconcile(104, 0, new Vec2(4f, 55f), new Vec2(1f, 0f), p, dead: true);
        predictor.Predict(130);
        Assert.That(predictor.Predicting, Is.False, "the dead");
    }
}
