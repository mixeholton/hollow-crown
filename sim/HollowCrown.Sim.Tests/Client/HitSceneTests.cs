using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M7: what shows that a hit landed, from the blow in the sim to the number over its target (docs/BLUEPRINT.md §8).</summary>
public class HitSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly byte[] Buffer = new byte[64 * 1024];

    private sealed class Rig
    {
        public readonly World World;
        public readonly Unit Me, Mate, Foe, Levy;
        public readonly SnapshotHistory History = new SnapshotHistory();
        public readonly UnitScene Units = new UnitScene(new UnitLooks(Content, Wire));
        public readonly HitScene Hits = new HitScene();
        public readonly SnapshotInterpolator Now = new SnapshotInterpolator();

        public Rig()
        {
            World = new World(64, seed: 1);
            Me = Spawn(TeamId.Team1, 10f, "claimant.vesper");
            Mate = Spawn(TeamId.Team1, 8f, "claimant.brakka");
            Foe = Spawn(TeamId.Team2, 16f, "claimant.grael");
            Levy = Spawn(TeamId.Team2, 14f, "levy.footman");
            Levy.GoldBounty = 21;
            Tick();
        }

        public Unit Spawn(TeamId team, float x, string archetype)
        {
            Unit u = World.Units.Spawn(team, new Vec2(x, 10f), 0.5f);
            u.Archetype = archetype;
            u.Role = archetype.StartsWith("claimant") ? UnitRole.Claimant : UnitRole.Expendable;
            u.Stats.SetBase(StatId.MaxHealth, 1000);
            u.RestoreFullHealth();
            return u;
        }

        /// <summary>The blows of the next tick, that tick, and its snapshot unless <paramref name="heard"/> is false.</summary>
        public Snapshot? Tick(Action? blows = null, bool heard = true)
        {
            // Blows belong to the tick being simulated.
            _blows.Do = blows;
            _match ??= new Match(World, new ISimSystem[] { _blows, new DeathSystem(), new VisionSystem() });
            _match.Step();
            return heard ? History.Capture(World, TeamId.Team1, Wire) : null;
        }

        private readonly Blows _blows = new Blows();
        private Match? _match;

        private sealed class Blows : ISimSystem
        {
            public Action? Do;
            public string Name => "Blows";
            public SimPhase Phase => SimPhase.Combat;
            public void Tick(World world) => Do?.Invoke();
        }

        public void Hit(Unit by, Unit at, float amount) => World.Combat.Deal(by, at, DamageType.True, amount);

        public void Draw(double at)
        {
            uint latest = (uint)World.Tick;
            while (!History.TryGet(latest, out _)) latest--;
            Assert.That(Now.Update(History, latest, at), Is.True);
            Units.Update(Now);
            Assert.That(History.TryGet(latest, out Snapshot newest), Is.True);
            Hits.Update(Now, Units, newest, Me.Id);
        }
    }

    // ---------------------------------------------------------------- the log

    [Test]
    public void The_log_keeps_what_Claimants_did_all_of_a_tick_together()
    {
        var rig = new Rig();
        HitLog log = rig.World.Combat.Hits;
        Assert.That(log.Count, Is.Zero);
        rig.Foe.Shields.Add(rig.World.NewModifierSource(), 50f, 1000);
        rig.Tick(() =>
        {
            rig.Hit(rig.Me, rig.Foe, 30f);
            rig.Hit(rig.Mate, rig.Foe, 5f);
            rig.Hit(rig.Me, rig.Levy, 400f);
            rig.Hit(rig.Me, rig.Foe, 70f);
            rig.Hit(rig.Levy, rig.Me, 9f);      // no Claimant
            rig.Hit(rig.Me, rig.Mate, 9f);      // its own side
            rig.World.Combat.Deal(null, rig.Foe, DamageType.True, 9f); // nobody left to tell
        });
        rig.Tick(() => { rig.Hit(rig.Me, rig.Levy, 1f); rig.Hit(rig.Me, rig.Levy, 5000f); });
        Assert.That(log.Count, Is.EqualTo(4));
        var all = Enumerable.Range(0, 4).Select(i => log[i]).ToArray();
        long t = rig.World.Tick - 1;
        Assert.That(all.Select(h => (h.Tick, h.Team, h.Source, h.Target, h.Amount, h.Killed, h.Gold)), Is.EqualTo(new[]
        {
            (t, TeamId.Team1, rig.Me.Id, rig.Foe.Id, 100f, false, 0),
            (t, TeamId.Team1, rig.Mate.Id, rig.Foe.Id, 5f, false, 0),
            (t, TeamId.Team1, rig.Me.Id, all[2].Target, 400f, false, 0),
            (t + 1, TeamId.Team1, rig.Me.Id, all[2].Target, 600f, true, 21),
        }), "a shield's part counts; past the end does not");
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = log[4]; });
    }

    [Test]
    public void The_log_never_grows_and_drops_the_oldest()
    {
        var rig = new Rig();
        for (int i = 0; i < HitLog.Capacity + 10; i++) rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 1f));
        HitLog log = rig.World.Combat.Hits;
        Assert.That(log.Count, Is.EqualTo(HitLog.Capacity));
        Assert.That(log[log.Count - 1].Tick, Is.EqualTo(rig.World.Tick));
        for (int i = 1; i < log.Count; i++) Assert.That(log[i].Tick, Is.EqualTo(log[i - 1].Tick + 1));
        Assert.That(Allocated(() => rig.Hit(rig.Me, rig.Foe, 0.01f)), Is.Zero);
    }

    [Test]
    public void A_hit_on_someone_the_team_does_not_see_is_not_told()
    {
        var live = new LiveMatch(4);
        live.To(2 * 1800);
        World world = live.World;
        int hidden = 0, seen = 0;
        int before = world.Combat.Hits.Count;
        Unit[] claimants = world.Units.Where2(u => u.Role == UnitRole.Claimant && !u.IsDead);
        foreach (Unit a in claimants)
            foreach (Unit b in claimants)
            {
                if (a.Team == b.Team || b.IsDead || b.IsInvulnerable) continue;
                long last = world.Combat.Tick;
                float amount = 0.5f;
                bool sees = world.CanSee(a.Team, b);
                float had = Logged(world, a.Id, b.Id, last);
                world.Combat.Deal(a, b, DamageType.True, amount);
                Assert.That(Logged(world, a.Id, b.Id, last) > had, Is.EqualTo(sees));
                if (sees) seen++; else hidden++;
            }
        Assert.That(hidden, Is.GreaterThan(5));
        Assert.That(seen, Is.GreaterThan(0));
    }

    private static float Logged(World world, UnitId source, UnitId target, long tick)
    {
        float sum = 0;
        for (int i = 0; i < world.Combat.Hits.Count; i++)
        {
            LoggedHit h = world.Combat.Hits[i];
            if (h.Source == source && h.Target == target && h.Tick == tick) sum += h.Amount;
        }
        return sum;
    }

    // ---------------------------------------------------------------- the wire

    [Test]
    public void A_strike_is_told_for_twelve_ticks_to_its_own_side()
    {
        var rig = new Rig();
        Snapshot s = rig.Tick(() => { rig.Hit(rig.Me, rig.Foe, 0.2f); rig.Hit(rig.Foe, rig.Mate, 40f); })!;
        uint at = s.Tick;
        for (int i = 0; i < Snapshot.StrikeTicks; i++)
        {
            Assert.That(s.StrikeCount, Is.EqualTo(1), $"{i} later");
            StrikeView v = s.Strike(0);
            Assert.That((v.Tick, v.Source, v.Target, v.Amount, v.Killed, v.Gold), Is.EqualTo((at, rig.Me.Id, rig.Foe.Id, 1, false, 0)), "never a hit for nothing");
            var theirs = new Snapshot();
            theirs.Capture(rig.World, TeamId.Team2, Wire);
            Assert.That((theirs.StrikeCount, theirs.Strike(0).Source, theirs.Strike(0).Amount), Is.EqualTo((1, rig.Foe.Id, 40)));
            s = rig.Tick()!;
        }
        Assert.That(s.StrikeCount, Is.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Strike(0));
    }

    private static int Bytes(Action<BitWriter> write)
    {
        var w = new BitWriter(Buffer);
        write(w);
        Assert.That(w.Overflowed, Is.False);
        return w.ByteCount;
    }

    /// <summary>Random blows, some ticks with more than fit: every full snapshot and every change against one a few ticks back arrives as it was.</summary>
    [Test]
    public void Full_and_as_changes_strikes_arrive_as_they_were()
    {
        var rig = new Rig();
        var foes = new List<Unit>();
        for (int i = 0; i < 50; i++) foes.Add(rig.Spawn(TeamId.Team2, 20f + i, i % 5 == 0 ? "claimant.kesh" : "levy.footman"));
        foreach (Unit f in foes) { f.Stats.SetBase(StatId.MaxHealth, 100000); f.RestoreFullHealth(); }
        var random = new Random(4);
        var kept = new List<Snapshot>();
        int most = 0, whole = 0;
        for (int t = 0; t < 300; t++)
        {
            bool storm = t % 60 > 50;
            rig.Tick(() =>
            {
                for (int k = storm ? 40 : random.Next(4) - 1; k > 0; k--)
                    rig.Hit(random.Next(2) == 0 ? rig.Me : rig.Mate, foes[random.Next(foes.Count)], 1f + 300f * (float)random.NextDouble());
            }, heard: false);
            var s = new Snapshot();
            s.Capture(rig.World, TeamId.Team1, Wire);
            most = Math.Max(most, s.StrikeCount);
            var back = new Snapshot();
            int bytes = Bytes(w => s.Write(w));
            Assert.That(back.TryRead(new BitReader(Buffer, bytes), Wire) && back.ContentEquals(s), Is.True, $"tick {s.Tick} in full");
            if (kept.Count > 0)
            {
                Snapshot baseline = kept[Math.Max(0, kept.Count - 1 - random.Next(20))];
                bytes = Bytes(w => s.WriteDelta(w, baseline));
                Assert.That(back.TryReadDelta(new BitReader(Buffer, bytes), baseline, Wire) && back.ContentEquals(s), Is.True, $"tick {s.Tick} from {baseline.Tick}");
                if (s.StrikeCount == Snapshot.MaxStrikes) whole++;
            }
            kept.Add(s);
        }
        Assert.That(most, Is.EqualTo(Snapshot.MaxStrikes), "as many as fit");
        Assert.That(whole, Is.GreaterThan(5));
    }

    [Test]
    public void An_acknowledged_strike_is_not_sent_again()
    {
        var quiet = new Rig();
        Snapshot q0 = quiet.Tick()!, q1 = quiet.Tick()!;
        int nothing = Bytes(w => q1.WriteDelta(w, q0));
        var rig = new Rig();
        Snapshot before = rig.Tick()!;
        rig.Levy.Stats.SetBase(StatId.MaxHealth, 100000);
        rig.Tick(() => { rig.Hit(rig.Me, rig.Foe, 90f); });
        Snapshot a = rig.Tick()!, b = rig.Tick()!;
        Assert.That(a.StrikeCount, Is.EqualTo(1));
        Assert.That(Bytes(w => b.WriteDelta(w, a)), Is.EqualTo(nothing));
        Assert.That(Bytes(w => a.WriteDelta(w, before)), Is.InRange(nothing + 5, nothing + 20), "with the health it took");
    }

    [Test]
    public void Every_part_of_a_strike_counts_when_two_views_are_compared()
    {
        Snapshot One(Unit? by = null, float amount = 100f, bool kill = false, int bounty = 21, bool onFoe = false, bool late = false, float pool = 1000f)
        {
            var rig = new Rig();
            rig.Levy.GoldBounty = bounty;
            rig.Levy.Stats.SetBase(StatId.MaxHealth, pool);
            rig.Levy.RestoreFullHealth();
            void Blow() => rig.Hit(by == null ? rig.Me : rig.Mate, onFoe ? rig.Foe : rig.Levy, kill ? 1000f : amount);
            rig.Tick(late ? null : Blow);
            return rig.Tick(late ? Blow : null)!;
        }
        var someone = new Rig().Mate;
        Assert.That(One().ContentEquals(One()), Is.True);
        Assert.That(One().Strike(0).Amount, Is.EqualTo(100));
        Assert.That(One().ContentEquals(One(by: someone)), Is.False);
        Assert.That(One(kill: true).ContentEquals(One(kill: true)), Is.True);
        Assert.That(One(kill: true).ContentEquals(One(kill: true, bounty: 22)), Is.False);
        Assert.That(One(kill: true).ContentEquals(One(kill: true, late: true)), Is.False);
        Assert.That(One(kill: true).ContentEquals(One(kill: true, pool: 900f)), Is.False);
        Assert.That(One(kill: true).Strike(0).Killed, Is.True);
        Assert.That(One().Strike(0).Killed, Is.False);
    }

    [Test]
    public void Forged_strikes_are_refused()
    {
        Assert.That(Forged(100, (3, 5)), Is.EqualTo(1));
        Assert.That(Forged(100, (11, 5), (3, 5), (3, 5), (0, 5)), Is.EqualTo(4));
        Assert.That(Forged(100, (3, 5), (4, 5)), Is.Null, "out of order");
        Assert.That(Forged(100, (3, 0)), Is.Null, "a hit for nothing");
        Assert.That(Forged(100, (3, uint.MaxValue)), Is.Null, "too much for a number");
        Assert.That(Forged(100, (0, 5, uint.MaxValue)), Is.Null, "too much gold");
        Assert.That(Forged(2, (2, 5)), Is.EqualTo(1));
        Assert.That(Forged(2, (3, 5)), Is.Null, "before the match");
        Assert.That(Forged(100, Enumerable.Repeat((0, 5u), Snapshot.MaxStrikes).ToArray()), Is.EqualTo(Snapshot.MaxStrikes));
        Assert.That(Forged(100, Enumerable.Repeat((0, 5u), Snapshot.MaxStrikes + 1).ToArray()), Is.Null, "more than there can be");
    }

    private static int? Forged(uint tick, params (int Age, uint Amount)[] strikes) => Forged(tick, strikes.Select(s => (s.Age, s.Amount, 7u)).ToArray());

    private static int? Forged(uint tick, params (int Age, uint Amount, uint Gold)[] strikes)
    {
        var w = new BitWriter(Buffer);
        w.WriteBits((uint)MessageType.Snapshot, 8);
        w.WriteVarUInt(tick);
        w.WriteBits(0, 16);
        w.WriteRanged(1, 1, 2);
        w.WriteRanged(0, 0, 3);
        w.WriteRanged(0, 0, 2);
        w.WriteBool(true);
        w.WriteBool(false);
        SnapshotNewsTests.WriteNoNews(w);
        w.WriteRanged(0, 0, Snapshot.MaxLanterns);
        w.WriteRanged(0, 0, Snapshot.MaxWalls);
        w.WriteVarBits(0, 4); // no marks
        w.WriteVarBits((uint)strikes.Length, 4);
        foreach (var (age, amount, gold) in strikes)
        {
            w.WriteRanged(age, 0, Snapshot.StrikeTicks - 1);
            w.WriteRanged(1, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt(1);
            w.WriteRanged(2, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt(1);
            w.WriteVarBits(amount, 5);
            w.WriteBool(true);
            w.WriteVarBits(gold, 5);
        }
        w.WriteVarBits(0, 4); // no casts
        w.WriteRanged(0, 0, Snapshot.MaxUnits);
        w.WriteRanged(0, 0, Snapshot.MaxProjectiles);
        w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(0, 0, Snapshot.MaxClaimants);
        var rig = new Rig();
        Snapshot s = rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 1f))!; // a refused message leaves nothing of the one before it
        Assert.That(s.StrikeCount, Is.EqualTo(1));
        if (s.TryRead(new BitReader(Buffer, w.ByteCount), Wire)) return s.StrikeCount;
        Assert.That(s.StrikeCount, Is.Zero);
        return null;
    }

    // ---------------------------------------------------------------- on screen

    [Test]
    public void My_hit_pops_once_as_the_moment_drawn_reaches_it()
    {
        var rig = new Rig();
        rig.Draw(1);
        rig.Tick();
        rig.Tick(() => { rig.Hit(rig.Me, rig.Foe, 90f); rig.Hit(rig.Mate, rig.Levy, 80f); }); // tick 3
        rig.Tick();
        rig.Draw(2.9);
        Assert.That((rig.Hits.PopCount, rig.Hits.Flash(rig.Foe.Id)), Is.EqualTo((0, 0f)), "the arrow is still seen to fly");
        rig.Draw(3.4);
        Assert.That(rig.Hits.PopCount, Is.EqualTo(1), "mine alone");
        ScenePop p = rig.Hits.Pop(0);
        Assert.That((p.Target, p.Amount, p.Gold, p.Killed, p.Big, p.Age, p.Radius), Is.EqualTo((rig.Foe.Id, 90, 0, false, false, 0f, rig.Units[rig.Units.Find(rig.Foe.Id)].Radius)));
        Assert.That(p.Position, Is.EqualTo(rig.Units[rig.Units.Find(rig.Foe.Id)].Position));
        Assert.That((rig.Hits.Flash(rig.Foe.Id), rig.Hits.Flash(rig.Levy.Id), rig.Hits.Flash(rig.Me.Id)), Is.EqualTo((1f, 1f, 0f)), "who is hurt flashes, whoever did it");
        Assert.That(rig.Hits.Shake, Is.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Hits.Pop(1));

        rig.Foe.Position = new Vec2(17f, 12f);
        for (int i = 0; i < 40; i++) rig.Tick();
        rig.Draw(5.4);
        Assert.That(rig.Hits.PopCount, Is.EqualTo(1), "once, though every snapshot of 12 ticks told it");
        Assert.That(rig.Hits.Pop(0).Age, Is.EqualTo(2.4f / 30f).Within(0.001f));
        Assert.That(rig.Hits.Pop(0).Position, Is.EqualTo(new Vec2(17f, 12f)), "with who was hit");
        Assert.That(rig.Hits.Flash(rig.Foe.Id), Is.EqualTo(1f - 2f / 30f / HitScene.FlashSeconds).Within(0.001f));
        rig.Draw(3 + 23.9);
        Assert.That((rig.Hits.PopCount, rig.Hits.Flash(rig.Foe.Id)), Is.EqualTo((1, 0f)));
        rig.Draw(3 + 24.1);
        Assert.That(rig.Hits.PopCount, Is.Zero, $"{HitScene.PopSeconds} s");
    }

    [Test]
    public void A_killed_Levy_pays_where_it_stood()
    {
        var rig = new Rig();
        rig.Draw(1);
        UnitId levy = rig.Levy.Id;
        rig.Tick(() => rig.Hit(rig.Me, rig.Levy, 5000f));
        rig.Tick();
        Assert.That(rig.World.Units.TryGet(levy, out _), Is.False);
        rig.Draw(3);
        Assert.That(rig.Units.Find(levy), Is.EqualTo(-1), "gone from the ground");
        ScenePop p = rig.Hits.Pop(0);
        Assert.That((p.Target, p.Amount, p.Gold, p.Killed, p.Big, p.Position), Is.EqualTo((levy, 1000, 21, true, false, new Vec2(14f, 10f))));
        Assert.That(rig.Hits.Shake, Is.Zero, "a Levy is nothing to shake at");
        rig.Spawn(TeamId.Team2, 30f, "levy.footman");
        rig.Tick();
        rig.Draw(4);
        Assert.That(rig.Hits.Pop(0).Position, Is.EqualTo(new Vec2(14f, 10f)), "whoever takes its place in the list");

        Unit heir = rig.Spawn(TeamId.Team2, 31f, "levy.footman");
        foreach (Unit u in rig.World.Units) if (u.Id.Index == levy.Index) heir = u;
        Assert.That(heir.Id.Index, Is.EqualTo(levy.Index));
        rig.Tick(() => rig.Hit(rig.Me, heir, 10f));
        rig.Draw(5);
        Assert.That((rig.Hits.Flash(heir.Id), rig.Hits.Flash(levy)), Is.EqualTo((1f, 0f)));

        // Come and gone between two snapshots: it was never on screen, so there is nowhere to show it.
        rig.Tick(() => rig.Hit(rig.Mate, heir, 5000f), heard: false);
        Unit brief = rig.Spawn(TeamId.Team2, 60f, "levy.footman");
        for (int i = 0; i < 40 && brief.Id.Index != levy.Index; i++) brief = rig.Spawn(TeamId.Team2, 32f + i, "levy.footman");
        Assert.That(brief.Id.Index, Is.EqualTo(levy.Index));
        rig.Tick(() => rig.Hit(rig.Me, brief, 5000f), heard: false);
        rig.Tick();
        rig.Draw(rig.World.Tick);
        Assert.That(rig.Hits.PopCount, Is.EqualTo(2), "the kill and the scratch, no third");
    }

    [TestCase(149f, false)]
    [TestCase(150f, true)]
    public void A_big_hit_of_mine_on_a_Claimant_shakes(float amount, bool big)
    {
        var rig = new Rig();
        rig.Draw(1);
        rig.Tick(() => { rig.Hit(rig.Me, rig.Foe, amount); rig.Hit(rig.Mate, rig.Foe, 500f); rig.Hit(rig.Me, rig.Levy, 600f); });
        for (int i = 0; i < 9; i++) rig.Tick();
        rig.Draw(2);
        Assert.That(rig.Hits.Shake, Is.EqualTo(big ? 1f : 0f));
        Assert.That(Enumerable.Range(0, rig.Hits.PopCount).Select(i => rig.Hits.Pop(i).Big), Is.EqualTo(new[] { big, false }));
        rig.Draw(5);
        Assert.That(rig.Hits.Shake, Is.EqualTo(big ? 0.5f : 0f).Within(0.001f));
        rig.Draw(8.5);
        Assert.That(rig.Hits.Shake, Is.Zero);
    }

    [Test]
    public void Killing_a_Claimant_shakes_however_little_it_had_left()
    {
        var rig = new Rig();
        rig.Tick(() => rig.Hit(rig.Mate, rig.Foe, 990f));
        rig.Draw(2);
        rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 50f));
        rig.Draw(3);
        Assert.That((rig.Hits.PopCount, rig.Hits.Pop(0).Killed, rig.Hits.Pop(0).Big, rig.Hits.Pop(0).Amount, rig.Hits.Shake), Is.EqualTo((1, true, true, 10, 1f)));
    }

    /// <summary>Lost snapshots, hits at the start, one come out of the fog, a new session: nothing is shown that was not just seen.</summary>
    [Test]
    public void What_is_missed_comes_late_and_what_is_old_never()
    {
        var rig = new Rig();
        rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 90f));
        rig.Tick();
        rig.Draw(3);
        Assert.That((rig.Hits.PopCount, rig.Hits.Flash(rig.Foe.Id)), Is.EqualTo((0, 0f)), "from before the first frame");

        rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 70f), heard: false); // tick 4
        for (int i = 0; i < 4; i++) rig.Tick(heard: false);
        rig.Draw(3); // nothing newer than tick 3 has come: the moment drawn waits there
        rig.Draw(8);
        Assert.That(rig.Hits.PopCount, Is.Zero);
        rig.Tick(); // tick 9
        rig.Draw(9);
        Assert.That((rig.Hits.PopCount, rig.Hits.Pop(0).Amount, rig.Hits.Pop(0).Age), Is.EqualTo((1, 70, 0f)), "five snapshots lost");
        Assert.That(rig.Hits.Flash(rig.Foe.Id), Is.EqualTo(1f));

        rig.Hits.Reset();
        rig.Draw(9);
        Assert.That((rig.Hits.PopCount, rig.Hits.Shake, rig.Hits.Flash(rig.Foe.Id)), Is.EqualTo((0, 0f, 0f)));
        rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 60f));
        rig.Hits.Reset();
        rig.Draw(10);
        Assert.That(rig.Hits.PopCount, Is.Zero, "from before the first frame of the new session");
        rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 200f));
        rig.Draw(11);
        Assert.That((rig.Hits.PopCount, rig.Hits.Shake), Is.EqualTo((1, 1f)));
        rig.Draw(8);
        Assert.That((rig.Hits.PopCount, rig.Hits.Shake), Is.EqualTo((0, 0f)), "the clock set back: over again");
        rig.Hits.Update(new SnapshotInterpolator(), rig.Units, null, rig.Me.Id); // nothing drawn
        Assert.That(rig.Hits.Flash(UnitId.None), Is.Zero);
        Assert.Throws<ArgumentNullException>(() => rig.Hits.Update(null!, rig.Units, null, rig.Me.Id));
        Assert.Throws<ArgumentNullException>(() => rig.Hits.Update(rig.Now, null!, null, rig.Me.Id));
    }

    [Test]
    public void Only_health_lost_in_sight_flashes()
    {
        var rig = new Rig();
        rig.Draw(1);
        rig.Tick(() => { rig.Foe.Stats.SetBase(StatId.MaxHealth, 2000); rig.Foe.Shields.Add(rig.World.NewModifierSource(), 50f, 2); });
        rig.Draw(2);
        Assert.That(rig.Hits.Flash(rig.Foe.Id), Is.Zero, "a larger pool, a shield");
        for (int i = 0; i < 4; i++) rig.Tick();
        rig.Draw(6);
        Assert.That(rig.Hits.Flash(rig.Foe.Id), Is.Zero, "a shield run out");

        // Out of sight and back with less.
        rig.World.Vision = VisionGrid.Build(Content.Map);
        foreach (Unit u in rig.World.Units)
        {
            u.Position += new Vec2(100f, 54f); // in the middle of the map
            u.SightRange = u.Team == TeamId.Team1 ? 12f : 0f;
        }
        for (int i = 0; i < 6; i++) rig.Tick();
        rig.Draw(12);
        Assert.That(rig.Units.Find(rig.Foe.Id), Is.Not.EqualTo(-1));
        rig.Foe.Position += new Vec2(0f, 30f);
        for (int i = 0; i < 6; i++) rig.Tick();
        rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 300f));
        rig.Draw(19);
        Assert.That(rig.Units.Find(rig.Foe.Id), Is.EqualTo(-1));
        Assert.That(rig.Hits.PopCount, Is.Zero, "nor is a hit into the dark told");
        rig.Foe.Position -= new Vec2(0f, 30f);
        for (int i = 0; i < 6; i++) rig.Tick();
        rig.Draw(25);
        Assert.That(rig.Units.Find(rig.Foe.Id), Is.Not.EqualTo(-1));
        Assert.That(rig.Hits.Flash(rig.Foe.Id), Is.Zero, "hurt while nobody looked");
    }

    [Test]
    public void More_numbers_than_there_is_room_for_drop_the_oldest_and_none_allocate()
    {
        var rig = new Rig();
        var foes = Enumerable.Range(0, HitScene.MaxPops + 3).Select(i => rig.Spawn(TeamId.Team2, 20f + i, "levy.footman")).ToArray();
        rig.Tick();
        rig.Draw(2);
        rig.Tick(() => { for (int i = 0; i < foes.Length; i++) rig.Hit(rig.Me, foes[i], i + 1f); });
        rig.Draw(3);
        Assert.That(Enumerable.Range(0, rig.Hits.PopCount).Select(i => rig.Hits.Pop(i).Amount), Is.EqualTo(Enumerable.Range(4, HitScene.MaxPops)));

        double at = 43;
        for (int i = 0; i < 60; i++) rig.Tick(() => rig.Hit(rig.Me, rig.Foe, 1f));
        rig.History.TryGet((uint)rig.World.Tick, out Snapshot newest);
        int most = 0;
        Assert.That(Allocated(() =>
        {
            rig.Now.Update(rig.History, newest.Tick, at += 0.5);
            rig.Units.Update(rig.Now);
            rig.Hits.Update(rig.Now, rig.Units, newest, rig.Me.Id);
            most = Math.Max(most, rig.Hits.PopCount);
        }), Is.Zero);
        Assert.That(most, Is.GreaterThan(5));
    }

    private static long Allocated(Action once)
    {
        for (int i = 0; i < 20; i++) once();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++) once();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // ---------------------------------------------------------------- a real match

    /// <summary>
    /// Four minutes of a 5v5 through lossy deltas: each Claimant's numbers, added up, are the damage it did to what its
    /// team saw, and each kill pays once.
    /// </summary>
    [Test]
    public void In_a_real_match_every_hit_is_shown_once()
    {
        var live = new LiveMatch(9);
        live.To(3 * 1800);
        World world = live.World;
        Unit me = world.Units.Where2(u => u.Role == UnitRole.Claimant && u.Team == TeamId.Team1).Single(u => u.Archetype == "claimant.vesper");
        var history = new SnapshotHistory();
        var now = new SnapshotInterpolator();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var hits = new HitScene();
        var random = new Random(6);
        var truth = new Dictionary<(long, UnitId), (int Amount, bool Killed)>();
        var shown = new List<(UnitId Target, int Amount, bool Killed)>();
        long start = 0;
        int kills = 0;
        for (int i = 0; i < world.Combat.Hits.Count; i++) // what landed just before is drawn just after
            if (world.Combat.Hits[i] is var h && h.Source == me.Id) truth[(h.Tick, h.Target)] = (Math.Max(1, Quantize.ToWhole(h.Amount)), h.Killed);
        for (int t = 0; t < 5 * 1800; t++)
        {
            live.Step();
            for (int i = 0; i < world.Combat.Hits.Count; i++)
            {
                LoggedHit h = world.Combat.Hits[i];
                if (h.Source == me.Id && h.Tick == world.Tick) truth[(h.Tick, h.Target)] = (Math.Max(1, Quantize.ToWhole(h.Amount)), h.Killed);
            }
            if (random.NextDouble() < 0.1 && t > 0 && t < 5 * 1800 - 20) continue;
            Snapshot newest = history.Capture(world, TeamId.Team1, Wire);
            Assert.That(now.Update(history, newest.Tick, newest.Tick - 3), Is.True);
            units.Update(now);
            hits.Update(now, units, newest, me.Id);
            if (start == 0) start = (long)now.RenderTick;
            for (int i = 0; i < hits.PopCount; i++)
                if (hits.Pop(i).Age == 0f) shown.Add((hits.Pop(i).Target, hits.Pop(i).Amount, hits.Pop(i).Killed));
        }
        var expected = truth.Where(h => h.Key.Item1 > start && h.Key.Item1 <= (long)now.RenderTick).ToList();
        kills = expected.Count(h => h.Value.Killed);
        TestContext.Progress.WriteLine($"HITS {me.Archetype}: {expected.Count} hits, {shown.Count} shown, {kills} kills");
        Assert.That(shown.Count, Is.LessThanOrEqualTo(expected.Count));
        Assert.That(shown.Count, Is.GreaterThan(expected.Count * 0.98), "but for a target that died in the very tick it came into sight");
        Assert.That(shown.Except(expected.Select(h => (h.Key.Item2, h.Value.Amount, h.Value.Killed))), Is.Empty);
        Assert.That(expected.Count, Is.GreaterThan(100));
        Assert.That(kills, Is.GreaterThanOrEqualTo(3));
    }
}

internal static class UnitQueries
{
    public static Unit[] Where2(this UnitPool units, Func<Unit, bool> which)
    {
        var found = new List<Unit>();
        foreach (Unit u in units)
            if (which(u)) found.Add(u);
        return found.ToArray();
    }
}
