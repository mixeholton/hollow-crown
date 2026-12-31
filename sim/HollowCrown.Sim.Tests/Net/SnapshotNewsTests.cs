using System;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>The public news in snapshots (docs/BLUEPRINT.md §3, Client match view row).</summary>
public class SnapshotNewsTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    private readonly byte[] _buffer = new byte[64 * 1024];

    /// <summary>For messages written by hand: news with nothing in it (no pits, camps, Bulwarks or Crown), and no one on the scoreboard.</summary>
    internal static void WriteNoNews(BitWriter w)
    {
        WriteEmptyNews(w);
        w.WriteRanged(0, 0, MatchScore.MaxSeats);
        w.WriteRanged(0, 0, Snapshot.MaxPings);
        w.WriteRanged(0, 0, Snapshot.MaxJourneys);
        w.WriteVarBits(0, 4); // nobody fell
    }

    /// <summary>The news part alone, for a message whose score is written after it.</summary>
    internal static void WriteEmptyNews(BitWriter w)
    {
        w.WriteBool(false); // no practice
        w.WriteRanged(0, 0, MatchNews.MaxPits);
        w.WriteRanged(0, 0, MatchNews.MaxCamps);
        w.WriteRanged(0, 0, MatchNews.MaxBulwarks);
        for (int t = 0; t < 2; t++)
        {
            w.WriteRanged(0, 0, Snapshot.MaxClaimants);
            WriteBoons(w, 0, 0, 0);
            w.WriteBool(false); // no knight, and none to come
            w.WriteVarUInt(0);
        }
        w.WriteBool(false);
    }

    /// <summary>What a team has of the great monsters by hand: this many Gaolers, of the second kind of Hound, and until when the third Gaoler's works.</summary>
    private static void WriteBoons(BitWriter w, int gaolers, int hounds, uint until)
    {
        w.WriteRanged(gaolers, 0, Boons.MostCounted);
        for (int k = 0; k < Boons.MostKinds; k++)
        {
            w.WriteBool(k == 1 && hounds > 0);
            if (k == 1 && hounds > 0) w.WriteRanged(hounds, 0, Boons.MostCounted);
            w.WriteBool(k == 2 && until > 0);
            if (k == 2 && until > 0) w.WriteVarUInt(until);
        }
    }

    /// <summary>The news <paramref name="team"/> is told about <paramref name="world"/>, as it comes off the wire.</summary>
    internal static PublicNews Told(World world, TeamId team)
    {
        var sent = new Snapshot();
        sent.Capture(world, team, Wire);
        var buffer = new byte[64 * 1024];
        var writer = new BitWriter(buffer);
        Assert.That(sent.Write(writer), Is.True);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(buffer, writer.ByteCount), Wire), Is.True);
        return back.News;
    }

    [Test]
    public void A_practice_match_tells_how_it_is_set_and_no_other_does()
    {
        var before = new Snapshot();
        var after = new Snapshot();
        World world = PracticeGround.Create(Content, MatchConfig.Standard(3, 1)).World;
        UnitId me = default;
        foreach (Unit u in world.Units) if (u.Role == UnitRole.Claimant) me = u.Id;
        var match = MatchFactory.Create(Content, MatchConfig.Standard(1, 1));
        PublicNews none = Told(match.World, TeamId.Team1), some = Told(world, TeamId.Team2);
        Assert.That((none.IsPractice, none.NoCooldowns, none.HasLevies), Is.EqualTo((false, false, false)));
        Assert.That((some.IsPractice, some.NoCooldowns, some.HasLevies), Is.EqualTo((true, false, false)));
        foreach (var (ask, ready, levies) in new[] { (PracticeAsk.CooldownsOff, true, false), (PracticeAsk.LeviesOn, true, true), (PracticeAsk.CooldownsOn, false, true), (PracticeAsk.LeviesOff, false, false) })
        {
            before.Capture(world, TeamId.Team1, Wire);
            world.Commands.Enqueue(Command.Practise(me, ask));
            new CommandSystem().Tick(world);
            after.Capture(world, TeamId.Team1, Wire);
            Assert.That(after.News.ContentEquals(before.News), Is.False, $"{ask}: a delta must say it");
            PublicNews told = Told(world, TeamId.Team1);
            Assert.That((told.IsPractice, told.NoCooldowns, told.HasLevies), Is.EqualTo((true, ready, levies)), ask.ToString());
            Assert.That(told.ContentEquals(after.News), Is.True);
        }
    }

    /// <summary>The news <paramref name="team"/> may be told, straight from the server's MatchNews.</summary>
    private static void AssertTells(PublicNews wire, MatchNews news, TeamId team, string what)
    {
        Assert.That(wire.PitCount, Is.EqualTo(news.PitCount), what);
        for (int i = 0; i < news.PitCount; i++)
        {
            MonsterPit p = news.Pit(i);
            Assert.That((wire.Pit(i).Up, wire.Pit(i).NextSpawnTick, wire.Pit(i).Monster, wire.Pit(i).Which, wire.Pit(i).IsElder), Is.EqualTo((p.Up, p.NextSpawnTick, p.Up ? p.Monster : UnitId.None, p.Which, p.IsElder)), what);
        }
        int own = 0;
        for (int i = 0; i < news.CampCount; i++)
        {
            JungleCamp c = news.Camp(i);
            if (c.Side != team) continue;
            Assert.That((wire.Camp(own).Up, wire.Camp(own).NextSpawnTick, wire.Camp(own).Monster), Is.EqualTo((c.Up, c.NextSpawnTick, UnitId.None)), what);
            own++;
        }
        Assert.That(wire.CampCount, Is.EqualTo(own), $"{what}: only its own half of the jungle");
        Assert.That(wire.BulwarkCount, Is.EqualTo(news.BulwarkCount), what);
        for (int i = 0; i < news.BulwarkCount; i++) Assert.That(wire.Standing(i), Is.EqualTo(news.Bulwark(i).Standing), what);
        foreach (TeamId t in new[] { TeamId.Team1, TeamId.Team2 })
            Assert.That((wire.Alive(t), wire.Boons(t).ContentEquals(news.Boons(t))), Is.EqualTo((news.Alive(t), true)), what);
        Assert.That((wire.HasCrown, wire.CrownSpawnTick, wire.CrownHolder), Is.EqualTo((news.HasCrown, news.CrownSpawnTick, news.CrownHolder)), what);
    }

    /// <summary>
    /// Every tick of a Medium 5v5, for both teams: the news as it came off the wire, in a full snapshot and in a
    /// delta against one sent a few ticks before, is what the server's MatchNews tells that team.
    /// </summary>
    [TestCase(9_000, 4UL)]
    [TestCase(40_000, 5UL, Category = "FullMatch")]
    public void Every_tick_the_wire_tells_each_team_the_news_the_bots_read(int ticks, ulong seed)
    {
        var match = new LiveMatch(seed);
        var news = new MatchNews();
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        const int Lag = 4;
        var sent = new Snapshot[2, Lag + 1];
        for (int t = 0; t < 2; t++)
            for (int k = 0; k <= Lag; k++) sent[t, k] = new Snapshot();
        var full = new Snapshot();
        var delta = new Snapshot();
        int changed = 0, deltas = 0, deadPits = 0, deadCamps = 0, fallen = 0, sieges = 0;
        while (match.World.Tick < ticks && !match.World.IsOver)
        {
            match.Step();
            if (match.World.Tick == 36_000) TakeWhatNobodyTook(match.World, news, sieges > 0);
            news.Update(match.World);
            long tick = match.World.Tick;
            for (int t = 0; t < 2; t++)
            {
                Snapshot now = sent[t, tick % (Lag + 1)];
                now.Capture(match.World, teams[t], Wire);
                string what = $"tick {tick}, {teams[t]}";
                AssertTells(now.News, news, teams[t], what);

                var writer = new BitWriter(_buffer);
                Assert.That(now.Write(writer), Is.True);
                Assert.That(full.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
                Assert.That(full.News.ContentEquals(now.News), Is.True, what);
                AssertTells(full.News, news, teams[t], what);

                Snapshot baseline = sent[t, (tick + 1) % (Lag + 1)]; // Lag ticks old
                if (tick <= Lag) continue;
                writer = new BitWriter(_buffer);
                Assert.That(now.WriteDelta(writer, baseline), Is.True);
                Assert.That(delta.TryReadDelta(new BitReader(_buffer, writer.ByteCount), baseline, Wire), Is.True, what);
                Assert.That((delta.ContentEquals(now), delta.News.ContentEquals(now.News)), Is.EqualTo((true, true)), what);
                AssertTells(delta.News, news, teams[t], $"{what}, by delta"); // not only by ContentEquals, which the delta itself relies on
                deltas++;
                if (!now.News.ContentEquals(baseline.News)) changed++;
            }
            for (int i = 0; i < news.PitCount; i++) if (!news.Pit(i).Up) deadPits++;
            for (int i = 0; i < news.CampCount; i++) if (!news.Camp(i).Up) deadCamps++;
            for (int i = 0; i < news.BulwarkCount; i++) if (!news.Bulwark(i).Standing) fallen++;
            if (news.Boons(TeamId.Team1).UntilLast + news.Boons(TeamId.Team2).UntilLast > 0) sieges++;
        }
        TestContext.Out.WriteLine($"{match.World.Tick} ticks: news changed in {changed} of {deltas} deltas; " +
                                  $"pits down {deadPits}, camps down {deadCamps}, Bulwarks fallen {fallen}, ticks with a Gaoler's gift {sieges}");
        Assert.That(changed, Is.InRange(1, deltas / 4), "the news changes seldom, so most deltas spend a bit on it");
        Assert.That(Math.Min(deadPits, deadCamps), Is.GreaterThan(0), "timers ran");
        if (ticks >= 40_000)
            Assert.That((fallen > 0, news.HasCrown, sieges > 0, news.Boons(TeamId.Team1).AllHounds + news.Boons(TeamId.Team2).AllHounds > 0), Is.EqualTo((true, true, true, true)),
                "Bulwarks fell, the Crown is on the timers, and both monsters were taken");
    }

    /// <summary>At 20 minutes a Claimant fells the great monsters no team has: whether bots do is not this test's concern.</summary>
    private static void TakeWhatNobodyTook(World world, MatchNews news, bool sieged)
    {
        Unit? hand = null;
        foreach (Unit u in world.Units) if (hand == null && u.Role == UnitRole.Claimant && !u.IsDead) hand = u;
        for (int i = 0; i < news.PitCount; i++)
        {
            MonsterPit pit = news.Pit(i);
            bool taken = pit.Kind == GreatMonster.Gaoler ? sieged : news.Boons(TeamId.Team1).AllHounds + news.Boons(TeamId.Team2).AllHounds > 0;
            if (!taken && world.Units.TryGet(pit.Monster, out Unit? monster)) world.Combat.Deal(hand, monster!, DamageType.True, 1e6f);
        }
    }

    /// <summary>A news section by hand: every field set, <paramref name="change"/> picks one to set otherwise.</summary>
    private static void WriteNews(BitWriter w, string change)
    {
        w.WriteBool(change != "practice");
        if (change != "practice") w.WriteBool(change == "cooldowns");
        if (change != "practice") w.WriteBool(change != "levies");
        w.WriteRanged(2, 0, MatchNews.MaxPits);
        w.WriteBool(true); // pit 0 up, its Gaoler slot 7 generation 1 (or 2)
        w.WriteVarUInt(change == "pit tick" ? 15_000u : 14_400u);
        w.WriteRanged(change == "which" ? 1 : 2, 0, Boons.MostKinds - 1);
        w.WriteBool(change != "elder");
        w.WriteBool(true);
        w.WriteRanged(7, 0, Snapshot.MaxUnits - 1);
        w.WriteVarUInt(change == "gaoler" ? 2u : 1u);
        w.WriteBool(change == "pit up"); // pit 1 down
        w.WriteVarUInt(20_000);
        w.WriteRanged(0, 0, Boons.MostKinds - 1);
        w.WriteBool(false);
        if (change == "pit up") w.WriteBool(false);
        w.WriteRanged(1, 0, MatchNews.MaxCamps);
        w.WriteBool(change != "camp up");
        w.WriteVarUInt(change == "camp tick" ? 3_000u : 2_700u);
        w.WriteRanged(3, 0, MatchNews.MaxBulwarks);
        for (int i = 0; i < 3; i++) w.WriteBool(i != 1 || change == "standing");
        w.WriteRanged(change == "alive" ? 3 : 4, 0, Snapshot.MaxClaimants);
        WriteBoons(w, change == "gaolers" ? 2 : 1, change == "hounds" ? 3 : 2, change == "until" ? 9_001u : 9_000u);
        w.WriteBool(change != "knight");
        if (change == "knight") w.WriteVarUInt(9_500);
        w.WriteRanged(5, 0, Snapshot.MaxClaimants);
        WriteBoons(w, 0, 1, 0);
        w.WriteBool(false);
        w.WriteVarUInt(change == "knight back" ? 9_601u : 9_600u);
        w.WriteBool(true);
        w.WriteVarUInt(change == "crown tick" ? 36_001u : 36_000u);
        w.WriteRanged(change == "holder" ? 2 : 1, 0, 2);
    }

    /// <summary>An empty snapshot of Team1 at <paramref name="tick"/> whose news is <see cref="WriteNews"/>'s.</summary>
    private static Snapshot Forged(uint tick, string change)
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
        WriteNews(w, change);
        w.WriteRanged(0, 0, MatchScore.MaxSeats);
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
        var s = new Snapshot();
        Assert.That(s.TryRead(new BitReader(buffer, w.ByteCount), Wire), Is.True, change);
        return s;
    }

    [Test]
    public void Every_field_of_the_news_counts_and_a_delta_that_leaves_it_out_keeps_all_of_it()
    {
        Snapshot was = Forged(10, "");
        PublicNews n = was.News;
        Assert.That((n.PitCount, n.Pit(0).Up, n.Pit(0).NextSpawnTick, n.Pit(0).Monster, n.Pit(1).Up, n.Pit(1).Monster),
            Is.EqualTo((2, true, 14_400L, new UnitId(7, 1), false, UnitId.None)));
        Assert.That((n.CampCount, n.Camp(0).Up, n.Camp(0).NextSpawnTick, n.BulwarkCount, n.Standing(0), n.Standing(1), n.Standing(2)),
            Is.EqualTo((1, true, 2_700L, 3, true, false, true)));
        Assert.That((n.Pit(0).Which, n.Pit(0).IsElder, n.Pit(1).Which, n.Pit(1).IsElder), Is.EqualTo((2, true, 0, false)));
        BoonNews one = n.Boons(TeamId.Team1), two = n.Boons(TeamId.Team2);
        Assert.That((n.Alive(TeamId.Team1), one.Gaolers, one.Until(2), one.UntilLast, one.Hounds(1), one.AllHounds), Is.EqualTo((4, 1, 9_000L, 9_000L, 2, 2)));
        Assert.That((n.Alive(TeamId.Team2), two.Gaolers, two.UntilLast, two.Hounds(1), two.AllHounds), Is.EqualTo((5, 0, 0L, 1, 1)));
        Assert.That((n.HasCrown, n.CrownSpawnTick, n.CrownHolder), Is.EqualTo((true, 36_000L, TeamId.Team1)));
        Assert.That((n.IsPractice, n.NoCooldowns, n.HasLevies), Is.EqualTo((true, false, true)));

        var buffer = new byte[256];
        foreach (string change in new[] { "pit tick", "gaoler", "pit up", "camp up", "camp tick", "standing", "alive", "which", "elder", "gaolers", "hounds", "until", "crown tick", "holder", "knight", "knight back", "practice", "cooldowns", "levies" })
        {
            Snapshot other = Forged(10, change);
            Assert.That((other.News.ContentEquals(was.News), other.ContentEquals(was)), Is.EqualTo((false, false)), change);
            Snapshot later = Forged(11, change);
            var w = new BitWriter(buffer);
            Assert.That(later.WriteDelta(w, was), Is.True);
            var back = new Snapshot();
            Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), was, Wire), Is.True, change);
            Assert.That(back.News.ContentEquals(later.News), Is.True, $"{change} goes by delta");
        }

        Snapshot same = Forged(12, "");
        var writer = new BitWriter(buffer);
        Assert.That(same.WriteDelta(writer, was), Is.True);
        var kept = new Snapshot();
        Assert.That(kept.TryReadDelta(new BitReader(buffer, writer.ByteCount), was, Wire), Is.True);
        PublicNews k = kept.News; // the delta said "as before": every field must come from the baseline
        Assert.That((k.PitCount, k.Pit(0).NextSpawnTick, k.Pit(0).Monster, k.CampCount, k.Camp(0).NextSpawnTick, k.BulwarkCount, k.Standing(1)),
            Is.EqualTo((2, 14_400L, new UnitId(7, 1), 1, 2_700L, 3, false)));
        Assert.That((k.Boons(TeamId.Team1).ContentEquals(one), k.Boons(TeamId.Team2).ContentEquals(two), one.ContentEquals(two)), Is.EqualTo((true, true, false)));
        Assert.That((k.Pit(0).Which, k.Pit(0).IsElder, k.Alive(TeamId.Team1), k.Alive(TeamId.Team2), k.HasCrown, k.CrownSpawnTick, k.CrownHolder),
            Is.EqualTo((2, true, 4, 5, true, 36_000L, TeamId.Team1)));
        Assert.That((k.IsPractice, k.NoCooldowns, k.HasLevies), Is.EqualTo((true, false, true)));
    }

    [Test]
    public void A_snapshot_never_captured_or_read_tells_nothing_and_a_bad_read_keeps_nothing()
    {
        var empty = new Snapshot();
        Assert.That((empty.News.PitCount, empty.News.CampCount, empty.News.BulwarkCount, empty.News.HasCrown, empty.News.CrownHolder),
            Is.EqualTo((0, 0, 0, false, TeamId.Neutral)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = empty.News.Pit(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = empty.News.Camp(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.News.Standing(0));
        Assert.Throws<ArgumentNullException>(() => empty.News.ContentEquals(null!));

        var match = new LiveMatch(seed: 4);
        match.Step(60 * 30);
        var s = new Snapshot();
        s.Capture(match.World, TeamId.Team1, Wire);
        var writer = new BitWriter(_buffer);
        Assert.That(s.Write(writer), Is.True);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
        Assert.That(back.News.ContentEquals(s.News) && back.News.PitCount > 0 && back.News.BulwarkCount > 0, Is.True);
        // A message cut short inside the news: refused, and the news read before stays.
        Assert.That(back.TryRead(new BitReader(_buffer, 6), Wire), Is.False);
        Assert.That(back.News.ContentEquals(s.News), Is.True, "a refused read changes no news");
        Assert.That(back.ContentEquals(s), Is.False, "though the snapshot is no longer valid");
    }
}
