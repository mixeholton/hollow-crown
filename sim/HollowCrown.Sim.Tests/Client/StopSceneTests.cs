using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M7: the held breath as an ultimate hits (docs/BLUEPRINT.md §8), seen by both sides and misleading nobody.</summary>
public class StopSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly EffectLooks Looks = new EffectLooks(Content, Wire);
    private const int Ultimate = 3;

    /// <summary>Somebody with every ability, a foe beside them, a Levy of the foe's and another foe far off.</summary>
    private sealed class Rig
    {
        public static readonly Vec2 Home = new Vec2(110f, 64f);
        public readonly World World = new World(64, seed: 3);
        public readonly Unit Me, Mate, Foe, Levy, Far;
        public readonly UnitScene Units = new UnitScene(new UnitLooks(Content, Wire));
        public readonly HitScene Hits = new HitScene();
        public readonly StopScene Stops = new StopScene(Looks);
        public Action? Blow;
        private readonly SnapshotHistory _mine = new SnapshotHistory(), _theirs = new SnapshotHistory();
        private readonly SnapshotInterpolator _now = new SnapshotInterpolator();
        private readonly Match _match;

        public Rig(string claimant, float apart = 1.6f)
        {
            _match = new Match(World, new ISimSystem[]
            {
                new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem(), new Blows(this), new DeathSystem(), new VisionSystem(),
            });
            Me = Spawn(claimant, TeamId.Team1, 0f);
            Foe = Spawn("claimant.grael", TeamId.Team2, apart);
            Mate = Spawn("claimant.quill", TeamId.Team1, -1.6f);
            Far = Spawn("claimant.brakka", TeamId.Team2, 15f);
            Levy = World.Units.Spawn(TeamId.Team2, Home + new Vec2(1f, 1f), 0.4f);
            Levy.Archetype = "levy.footman";
            Levy.Stats.SetBase(StatId.MaxHealth, 4000);
            Levy.RestoreFullHealth();
            Step(6);
        }

        private Unit Spawn(string id, TeamId team, float east)
        {
            Unit u = ClaimantSetup.Spawn(World, Content.Claimants.Get(id), team, Home + new Vec2(east, 0f));
            for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.Stats.SetBase(StatId.MaxHealth, 9000);
            u.RestoreFullResource();
            u.RestoreFullHealth();
            return u;
        }

        public void Step(int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                _match.Step();
                _mine.Capture(World, TeamId.Team1, Wire);
                _theirs.Capture(World, TeamId.Team2, Wire);
            }
        }

        public void Cast(int slot, Vec2? at = null) => World.Commands.Enqueue(Command.Cast(Me.Id, slot, at ?? Foe.Position, Foe.Id));

        public void Draw(double at, bool mine = true)
        {
            SnapshotHistory seen = mine ? _mine : _theirs;
            Assert.That(_now.Update(seen, (uint)World.Tick, at), Is.True);
            Assert.That(seen.TryGet((uint)World.Tick, out Snapshot newest), Is.True);
            Units.Update(_now);
            Hits.Update(_now, Units, newest, mine ? Me.Id : Foe.Id);
            Stops.Update(_now, Units, newest, Hits);
            _drawn = newest;
        }

        /// <summary>When the player's ultimate goes off, as the newest snapshot tells it; −1 before it is cast.</summary>
        public long OffAt()
        {
            for (int i = 0; _drawn != null && i < _drawn.CastCount; i++)
                if (_drawn.Cast(i).Source == Me.Id) return _drawn.Cast(i).Tick + _drawn.Cast(i).Windup;
            return -1;
        }

        /// <summary>Somebody else hurts them, every tick.</summary>
        public void Bleed(params Unit[] units) => Blow = () => { foreach (Unit u in units) World.Combat.Deal(null, u, DamageType.True, 5f); };

        private Snapshot? _drawn;
        /// <summary>The stops alone, of the same frame again.</summary>
        public void Again() => Stops.Update(_now, Units, _drawn, Hits);

        /// <summary>Casts, then steps and draws four frames a tick; what each frame says.</summary>
        public List<(float Me, float Foe, float Levy, float Far, float Shiver, float MyShiver)> Play(int slot, int ticks, bool mine = true)
        {
            var all = new List<(float, float, float, float, float, float)>();
            Cast(slot);
            for (int t = 0; t < ticks; t++)
            {
                Step();
                for (int f = 0; f < 4; f++)
                {
                    Draw(World.Tick - 1 + f * 0.25, mine);
                    all.Add((Stops.Behind(Me.Id), Stops.Behind(Foe.Id), Stops.Behind(Levy.Id), Stops.Behind(Far.Id), Stops.Shiver(Foe.Id), Stops.Shiver(Me.Id)));
                }
            }
            return all;
        }

        private sealed class Blows : ISimSystem
        {
            private readonly Rig _rig;
            public Blows(Rig rig) => _rig = rig;
            public string Name => "Blows";
            public SimPhase Phase => SimPhase.Combat;
            public void Tick(World world) => _rig.Blow?.Invoke();
        }
    }

    private const float Frame = 0.25f * (float)SimInfo.SecondsPerTick;

    [Test]
    public void As_an_ultimate_hits_both_stop_for_a_moment_and_make_up_for_it([Values] bool mine)
    {
        var seen = new Rig("claimant.vesper").Play(Ultimate, 40, mine);
        Assert.That(seen.Max(s => s.Foe), Is.EqualTo(StopScene.HoldSeconds).Within(Frame));
        Assert.That(seen.Max(s => s.Me), Is.EqualTo(StopScene.HoldSeconds).Within(Frame));
        Assert.That(seen.Count(s => s.Foe > 0f) * Frame, Is.EqualTo(StopScene.HoldSeconds + StopScene.CatchUpSeconds).Within(2 * Frame), "once");
        for (int i = 1; i < seen.Count; i++)
            Assert.That(seen[i].Foe - seen[i - 1].Foe, Is.LessThan(Frame + 1e-4f), "what is seen never goes back");
        Assert.That(seen[^1], Is.EqualTo((0f, 0f, 0f, 0f, 0f, 0f)));
        Assert.That(seen.Max(s => Math.Abs(s.Shiver)), Is.InRange(0.3f * StopScene.ShiverMetres, StopScene.ShiverMetres));
        Assert.That((seen.Min(s => s.Shiver) < 0f, seen.Max(s => s.Shiver) > 0f), Is.EqualTo((true, true)), "to and fro");
        Assert.That(seen.Max(s => Math.Abs(s.MyShiver)), Is.Zero, "only who was struck");
        Assert.That((seen.Max(s => s.Levy), seen.Max(s => s.Far)), Is.EqualTo((0f, 0f)), "a Levy does not, nor who was not hit");
    }

    [Test]
    public void No_other_ability_stops_anyone_nor_an_ultimate_that_hits_nobody()
    {
        Assert.That(new Rig("claimant.vesper").Play(0, 40).Max(s => Math.Max(s.Me, s.Foe)), Is.Zero);
        Assert.That(new Rig("claimant.vesper", apart: 12f).Play(Ultimate, 40).Max(s => Math.Max(s.Me, s.Foe)), Is.Zero);
    }

    [Test]
    public void Who_is_hurt_elsewhere_or_later_is_not_stopped_by_it()
    {
        var rig = new Rig("claimant.vesper");
        rig.Blow = () => rig.World.Combat.Deal(null, rig.Far, DamageType.True, 5f);
        var seen = rig.Play(Ultimate, 40);
        Assert.That((seen.Max(s => s.Far), seen.Max(s => s.Foe) > 0f), Is.EqualTo((0f, true)), "hurt all the time, and out of its reach");
        rig = new Rig("claimant.vesper", apart: 12f);
        long until = 0;
        rig.Blow = () => { if (rig.World.Tick > until && until > 0) rig.World.Combat.Deal(null, rig.Foe, DamageType.True, 5f); };
        rig.Cast(Ultimate);
        while (rig.OffAt() < 0 || rig.World.Tick < rig.OffAt() + 3)
        {
            rig.Step();
            rig.Draw(rig.World.Tick);
        }
        rig.Foe.Position = Rig.Home + new Vec2(2f, 0f);
        until = rig.World.Tick;
        float most = 0f;
        for (int i = 0; i < 12; i++)
        {
            rig.Step();
            rig.Draw(rig.World.Tick);
            most = Math.Max(most, rig.Stops.Behind(rig.Foe.Id));
        }
        Assert.That(most, Is.Zero, "it went off before that");
    }

    [Test]
    public void Nobody_is_stopped_before_it_goes_off_nor_twice_nor_on_its_own_side()
    {
        var rig = new Rig("claimant.bram"); // winds up for 0.4 s
        rig.Bleed(rig.Foe, rig.Mate);
        var behind = new List<(double At, float Foe, float Mate)>();
        rig.Cast(Ultimate);
        long off = -1;
        for (int i = 0; i < 40; i++)
        {
            rig.Step();
            for (int f = 0; f < 4; f++)
            {
                double at = rig.World.Tick - 1 + f * 0.25;
                rig.Draw(at);
                off = Math.Max(off, rig.OffAt());
                behind.Add((at, rig.Stops.Behind(rig.Foe.Id), rig.Stops.Behind(rig.Mate.Id)));
            }
        }
        Assert.That(off, Is.GreaterThan(12));
        Assert.That(behind.First(b => b.Foe > 0f).At, Is.InRange(off, off + 1.5));
        Assert.That(behind.Count(b => b.Foe > 0f) * Frame, Is.EqualTo(StopScene.HoldSeconds + StopScene.CatchUpSeconds).Within(2 * Frame), "hurt every tick, stopped once");
        Assert.That(behind.Max(b => b.Mate), Is.Zero, "one's own side, hurt beside it");
    }

    [Test]
    public void Whom_it_does_not_hurt_goes_on()
    {
        var rig = new Rig("claimant.vesper");
        rig.Blow = () => rig.Foe.RestoreFullHealth(); // before anybody sees it
        Assert.That(rig.Play(Ultimate, 30).Max(s => Math.Max(s.Me, s.Foe)), Is.Zero);
        rig = new Rig("claimant.brakka", apart: 7f);
        rig.Bleed(rig.Foe);
        rig.Cast(Ultimate, Rig.Home + new Vec2(1f, 0f)); // 3.5 m about that
        float most = 0f;
        long off = -1;
        for (int i = 0; i < 30; i++)
        {
            rig.Step();
            rig.Draw(rig.World.Tick);
            (most, off) = (Math.Max(most, rig.Stops.Behind(rig.Foe.Id)), Math.Max(off, rig.OffAt()));
        }
        Assert.That((off > 0, most), Is.EqualTo((true, 0f)), "outside its circle");
    }

    [Test]
    public void One_meant_for_somebody_stops_that_one_wherever_he_went_and_nobody_beside_him()
    {
        var rig = new Rig("claimant.mordaunt");
        rig.Far.Position = rig.Foe.Position + new Vec2(0f, 1.5f);
        rig.Bleed(rig.Far);
        rig.Cast(Ultimate);
        float foe = 0f, beside = 0f;
        for (int i = 0; i < 40; i++)
        {
            rig.Step();
            rig.Foe.Position += new Vec2(0.03f, 0f); // while it winds up
            rig.Draw(rig.World.Tick - 0.5); // between two places, neither of which is where it fell
            foe = Math.Max(foe, rig.Stops.Behind(rig.Foe.Id));
            beside = Math.Max(beside, rig.Stops.Behind(rig.Far.Id));
        }
        Assert.That((foe > 0f, beside), Is.EqualTo((true, 0f)));
    }

    [Test]
    public void One_sent_away_from_its_caster_stops_whom_it_meets_first()
    {
        var rig = new Rig("claimant.osmund");
        rig.Cast(Ultimate, Rig.Home + new Vec2(14f, 0f));
        float foe = 0f;
        for (int i = 0; i < 40; i++)
        {
            rig.Step();
            rig.Draw(rig.World.Tick);
            foe = Math.Max(foe, rig.Stops.Behind(rig.Foe.Id));
        }
        Assert.That(foe, Is.GreaterThan(0f));
    }

    [Test]
    public void The_shiver_dies_away_and_the_clock_set_back_ends_all()
    {
        var rig = new Rig("claimant.vesper");
        var shiver = rig.Play(Ultimate, 12).Select(s => Math.Abs(s.Shiver)).SkipWhile(s => s == 0f).TakeWhile(s => s > 0f).ToArray();
        int half = shiver.Length / 2;
        Assert.That(shiver.Skip(half).Max(), Is.LessThan(0.6f * shiver.Take(half).Max()), string.Join(" ", shiver));
        rig = new Rig("claimant.vesper");
        rig.Draw(rig.World.Tick);
        rig.Cast(Ultimate);
        while (rig.Stops.Behind(rig.Foe.Id) <= 0f)
        {
            rig.Step();
            rig.Draw(rig.World.Tick);
            Assert.That(rig.World.Tick, Is.LessThan(100));
        }
        rig.Draw(rig.OffAt() - 2);
        Assert.That((rig.Stops.Behind(rig.Foe.Id), rig.Stops.Shiver(rig.Foe.Id)), Is.EqualTo((0f, 0f)));
    }

    [Test]
    public void A_wind_up_is_never_held_and_nothing_goes_back_before_its_blow()
    {
        var rig = new Rig("claimant.vesper");
        rig.Draw(rig.World.Tick);
        rig.Cast(Ultimate);
        while (rig.Stops.Behind(rig.Foe.Id) < 0.05f)
        {
            rig.Step();
            rig.Draw(rig.World.Tick);
            Assert.That(rig.World.Tick, Is.LessThan(100));
        }
        float behind = rig.Stops.Behind(rig.Foe.Id);
        var u = new SceneUnit { Id = rig.Foe.Id, Act = ActKind.Attack, ActWindup = 0.3f, ActAge = 0.2f };
        Assert.That(rig.Stops.Held(in u).ActAge, Is.EqualTo(0.2f), "still winding up: its blow falls when it falls");
        u.ActAge = 0.31f;
        Assert.That(rig.Stops.Held(in u).ActAge, Is.EqualTo(0.3f));
        u.ActAge = 0.9f;
        Assert.That(rig.Stops.Held(in u).ActAge, Is.EqualTo(0.9f - behind).Within(1e-5f));
        u.Id = rig.Far.Id;
        Assert.That(rig.Stops.Held(in u).ActAge, Is.EqualTo(0.9f));
        Assert.That((rig.Stops.Behind(UnitId.None), rig.Stops.Shiver(UnitId.None)), Is.EqualTo((0f, 0f)));
        rig.Stops.Reset();
        Assert.That(rig.Stops.Behind(rig.Foe.Id), Is.Zero);
    }

    /// <summary>What the match itself does to an enemy beside the caster, in the tick it goes off and the two after.</summary>
    private static bool HurtsAsItGoesOff(string claimant)
    {
        var rig = new Rig(claimant);
        rig.Cast(Ultimate);
        long off = -1;
        for (int i = 0; i < 45; i++)
        {
            float before = rig.Foe.Health;
            rig.Step();
            rig.Draw(rig.World.Tick);
            off = Math.Max(off, rig.OffAt());
            if (rig.Foe.Health < before) return off >= 0 && rig.World.Tick <= off + StopScene.SoonTicks;
        }
        return false;
    }

    /// <summary>With an enemy beside them, those whose ultimate hurts at once stop; the rest have one that helps, waits, or flies.</summary>
    [Test]
    public void Every_ultimate_that_hurts_at_once_is_felt_and_no_other_even_if_somebody_else_hurts_them()
    {
        var felt = new List<string>();
        for (int i = 0; i < Content.Claimants.Count; i++)
        {
            string id = Content.Claimants[i].Id;
            bool alone = new Rig(id).Play(Ultimate, 45).Max(s => s.Foe) > 0f;
            Assert.That(HurtsAsItGoesOff(id), Is.EqualTo(alone), id);
            var rig = new Rig(id);
            rig.Bleed(rig.Foe);
            Assert.That(rig.Play(Ultimate, 45).Max(s => s.Foe) > 0f, Is.EqualTo(alone), id);
            Assert.That(Looks[Wire.AbilityIndex(Content.Claimants[i].Abilities[Ultimate].Id)].HurtsAtOnce, Is.EqualTo(alone), id);
            if (alone) felt.Add(id[9..]);
        }
        TestContext.Out.WriteLine($"{felt.Count} felt: {string.Join(", ", felt)}");
        Assert.That(felt, Has.Count.GreaterThanOrEqualTo(25));
        Assert.That(felt, Does.Contain("vesper").And.Contain("brakka").And.Contain("mordaunt").And.Not.Contain("grael").And.Not.Contain("wren"));
    }

    [Test]
    public void Nothing_is_allocated()
    {
        var rig = new Rig("claimant.vesper");
        rig.Play(Ultimate, 12);
        float behind = rig.Stops.Behind(rig.Foe.Id);
        rig.Again();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) rig.Again();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That(rig.Stops.Behind(rig.Foe.Id), Is.EqualTo(behind), "while no time passes, all stands");
    }
}
