using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The second playtest: "polish, juice and awesome effects". What flies about when things happen (docs/BLUEPRINT.md §8).</summary>
public class MoteSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly EffectLooks Looks = new EffectLooks(Content, Wire);
    private const int Q = 0, W = 1, E = 2, R = 3;

    /// <summary>One Claimant with every ability, an enemy 5 m to the right, a Levy of the enemy's behind; drawn at any frame rate.</summary>
    private sealed class Rig
    {
        public static readonly Vec2 Home = new Vec2(110f, 64f);
        public readonly World World = new World(64, seed: 3);
        public readonly Unit Me, Foe;
        public readonly MoteScene Motes = new MoteScene(Looks);
        public readonly CastScene Casts = new CastScene(Looks);
        public readonly FieldScene Field = new FieldScene(Looks);
        public Vec2 Eye = Home;
        private readonly Match _match;
        private readonly SnapshotHistory _history = new SnapshotHistory();
        private readonly UnitScene _units = new UnitScene(new UnitLooks(Content, Wire));
        private readonly HitScene _hits = new HitScene();
        private readonly SnapshotInterpolator _now = new SnapshotInterpolator();
        private double _drawn;

        public Rig(string claimant = "claimant.vesper")
        {
            _match = new Match(World, new ISimSystem[]
            {
                new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem(),
                new HideSystem(), new OathSystem(), new VowSystem(), new TerrainSystem(), new DeathSystem(), new VisionSystem(),
            });
            Me = Spawn(claimant, TeamId.Team1, Home);
            Foe = Spawn("claimant.grael", TeamId.Team2, Home + new Vec2(5f, 0f));
            for (int i = 0; i < 6; i++) Step();
            _drawn = World.Tick - 3;
            Draw(0);
            Draw(1);
            Assert.That(Motes.Count, Is.Zero, "nothing has happened yet");
        }

        public Unit Spawn(string id, TeamId team, Vec2 at)
        {
            Unit u = ClaimantSetup.Spawn(World, Content.Claimants.Get(id), team, at);
            for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.RestoreFullResource();
            return u;
        }

        public Unit Thing(string archetype, TeamId team, Vec2 at)
        {
            Unit u = World.Units.Spawn(team, at, 0.5f);
            u.Archetype = archetype;
            if (archetype.StartsWith("levy")) u.Role = UnitRole.Expendable;
            u.Stats.SetBase(StatId.MaxHealth, 1000);
            u.RestoreFullHealth();
            return u;
        }

        private void Step()
        {
            _match.Step();
            _history.Capture(World, TeamId.Team1, Wire);
        }

        /// <summary>So many ticks on, in one frame.</summary>
        public void Draw(double ticks)
        {
            _drawn += ticks;
            while (World.Tick < _drawn + 3) Step();
            Assert.That(_now.Update(_history, (uint)World.Tick, _drawn), Is.True);
            Assert.That(_history.TryGet((uint)World.Tick, out Snapshot newest), Is.True);
            _units.Update(_now);
            Field.Update(_now, _units, newest);
            Casts.Update(_now, _units, newest);
            _hits.Update(_now, _units, newest, Me.Id);
            Motes.Update(_now, _units, Field, Casts, _hits, Eye);
        }

        public void Cast(int slot, Vec2 ground) => World.Commands.Enqueue(Command.Cast(Me.Id, slot, ground, UnitId.None));

        public List<SceneMote> All() => Enumerable.Range(0, Motes.Count).Select(i => Motes[i]).ToList();
        /// <summary>Those that came this frame.</summary>
        public List<SceneMote> Fresh() => All().Where(m => m.Age == 0f).ToList();

        /// <summary>Everything that comes over so many ticks.</summary>
        public List<SceneMote> Over(int ticks, double step = 1)
        {
            var all = new List<SceneMote>();
            for (double t = 0; t < ticks; t += step)
            {
                Draw(step);
                all.AddRange(Fresh());
            }
            return all;
        }
    }

    private static int Colour(string ability) => EffectLooks.ColourOf(ability);

    [Test]
    public void Every_ability_throws_what_its_caster_works_with()
    {
        for (int i = 0; i < Looks.Count; i++) Assert.That(MatterLook.Of(Looks[i].Ability, out _), Is.True, Looks[i].Ability);
        Assert.That(MatterLook.Of("nobody.knows", out Matter unknown), Is.False);
        Assert.That(unknown, Is.EqualTo(Matter.Light));
        Assert.That(MatterLook.Of("no_dot", out _), Is.False);
        foreach (Matter matter in Enum.GetValues(typeof(Matter)))
        {
            MatterLook look = MatterLook.Of(matter);
            Assert.That(look.Life, Is.InRange(0.3f, 1.5f), $"{matter}: seen, and soon gone");
            Assert.That(look.Size, Is.InRange(0.15f, 1.5f), $"{matter}: a thing of 0.1 m is a speck from where the camera hangs");
            Assert.That(look.Speed < 0f, Is.EqualTo(matter == Matter.Soot), "only a flame put out draws in");
        }
        Assert.That((Name("vesper.wick_bolt"), Name("vesper.snuff"), Name("brakka.collapse"), Name("quill.blot"), Name("quill.final_edict"), Name("kesh.knife_flurry")),
            Is.EqualTo((Matter.Ember, Matter.Soot, Matter.Stone, Matter.Ink, Matter.Ember, Matter.Iron)));
        static Matter Name(string ability) { MatterLook.Of(ability, out Matter m); return m; }
    }

    [Test]
    public void A_bolt_leaves_embers_along_its_way_and_breaks_where_it_strikes()
    {
        var rig = new Rig();
        rig.Cast(Q, rig.Foe.Position);
        int trail = 0;
        var broke = new List<SceneMote>();
        for (int frame = 0; frame < 60 && broke.Count == 0; frame++)
        {
            bool flew = rig.Field.ShotCount == 1;
            Vec2 last = flew ? rig.Field.Shot(0).Position : default;
            rig.Draw(0.5);
            if (rig.Field.ShotCount == 1)
            {
                foreach (SceneMote m in rig.Fresh().Where(m => m.Height > 0.9f && m.Height < 1.3f && m.Size < 0.5f && m.Position.X > Rig.Home.X + 1.5f))
                {
                    trail++;
                    Assert.That((m.Shape, m.Colour), Is.EqualTo((MoteShape.Spark, Colour("vesper.wick_bolt"))));
                    Assert.That(Math.Abs(m.Position.Y - Rig.Home.Y), Is.LessThan(0.5f), "along its way");
                    Assert.That(m.Position.X, Is.LessThan(rig.Field.Shot(0).Position.X + 0.5f), "behind it");
                }
            }
            else if (flew)
            {
                broke = rig.Fresh().Where(m => m.Colour == Colour("vesper.wick_bolt")).ToList();
                Assert.That(broke, Has.Count.EqualTo(19), "eighteen embers and a flash");
                Assert.That(broke.All(m => m.Position == last), Is.True);
                Assert.That(Vec2.Distance(last, rig.Foe.Position), Is.LessThan(1.2f));
                Assert.That(broke.Count(m => m.Size > 1.5f), Is.EqualTo(1));
            }
        }
        Assert.That(broke, Is.Not.Empty);
        Assert.That(trail, Is.GreaterThan(6));
        rig.Over(60);
        Assert.That(rig.Motes.Count, Is.Zero, "and in two seconds nothing is left");
    }

    [Test]
    public void Each_of_two_bolts_breaks_where_it_ends()
    {
        var rig = new Rig();
        Unit mate = rig.Spawn("claimant.vesper", TeamId.Team1, Rig.Home + new Vec2(0f, 6f));
        rig.Over(6);
        rig.Cast(Q, rig.Foe.Position);
        rig.World.Commands.Enqueue(Command.Cast(mate.Id, Q, mate.Position + new Vec2(-9f, 0f), UnitId.None));
        int shots = 0;
        var broke = new List<(int Left, int Motes, float X)>();
        for (int i = 0; i < 60; i++)
        {
            rig.Draw(0.5);
            if (rig.Field.ShotCount < shots)
            {
                SceneMote flash = rig.Fresh().Single(m => m.Size == 1.8f);
                broke.Add((rig.Field.ShotCount, rig.Fresh().Count(m => m.Position == flash.Position), flash.Position.X));
            }
            shots = rig.Field.ShotCount;
        }
        Assert.That(broke.Select(b => (b.Left, b.Motes)), Is.EqualTo(new[] { (1, 19), (0, 19) }));
        Assert.That(broke[0].X, Is.GreaterThan(Rig.Home.X + 3f), "the one that struck");
        Assert.That(broke[1].X, Is.LessThan(Rig.Home.X - 7f), "the one that ran out");
    }

    [Test]
    public void A_cast_gathers_from_its_edge_and_bursts_once()
    {
        var rig = new Rig("claimant.quill");
        Vec2 at = Rig.Home + new Vec2(0f, 7f);
        rig.Cast(R, at);
        int gathered = 0, bursts = 0;
        float radius = 0f;
        for (int frame = 0; frame < 90; frame++)
        {
            rig.Draw(0.5);
            var mine = rig.Fresh().Where(m => m.Colour == Colour("quill.final_edict")).ToList();
            if (rig.Casts.Count == 0) { Assert.That(mine, Is.Empty); continue; }
            radius = rig.Casts[0].Radius;
            if (rig.Casts[0].Age < 0f)
                foreach (SceneMote m in mine)
                {
                    gathered++;
                    Assert.That(Vec2.Distance(m.Position, at), Is.EqualTo(radius).Within(0.05f), "from the edge");
                    Vec2 left = at - m.Position;
                    Assert.That(left.X * m.Speed.X + left.Y * m.Speed.Y, Is.GreaterThan(0f), "inwards");
                    Assert.That(m.Speed.Length * m.Life, Is.LessThan(radius), "and not past the middle");
                }
            else if (mine.Count > 0)
            {
                bursts++;
                Assert.That(mine, Has.Count.EqualTo(Math.Min(MoteScene.MostInABurst, 10 + (int)(1.3f * radius * radius)) + 1));
                Assert.That(mine.Max(m => Vec2.Distance(m.Position, at)), Is.LessThan(radius), "all inside what it hits");
                Assert.That(mine.Where(m => m.Size < 1f).All(m => Outwards(m, at)), Is.True);
            }
        }
        Assert.That(bursts, Is.EqualTo(1));
        Assert.That(gathered, Is.GreaterThan(5));
    }

    private static bool Outwards(SceneMote m, Vec2 middle)
    {
        Vec2 way = m.Position - middle;
        return way.X * m.Speed.X + way.Y * m.Speed.Y > 0f;
    }

    [Test]
    public void Vespers_dark_draws_in_and_goes_on_while_it_lies()
    {
        var rig = new Rig();
        Vec2 at = Rig.Home + new Vec2(-6f, 0f);
        rig.Cast(E, at);
        List<SceneMote> soot = new List<SceneMote>(), light = new List<SceneMote>();
        for (int i = 0; i < 90; i++)
        {
            rig.Draw(1);
            if (rig.Field.AreaCount == 0) continue;
            soot.AddRange(rig.Fresh().Where(m => m.Shape == MoteShape.Smoke));
            light.AddRange(rig.Fresh().Where(m => m.Colour == MoteScene.Candle));
        }
        Assert.That(soot.Count, Is.GreaterThan(50));
        Assert.That(soot.All(m => !Outwards(m, at)), Is.True);
        Assert.That(soot.All(m => Vec2.Distance(m.Position, at) <= 3.5f), Is.True);
        Assert.That(light.Count, Is.GreaterThan(20), "and what goes in is the light");
        Assert.That(light.All(m => !Outwards(m, at) && m.Speed.Length * m.Life < 3.5f), Is.True);
    }

    [Test]
    public void Where_a_flame_is_put_out_the_light_goes_in_at_once_and_all_the_while()
    {
        var rig = new Rig();
        rig.Cast(E, Rig.Home + new Vec2(-6f, 0f));
        int bursts = 0, after = 0, frames = 0;
        for (int i = 0; i < 60; i++)
        {
            rig.Draw(1);
            if (rig.Casts.Count == 0 || rig.Casts[0].Age < 0f) continue;
            int light = rig.Fresh().Count(m => m.Colour == MoteScene.Candle);
            List<SceneMote> smoke = rig.Fresh().Where(m => m.Shape == MoteShape.Smoke).ToList();
            if (light >= 8 + (int)(4f * rig.Casts[0].Radius))
            {
                bursts++;
                Assert.That(smoke.Count(m => m.Colour == MoteScene.Smoulder), Is.EqualTo(smoke.Count / 2).Within(2), "black on dark ground is not seen: every other wisp is paler");
                Assert.That(smoke.Count(m => m.Colour == Colour("vesper.snuff")), Is.EqualTo(smoke.Count / 2).Within(2));
            }
            else
            {
                after += light;
                frames++;
            }
        }
        Assert.That(bursts, Is.EqualTo(1));
        Assert.That(after, Is.GreaterThan(frames / 4), "and as long as it lies");
    }

    [Test]
    public void No_light_gathers_for_a_blow_out_of_the_dark()
    {
        var rig = new Rig("claimant.kesh");
        Unit near = rig.Spawn("claimant.grael", TeamId.Team2, Rig.Home + new Vec2(1.6f, 0f));
        rig.Over(6);
        rig.World.Commands.Enqueue(Command.Cast(rig.Me.Id, R, near.Position, near.Id));
        int gathered = 0;
        for (int i = 0; i < 60; i++)
        {
            rig.Draw(0.5);
            if (rig.Casts.Count == 0 || rig.Casts[0].Age >= 0f) continue;
            gathered += rig.Fresh().Count;
            Assert.That(rig.Fresh().All(m => m.Shape == MoteShape.Smoke), Is.True);
        }
        Assert.That(gathered, Is.GreaterThan(2));
    }

    [Test]
    public void As_much_flies_about_at_any_frame_rate()
    {
        int At(double step)
        {
            var rig = new Rig("claimant.sorrel");
            rig.Cast(R, Rig.Home);
            rig.Over(30, step);
            Assert.That(rig.Field.AreaCount, Is.EqualTo(1));
            List<SceneMote> all = rig.Over(60, step);
            int count = all.Count;
            Assert.That(all.All(m => m.Shape == MoteShape.Spark), Is.True, "what helps is light, and no petals");
            Assert.That(all.Any(m => m.Colour == MoteScene.Candle), Is.False, "only the dark takes light in");
            Assert.That(rig.Field.AreaCount, Is.EqualTo(1));
            return count;
        }
        int slow = At(1), fast = At(0.2);
        Assert.That(slow, Is.GreaterThan(20));
        Assert.That(fast, Is.EqualTo(slow).Within(0.3f * slow));
    }

    [TestCase("levy.footman", 0xE8DCC0, MoteShape.Shard)]
    [TestCase("monster.wolf", 0xD8CFB8, MoteShape.Shard)]
    [TestCase("bulwark.tier1", 0xA39A86, MoteShape.Shard)]
    [TestCase("claimant", 0xFFF1D0, MoteShape.Spark)]
    public void A_blow_knocks_off_what_a_body_is_made_of(string what, int colour, MoteShape shape)
    {
        var rig = new Rig();
        Unit hit = what == "claimant" ? rig.Foe : rig.Thing(what, TeamId.Team2, Rig.Home + new Vec2(2f, 2f));
        rig.Over(6);
        rig.World.Combat.Deal(rig.Foe, hit, DamageType.True, 0.02f * hit.Stats.Get(StatId.MaxHealth));
        int light = Chips();
        rig.World.Combat.Deal(rig.Foe, hit, DamageType.True, 0.5f * hit.Stats.Get(StatId.MaxHealth));
        int heavy = Chips();
        Assert.That(light, Is.InRange(2, 3));
        Assert.That(heavy, Is.GreaterThan(light));
        Assert.That(heavy, Is.LessThanOrEqualTo(14));

        int Chips()
        {
            List<SceneMote> all = rig.Over(6);
            Assert.That(all.Where(m => m.Size < 0.5f).All(m => (m.Colour, m.Shape) == (colour, shape)), Is.True);
            Assert.That(all.All(m => Vec2.Distance(m.Position, hit.Position) < Math.Max(hit.Radius, 1.5f) && m.Height > 0.2f), Is.True, "off its body");
            return all.Count;
        }
    }

    [Test]
    public void A_wall_that_falls_goes_to_rubble_and_dust()
    {
        var rig = new Rig();
        Unit wall = rig.Thing("bulwark.tier1", TeamId.Team2, Rig.Home + new Vec2(3f, 3f));
        rig.Over(6);
        rig.World.Combat.Deal(rig.Foe, wall, DamageType.True, 1e6f);
        List<SceneMote> all = rig.Over(8);
        Assert.That(all.Count(m => m.Colour == MoteScene.Rubble), Is.EqualTo(48));
        Assert.That(all.Count(m => m.Colour == MoteScene.Dust && m.Shape == MoteShape.Smoke), Is.EqualTo(14));
    }

    /// <summary>It lies nowhere, as she would: what was a likeness comes down in scraps of canvas and paint.</summary>
    [Test]
    public void A_broken_likeness_comes_apart_in_scraps()
    {
        var rig = new Rig("claimant.sidony");
        rig.Cast(Q, Rig.Home);
        rig.Over(20);
        Unit one = rig.Me.BodyAt(1)!;
        Assert.That(one.IsAway, Is.False);
        Vec2 at = one.Position;
        rig.World.Combat.Deal(null, one, DamageType.True, 1e6f);
        List<SceneMote> all = rig.Over(6);
        Assert.That((all.Count(m => m.Colour == MoteScene.Canvas), all.Count(m => m.Colour == MoteScene.Paint), all.Count(m => m.Colour == MoteScene.Dust), all.Count(m => m.Colour == MoteScene.Smoulder)), Is.EqualTo((22, 12, 4, 0)));
        Assert.That(all.Where(m => m.Colour == MoteScene.Canvas).All(m => Vec2.Distance(m.Position, at) < 1f), Is.True);
        Assert.That(rig.Over(6), Is.Empty, "once");
    }

    [Test]
    public void The_fallen_the_raised_and_the_mended()
    {
        var rig = new Rig();
        rig.World.Combat.Deal(rig.Me, rig.Foe, DamageType.True, 200f);
        rig.Over(40);
        rig.World.Combat.Heal(null, rig.Foe, rig.Foe.Stats.Get(StatId.MaxHealth) * 0.02f);
        Assert.That(rig.Over(6).Count(m => m.Colour == MoteScene.Mending), Is.Zero, "a trickle is not shown");
        rig.World.Combat.Heal(null, rig.Foe, 100f);
        Assert.That(rig.Over(6).Count(m => m.Colour == MoteScene.Mending), Is.EqualTo(9));

        rig.Me.Stats.Level = 2;
        rig.Me.RestoreFullHealth();
        List<SceneMote> raised = rig.Over(6);
        Assert.That(raised.Count(m => m.Colour == MoteScene.Candle), Is.EqualTo(29), "a ring of light, and a flash");
        Assert.That(raised.Count(m => m.Colour == MoteScene.Mending), Is.Zero, "the health of a new level is no healing");
        Assert.That(raised.All(m => Vec2.Distance(m.Position, rig.Me.Position) < 1.2f && m.Climb >= 0f), Is.True);

        rig.World.Combat.Deal(rig.Foe, rig.Me, DamageType.True, 1e6f);
        List<SceneMote> fallen = rig.Over(6);
        Assert.That(fallen.Count(m => m.Colour == MoteScene.Smoulder), Is.EqualTo(6));
        Assert.That(fallen.Count(m => m.Colour == EffectLooks.AttackColour), Is.EqualTo(16 + 18));
        Assert.That(rig.Over(10), Is.Empty, "once");
        while (rig.World.Tick + 3 < rig.Me.RespawnAtTick) rig.Draw(1);
        Assert.That(rig.Over(6).Count(m => m.Colour == MoteScene.Candle), Is.EqualTo(29), "back from the dead");
    }

    [Test]
    public void What_the_player_kills_pays_in_candle_sparks()
    {
        var rig = new Rig();
        Unit levy = rig.Thing("levy.footman", TeamId.Team2, Rig.Home + new Vec2(2f, 2f));
        Unit other = rig.Thing("levy.footman", TeamId.Team2, Rig.Home + new Vec2(-2f, 2f));
        levy.GoldBounty = other.GoldBounty = 21;
        Assert.That(rig.Over(6), Is.Empty, "that they are there is nothing that happens");
        rig.World.Combat.Deal(rig.Foe, other, DamageType.True, 5000f);
        Assert.That(rig.Over(8, 0.5).Count(m => m.Colour == MoteScene.Candle), Is.Zero, "not the player's");
        rig.World.Combat.Deal(rig.Me, levy, DamageType.True, 5000f);
        int sparks = 0;
        for (int i = 0; i < 8; i++)
        {
            rig.Draw(1);
            sparks += rig.Fresh().Count(m => m.Colour == MoteScene.Candle);
            int there = rig.Motes.Count;
            rig.Draw(0);
            Assert.That(rig.Motes.Count, Is.EqualTo(there), "a frame in which no time passes shows the same blows again");
        }
        Assert.That(sparks, Is.EqualTo(7));
        rig.Over(60);
        Unit lost = rig.Thing("levy.footman", TeamId.Team2, Rig.Home + new Vec2(2f, 2f));
        rig.Over(6);
        rig.World.Units.Despawn(lost.Id);
        Assert.That(rig.Over(8), Is.Empty, "one only lost from sight has not fallen");
    }

    [Test]
    public void What_is_thrown_falls_to_the_ground_and_lies()
    {
        var rig = new Rig("claimant.brakka");
        rig.Cast(R, Rig.Home + new Vec2(0f, 4f));
        int lying = 0, thrown = 0;
        for (int i = 0; i < 90; i++)
        {
            rig.Draw(1);
            foreach (SceneMote m in rig.All())
            {
                Assert.That(m.Height, Is.GreaterThanOrEqualTo(0f));
                Assert.That(m.Age, Is.LessThan(m.Life));
                if (m.Shape != MoteShape.Shard) continue;
                thrown++;
                if (m.Height == 0f) lying++;
            }
        }
        Assert.That(thrown, Is.GreaterThan(100));
        Assert.That(lying, Is.GreaterThan(10));
    }

    [Test]
    public void Nothing_moves_while_time_stands_and_a_long_pause_clears_the_air()
    {
        var rig = new Rig();
        rig.Cast(W, Rig.Home + new Vec2(3f, 0f));
        rig.Over(20);
        List<SceneMote> before = rig.All();
        Assert.That(before, Is.Not.Empty);
        rig.Draw(0);
        Assert.That(rig.All(), Is.EqualTo(before));
        rig.Draw(0);
        Assert.That(rig.All(), Is.EqualTo(before));
        rig.World.Combat.Deal(rig.Me, rig.Foe, DamageType.True, 200f);
        rig.Draw(20);
        Assert.That(rig.Motes.Count, Is.Zero, "nor is what happened meanwhile made up for");
        rig.Over(300);
        rig.Cast(Q, rig.Foe.Position);
        for (int i = 0; i < 30 && rig.Field.ShotCount == 0; i++) rig.Draw(1);
        Assert.That(rig.Field.ShotCount, Is.EqualTo(1));
        rig.Draw(20);
        Assert.That((rig.Field.ShotCount, rig.Motes.Count), Is.EqualTo((0, 0)), "nor a bolt that ended in it");
    }

    [Test]
    public void Far_from_where_the_camera_looks_nothing_is_thrown_about()
    {
        var rig = new Rig { Eye = Rig.Home + new Vec2(MoteScene.FarthestMetres + 12f, 0f) };
        rig.Cast(Q, rig.Foe.Position);
        bool flew = false;
        for (int i = 0; i < 30; i++)
        {
            Assert.That(rig.Over(1), Is.Empty);
            flew |= rig.Field.ShotCount > 0;
        }
        Assert.That(flew, Is.True);
        rig.Cast(R, rig.Me.Position);
        rig.World.Combat.Deal(rig.Me, rig.Foe, DamageType.True, 1e6f);
        Assert.That(rig.Over(90), Is.Empty);
    }

    [Test]
    public void The_air_is_never_fuller_than_it_may_be_and_nothing_is_allocated()
    {
        var rig = new Rig();
        for (int i = 0; i < 40; i++) rig.Thing("bulwark.tier1", TeamId.Team2, Rig.Home + new Vec2(-10f + 0.5f * i, 6f));
        rig.Over(8);
        foreach (Unit u in rig.World.Units) if (u.Archetype == "bulwark.tier1") rig.World.Combat.Deal(null, u, DamageType.True, 1e6f);
        rig.Over(5);
        Assert.That(rig.Motes.Count, Is.EqualTo(MoteScene.MaxMotes));
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = rig.Motes[rig.Motes.Count]; });
    }

    [Test]
    public void It_allocates_nothing()
    {
        var rig = new Rig();
        rig.Cast(R, rig.Me.Position);
        rig.Over(30);
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var now = new SnapshotInterpolator();
        var history = new SnapshotHistory();
        for (int i = 0; i < 40; i++)
        {
            rig.World.Combat.Deal(rig.Me, rig.Foe, DamageType.True, 5f);
            rig.Draw(1);
            history.Capture(rig.World, TeamId.Team1, Wire);
        }
        var motes = new MoteScene(Looks);
        var hits = new HitScene();
        uint latest = (uint)rig.World.Tick;
        void Frame(double at)
        {
            now.Update(history, latest, at);
            history.TryGet(latest, out Snapshot newest);
            units.Update(now);
            rig.Field.Update(now, units, newest);
            rig.Casts.Update(now, units, newest);
            hits.Update(now, units, newest, rig.Me.Id);
            motes.Update(now, units, rig.Field, rig.Casts, hits, Rig.Home);
        }
        for (int i = 0; i < 40; i++) Frame(latest - 25 + 0.2 * i);
        Assert.That(motes.Count, Is.GreaterThan(20));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 40; i < 90; i++) Frame(latest - 25 + 0.2 * i);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
