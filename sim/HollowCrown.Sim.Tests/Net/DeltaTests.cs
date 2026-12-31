using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>Delta snapshots against an acknowledged baseline (docs/BLUEPRINT.md §3).</summary>
public class DeltaTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);
    private static readonly TeamId[] Teams = { TeamId.Team1, TeamId.Team2 };

    /// <summary>
    /// What one client of each team would get, playing a Medium 5v5 with the server's snapshot history and the
    /// client's own, the client acknowledging <paramref name="lag"/> ticks late. Every decoded snapshot is checked
    /// against the server's; returns the bytes sent per team per tick, and fills <paramref name="full"/>, if given,
    /// with what a full snapshot would have cost instead.
    /// </summary>
    private static List<int>[] Play(long ticks, int lag, int seed = 4, List<int>[]? full = null)
    {
        var live = new LiveMatch((ulong)seed);
        var session = live.Session;
        World world = session.World;
        var server = new[] { new SnapshotHistory(), new SnapshotHistory() };
        var client = new[] { new SnapshotHistory(), new SnapshotHistory() };
        var received = new uint[] { 0, 0 };
        var bytes = new[] { new List<int>(), new List<int>() };
        var buffer = new byte[64 * 1024];
        var writer = new BitWriter(buffer);
        var fullWriter = new BitWriter(new byte[64 * 1024]);
        while (world.Tick < ticks && !world.IsOver)
        {
            live.To(world.Tick + 1);
            uint tick = (uint)world.Tick;
            for (int t = 0; t < 2; t++)
            {
                Snapshot sent = server[t].Capture(world, Teams[t], Wire);
                // The client's acknowledgement of what it had `lag` ticks ago reaches the server now.
                uint acked = received[t] > 0 && tick > (uint)lag ? Math.Min(received[t], tick - (uint)lag) : 0;
                writer.Reset();
                Assert.That(server[t].Write(writer, tick, acked, out bool delta), Is.True);
                Assert.That(client[t].TryReceive(buffer, writer.ByteCount, Wire, out Snapshot? got), Is.True, $"tick {tick} team {t + 1} delta {delta}");
                if (!got!.ContentEquals(sent)) Assert.Fail($"tick {tick} team {t + 1}: the decoded snapshot differs (delta {delta} against {acked})");
                received[t] = tick;
                bytes[t].Add(writer.ByteCount);
                if (full == null) continue;
                fullWriter.Reset();
                sent.Write(fullWriter);
                full[t].Add(fullWriter.ByteCount);
            }
        }
        return bytes;
    }

    [TestCase(1)]
    [TestCase(6)]
    [TestCase(40)]
    public void Three_minutes_of_deltas_decode_to_exactly_the_snapshots_sent(int lag)
    {
        List<int>[] bytes = Play(3 * 1800, lag);
        double perSecond = bytes.Average(b => b.Average()) * 30 / 1024.0;
        TestContext.Out.WriteLine($"lag {lag}: {perSecond:0.00} KiB/s per client over the first 3 minutes");
        Assert.That(bytes[0], Has.Count.EqualTo(3 * 1800));
    }

    [Test, Category(BotMatchTests.FullMatch)]
    public void A_whole_5v5_runs_under_the_bandwidth_target_at_200_ms()
    {
        // Lag 6 ticks: the acknowledgement of a snapshot arrives 200 ms after it was sent.
        var full = new[] { new List<int>(), new List<int>() };
        List<int>[] bytes = Play(60 * 1800, lag: 6, full: full);
        for (int t = 0; t < 2; t++)
        {
            List<int> b = bytes[t];
            double mean = b.Average() * 30 / 1000.0;
            var seconds = Enumerable.Range(0, b.Count / 30).Select(k => b.Skip(k * 30).Take(30).Sum() / 1000.0).OrderBy(x => x).ToList();
            double p95 = seconds[(int)(seconds.Count * 0.95)], peak = seconds[^1];
            TestContext.Out.WriteLine($"team {t + 1}: {b.Count / 1800.0:0.0} min, mean {mean:0.00} kB/s, p95 second {p95:0.00} kB/s, " +
                $"worst second {peak:0.00} kB/s, largest message {b.Max()} bytes; full snapshots {full[t].Average():0} bytes on average, {full[t].Max()} at most");
            Assert.That(mean, Is.LessThan(12), "BLUEPRINT §3 target: under 12 kB/s per client at 5v5");
        }
    }

    /// <summary>One spell for another at the same rank: nothing else of the player's changes with it.</summary>
    [Test]
    public void A_spell_changed_alone_is_told()
    {
        MatchSession s = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[64 * 1024];
        var writer = new BitWriter(buffer);
        foreach (int spell in new[] { 0, 1, 2, 2 })
        {
            uint before = (uint)s.World.Tick;
            s.World.Commands.Enqueue(Command.Choose(s.Team1[0].Id, spell, 1));
            s.Match.Step();
            Snapshot sent = server.Capture(s.World, TeamId.Team1, Wire);
            writer.Reset();
            Assert.That(server.Write(writer, sent.Tick, spell == 0 ? 0 : before, out bool delta), Is.True);
            Assert.That(delta, Is.EqualTo(spell != 0));
            Assert.That(client.TryReceive(buffer, writer.ByteCount, Wire, out Snapshot? got), Is.True);
            Assert.That(got!.Private(0).Spells, Is.EqualTo(new[] { 0, spell + 1 }));
        }
    }

    /// <summary>Protocol 21: a role taken at the shop, and nothing else with it.</summary>
    [Test]
    public void A_role_changed_alone_is_told()
    {
        var (world, a, _) = Pair();
        var (before, after) = BeforeAndAfter(world, () => typeof(Unit).GetProperty(nameof(Unit.Calling))!.SetValue(a, HollowCrown.Sim.Claimants.ClaimantRole.Support));
        Assert.That(before.ContentEquals(after), Is.False);
        Assert.That(RoundTrip(before, after, out Snapshot back, out _), Is.True);
        Assert.That((back.ContentEquals(after), back.Private(0).Calling), Is.EqualTo((true, HollowCrown.Sim.Claimants.ClaimantRole.Support)));
        (before, after) = BeforeAndAfter(world, () => typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(a, 777));
        Assert.That(RoundTrip(before, after, out back, out _), Is.True);
        Assert.That((back.Private(0).Gold, back.Private(0).Calling), Is.EqualTo((777, HollowCrown.Sim.Claimants.ClaimantRole.Support)), "kept when it is not told again");
    }

    [Test]
    public void A_delta_is_a_small_part_of_a_full_snapshot()
    {
        var live = new LiveMatch(4);
        var session = live.Session;
        live.To(3 * 1800);
        var before = new Snapshot();
        before.Capture(session.World, TeamId.Team1, Wire);
        live.To(session.World.Tick + 1);
        var now = new Snapshot();
        now.Capture(session.World, TeamId.Team1, Wire);
        var w = new BitWriter(new byte[64 * 1024]);
        now.Write(w);
        int full = w.ByteCount;
        w.Reset();
        now.WriteDelta(w, before);
        TestContext.Out.WriteLine($"3:00, one tick on: full {full} bytes, delta {w.ByteCount}");
        Assert.That(w.ByteCount, Is.LessThan(full / 3));
    }

    // ---------------- Hand-made worlds ----------------

    /// <summary>A world with no fog and two Team 1 Claimants at slots 0 and 1.</summary>
    private static (World World, Unit A, Unit B) Pair()
    {
        var world = new World(8, seed: 1);
        Unit a = Body(world, new Vec2(10, 10));
        Unit b = Body(world, new Vec2(20, 20));
        return (world, a, b);
    }

    private static Unit Body(World world, Vec2 at)
    {
        Unit u = world.Units.Spawn(TeamId.Team1, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 500);
        u.RestoreFullHealth();
        return u;
    }

    private static Snapshot Snap(World world)
    {
        var s = new Snapshot();
        s.Capture(world, TeamId.Team1, Wire);
        return s;
    }

    /// <summary>Snapshots at ticks 10 and 13 (no systems run: the tick is moved by stepping an empty match).</summary>
    private static (Snapshot Before, Snapshot After) BeforeAndAfter(World world, Action change)
    {
        var match = new Match(world, Array.Empty<ISimSystem>());
        long from = Math.Max(world.Tick, 10);
        while (world.Tick < from) match.Step();
        Snapshot before = Snap(world);
        change();
        while (world.Tick < from + 3) match.Step();
        return (before, Snap(world));
    }

    private static bool RoundTrip(Snapshot before, Snapshot after, out Snapshot back, out int bytes)
    {
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        Assert.That(after.WriteDelta(w, before), Is.True);
        bytes = w.ByteCount;
        back = new Snapshot();
        return back.TryReadDelta(new BitReader(buffer, w.ByteCount), before, Wire);
    }

    /// <summary>
    /// What a unit is seen to begin (protocol 11). Lady Vesper attacks, casts, attacks again, recalls and is stopped;
    /// each tick crosses a delta against three ticks before and must say what the server has her doing.
    /// </summary>
    [Test]
    public void What_a_unit_does_crosses_a_delta_with_its_tick_and_wind_up()
    {
        var world = new World(8, seed: 1);
        var match = new Match(world, new ISimSystem[] { new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(), new RecallSystem(MatchFactoryTests.Content().Economy) });
        Unit vesper = ClaimantSetup.Spawn(world, ClaimantCatalogueTests.Roster().Get("claimant.vesper"), TeamId.Team1, new Vec2(10, 10));
        for (int slot = 0; slot < 3; slot++) vesper.Abilities.Learn(slot);
        Unit foe = world.Units.Spawn(TeamId.Team2, new Vec2(13, 10), 0.5f);
        foe.Stats.SetBase(StatId.MaxHealth, 100_000);
        foe.RestoreFullHealth();

        var history = new List<Snapshot>();
        var again = new Snapshot();
        var seen = new List<(ActKind Act, int Slot, uint Tick, int Windup)>();
        void Play(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                match.Step();
                Snapshot now = Snap(world);
                again.Capture(world, TeamId.Team1, Wire);
                Assert.That(again.ContentEquals(now), Is.True, "nothing left over from the tick before");
                history.Add(now);
                if (history.Count < 4) continue;
                Assert.That(RoundTrip(history[^4], now, out Snapshot back, out _), Is.True);
                Assert.That(back.ContentEquals(now), Is.True);
                UnitView v = back[0];
                (ActKind, int, uint, int) told = (v.Act, v.ActSlot, v.ActTick, v.ActWindup);
                UnitAct act = vesper.Act;
                Assert.That(told, Is.EqualTo(vesper.RecallStartTick != 0 ? (ActKind.Recall, 0, (uint)vesper.RecallStartTick, 0)
                    : act.Kind == UnitActKind.None || world.Tick > act.BeganAtTick + act.WindupTicks + 60 ? (ActKind.None, 0, 0u, 0)
                    : (act.Kind == UnitActKind.Cast ? ActKind.Cast : ActKind.Attack, act.Slot, (uint)act.BeganAtTick, act.WindupTicks)), $"tick {world.Tick}");
                if (seen.Count == 0 || seen[^1] != told) seen.Add(told);
            }
        }

        Play(5);
        world.Commands.Enqueue(Command.Attack(vesper.Id, foe.Id));
        Play(60);
        world.Commands.Enqueue(Command.Cast(vesper.Id, 1, new Vec2(12, 12), UnitId.None));
        Play(2);
        world.Commands.Enqueue(Command.Cast(vesper.Id, 2, new Vec2(12, 12), UnitId.None));
        Play(60);
        world.Commands.Enqueue(Command.Recall(vesper.Id));
        Play(20);
        world.Commands.Enqueue(Command.Stop(vesper.Id));
        Play(5);

        // Every 1/0.63 s an attack, its blow a fifth of that in (10 ticks, the first of them its own).
        Assert.That(seen.Select(s => (s.Act, s.Slot, s.Windup)), Is.EqualTo(new[]
        {
            (ActKind.None, 0, 0), (ActKind.Attack, 0, 9), (ActKind.Attack, 0, 9), (ActKind.Cast, 1, 0), (ActKind.Cast, 2, 0),
            (ActKind.Attack, 0, 9), (ActKind.Recall, 0, 0), (ActKind.Attack, 0, 9),
        }), string.Join(" ", seen));
        Assert.That(seen[^1].Tick, Is.EqualTo(seen[^3].Tick), "the recall broken off, her last attack is the last thing she did");

        // Told once: with nothing new, the same as if she had done nothing at all.
        Play(3);
        Assert.That(RoundTrip(history[^4], history[^1], out _, out int bytes), Is.True);
        var (quiet, _, _) = Pair();
        var (one, two) = BeforeAndAfter(quiet, () => { });
        Assert.That(RoundTrip(one, two, out _, out int quietBytes), Is.True);
        Assert.That(bytes, Is.LessThanOrEqualTo(quietBytes));

        // Two seconds after its blow nobody is told of it any more: an enemy in the fog may have done it.
        int before = seen.Count;
        Play(70);
        Assert.That(seen.Skip(before), Is.EqualTo(new[] { (ActKind.None, 0, 0u, 0) }));
        Assert.That(vesper.Act.Kind, Is.EqualTo(UnitActKind.Attack), "though she did nothing since");

        vesper.Stats.SetBase(StatId.AttackSpeed, 0.02f);
        world.Commands.Enqueue(Command.Attack(vesper.Id, foe.Id));
        match.Step();
        Assert.That(vesper.Act.WindupTicks, Is.GreaterThan(255));
        Snapshot slow = Snap(world);
        Assert.That((slow[0].Act, slow[0].ActWindup), Is.EqualTo((ActKind.Attack, 255)), "the longest told");
        Assert.That(RoundTrip(history[^1], slow, out Snapshot told255, out _) && told255.ContentEquals(slow), Is.True);
    }

    [Test]
    public void An_order_and_a_hit_cross_a_delta_and_an_old_hit_costs_nothing()
    {
        var (world, a, b) = Pair();
        Unit foe = world.Units.Spawn(TeamId.Team2, new Vec2(11, 10), 0.5f);
        var match = new Match(world, Array.Empty<ISimSystem>());
        while (world.Tick < 5) match.Step();
        Assert.That(Snap(world).Private(0).HitTicksAgo, Is.EqualTo(-1), "never hit");
        world.Combat.Deal(foe, a, global::HollowCrown.Sim.Combat.DamageType.True, 1f);
        a.Order = UnitOrder.CastAbility(1, new Vec2(12, 10), b.Id);
        while (world.Tick < 10) match.Step();
        Snapshot before = Snap(world);
        Assert.That(before.Private(0).HitTicksAgo, Is.EqualTo(5));

        // Only the slot changes: the order is still sent.
        a.Order = UnitOrder.CastAbility(2, new Vec2(12, 10), b.Id);
        while (world.Tick < 13) match.Step();
        Snapshot after = Snap(world);
        Assert.That(RoundTrip(before, after, out Snapshot back, out _), Is.True);
        Assert.That(back.ContentEquals(after), Is.True);
        Assert.That((back.Private(0).Order, back.Private(0).OrderSlot, back.Private(0).HitTicksAgo), Is.EqualTo((OrderType.Cast, 2, 8)));

        // Nothing new: the old hit has only counted up, so the block costs what an unchanged one costs.
        while (world.Tick < 16) match.Step();
        Snapshot later = Snap(world);
        Assert.That(RoundTrip(after, later, out back, out int bytes), Is.True);
        Assert.That(back.ContentEquals(later), Is.True);
        var (quiet, _, _) = Pair();
        var (q1, q2) = BeforeAndAfter(quiet, () => { });
        Assert.That(RoundTrip(q1, q2, out _, out int quietBytes), Is.True);
        Assert.That(bytes, Is.EqualTo(quietBytes));
    }

    /// <summary>
    /// What the own client needs to predict its Claimant's steps (protocol 8): the speed it walks at now, to the
    /// millimetre a second, whether it may walk, and whether a dash or knockback is moving it instead.
    /// </summary>
    [Test]
    public void Speed_a_stun_and_a_dash_cross_a_delta_and_a_full_snapshot()
    {
        var (world, a, b) = Pair();
        a.Stats.SetBase(StatId.MoveSpeed, 3.45f);
        b.Stats.SetBase(StatId.MoveSpeed, 3.3f);
        var (before, after) = BeforeAndAfter(world, () =>
        {
            a.ApplyStatus(HollowCrown.Sim.Statuses.StatusKind.Slow, world.NewModifierSource(), b.Id, world.Tick, 60, 0.3f);
            a.Displacement.Start(DisplacementKind.Dash, new Vec2(1, 0), 12f, 4f);
            b.ApplyStatus(HollowCrown.Sim.Statuses.StatusKind.Stun, world.NewModifierSource(), a.Id, world.Tick, 60);
        });
        Assert.That((before.Private(0).MoveSpeedMm, before.Private(0).CanMove, before.Private(0).Displaced), Is.EqualTo((3450, true, false)));
        Assert.That((before.Private(1).MoveSpeedMm, before.Private(1).CanMove, before.Private(1).Displaced), Is.EqualTo((3300, true, false)));
        Assert.That((after.Private(0).MoveSpeedMm, after.Private(0).CanMove, after.Private(0).Displaced), Is.EqualTo((2415, true, true)), "slowed by 30 % and dashing");
        Assert.That((after.Private(1).MoveSpeedMm, after.Private(1).CanMove, after.Private(1).Displaced), Is.EqualTo((3300, false, false)), "stunned");

        Assert.That(RoundTrip(before, after, out Snapshot back, out _), Is.True);
        Assert.That(back.ContentEquals(after), Is.True);
        Assert.That((back.Private(0).MoveSpeedMm, back.Private(0).Displaced, back.Private(1).CanMove), Is.EqualTo((2415, true, false)));
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        Assert.That(after.Write(w), Is.True);
        var whole = new Snapshot();
        Assert.That(whole.TryRead(new BitReader(buffer, w.ByteCount), Wire), Is.True);
        Assert.That(whole.ContentEquals(after), Is.True);
        Assert.That((whole.Private(0).MoveSpeedMm, whole.Private(0).Displaced, whole.Private(1).CanMove), Is.EqualTo((2415, true, false)));

        // Unchanged since: costs what a quiet block costs.
        var match = new Match(world, Array.Empty<ISimSystem>());
        while (world.Tick < 16) match.Step();
        Snapshot later = Snap(world);
        Assert.That(RoundTrip(after, later, out back, out int bytes), Is.True);
        Assert.That(back.ContentEquals(later), Is.True);
        var (quiet, qa, qb) = Pair();
        qa.Stats.SetBase(StatId.MoveSpeed, 3.45f);
        qb.Stats.SetBase(StatId.MoveSpeed, 3.3f);
        var (q1, q2) = BeforeAndAfter(quiet, () => { });
        Assert.That(RoundTrip(q1, q2, out _, out int quietBytes), Is.True);
        Assert.That(bytes, Is.EqualTo(quietBytes));

        // Each on its own: only a speed, then only the end of the dash.
        b.Stats.SetBase(StatId.MoveSpeed, 3.5f);
        while (world.Tick < 19) match.Step();
        Snapshot faster = Snap(world);
        Assert.That(RoundTrip(later, faster, out back, out _), Is.True);
        Assert.That((back.ContentEquals(faster), back.Private(1).MoveSpeedMm), Is.EqualTo((true, 3500)));
        a.Displacement.Clear();
        while (world.Tick < 22) match.Step();
        Snapshot landed = Snap(world);
        Assert.That(RoundTrip(faster, landed, out back, out _), Is.True);
        Assert.That((back.ContentEquals(landed), back.Private(0).Displaced), Is.EqualTo((true, false)));
    }

    /// <summary>Protocol 13: the player is told which enemy Bulwark shoots at it, seen or not, and nobody else's business.</summary>
    [Test]
    public void Who_aims_at_an_own_Claimant_crosses_a_delta_and_a_full_snapshot()
    {
        var (world, a, b) = Pair();
        Unit Bulwark(TeamId team, float x)
        {
            Unit u = world.Units.Spawn(team, new Vec2(x, 30f), 1f);
            u.Role = UnitRole.Structure;
            u.Brain.AssignStructure(BrainKind.Bulwark, null, 1, 100f, 0f);
            return u;
        }
        Unit first = Bulwark(TeamId.Team2, 10f), second = Bulwark(TeamId.Team2, 14f), ours = Bulwark(TeamId.Team1, 18f);
        Unit brute = world.Units.Spawn(TeamId.Team2, new Vec2(11f, 10f), 0.5f);
        brute.Order = ours.Order = UnitOrder.AttackUnit(b.Id);
        var (before, after) = BeforeAndAfter(world, () => first.Order = second.Order = UnitOrder.AttackUnit(a.Id));
        Assert.That((before.Private(0).AimedAtBy, before.Private(1).AimedAtBy), Is.EqualTo((UnitId.None, UnitId.None)), "a Bulwark of the other side, nothing else");
        Assert.That((after.Private(0).AimedAtBy, after.Private(1).AimedAtBy), Is.EqualTo((first.Id, UnitId.None)));

        Assert.That(RoundTrip(before, after, out Snapshot back, out _), Is.True);
        Assert.That((back.ContentEquals(after), back.Private(0).AimedAtBy), Is.EqualTo((true, first.Id)));
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        Assert.That(after.Write(w), Is.True);
        var whole = new Snapshot();
        Assert.That(whole.TryRead(new BitReader(buffer, w.ByteCount), Wire), Is.True);
        Assert.That((whole.ContentEquals(after), whole.Private(0).AimedAtBy), Is.EqualTo((true, first.Id)));

        var match = new Match(world, Array.Empty<ISimSystem>());
        while (world.Tick < 16) match.Step();
        Snapshot later = Snap(world);
        Assert.That(RoundTrip(after, later, out back, out _), Is.True);
        Assert.That((back.ContentEquals(later), back.Private(0).AimedAtBy), Is.EqualTo((true, first.Id)), "still");
        first.Order = UnitOrder.None;
        Assert.That(Snap(world).Private(0).AimedAtBy, Is.EqualTo(second.Id), "the other one");
        second.Order = UnitOrder.MoveTo(new Vec2(1f, 1f));
        while (world.Tick < 19) match.Step();
        Snapshot gone = Snap(world);
        Assert.That(RoundTrip(later, gone, out back, out _), Is.True);
        Assert.That((back.ContentEquals(gone), back.Private(0).AimedAtBy), Is.EqualTo((true, UnitId.None)));
        later.Capture(world, TeamId.Team1, Wire); // the server fills the same snapshots again and again
        Assert.That(later.Private(0).AimedAtBy, Is.EqualTo(UnitId.None), "nothing left from what it held before");
    }

    /// <summary>Protocol 14: a player's own stats, for its panel; only those that changed, and nothing while none does.</summary>
    [Test]
    public void Own_stats_cross_a_delta_and_a_full_snapshot()
    {
        var (world, a, b) = Pair();
        for (int i = 0; i < OwnStats.Count; i++)
        {
            StatId stat = OwnStats.Id(i);
            b.Stats.SetBase(StatId.AbilityHaste, 12f);
            var (before, after) = BeforeAndAfter(world, () => a.Stats.SetBase(stat, stat == StatId.Armor ? -20.25f : 31.254f));
            Assert.That((before.Private(0).Stats[i] != after.Private(0).Stats[i], after.Private(0).Stats[i]), Is.EqualTo((true, stat == StatId.Armor ? -2025 : 3125)), stat.ToString());
            Assert.That(RoundTrip(before, after, out Snapshot back, out int bytes), Is.True);
            Assert.That(bytes, Is.LessThanOrEqualTo(22), "17 for no news; thirteen bits to say which one, and that one");
            Assert.That(back.ContentEquals(after), Is.True, stat.ToString());
            Assert.That(back.Private(0).Stats, Is.EqualTo(after.Private(0).Stats));
            Assert.That(back.Private(1).Stats, Is.EqualTo(before.Private(1).Stats).And.Contain(1200), "nobody else's");
            var buffer = new byte[4096];
            var w = new BitWriter(buffer);
            Assert.That(after.Write(w), Is.True);
            var whole = new Snapshot();
            Assert.That(whole.TryRead(new BitReader(buffer, w.ByteCount), Wire) && whole.ContentEquals(after), Is.True);
            (world, a, b) = Pair();
        }
    }

    [Test]
    public void A_stat_goes_on_the_wire_to_the_hundredth_and_a_bad_one_as_nothing()
    {
        Assert.That(OwnStats.Hundredths(0.625f), Is.EqualTo(62));
        Assert.That(OwnStats.Hundredths(0.627f), Is.EqualTo(63));
        Assert.That(OwnStats.Hundredths(-3.5f), Is.EqualTo(-350));
        Assert.That(OwnStats.Hundredths(float.NaN), Is.Zero);
        Assert.That((OwnStats.Hundredths(float.PositiveInfinity), OwnStats.Hundredths(float.NegativeInfinity)), Is.EqualTo((OwnStats.Max, OwnStats.Min)));
        Assert.That((OwnStats.Hundredths(1e9f), OwnStats.Hundredths(-1e9f)), Is.EqualTo((OwnStats.Max, OwnStats.Min)));
    }

    [Test]
    public void A_speed_goes_on_the_wire_to_the_millimetre_a_second_and_a_bad_one_as_standing_still()
    {
        Assert.That(Snapshot.SpeedMm(3.4567f), Is.EqualTo(3457));
        Assert.That(Snapshot.SpeedMm(0.0004f), Is.EqualTo(0));
        Assert.That(Snapshot.SpeedMm(0f), Is.EqualTo(0));
        Assert.That(Snapshot.SpeedMm(-2f), Is.EqualTo(0));
        Assert.That(Snapshot.SpeedMm(float.NaN), Is.EqualTo(0));
        Assert.That(Snapshot.SpeedMm(29.9994f), Is.EqualTo(29_999));
        Assert.That(Snapshot.SpeedMm(30f), Is.EqualTo(Snapshot.MaxMoveSpeedMm));
        Assert.That(Snapshot.SpeedMm(float.PositiveInfinity), Is.EqualTo(Snapshot.MaxMoveSpeedMm));
        Assert.That(new ClaimantPrivate { MoveSpeedMm = 3457 }.MoveSpeed, Is.EqualTo(3.457f));
    }

    [Test]
    public void Nothing_changed_costs_a_few_bytes()
    {
        var (world, _, _) = Pair();
        var (before, after) = BeforeAndAfter(world, () => { });
        Assert.That(RoundTrip(before, after, out Snapshot back, out int bytes), Is.True);
        Assert.That(back.ContentEquals(after), Is.True);
        // Header, input acknowledgement, state and empty lists take 11 bytes; each Claimant's private block still
        // costs 22 bits unchanged (its unit's place, "has a baseline", an empty mask): 5 a team is about 390 bytes a second.
        Assert.That(bytes, Is.LessThanOrEqualTo(18));
    }

    [Test]
    public void A_step_a_shield_a_death_a_new_unit_and_a_reused_slot_all_come_back_exactly()
    {
        var (world, a, b) = Pair();
        var (before, after) = BeforeAndAfter(world, () =>
        {
            a.Position += new Vec2(0.17f, -0.05f);
            a.Stats.SetBase(StatId.MaxHealth, 640.5f);
            a.Shields.Add(world.NewModifierSource(), 80);
            world.Units.Despawn(b.Id);
            Body(world, new Vec2(30, 30)); // takes slot 1 again, a new generation
            Body(world, new Vec2(40, 40)); // slot 2, new
        });
        Assert.That(after.Count, Is.EqualTo(3));
        Assert.That(after[1].Id, Is.Not.EqualTo(before[1].Id), "slot 1 was reused");
        Assert.That(RoundTrip(before, after, out Snapshot back, out _), Is.True);
        Assert.That(back.ContentEquals(after), Is.True);
    }

    [Test]
    public void A_unit_that_left_is_listed_gone()
    {
        var (world, a, b) = Pair();
        var (before, after) = BeforeAndAfter(world, () => world.Units.Despawn(a.Id));
        Assert.That(RoundTrip(before, after, out Snapshot back, out _), Is.True);
        Assert.That(back.Count, Is.EqualTo(1));
        Assert.That(back[0].Id, Is.EqualTo(b.Id));
        Assert.That(back.ContentEquals(after), Is.True);
    }

    [Test]
    public void An_area_that_only_counts_down_costs_nothing()
    {
        var (world, a, _) = Pair();
        var (before, after) = BeforeAndAfter(world, () => { });
        Assert.That(RoundTrip(before, after, out _, out int empty), Is.True);

        (world, a, _) = Pair();
        Assert.That(world.Areas.Spawn(a, new Vec2(12, 12), 3, Affects.Enemies, 2, 0, 0, 15, 300, Array.Empty<IEffect>(), ability: Wire.Ability(1)), Is.True);
        (before, after) = BeforeAndAfter(world, () => { });
        Assert.That((before.AreaCount, after.Area(0).TicksLeft), Is.EqualTo((1, before.Area(0).TicksLeft - 3)));
        Assert.That(RoundTrip(before, after, out Snapshot back, out int bytes), Is.True);
        Assert.That(back.ContentEquals(after), Is.True);
        Assert.That(bytes, Is.EqualTo(empty));
    }

    [Test]
    public void Hiding_in_a_Levy_and_coming_out_come_back_exactly()
    {
        var world = new World(32, seed: 8);
        var match = new Match(world, new ISimSystem[] { new CommandSystem(), new CastingSystem(), new HideSystem() });
        Unit kesh = ClaimantSetup.Spawn(world, ClaimantCatalogueTests.Roster().Get("claimant.kesh"), TeamId.Team1, new Vec2(10, 12));
        for (int slot = 0; slot < 3; slot++) kesh.Abilities.Learn(slot);
        Unit host = world.Units.Spawn(TeamId.Team1, new Vec2(11, 10), 0.4f);
        host.Role = UnitRole.Expendable;
        host.Stats.SetBase(StatId.MaxHealth, 400);
        host.RestoreFullHealth();
        host.Brain.AssignLevy(new Lane("road", new[] { new Vec2(5, 10), new Vec2(55, 10) }), TeamId.Team1);
        match.Step();
        var before = new Snapshot();
        before.Capture(world, TeamId.Team1, Wire);
        world.Commands.Enqueue(Command.Cast(kesh.Id, 2, host.Position, host.Id));
        match.Step();
        Assert.That(kesh.Hidden.IsActive, Is.True, "inside");
        var inside = new Snapshot();
        inside.Capture(world, TeamId.Team1, Wire);
        Assert.That(RoundTrip(before, inside, out Snapshot back, out _), Is.True);
        Assert.That(back.ContentEquals(inside), Is.True);
        Assert.That(back[0].Hidden, Is.True);

        world.Commands.Enqueue(Command.Move(kesh.Id, new Vec2(20, 20))); // any order bursts him out
        match.Step();
        Assert.That(kesh.Hidden.IsActive, Is.False, "out");
        var outside = new Snapshot();
        outside.Capture(world, TeamId.Team1, Wire);
        Assert.That(RoundTrip(inside, outside, out back, out _), Is.True);
        Assert.That(back.ContentEquals(outside), Is.True);
        Assert.That(back[0].Hidden, Is.False);
    }

    [Test]
    public void Cooldowns_respawn_and_areas_count_down_without_being_sent()
    {
        var live = new LiveMatch(4);
        var session = live.Session;
        live.To(3 * 1800);
        while (session.World.Tick < 6 * 1800 && !session.Team1.Any(u => Enumerable.Range(0, 4).Any(i => u.Abilities[i].ReadyAtTick > session.World.Tick + 20))) live.To(session.World.Tick + 1);
        var before = new Snapshot();
        before.Capture(session.World, TeamId.Team1, Wire);
        Assert.That(Enumerable.Range(0, before.PrivateCount).Any(i => before.Private(i).CooldownTicks.Any(c => c > 10)), Is.True,
            "something is on cooldown between 3:00 and 6:00");
        var after = new Snapshot();
        live.To(session.World.Tick + 5);
        after.Capture(session.World, TeamId.Team1, Wire);
        Assert.That(RoundTrip(before, after, out Snapshot back, out _), Is.True);
        Assert.That(back.ContentEquals(after), Is.True);
    }

    // ---------------- Wrong baselines and bad input ----------------

    [Test]
    public void A_delta_needs_the_baseline_it_was_written_against()
    {
        var (world, a, _) = Pair();
        var otherTeam = new Snapshot();
        var (before, after) = BeforeAndAfter(world, () =>
        {
            otherTeam.Capture(world, TeamId.Team2, Wire); // the baseline's tick, the other team
            a.Position += new Vec2(1, 0);
        });
        Assert.That(otherTeam.Tick, Is.EqualTo(before.Tick));
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        after.WriteDelta(w, before);
        var back = new Snapshot();
        Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), after, Wire), Is.False, "the wrong tick");
        Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), otherTeam, Wire), Is.False, "the other team's");
        var refused = new Snapshot();
        refused.TryRead(new BitReader(Array.Empty<byte>(), 0), Wire);
        Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), refused, Wire), Is.False, "a snapshot that never decoded");
        Assert.That(back.TryRead(new BitReader(buffer, w.ByteCount), Wire), Is.False, "a delta is not a full snapshot");
        Assert.That(back.IsValid, Is.False);
        Assert.Throws<ArgumentException>(() => after.WriteDelta(w, after));
        Assert.Throws<ArgumentException>(() => before.WriteDelta(w, after), "the baseline must be older");
        Assert.Throws<ArgumentException>(() => after.WriteDelta(w, otherTeam));
        Assert.Throws<ArgumentException>(() => after.TryReadDelta(new BitReader(buffer, w.ByteCount), after, Wire));
    }

    [Test]
    public void A_delta_cut_short_or_with_any_bit_flipped_never_throws_and_never_gives_a_malformed_snapshot()
    {
        var live = new LiveMatch(4);
        var session = live.Session;
        live.To(3 * 1800);
        var before = new Snapshot();
        before.Capture(session.World, TeamId.Team2, Wire);
        live.To(session.World.Tick + 6);
        var after = new Snapshot();
        after.Capture(session.World, TeamId.Team2, Wire);
        var buffer = new byte[64 * 1024];
        var w = new BitWriter(buffer);
        after.WriteDelta(w, before);
        int bytes = w.ByteCount;
        var back = new Snapshot();
        for (int cut = 0; cut < bytes; cut++)
            Assert.That(back.TryReadDelta(new BitReader(buffer, cut), before, Wire), Is.False, $"cut to {cut} of {bytes}");
        int accepted = 0;
        for (int bit = 0; bit < bytes * 8; bit++)
        {
            buffer[bit >> 3] ^= (byte)(1 << (bit & 7));
            if (back.TryReadDelta(new BitReader(buffer, bytes), before, Wire))
            {
                accepted++;
                for (int i = 1; i < back.Count; i++) Assert.That(back[i].Id.Index, Is.GreaterThan(back[i - 1].Id.Index));
                for (int i = 0; i < back.Count; i++) Assert.That(back[i].Health >= 0 && back[i].Position.IsFinite, Is.True);
                for (int i = 0; i < back.PrivateCount; i++) Assert.That(back[back.Private(i).View].Team, Is.EqualTo(TeamId.Team2));
            }
            buffer[bit >> 3] ^= (byte)(1 << (bit & 7));
        }
        TestContext.Out.WriteLine($"{bytes} bytes; {accepted} of {bytes * 8} single-bit flips still decode");
        Assert.That(back.TryReadDelta(new BitReader(buffer, bytes), before, Wire), Is.True);
        Assert.That(back.ContentEquals(after), Is.True);
    }

    [Test]
    public void Random_bytes_after_a_delta_header_never_throw()
    {
        var (world, _, _) = Pair();
        var (before, _) = BeforeAndAfter(world, () => { });
        var rng = new Pcg32(3, 3);
        var buffer = new byte[512];
        var back = new Snapshot();
        for (int round = 0; round < 20_000; round++)
        {
            int length = 3 + rng.NextInt(buffer.Length - 3);
            for (int i = 0; i < length; i++) buffer[i] = (byte)rng.NextUInt();
            var w = new BitWriter(buffer);
            w.WriteBits((uint)MessageType.Delta, 8);
            w.WriteVarUInt(13);
            w.WriteVarUInt(3); // the right baseline, so the fuzz reaches the lists
            w.WriteBits(0, 16); // input acknowledgement
            back.TryReadDelta(new BitReader(buffer, length), before, Wire);
        }
    }

    /// <summary>
    /// A delta against <paramref name="before"/> (two units, slots 0 and 1, tick 10) to tick 13, with the unit lists
    /// written by hand: <paramref name="units"/> writes the gone list and the changed list. Shots, areas and private
    /// blocks are left as they were.
    /// </summary>
    /// <summary>The private block's change mask: eleven fields since protocol 13 (who aims at it is bit 10).</summary>
    private const int PrivateMaskBits = 14;

    private static bool Forged(Snapshot before, Action<BitWriter> units, Action<BitWriter>? privates = null)
    {
        var buffer = new byte[512];
        var w = new BitWriter(buffer);
        w.WriteBits((uint)MessageType.Delta, 8);
        w.WriteVarUInt(13);
        w.WriteVarUInt(3);
        w.WriteBits(0, 16); // input acknowledgement
        w.WriteRanged(1, 1, 2); // team 1
        w.WriteRanged(0, 0, 3);
        w.WriteRanged(0, 0, 2); // no crown
        w.WriteBool(true);
        w.WriteBool(false);
        w.WriteBool(false); // the news as it was
        w.WriteBool(false); // the score as well
        w.WriteBool(false); // nobody pings
        w.WriteBool(false); // nobody is about to be elsewhere
        w.WriteBool(false); // nobody fell
        w.WriteBool(false); // the lanterns too
        w.WriteBool(false); // and the walls
        w.WriteBool(false); // and the marks
        w.WriteBool(false); // no new strikes
        w.WriteBool(false); // and no casts
        units(w);
        w.WriteVarBits(0, 4); // shots: none gone,
        w.WriteVarBits(0, 4); // none changed
        w.WriteVarBits(0, 4); // areas likewise
        w.WriteVarBits(0, 4);
        w.WriteRanged(before.PrivateCount, 0, Snapshot.MaxClaimants);
        for (int i = 0; i < before.PrivateCount; i++)
        {
            w.WriteRanged(before.Private(i).View, 0, Snapshot.MaxUnits - 1);
            w.WriteBool(true);
            if (i == 0 && privates != null) privates(w); // the first block's mask and payload, by hand
            else w.WriteBits(0, PrivateMaskBits); // nothing changed
        }
        return new Snapshot().TryReadDelta(new BitReader(buffer, w.ByteCount), before, Wire);
    }

    // The wire format's own numbers: gap and count groups of 4 bits, unit mask of 12 bits (bit 0 position, bit 2
    // life), steps in groups of 5, amounts in groups of 6.
    private static void None(BitWriter w) => w.WriteVarBits(0, 4);
    private static void Gone(BitWriter w, params int[] slots)
    {
        w.WriteVarBits((uint)slots.Length, 4);
        int last = -1;
        foreach (int s in slots)
        {
            w.WriteVarBits((uint)(s - last - 1), 4);
            last = s;
        }
    }
    private static void Changed(BitWriter w, int slot, int mask, Action<BitWriter> payload)
    {
        w.WriteVarBits(1, 4);
        w.WriteVarBits((uint)slot, 4);
        w.WriteBool(false); // a change, not a new unit
        w.WriteBits((uint)mask, 12);
        payload(w);
    }

    [Test]
    public void Forged_unit_changes_are_refused()
    {
        var (world, a, _) = Pair();
        a.Position = new Vec2(10, 10);
        var (before, _) = BeforeAndAfter(world, () => { });
        Assert.That(Forged(before, w => { None(w); Changed(w, 0, 1, p => { p.WriteSigned(1, 5); p.WriteSigned(0, 5); }); }), Is.True,
            "the forger itself writes a good delta: one step east");
        Assert.That(Forged(before, w => { Gone(w, 3); None(w); }), Is.False, "gone from a slot the baseline has nothing in");
        Assert.That(Forged(before, w => { None(w); Changed(w, 4, 1, p => { p.WriteSigned(1, 5); p.WriteSigned(0, 5); }); }), Is.False,
            "a change to a unit the baseline does not have");
        Assert.That(Forged(before, w => { Gone(w, 0); Changed(w, 0, 1, p => { p.WriteSigned(1, 5); p.WriteSigned(0, 5); }); }), Is.False,
            "gone and changed at once");
        Assert.That(Forged(before, w => { None(w); Changed(w, 0, 0, _ => { }); }), Is.False, "an empty change");
        Assert.That(Forged(before, w => { None(w); Changed(w, 0, 1, p => { p.WriteSigned(-1_000_000, 5); p.WriteSigned(0, 5); }); }), Is.False,
            "a step off the wire range");
        Assert.That(Forged(before, w => { None(w); Changed(w, 0, 1, p => { p.WriteSigned(1_000_000, 5); p.WriteSigned(0, 5); }); }), Is.False,
            "a step off the far end");
        Assert.That(Forged(before, w => { None(w); Changed(w, 0, 1 << 2, p => { p.WriteBool(false); p.WriteSigned(-501, 6); }); }), Is.False,
            "health below zero");
        // Mask bit 9 is the act: kind (3 bits), age and wind-up in groups of 4, a cast's slot (4 bits) between them.
        bool Acts(int kind, uint age, uint windup, int slot = -1) => Forged(before, w =>
        {
            None(w);
            Changed(w, 0, 1 << 9, p =>
            {
                p.WriteBits((uint)kind, 3);
                p.WriteVarBits(age, 4);
                if (slot >= 0) p.WriteBits((uint)slot, 4);
                if (kind < 3) p.WriteVarBits(windup, 4);
            });
        });
        Assert.That(Acts(1, 13, 255), Is.True, "an attack begun on tick 0, with the longest wind-up told");
        Assert.That((Acts(2, 0, 0, 7), Acts(2, 0, 0, 10), Acts(2, 0, 0, 11)), Is.EqualTo((true, true, false)), "the last slot there is, and one more");
        Assert.That(Acts(4, 5, 0), Is.True);
        Assert.That(Acts(1, 14, 0), Is.False, "begun before the match");
        Assert.That(Acts(3, uint.MaxValue, 0), Is.False);
        Assert.That(Acts(1, 0, 256), Is.False, "a wind-up longer than any told");
        Assert.That(Acts(2, 0, uint.MaxValue, 0), Is.False);
        Assert.That(Acts(5, 0, 0), Is.False, "no such act");
        Assert.That(Forged(before, w => { Gone(w, 0, 0); None(w); }), Is.False, "the same slot gone twice can't be written: gaps only rise");

        // Private mask bit 6 is Regalia: one var int per inventory slot, 0 for empty, else the piece doubled and one more
        // before how often it has grown; then what may be undone, doubled, and one more for a sale.
        void Regalia(BitWriter p, int id, int grown = -1, uint undo = 0)
        {
            p.WriteBits(1 << 6, PrivateMaskBits);
            for (int slot = 0; slot < Inventory.Slots; slot++)
            {
                p.WriteVarUInt(slot == 0 ? (uint)id << 1 | (grown < 0 ? 0u : 1u) : 0);
                if (slot == 0 && grown >= 0) p.WriteVarUInt((uint)grown);
            }
            p.WriteVarUInt(undo);
        }
        Assert.That(Forged(before, None2, p => Regalia(p, Wire.RegaliaCount)), Is.True, "the last Regalia there is");
        Assert.That(Forged(before, None2, p => Regalia(p, Wire.RegaliaCount + 1)), Is.False, "a Regalia we do not have");
        int axe = Content.Regalia.Get("regalia.notched_axe").Index + 1, band = Content.Regalia.Get("regalia.iron_band").Index + 1;
        Assert.That(Forged(before, None2, p => Regalia(p, axe, 60)), Is.True, "as many notches as it takes");
        Assert.That(Forged(before, None2, p => Regalia(p, axe, 61)), Is.False, "more than it takes");
        Assert.That(Forged(before, None2, p => Regalia(p, axe, 0)), Is.False, "grown, but not once");
        Assert.That(Forged(before, None2, p => Regalia(p, band, 1)), Is.False, "a piece that does not grow");
        Assert.That(Forged(before, None2, p => Regalia(p, 0, 1)), Is.False, "nothing cannot grow");
        uint last = (uint)Wire.RegaliaCount << 1;
        Assert.That(Forged(before, None2, p => Regalia(p, 0, undo: last)) && Forged(before, None2, p => Regalia(p, 0, undo: last | 1)), Is.True, "bought or sold, the last there is");
        Assert.That(Forged(before, None2, p => Regalia(p, 0, undo: last + 2)), Is.False, "no such piece to undo");
        Assert.That(Forged(before, None2, p => Regalia(p, 0, undo: 1)), Is.False, "a sale of nothing");

        // Bit 9 is motion: the speed in mm/s, then whether it may walk and whether it is being moved.
        void Motion(BitWriter p, uint speed)
        {
            p.WriteBits(1 << 9, PrivateMaskBits);
            p.WriteVarUInt(speed);
            p.WriteBool(true);
            p.WriteBool(false);
        }
        Assert.That(Forged(before, None2, p => Motion(p, Snapshot.MaxMoveSpeedMm)), Is.True, "the fastest walk the wire carries");
        Assert.That(Forged(before, None2, p => Motion(p, Snapshot.MaxMoveSpeedMm + 1)), Is.False, "faster than any unit walks");

        // Bit 11 is the stats: for each, whether it changed and then its hundredths.
        void Stat(BitWriter p, int hundredths)
        {
            p.WriteBits(1 << 11, PrivateMaskBits);
            for (int i = 0; i < OwnStats.Count; i++)
            {
                p.WriteBool(i == 2);
                if (i == 2) p.WriteSigned(hundredths, 6);
            }
        }
        Assert.That(Forged(before, None2, p => Stat(p, OwnStats.Max)) && Forged(before, None2, p => Stat(p, OwnStats.Min)), Is.True, "the most and the least");
        Assert.That(Forged(before, None2, p => Stat(p, OwnStats.Max + 1)) || Forged(before, None2, p => Stat(p, OwnStats.Min - 1)), Is.False, "past them");
    }

    [Test]
    public void A_forged_draught_is_refused()
    {
        var (world, _, _) = Pair();
        var (before, _) = BeforeAndAfter(world, () => { });
        int cordial = Content.Regalia.Get("regalia.wrath_cordial").Index + 1, band = Content.Regalia.Get("regalia.iron_band").Index + 1;
        bool Told(int draught, int ticks) => Forged(before, None2, p =>
        {
            p.WriteBits(1 << 12, PrivateMaskBits); // bit 12: whether there is one, then which and for how long
            p.WriteBool(true);
            p.WriteVarUInt((uint)draught);
            p.WriteVarUInt((uint)ticks);
        });
        Assert.That(Told(cordial, 180 * SimInfo.TicksPerSecond) && Told(cordial, 1), Is.True, "the longest and the last tick");
        Assert.That(Told(cordial, 180 * SimInfo.TicksPerSecond + 1) || Told(cordial, 0), Is.False);
        Assert.That(Told(band, 1), Is.False, "nothing to drink");
        Assert.That(Told(0, 1) || Told(Wire.RegaliaCount + 1, 1), Is.False, "no such piece");
    }

    [Test]
    public void A_forged_rest_of_what_heals_is_refused()
    {
        var (world, _, _) = Pair();
        var (before, _) = BeforeAndAfter(world, () => { });
        bool Told(uint ticks) => Forged(before, None2, p =>
        {
            p.WriteBits(1 << 13, PrivateMaskBits); // bit 13: how long until it may heal again
            p.WriteVarUInt(ticks);
        });
        Assert.That(Told(75 * SimInfo.TicksPerSecond) && Told(0), Is.True, "just begun, and over");
        Assert.That(Told(75 * SimInfo.TicksPerSecond + 1), Is.False);
    }

    private static void None2(BitWriter w)
    {
        None(w);
        None(w);
    }

    [Test]
    public void A_baseline_of_the_other_team_is_refused_even_when_no_Claimant_gives_it_away()
    {
        var world = new World(8, seed: 1);
        Unit levy = world.Units.Spawn(TeamId.Team1, new Vec2(10, 10), 0.4f); // no Claimants: no private blocks
        levy.Role = UnitRole.Expendable;
        levy.Stats.SetBase(StatId.MaxHealth, 300);
        levy.RestoreFullHealth();
        var otherTeam = new Snapshot();
        var (before, after) = BeforeAndAfter(world, () =>
        {
            otherTeam.Capture(world, TeamId.Team2, Wire);
            levy.Position += new Vec2(1, 0);
        });
        Assert.That((otherTeam.Count, otherTeam.Tick, before.PrivateCount), Is.EqualTo((1, before.Tick, 0)), "no fog: Team 2 sees the Levy too");
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        after.WriteDelta(w, before);
        var back = new Snapshot();
        Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), before, Wire), Is.True);
        Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), otherTeam, Wire), Is.False);
    }

    // ---------------- The history ----------------

    [Test]
    public void The_server_sends_a_full_snapshot_until_an_acknowledged_one_is_still_kept()
    {
        var (world, a, _) = Pair();
        var match = new Match(world, Array.Empty<ISimSystem>());
        var server = new SnapshotHistory(capacity: 8);
        var w = new BitWriter(new byte[4096]);
        match.Step();
        server.Capture(world, TeamId.Team1, Wire);
        Assert.That(server.Write(w, 1, ackedTick: 0, out bool delta) && !delta, Is.True, "nothing acknowledged yet");
        for (int i = 0; i < 10; i++)
        {
            match.Step();
            server.Capture(world, TeamId.Team1, Wire);
        }
        uint now = (uint)world.Tick;
        w.Reset();
        Assert.That(server.Write(w, now, now - 3, out delta) && delta, Is.True);
        w.Reset();
        Assert.That(server.Write(w, now, now - 8, out delta) && !delta, Is.True, "older than the ring holds");
        w.Reset();
        Assert.That(server.Write(w, now, now, out delta) && !delta, Is.True, "not older than now");
        Assert.Throws<InvalidOperationException>(() => server.Write(w, now + 1, now, out _));
        Assert.That(server.TryGet(now - 7, out _), Is.True);
        Assert.That(server.TryGet(now - 8, out _), Is.False, "overwritten");
    }

    [Test]
    public void A_baseline_further_back_than_the_ring_is_never_used_even_if_its_slot_was_never_overwritten()
    {
        var (world, _, _) = Pair();
        var match = new Match(world, Array.Empty<ISimSystem>());
        var server = new SnapshotHistory(capacity: 8);
        match.Step();
        server.Capture(world, TeamId.Team1, Wire); // tick 1, slot 1
        for (int i = 0; i < 10; i++) match.Step(); // ticks not captured: the server was paused
        server.Capture(world, TeamId.Team1, Wire); // tick 11, slot 3
        Assert.That(server.TryGet(1, out _), Is.True, "slot 1 still holds tick 1");
        var w = new BitWriter(new byte[4096]);
        Assert.That(server.Write(w, 11, ackedTick: 1, out bool delta) && !delta, Is.True,
            "a client's ring of the same size no longer has tick 1, so it gets a full snapshot");
    }

    [Test]
    public void A_client_keeps_what_it_had_when_a_message_is_bad_and_refuses_deltas_on_what_it_never_got()
    {
        var (world, a, _) = Pair();
        var match = new Match(world, Array.Empty<ISimSystem>());
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        for (int i = 0; i < 5; i++)
        {
            match.Step();
            server.Capture(world, TeamId.Team1, Wire);
        }
        server.Write(w, 5, 0, out _);
        Assert.That(client.TryReceive(buffer, w.ByteCount, Wire, out Snapshot? got) && got!.Tick == 5, Is.True);

        Assert.That(client.TryReceive(buffer, w.ByteCount - 1, Wire, out _), Is.False, "cut short");
        Assert.That(client.TryGet(5, out Snapshot kept) && kept.ContentEquals(server.TryGet(5, out Snapshot s5) ? s5 : null!), Is.True,
            "a bad message destroys nothing");

        a.Position += new Vec2(2, 0);
        match.Step();
        server.Capture(world, TeamId.Team1, Wire);
        w.Reset();
        server.Write(w, 6, 4, out bool delta); // against tick 4, which this client never received
        Assert.That(delta, Is.True);
        Assert.That(client.TryReceive(buffer, w.ByteCount, Wire, out _), Is.False);
        w.Reset();
        server.Write(w, 6, 5, out _);
        Assert.That(client.TryReceive(buffer, w.ByteCount, Wire, out got) && got!.Tick == 6, Is.True);
        Assert.That(got!.ContentEquals(server.TryGet(6, out Snapshot s6) ? s6 : null!), Is.True);
        Assert.That(client.TryReceive(buffer, 0, Wire, out _), Is.False);
        Assert.That(client.TryReceive(new byte[] { 99, 1 }, 2, Wire, out _), Is.False, "unknown type");
    }

    [Test]
    public void A_snapshot_that_arrives_late_never_replaces_a_newer_one()
    {
        var (world, a, _) = Pair();
        var match = new Match(world, Array.Empty<ISimSystem>());
        var server = new SnapshotHistory();
        var client = new SnapshotHistory(capacity: 8);
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        byte[] late = Array.Empty<byte>();
        for (int i = 0; i < 10; i++)
        {
            a.Position += new Vec2(1, 0);
            match.Step();
            server.Capture(world, TeamId.Team1, Wire);
            w.Reset();
            server.Write(w, (uint)world.Tick, 0, out _);
            if (world.Tick == 2) late = buffer.AsSpan(0, w.ByteCount).ToArray(); // held up in the network
            else Assert.That(client.TryReceive(buffer, w.ByteCount, Wire, out _), Is.True);
        }

        Assert.That(client.TryReceive(late, late.Length, Wire, out _), Is.False, "tick 2 would land where tick 10 is");
        Assert.That(client.TryGet(10, out Snapshot kept) && kept.ContentEquals(server.TryGet(10, out Snapshot s10) ? s10 : null!), Is.True);
        Assert.That(client.TryReceive(buffer, w.ByteCount, Wire, out _), Is.False, "tick 10 again: nothing new");
        Assert.That(client.TryGet(10, out _), Is.True);
    }

    [Test]
    public void Capturing_and_sending_deltas_allocate_nothing()
    {
        var live = new LiveMatch(4);
        var session = live.Session;
        World world = session.World;
        var server = new SnapshotHistory();
        var client = new SnapshotHistory();
        var buffer = new byte[64 * 1024];
        var w = new BitWriter(buffer);
        live.To(60);
        void Tick()
        {
            uint tick = (uint)world.Tick;
            server.Capture(world, TeamId.Team1, Wire);
            w.Reset();
            server.Write(w, tick, tick - 3, out _);
            client.TryReceive(buffer, w.ByteCount, Wire, out _);
        }
        var match = new Match(world, Array.Empty<ISimSystem>()); // steps the tick only, so the bots' own costs stay out
        for (int i = 0; i < 10; i++) { match.Step(); Tick(); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) { match.Step(); Tick(); }
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
