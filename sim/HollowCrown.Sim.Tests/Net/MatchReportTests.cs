using System;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>What the server tells of a match that is over (M10).</summary>
public class MatchReportTests
{
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(MatchFactoryTests.Content());

    private readonly byte[] _buffer = new byte[4096];
    private MatchSession _session = null!;
    private World World => _session.World;

    [SetUp]
    public void SetUp()
    {
        _session = MatchFactory.Create(MatchFactoryTests.Content(), MatchConfig.Standard(5, 3));
        for (int t = 0; t < 30; t++) _session.Match.Step();
    }

    /// <summary>A match in which something happened, over.</summary>
    private MatchReport Played()
    {
        Unit me = _session.Team1[2], foe = _session.Team2[1];
        World.Combat.Deal(foe, me, DamageType.True, 30.2f);
        World.Combat.Heal(_session.Team1[1], me, 12f);
        World.Combat.Deal(me, foe, DamageType.True, 1e6f);
        World.Combat.Deal(foe, World.Units.TryGet(Structure(), out Unit? stone) ? stone! : throw new AssertionException("none"), DamageType.True, 9f);
        me.GetType().GetProperty("Gold")!.SetValue(me, 100_000);
        _session.Match.Step();
        typeof(World).GetMethod("End", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!.Invoke(World, new object[] { MatchResult.Team1Won });
        var report = new MatchReport();
        report.Capture(World, Wire);
        return report;
    }

    private UnitId Structure()
    {
        foreach (Unit u in World.Units) if (u.Team == TeamId.Team1 && u.Role == UnitRole.Structure && !u.IsInvulnerable) return u.Id;
        return UnitId.None;
    }

    private static string[] Lines(MatchReport r) => Enumerable.Range(0, r.Count).Select(i =>
        $"{r[i].Unit} {r[i].Team} {Wire.Archetype(r[i].Archetype)} {r[i].Level} {r[i].Kills}/{r[i].Deaths}/{r[i].Assists} {r[i].ToClaimants} {r[i].ToBuildings} {r[i].Taken} {r[i].Healed} {r[i].Gold} {r[i].LastHits} "
        + string.Join(",", Enumerable.Range(0, Inventory.Slots).Select(s => r.Regalia(i, s)))).ToArray();

    private MatchReport? Read(int count) => MatchReport.TryRead(new BitReader(_buffer.ToArray(), count), Wire);

    [Test]
    public void It_tells_of_everybody_what_the_match_has_counted()
    {
        MatchReport report = Played();
        Assert.That((report.Result, report.Tick, report.Count), Is.EqualTo((MatchResult.Team1Won, (uint)World.Tick, 10)));
        Unit me = _session.Team1[2], foe = _session.Team2[1];
        ref readonly ReportLine mine = ref report[me.Seat], theirs = ref report[foe.Seat];
        Assert.That((mine.Unit, mine.Team, Wire.Archetype(mine.Archetype), mine.Level), Is.EqualTo((me.Id, TeamId.Team1, me.Archetype, me.Stats.Level)));
        Assert.That((mine.Kills, mine.Deaths, mine.Assists, theirs.Kills, theirs.Deaths, theirs.Assists), Is.EqualTo((1, 0, 0, 0, 1, 0)));
        Assert.That((mine.Taken, theirs.ToClaimants), Is.EqualTo((31, 31)), "rounded up");
        Assert.That((mine.ToClaimants, mine.ToBuildings, theirs.Taken), Is.EqualTo((theirs.Taken, 0, (int)Math.Ceiling(World.Tally[foe.Seat].Taken))));
        Assert.That(theirs.ToBuildings, Is.EqualTo((int)Math.Ceiling(World.Tally[foe.Seat].ToBuildings)).And.GreaterThan(0));
        Assert.That((report[_session.Team1[1].Seat].Healed, mine.Healed), Is.EqualTo((12, 0)));
        Assert.That((mine.Gold, mine.LastHits), Is.EqualTo((World.Tally[me.Seat].Gold, World.Tally[me.Seat].LastHits)));
        Assert.That(mine.Gold, Is.LessThan(100_000), "what was paid, not what it has");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = report[10]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = report[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => report.Regalia(10, 0));
    }

    [Test]
    public void It_tells_what_everybody_carries_seen_or_not()
    {
        Unit foe = _session.Team2[3];
        RegaliaDefinition piece = MatchFactoryTests.Content().Regalia[4];
        foe.Regalia.GetType().GetMethod("Put", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!.Invoke(foe.Regalia, new object[] { 2, piece, new global::HollowCrown.Sim.Stats.ModifierSource(77), 1L });
        MatchReport report = Played();
        Assert.That(Enumerable.Range(0, Inventory.Slots).Select(s => report.Regalia(foe.Seat, s)), Is.EqualTo(new[] { 0, 0, piece.Index + 1, 0, 0, 0 }.Take(Inventory.Slots)));
        Assert.That(report.Regalia(foe.Seat - 1, 2), Is.Zero);
    }

    [Test]
    public void It_goes_over_the_wire_as_it_is_and_nothing_malformed_does()
    {
        MatchReport report = Played();
        var w = new BitWriter(_buffer);
        Assert.That((report.Write(w), w.ByteCount < 1000), Is.EqualTo((true, true)));
        MatchReport read = Read(w.ByteCount)!;
        Assert.That(Lines(read), Is.EqualTo(Lines(report)));
        Assert.That((read.Result, read.Tick), Is.EqualTo((report.Result, report.Tick)));

        for (int cut = 0; cut < w.ByteCount; cut++) Assert.That(Read(cut), Is.Null, $"cut at {cut}");
        Assert.That(Read(w.ByteCount + 1), Is.Null, "bytes left over");
        byte[] good = _buffer.Take(w.ByteCount).ToArray();
        _buffer[0] = (byte)MessageType.DeathRecap;
        Assert.That(Read(w.ByteCount), Is.Null, "another kind of message");
        var random = new Random(5);
        for (int i = 0; i < 2000; i++)
        {
            good.CopyTo(_buffer, 0);
            for (int k = 0; k < 3; k++) _buffer[1 + random.Next(w.ByteCount - 1)] = (byte)random.Next(256);
            MatchReport? odd = Read(w.ByteCount);
            if (odd == null) continue;
            Assert.DoesNotThrow(() => Lines(odd), "whatever is taken has names");
            for (int l = 0; l < odd.Count; l++)
                for (int s = 0; s < Inventory.Slots; s++) Assert.That(odd.Regalia(l, s), Is.InRange(0, Wire.RegaliaCount));
        }
        Assert.That(report.Write(new BitWriter(new byte[50])), Is.False, "no room");
    }

    [TestCase(MatchResult.Team2Won, 1u, 1u, true)]
    [TestCase(MatchResult.Draw, 0u, 0u, true)]
    [TestCase(MatchResult.Ongoing, 1u, 1u, false)]
    [TestCase(MatchResult.Team2Won, 100_000u, 1u, false)]
    [TestCase(MatchResult.Team2Won, uint.MaxValue, 1u, false)]
    [TestCase(MatchResult.Team2Won, 1u, 100_000u, false)]
    [TestCase(MatchResult.Team2Won, 1u, uint.MaxValue, false)]
    public void What_there_is_not_is_refused(MatchResult result, uint archetype, uint piece, bool taken)
    {
        Assert.That(Line(result, archetype, piece) != null, Is.EqualTo(taken));
    }

    [Test]
    public void The_last_of_the_content_is_taken_and_one_beyond_is_not()
    {
        uint kinds = (uint)Wire.ArchetypeCount, pieces = (uint)Wire.RegaliaCount;
        Assert.That(new[] { Line(MatchResult.Draw, kinds - 1, pieces), Line(MatchResult.Draw, kinds, pieces), Line(MatchResult.Draw, kinds - 1, pieces + 1) }.Select(r => r != null), Is.EqualTo(new[] { true, false, false }));
    }

    /// <summary>A report of one Claimant, by hand.</summary>
    private MatchReport? Line(MatchResult result, uint archetype, uint piece)
    {
        var w = new BitWriter(_buffer);
        w.WriteBits((uint)MessageType.MatchReport, 8);
        w.WriteRanged((int)result, 0, (int)MatchResult.Draw);
        w.WriteVarUInt(900);
        w.WriteRanged(1, 0, 10);
        w.WriteBool(false); // no unit
        w.WriteRanged(2, 1, 2);
        w.WriteVarUInt(archetype);
        w.WriteRanged(3, 0, MatchReport.MaxLevel);
        for (int i = 0; i < 3; i++) w.WriteRanged(4, 0, PublicScore.MaxCount);
        for (int i = 0; i < 6; i++) w.WriteRanged(5, 0, Quantize.MaxWhole);
        for (int i = 0; i < Inventory.Slots; i++) w.WriteVarUInt(i == 1 ? piece : 0);
        return Read(w.ByteCount);
    }
}
