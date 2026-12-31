using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>Pings in snapshots: whole, by delta, and to nobody else (docs/BLUEPRINT.md §3).</summary>
public class SnapshotPingsTests
{
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(MatchFactoryTests.Content());

    private readonly byte[] _buffer = new byte[64 * 1024];
    private MatchSession _s = null!;

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(MatchFactoryTests.Content(), MatchConfig.Standard(5, 3));
        _s.Match.Step();
    }

    private void Ping(Unit by, Vec2 at, PingKind kind)
    {
        _s.World.Commands.Enqueue(Command.Ping(by.Id, at, kind));
        _s.Match.Step();
    }

    private Snapshot Capture(TeamId team)
    {
        var s = new Snapshot();
        s.Capture(_s.World, team, Wire);
        return s;
    }

    private Snapshot Whole(Snapshot sent)
    {
        var w = new BitWriter(_buffer);
        sent.Write(w);
        var got = new Snapshot();
        Assert.That(got.TryRead(new BitReader(_buffer, w.ByteCount), Wire), Is.True);
        return got;
    }

    private Snapshot Delta(Snapshot sent, Snapshot baseline, out int bytes)
    {
        var w = new BitWriter(_buffer);
        sent.WriteDelta(w, baseline);
        bytes = w.ByteCount;
        var got = new Snapshot();
        Assert.That(got.TryReadDelta(new BitReader(_buffer, w.ByteCount), baseline, Wire), Is.True);
        return got;
    }

    private static void AssertPing(PingView p, Unit by, PingKind kind, Vec2 at, long tick) =>
        Assert.That((p.Unit, p.Kind, p.At, p.Tick), Is.EqualTo((by.Id, kind, Quantize.Point(at), (uint)tick)));

    [Test]
    public void The_team_is_told_and_the_other_never()
    {
        Unit a = _s.Team1[0], b = _s.Team1[4], foe = _s.Team2[2];
        Ping(a, new Vec2(100.123f, 50), PingKind.Danger);
        long first = _s.World.Tick;
        Ping(b, new Vec2(20, 30), PingKind.Here);
        Ping(foe, new Vec2(150, 60), PingKind.Here);
        long now = _s.World.Tick;
        Snapshot one = Capture(TeamId.Team1), two = Capture(TeamId.Team2);
        foreach (Snapshot s in new[] { one, Whole(one) })
        {
            Assert.That(s.PingCount, Is.EqualTo(2));
            AssertPing(s.Ping(0), a, PingKind.Danger, new Vec2(100.123f, 50), first);
            AssertPing(s.Ping(1), b, PingKind.Here, new Vec2(20, 30), now - 1);
        }
        Snapshot theirs = Whole(two);
        Assert.That(theirs.PingCount, Is.EqualTo(1));
        AssertPing(theirs.Ping(0), foe, PingKind.Here, new Vec2(150, 60), now);
        Assert.That(() => theirs.Ping(1), Throws.TypeOf<System.ArgumentOutOfRangeException>());
    }

    [Test]
    public void It_goes_after_five_seconds_and_a_delta_tells_of_both()
    {
        Snapshot before = Capture(TeamId.Team1);
        Ping(_s.Team1[1], new Vec2(60, 40), PingKind.Here);
        long at = _s.World.Tick;
        Snapshot with = Capture(TeamId.Team1);
        Assert.That(with.ContentEquals(Delta(with, before, out _)), Is.True);
        while (_s.World.Tick < at + Snapshot.PingTicks - 1) _s.Match.Step();
        Snapshot last = Capture(TeamId.Team1);
        Snapshot kept = Delta(last, with, out _);
        Assert.That(kept.PingCount, Is.EqualTo(1), "unchanged: kept from the one before");
        AssertPing(kept.Ping(0), _s.Team1[1], PingKind.Here, new Vec2(60, 40), at);
        Assert.That(kept.ContentEquals(last), Is.True);
        _s.Match.Step();
        Snapshot after = Capture(TeamId.Team1);
        Assert.That((after.PingCount, Delta(after, last, out _).PingCount), Is.EqualTo((0, 0)));
    }

    /// <summary>An empty snapshot of Team1 with one ping written by hand; false if refused.</summary>
    private static bool Forged(uint tick, Snapshot into, int unit = 3, int kind = 0, int age = 5, float x = 60f)
    {
        var buffer = new byte[256];
        var w = new BitWriter(buffer);
        w.WriteBits((uint)MessageType.Snapshot, 8);
        w.WriteVarUInt(tick);
        w.WriteBits(0, 16);
        w.WriteRanged(1, 1, 2);
        w.WriteRanged(0, 0, 3);
        w.WriteRanged(0, 0, 2); // crown absent
        w.WriteBool(true);
        w.WriteBool(false);
        SnapshotNewsTests.WriteEmptyNews(w);
        w.WriteRanged(0, 0, HollowCrown.Sim.Scoring.MatchScore.MaxSeats);
        w.WriteRanged(1, 0, Snapshot.MaxPings);
        w.WriteRanged(unit, 0, Snapshot.MaxUnits - 1);
        w.WriteVarUInt(1); // its generation
        w.WriteRanged(kind, 0, 1);
        w.WriteRanged(age, 0, Snapshot.PingTicks - 1);
        foreach (float metres in new[] { x, 40f }) w.WriteQuantized(metres, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
        w.WriteRanged(0, 0, Snapshot.MaxJourneys);
        WriteNothingMore(w);
        return into.TryRead(new BitReader(buffer, w.ByteCount), Wire);
    }

    /// <summary>What comes after the journeys, with nothing in it.</summary>
    internal static void WriteNothingMore(BitWriter w)
    {
        w.WriteVarBits(0, 4); // nobody fell
        w.WriteRanged(0, 0, Snapshot.MaxLanterns);
        w.WriteRanged(0, 0, Snapshot.MaxWalls);
        w.WriteVarBits(0, 4); // no marks
        w.WriteVarBits(0, 4); // no strikes
        w.WriteVarBits(0, 4); // no casts
        w.WriteRanged(0, 0, Snapshot.MaxUnits);
        w.WriteRanged(0, 0, Snapshot.MaxProjectiles);
        w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(0, 0, Snapshot.MaxClaimants);
    }

    [Test]
    public void Every_field_counts()
    {
        Snapshot was = new Snapshot(), same = new Snapshot();
        Assert.That(Forged(900, was) && Forged(900, same) && same.ContentEquals(was), Is.True);
        void Differs(string what, int unit = 3, int kind = 0, int age = 5, float x = 60f)
        {
            var other = new Snapshot();
            Assert.That(Forged(900, other, unit, kind, age, x), Is.True, what);
            Assert.That(other.ContentEquals(was), Is.False, what);
            var later = new Snapshot();
            Assert.That(Forged(901, later, unit, kind, age + 1, x), Is.True, what);
            Assert.That(Delta(later, was, out _).ContentEquals(later), Is.True, what);
        }
        Differs("who", unit: 4);
        Differs("what", kind: 1);
        Differs("when", age: 6);
        Differs("where", x: 61f);
    }

    [Test]
    public void One_from_before_the_match_is_refused()
    {
        Assert.That(Forged(6, new Snapshot()), Is.True, "on the first tick");
        Assert.That(Forged(5, new Snapshot()), Is.False);
    }

    [Test]
    public void All_five_fit_at_once()
    {
        for (int i = 0; i < 5; i++) _s.World.Commands.Enqueue(Command.Ping(_s.Team2[i].Id, new Vec2(10 * i, 5), (PingKind)(i % 2)));
        _s.Match.Step();
        Snapshot s = Whole(Capture(TeamId.Team2));
        Assert.That(s.PingCount, Is.EqualTo(Snapshot.MaxPings));
        for (int i = 0; i < 5; i++) AssertPing(s.Ping(i), _s.Team2[i], (PingKind)(i % 2), new Vec2(10 * i, 5), _s.World.Tick);
    }
}
