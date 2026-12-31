using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>"Better way to other player can see u are teleporting": who is told what of a recall, a passage and a door (docs/BLUEPRINT.md §13).</summary>
public class SnapshotJourneysTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);
    private static readonly int Recall = (int)SimInfo.SecondsToTicks(Content.Economy.RecallSeconds), Stair = (int)SimInfo.SecondsToTicks(Content.Economy.PassageSeconds);
    private static readonly Vec2 Road = new Vec2(104, 64);

    private readonly byte[] _buffer = new byte[64 * 1024];
    private MatchSession _s = null!;
    private Unit _me = null!, _foe = null!;

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { "claimant.vesper" }, Team2 = new[] { "claimant.brakka" }, Seed = 7 });
        (_me, _foe) = (_s.Team1[0], _s.Team2[0]);
        Run(1);
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _s.Match.Step();
    }

    private void Order(Command command)
    {
        _s.World.Commands.Enqueue(command);
        Run(1);
    }

    /// <summary>Stands there, and the teams' sight is brought up to date.</summary>
    private void Place(Unit unit, Vec2 at)
    {
        unit.Position = at;
        Run(VisionSystem.UpdateTicks);
    }

    private Snapshot Seen(TeamId team)
    {
        var s = new Snapshot();
        s.Capture(_s.World, team, Wire);
        return s;
    }

    /// <summary>As it comes out at the other end of the line.</summary>
    private Snapshot Told(TeamId team)
    {
        Snapshot sent = Seen(team), got = new Snapshot();
        var w = new BitWriter(_buffer);
        sent.Write(w);
        Assert.That(got.TryRead(new BitReader(_buffer, w.ByteCount), Wire), Is.True);
        Assert.That(got.ContentEquals(sent), Is.True);
        return got;
    }

    private static JourneyView Only(Snapshot s)
    {
        Assert.That(s.JourneyCount, Is.EqualTo(1));
        return s.Journey(0);
    }

    private static void Same(Vec2 told, Vec2 real) => Assert.That(Vec2.Distance(told, real), Is.LessThan(0.02f));

    [Test]
    public void The_own_side_is_told_both_ends_of_a_recall_and_who()
    {
        Place(_me, Road);
        Place(_foe, new Vec2(60, 20));
        Order(Command.Recall(_me.Id));
        long began = _s.World.Tick;
        Run(10);
        JourneyView j = Only(Told(TeamId.Team1));
        Assert.That((j.Way, j.Team, j.Unit, j.Arrived, j.Tick, j.KnowsFrom, j.KnowsTo), Is.EqualTo((JourneyWay.Home, TeamId.Team1, _me.Id, false, (uint)began, true, true)));
        Same(j.From, Road);
        Same(j.To, _me.RespawnPoint);
        Assert.That(Told(TeamId.Team2).JourneyCount, Is.Zero, "nobody of theirs sees it");
    }

    [Test]
    public void Whoever_sees_one_go_is_told_that_end_alone_and_not_who()
    {
        Place(_me, Road);
        Place(_foe, Road + new Vec2(6, 0));
        Order(Command.Recall(_me.Id));
        JourneyView j = Only(Told(TeamId.Team2));
        Assert.That((j.Way, j.Team, j.Unit, j.Arrived, j.KnowsFrom, j.KnowsTo, j.To), Is.EqualTo((JourneyWay.Home, TeamId.Team1, UnitId.None, false, true, false, Vec2.Zero)));
        Same(j.From, Road);
        Run(Recall - 1);
        Assert.That(Vec2.Distance(_me.Position, _me.RespawnPoint), Is.LessThan(1f));
        long came = _s.World.Tick;
        j = Only(Told(TeamId.Team2));
        Assert.That((j.Arrived, j.Tick, j.KnowsFrom, j.KnowsTo), Is.EqualTo((true, (uint)came, true, false)), "it was seen to go, not where to");
        Same(j.From, Road);
        Run(Snapshot.ArrivedTicks - 1);
        Assert.That(Only(Told(TeamId.Team1)).Tick, Is.EqualTo((uint)came));
        Run(1);
        Assert.That((Told(TeamId.Team1).JourneyCount, Told(TeamId.Team2).JourneyCount), Is.EqualTo((0, 0)));
    }

    [Test]
    public void One_broken_off_is_told_of_no_more()
    {
        Place(_me, Road);
        Place(_foe, Road + new Vec2(6, 0));
        Order(Command.Recall(_me.Id));
        Run(20);
        _s.World.Combat.Deal(_foe, _me, DamageType.True, 1f);
        Run(2);
        Assert.That((Told(TeamId.Team1).JourneyCount, Told(TeamId.Team2).JourneyCount), Is.EqualTo((0, 0)));
        Assert.That(_s.World.Journeys.Count, Is.Zero);
    }

    /// <summary>He who lies in wait at the Bulwark sees that somebody is about to come out, though not from where.</summary>
    [TestCase("moat")]
    [TestCase("orchard")]
    public void Whoever_sees_where_a_stair_comes_out_is_warned(string lane)
    {
        Passage way = Content.Map.Passages.Single(p => p.Team == TeamId.Team1 && p.Lane == lane);
        _foe.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 1e6f);
        _foe.RestoreFullHealth();
        Place(_foe, way.Exit + new Vec2(2, 0));
        _me.Position = way.Door + new Vec2(1, 0);
        Run(1);
        long began = _s.World.Tick;
        Run(5);
        JourneyView own = Only(Told(TeamId.Team1)), theirs = Only(Told(TeamId.Team2));
        Assert.That((own.Way, own.Unit, own.Arrived, own.Tick), Is.EqualTo((JourneyWay.Passage, _me.Id, false, (uint)began)));
        Same(own.From, way.Door);
        Same(own.To, way.Exit);
        Assert.That((theirs.Way, theirs.Unit, theirs.Tick, theirs.KnowsFrom, theirs.KnowsTo, theirs.From), Is.EqualTo((JourneyWay.Passage, UnitId.None, (uint)began, false, true, Vec2.Zero)));
        Same(theirs.To, way.Exit);
        Run(Stair - 5);
        theirs = Only(Told(TeamId.Team2));
        Assert.That((theirs.Arrived, theirs.KnowsFrom, theirs.KnowsTo), Is.EqualTo((true, false, true)));
    }

    [Test]
    public void One_who_only_walks_over_a_stair_is_no_traveller()
    {
        Passage way = Content.Map.Passages.First(p => p.Team == TeamId.Team1);
        _me.Position = way.Door - new Vec2(0, 4);
        _s.World.Commands.Enqueue(Command.Move(_me.Id, way.Door + new Vec2(0, 4)));
        bool at = false;
        for (int i = 0; i < 120; i++)
        {
            Run(1);
            at |= _me.DoorSinceTick != 0;
            Assert.That(Seen(TeamId.Team1).JourneyCount, Is.Zero);
        }
        Assert.That(at, Is.True);
    }

    private void AimDoor(Vec2 at)
    {
        Order(Command.Choose(_me.Id, Content.Spells.IndexOf(Content.Abilities.Get("spell.servants_door")), 0));
        Place(_me, Road);
        Order(Command.Cast(_me.Id, SpellCatalogue.FirstSlot, at, UnitId.None));
        Assert.That(_me.Casting.IsActive, Is.True);
    }

    [Test]
    public void A_door_says_where_it_leads_to_whoever_may_know_and_never_where_it_was_aimed()
    {
        _foe.Position = Road + new Vec2(6, 0);
        var aimed = new Vec2(70, 90);
        AimDoor(aimed);
        long began = _s.World.Tick;
        JourneyView own = Only(Told(TeamId.Team1)), theirs = Only(Told(TeamId.Team2));
        Assert.That((own.Way, own.Tick, theirs.Way, theirs.KnowsFrom, theirs.KnowsTo), Is.EqualTo((JourneyWay.Bulwark, (uint)began, JourneyWay.Bulwark, true, false)));
        for (int n = 0; n < 40; n += 20)
        {
            Snapshot s = Told(TeamId.Team2);
            for (int i = 0; i < s.CastCount; i++) Assert.That(Vec2.Distance(s.Cast(i).At, aimed), Is.GreaterThan(10f), "it would tell where he goes");
            Assert.That(s.CastCount, Is.EqualTo(1));
            Same(s.Cast(0).At, Road);
            Run(20);
        }
        Run((int)(began + SimInfo.SecondsToTicks(3) - _s.World.Tick));
        JourneyView made = Only(Told(TeamId.Team1));
        Assert.That(made.Arrived, Is.True);
        Same(made.To, own.To);
        Same(made.To, _me.Position);
        Same(made.From, Road);
    }

    [Test]
    public void Another_spell_that_takes_its_time_is_no_journey()
    {
        Order(Command.Choose(_me.Id, Content.Spells.IndexOf(Content.Abilities.Get("spell.gaolers_grip")), 0));
        Place(_me, Road);
        Place(_foe, Road + new Vec2(3, 0));
        Order(Command.Cast(_me.Id, SpellCatalogue.FirstSlot, _foe.Position, _foe.Id));
        Assert.That(_me.Casting.IsActive, Is.True);
        Assert.That(Seen(TeamId.Team1).JourneyCount, Is.Zero);
    }

    [Test]
    public void A_delta_tells_of_the_beginning_the_end_and_nothing_between()
    {
        Snapshot Next(Snapshot now, Snapshot before, out int bytes)
        {
            var w = new BitWriter(_buffer);
            now.WriteDelta(w, before);
            bytes = w.ByteCount;
            var got = new Snapshot();
            Assert.That(got.TryReadDelta(new BitReader(_buffer, w.ByteCount), before, Wire), Is.True);
            Assert.That(got.ContentEquals(now), Is.True);
            return got;
        }
        Place(_me, Road);
        Snapshot without = Seen(TeamId.Team1);
        Order(Command.Recall(_me.Id));
        Snapshot with = Next(Seen(TeamId.Team1), without, out _);
        Assert.That(with.JourneyCount, Is.EqualTo(1));
        Assert.That(with.ContentEquals(without), Is.False);
        Run(3);
        Snapshot later = Next(Seen(TeamId.Team1), with, out _);
        Assert.That(Only(later).Tick, Is.EqualTo(Only(with).Tick));
        Order(Command.Stop(_me.Id));
        Run(1);
        Assert.That(Next(Seen(TeamId.Team1), later, out _).JourneyCount, Is.Zero);
    }

    private Snapshot Next(Snapshot before)
    {
        Snapshot now = Seen(TeamId.Team1), got = new Snapshot();
        var w = new BitWriter(_buffer);
        now.WriteDelta(w, before);
        Assert.That(got.TryReadDelta(new BitReader(_buffer, w.ByteCount), before, Wire), Is.True);
        return got;
    }

    /// <summary>Hurt on the stair he begins again, and a Bulwark may fall while somebody is on the way to it.</summary>
    [Test]
    public void A_delta_tells_that_one_begins_again_or_goes_elsewhere()
    {
        _me.Position = Content.Map.Passages.First(p => p.Team == TeamId.Team1).Door;
        Run(5);
        Snapshot before = Seen(TeamId.Team1);
        _s.World.Combat.Deal(_foe, _me, DamageType.True, 1f);
        Run(1);
        Assert.That(Only(Next(before)).Tick, Is.GreaterThan(Only(before).Tick));

        _me.Position = _me.RespawnPoint; // where the shop is
        AimDoor(new Vec2(110, 64));
        before = Seen(TeamId.Team1);
        Vec2 to = Only(before).To;
        Assert.That(_s.World.Units.TryGet(Nearest(to), out Unit? found), Is.True);
        Unit gate = found!;
        _s.World.Combat.Deal(null, gate, DamageType.True, 1e7f);
        Assert.That(gate.IsDead, Is.True);
        Run(1);
        Assert.That(Vec2.Distance(Only(Next(before)).To, to), Is.GreaterThan(5f));
    }

    private UnitId Nearest(Vec2 at)
    {
        (UnitId best, float far) = (UnitId.None, float.MaxValue);
        foreach (Unit u in _s.World.Units)
            if (u.Role == UnitRole.Structure && Vec2.Distance(u.Position, at) is float d && d < far) (best, far) = (u.Id, d);
        return best;
    }

    /// <summary>As many as the wire has room for, however many the log keeps; and one more alone is another snapshot.</summary>
    [Test]
    public void No_more_are_told_than_fit()
    {
        System.Reflection.MethodInfo add = typeof(JourneyLog).GetMethod("Add", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Snapshot before = Seen(TeamId.Team1);
        Assert.That(Seen(TeamId.Team1).ContentEquals(before), Is.True);
        for (int i = 0; i < JourneyLog.Capacity; i++)
        {
            add.Invoke(_s.World.Journeys, new object[] { _s.World, _me, JourneyWay.Home, Road });
            if (i == 0) Assert.That(Seen(TeamId.Team1).ContentEquals(before), Is.False);
        }
        Assert.That(Told(TeamId.Team1).JourneyCount, Is.EqualTo(Snapshot.MaxJourneys));
    }

    /// <summary>A snapshot of Team1 with one journey written by hand; false if refused.</summary>
    private static bool Forged(uint tick, int way = 0, bool own = true, bool arrived = false, uint age = 5, bool from = true, bool to = true, int count = 1)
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
        w.WriteRanged(0, 0, Snapshot.MaxPings);
        w.WriteRanged(count, 0, Snapshot.MaxJourneys);
        w.WriteBits((uint)way, 2);
        w.WriteBool(own);
        if (own)
        {
            w.WriteRanged(3, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt(1);
        }
        w.WriteBool(arrived);
        w.WriteVarBits(age, 4);
        foreach (bool known in new[] { from, to })
        {
            w.WriteBool(known);
            if (!known) continue;
            foreach (float metres in new[] { 60f, 40f }) w.WriteQuantized(metres, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
        }
        SnapshotPingsTests.WriteNothingMore(w);
        return new Snapshot().TryRead(new BitReader(buffer, w.ByteCount), Wire);
    }

    [Test]
    public void What_cannot_be_is_refused()
    {
        Assert.That(Forged(100), Is.True);
        Assert.That(Forged(100, own: false, to: false), Is.True);
        Assert.That(Forged(100, own: false, from: false), Is.True);
        Assert.That(Forged(100, way: 3), Is.False);
        Assert.That(Forged(100, own: false, from: false, to: false), Is.False, "nothing is known of it");
        Assert.That(Forged(100, to: false), Is.False, "the own side knows both");
        Assert.That(Forged(5), Is.False, "before the match");
        Assert.That(Forged(6), Is.True);
        Assert.That(Forged(200, arrived: true, age: Snapshot.ArrivedTicks - 1), Is.True);
        Assert.That(Forged(200, arrived: true, age: Snapshot.ArrivedTicks), Is.False);
    }

    /// <summary>All ten recall at once, the log runs over, and nothing is lost on the way.</summary>
    [Test]
    public void All_of_them_fit_and_the_log_keeps_the_latest()
    {
        _s = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
        Run(1);
        var all = new List<Unit>(_s.Team1.Concat(_s.Team2));
        for (int n = 0; n < 2; n++)
        {
            foreach (Unit u in all) _s.World.Commands.Enqueue(Command.Recall(u.Id));
            Run(3);
            int own = 0;
            Snapshot s = Told(TeamId.Team2);
            for (int i = 0; i < s.JourneyCount; i++) if (s.Journey(i).Unit != UnitId.None) own++;
            Assert.That(own, Is.EqualTo(5));
            Run(Recall + Snapshot.ArrivedTicks);
        }
        JourneyLog log = _s.World.Journeys;
        Assert.That(log.Count, Is.EqualTo(JourneyLog.Capacity));
        for (int i = 1; i < log.Count; i++) Assert.That(log[i].Tick, Is.GreaterThanOrEqualTo(log[i - 1].Tick));
        long last = log[log.Count - 1].Tick;
        Assert.That(Enumerable.Range(0, log.Count).Count(i => log[i].Tick == last), Is.EqualTo(10), "the ten of the second time");
        Assert.That(() => log[JourneyLog.Capacity], Throws.TypeOf<ArgumentOutOfRangeException>());
        Assert.That(() => new Snapshot().Journey(0), Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}
