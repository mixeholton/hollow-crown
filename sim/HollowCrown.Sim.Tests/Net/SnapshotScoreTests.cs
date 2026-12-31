using System;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>The score in snapshots (docs/BLUEPRINT.md §3, Score row).</summary>
public class SnapshotScoreTests
{
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(MatchFactoryTests.Content());

    private readonly byte[] _buffer = new byte[64 * 1024];

    /// <summary>The score off the wire is the server's, field by field.</summary>
    private static void AssertTells(PublicScore wire, World world, TeamId team, string what)
    {
        MatchScore score = world.Score;
        Assert.That((wire.SeatCount, wire.FallCount, wire.RecentFalls), Is.EqualTo((score.SeatCount, score.FallCount, score.RecentFalls)), what);
        for (int i = 0; i < score.SeatCount; i++)
        {
            SeatView v = wire.Seat(i);
            Assert.That(world.Units.TryGet(score.UnitAt(i), out Unit? u), Is.True);
            Assert.That((v.Unit, v.Team, Wire.Archetype(v.Archetype)), Is.EqualTo((u!.Id, u.Team, u.Archetype)), what);
            Assert.That((v.Kills, v.Deaths, v.Assists), Is.EqualTo((score.Kills(i), score.Deaths(i), score.Assists(i))), what);
            Assert.That(v.RespawnAtTick, Is.EqualTo(u.IsDead ? u.RespawnAtTick : 0), what);
            for (int s = 0; s < Inventory.Slots; s++)
            {
                RegaliaDefinition? piece = u.Team == team ? u.Regalia[s] : score.Shown(i, s); // an enemy's as last seen
                Assert.That(wire.Regalia(i, s), Is.EqualTo(piece == null ? 0 : piece.Index + 1), what);
            }
        }
        for (int i = 0; i < score.RecentFalls; i++)
        {
            Fall a = wire.Recent(i), b = score.Recent(i);
            Assert.That((a.Tick, a.Victim, a.Killer, a.Assists), Is.EqualTo((b.Tick, b.Victim, b.Killer, b.Assists)), what);
        }
    }

    [Test]
    public void Every_tick_both_teams_are_told_the_servers_score_whole_and_by_delta()
    {
        var match = new LiveMatch(seed: 6);
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        const int Lag = 4;
        var sent = new Snapshot[2, Lag + 1];
        for (int t = 0; t < 2; t++)
            for (int k = 0; k <= Lag; k++) sent[t, k] = new Snapshot();
        var full = new Snapshot();
        var delta = new Snapshot();
        int changed = 0, deltas = 0, dead = 0;
        while (match.World.Tick < 12_000)
        {
            match.Step();
            long tick = match.World.Tick;
            for (int t = 0; t < 2; t++)
            {
                Snapshot now = sent[t, tick % (Lag + 1)];
                now.Capture(match.World, teams[t], Wire);
                string what = $"tick {tick}, {teams[t]}";
                var writer = new BitWriter(_buffer);
                Assert.That(now.Write(writer), Is.True);
                Assert.That(full.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
                AssertTells(full.Score, match.World, teams[t], what);

                if (tick <= Lag) continue;
                Snapshot baseline = sent[t, (tick + 1) % (Lag + 1)]; // Lag ticks old
                writer = new BitWriter(_buffer);
                Assert.That(now.WriteDelta(writer, baseline), Is.True);
                Assert.That(delta.TryReadDelta(new BitReader(_buffer, writer.ByteCount), baseline, Wire), Is.True, what);
                AssertTells(delta.Score, match.World, teams[t], $"{what}, by delta");
                deltas++;
                if (!now.Score.ContentEquals(baseline.Score)) changed++;
            }
            for (int i = 0; i < 10; i++) if (full.Score.Seat(i).RespawnAtTick > 0) dead++;
        }
        TestContext.Out.WriteLine($"{full.Score.FallCount} deaths; the score changed in {changed} of {deltas} deltas; seats dead for {dead} ticks");
        Assert.That(full.Score.FallCount, Is.GreaterThan(0));
        Assert.That(dead, Is.GreaterThan(0));
        Assert.That(changed, Is.InRange(1, deltas / 20), "it changes seldom, so most deltas spend a bit on it");
    }

    /// <summary>A score by hand: two seats and nine deaths, every field set; <paramref name="change"/> picks one to set otherwise.</summary>
    private static void WriteScore(BitWriter w, string change)
    {
        w.WriteRanged(change == "seats" ? 3 : 2, 0, MatchScore.MaxSeats);
        for (int i = 0; i < (change == "seats" ? 3 : 2); i++)
        {
            bool b = i == 1;
            w.WriteBool(true);
            w.WriteRanged(b && change == "unit" ? 9 : i, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt(1);
            w.WriteRanged(change == "team" || i == 0 ? 1 : 2, 1, 2);
            w.WriteVarUInt(b && change == "archetype" ? 3u : b && change == "no such archetype" ? (uint)Wire.ArchetypeCount : 2u);
            w.WriteRanged(b && change == "level" ? 18 : 11, 0, 18);
            w.WriteRanged(b && change == "kills" ? 8 : 7, 0, PublicScore.MaxCount);
            w.WriteRanged(b && change == "deaths" ? 6 : 5, 0, PublicScore.MaxCount);
            w.WriteRanged(b && change == "assists" ? 4 : 3, 0, PublicScore.MaxCount);
            w.WriteBool(b && change != "alive");
            if (b && change != "alive") w.WriteVarUInt(change == "respawn" ? 901u : 900u);
            for (int s = 0; s < Inventory.Slots; s++)
                w.WriteVarBits(!b || s != 5 ? (uint)s : change == "regalia" ? 0u : change == "no such piece" ? (uint)Wire.RegaliaCount + 1 : (uint)Wire.RegaliaCount, 6);
        }
        int seats = change == "seats" ? 3 : 2;
        int falls = change == "falls" ? 10 : 9;
        w.WriteRanged(falls, 0, MatchScore.MaxSeats * PublicScore.MaxCount);
        for (int i = 0; i < MatchScore.MaxFalls; i++)
        {
            bool last = i == MatchScore.MaxFalls - 1;
            w.WriteVarUInt(last && change == "fall tick" ? 109u : 100u + (uint)i);
            w.WriteRanged(last && change == "victim" ? 0 : 1, 0, seats - 1);
            if (last && change == "no such killer") w.WriteBits(3, 2);
            else w.WriteRanged(last && change == "killer" ? MatchScore.NoSeat : 0, MatchScore.NoSeat, seats - 1);
            w.WriteBits(last && change == "assisted" ? 1u : 0u, seats);
        }
    }

    /// <summary>An empty snapshot of Team1 at <paramref name="tick"/> whose score is <see cref="WriteScore"/>'s; false if refused.</summary>
    private static bool Forged(uint tick, string change, Snapshot into)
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
        WriteScore(w, change);
        w.WriteRanged(0, 0, Snapshot.MaxPings);
        w.WriteRanged(0, 0, Snapshot.MaxJourneys);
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
        return into.TryRead(new BitReader(buffer, w.ByteCount), Wire);
    }

    [Test]
    public void Every_field_of_the_score_counts_and_a_delta_that_leaves_it_out_keeps_all_of_it()
    {
        var was = new Snapshot();
        Assert.That(Forged(10, "", was), Is.True);
        void IsAsForged(PublicScore s)
        {
            SeatView a = s.Seat(0), b = s.Seat(1);
            Assert.That((s.SeatCount, s.FallCount, s.RecentFalls), Is.EqualTo((2, 9, 8)));
            Assert.That((a.Unit, a.Team, a.RespawnAtTick), Is.EqualTo((new UnitId(0, 1), TeamId.Team1, 0L)));
            Assert.That((a.Level, b.Level), Is.EqualTo((11, 11)));
            Assert.That((b.Unit, b.Team, b.Archetype, b.Kills, b.Deaths, b.Assists, b.RespawnAtTick),
                Is.EqualTo((new UnitId(1, 1), TeamId.Team2, 2, 7, 5, 3, 900L)));
            for (int r = 0; r < Inventory.Slots; r++) Assert.That((s.Regalia(0, r), s.Regalia(1, r)), Is.EqualTo((r, r == 5 ? Wire.RegaliaCount : r)));
            for (int i = 0; i < 8; i++)
                Assert.That((s.Recent(i).Tick, s.Recent(i).Victim, s.Recent(i).Killer, s.Recent(i).Assists), Is.EqualTo((100L + i, 1, 0, 0)));
        }
        IsAsForged(was.Score);

        var buffer = new byte[256];
        foreach (string change in new[] { "seats", "unit", "team", "archetype", "level", "kills", "deaths", "assists", "alive", "respawn", "regalia", "falls", "fall tick", "victim", "killer", "assisted" })
        {
            var other = new Snapshot();
            Assert.That(Forged(10, change, other), Is.True, change);
            Assert.That((other.Score.ContentEquals(was.Score), other.ContentEquals(was)), Is.EqualTo((false, false)), change);
            var later = new Snapshot();
            Assert.That(Forged(11, change, later), Is.True, change);
            var w = new BitWriter(buffer);
            Assert.That(later.WriteDelta(w, was), Is.True);
            var back = new Snapshot();
            Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), was, Wire), Is.True, change);
            Assert.That(back.Score.ContentEquals(later.Score), Is.True, $"{change} goes by delta");
        }

        var same = new Snapshot();
        Assert.That(Forged(12, "", same), Is.True);
        var writer = new BitWriter(buffer);
        Assert.That(same.WriteDelta(writer, was), Is.True);
        Assert.That(writer.ByteCount, Is.LessThan(16), "an unchanged score takes one bit");
        var kept = new Snapshot();
        Assert.That(kept.TryReadDelta(new BitReader(buffer, writer.ByteCount), was, Wire), Is.True);
        IsAsForged(kept.Score);
    }

    [TestCase("no such archetype")]
    [TestCase("no such killer")]
    [TestCase("no such piece")]
    public void A_score_that_names_what_is_not_there_is_refused_and_the_last_one_stays(string lie)
    {
        var s = new Snapshot();
        Assert.That(Forged(10, "kills", s), Is.True);
        Assert.That(Forged(11, lie, s), Is.False);
        Assert.That((s.IsValid, s.Score.SeatCount, s.Score.Seat(1).Kills), Is.EqualTo((false, 2, 8)));
    }

    [Test]
    public void A_match_with_no_one_seated_has_an_empty_score()
    {
        var world = new World(unitCapacity: 8, seed: 1);
        var sent = new Snapshot();
        sent.Capture(world, TeamId.Team1, Wire);
        var writer = new BitWriter(_buffer);
        Assert.That(sent.Write(writer), Is.True);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
        Assert.That((back.Score.SeatCount, back.Score.FallCount, back.Score.RecentFalls), Is.EqualTo((0, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = back.Score.Seat(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = back.Score.Recent(0));
        Assert.Throws<ArgumentNullException>(() => back.Score.ContentEquals(null!));
    }
}
