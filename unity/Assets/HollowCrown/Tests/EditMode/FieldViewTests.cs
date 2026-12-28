using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>Missiles and circles on the ground (M7): one object for each, where the scene has it, as large, in its side's colour.</summary>
    public class FieldViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GreyboxMaterials _materials = null!;
        private GameObject _root = null!;
        private FieldView _view = null!;
        private World _world = null!;
        private Match _match = null!;
        private Unit _mine = null!, _theirs = null!;
        private SnapshotHistory _history = null!;
        private WireContent _wire = null!;
        private FieldScene _scene = null!;
        private UnitScene _units = null!;
        private readonly SnapshotInterpolator _interpolator = new SnapshotInterpolator();

        [SetUp]
        public void Build()
        {
            _materials = GreyboxMaterials.CreateDefault();
            _root = new GameObject("Root");
            _view = new FieldView(_root.transform, _materials.SeenBy(TeamId.Team2));
            _world = new World(8, seed: 1);
            _match = new Match(_world, new ISimSystem[] { new ProjectileSystem(), new AreaSystem() });
            _mine = Spawn(TeamId.Team2, new Vec2(10f, 10f));
            _theirs = Spawn(TeamId.Team1, new Vec2(17f, 10f));
            _history = new SnapshotHistory();
            _wire = new WireContent(Content);
            _scene = new FieldScene(new EffectLooks(Content, _wire));
            _units = new UnitScene(new UnitLooks(Content, _wire));
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private Unit Spawn(TeamId team, Vec2 at)
        {
            Unit u = _world.Units.Spawn(team, at, 0.5f);
            u.Stats.SetBase(StatId.MaxHealth, 1000f);
            u.RestoreFullHealth();
            return u;
        }

        private void Cast(string ability, Unit caster, Vec2 at)
        {
            foreach (IEffect effect in Content.Abilities.Get(ability).Effects) effect.Apply(new EffectContext(_world, caster, 1, at, caster));
        }

        /// <summary>Ticks of Team 2's snapshots, and the frame half a tick before the last.</summary>
        private void Play(int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                _match.Step();
                _history.Capture(_world, TeamId.Team2, _wire);
            }
            Assert.That(_interpolator.Update(_history, (uint)_world.Tick, _world.Tick - 0.5), Is.True);
            _units.Update(_interpolator);
            _history.TryGet((uint)_world.Tick, out Snapshot newest);
            _scene.Update(_interpolator, _units, newest);
            _view.Apply(_scene);
        }

        private static void Near(Vec2 actual, Vec2 expected) => Assert.That(Vec2.Distance(actual, expected), Is.LessThan(1e-3f), $"{actual}, not {expected}");

        [Test]
        public void A_skillshot_flies_where_it_is_with_a_mark_as_wide_as_it_hits_under_it()
        {
            Cast("vesper.wick_bolt", _mine, new Vec2(10f, 14f));
            Play(4);
            Assert.That((_view.Missiles, _view.Circles), Is.EqualTo((1, 0)));
            SceneShot shot = _scene.Shot(0);
            FieldView.Missile m = _view.MissileAt(0);
            Transform t = m.Object.transform;
            Assert.That((m.Shown, m.Mark.Shown), Is.EqualTo((true, true)));
            Near(MapSpace.ToSim(t.position), shot.Position);
            Assert.That(shot.Position.Y, Is.GreaterThan(11.5f));
            Assert.That(t.position.y, Is.EqualTo(FieldView.FlightHeight).Within(1e-5f));
            Assert.That(Vector3.Distance(t.forward, new Vector3(0f, 0f, 1f)), Is.LessThan(0.02f));
            Near(MapSpace.ToSim(t.TransformPoint(1f, 0f, 0f)), shot.Position + new Vec2(0.35f, 0f));
            Assert.That(Vector3.Distance(m.Mark.Object.transform.position, MapSpace.ToWorld(shot.Position, FieldView.MarkLift)), Is.LessThan(1e-3f));
            Assert.That(m.Mark.Material.GetFloat("_Round"), Is.EqualTo(0.35f).Within(1e-5f));
            Assert.That(m.Renderer.sharedMaterial.GetColor("_BaseColor"), Is.EqualTo(FieldView.Rgb(0xFFA63D)));
            Assert.That(m.Renderer.sharedMaterial.GetColor("_Side"), Is.EqualTo(_materials.Team1!.color), "the own side is blue, whichever team it is");

            Play(20); // it has run out
            Assert.That((_view.Missiles, m.Shown, m.Mark.Shown, _view.MissilesMade), Is.EqualTo((0, false, false, 1)));
        }

        [Test]
        public void An_arrow_has_no_mark_and_the_enemys_is_red()
        {
            _world.Projectiles.SpawnHoming(_theirs, _mine, 14f, DamageType.Physical, 1f);
            Play(4);
            FieldView.Missile m = _view.MissileAt(0);
            Assert.That((_view.Missiles, m.Shown, m.Mark.Shown), Is.EqualTo((1, true, false)));
            Assert.That(m.Renderer.sharedMaterial.GetColor("_Side"), Is.EqualTo(_materials.Team2!.color));
            Assert.That(Vector3.Distance(m.Object.transform.forward, Vector3.left), Is.LessThan(0.01f));
            Assert.That(m.Object.transform.localScale.x, Is.EqualTo(FieldScene.MissileRadius).Within(1e-5f));
        }

        [Test]
        public void A_circle_is_as_large_as_it_hits_and_says_what_it_is()
        {
            Cast("vesper.snuff", _theirs, new Vec2(14f, 12f));
            Cast("sorrel.seed", _mine, new Vec2(8f, 8f));
            Cast("vesper.lantern", _mine, new Vec2(10f, 10f));
            Play(30);
            Assert.That((_view.Circles, _view.Missiles), Is.EqualTo((3, 0)));
            Transform t = _view.CircleAt(0).Object.transform;
            Near(MapSpace.ToSim(t.TransformPoint(1f, 0f, 0f)), _scene.Area(0).Centre + new Vec2(3.5f, 0f));
            Near(MapSpace.ToSim(t.TransformPoint(0f, 0f, -1f)), _scene.Area(0).Centre - new Vec2(0f, 3.5f));
            Material snuff = _view.CircleAt(0).Material, seed = _view.CircleAt(1).Material, lantern = _view.CircleAt(2).Material;
            Assert.That((snuff.GetFloat("_Kind"), seed.GetFloat("_Kind"), lantern.GetFloat("_Kind")), Is.EqualTo((FieldView.Harms, FieldView.Helps, FieldView.IsLantern)));
            Assert.That(snuff.GetFloat("_Radius"), Is.EqualTo(3.5f).Within(1e-3f));
            Assert.That(snuff.GetColor("_BaseColor"), Is.EqualTo(_materials.Team2!.color));
            Assert.That(seed.GetColor("_BaseColor"), Is.EqualTo(_materials.Team1!.color));
            Assert.That(snuff.GetColor("_Inside"), Is.EqualTo(FieldView.Rgb(0x1C1A26)));
            Assert.That((snuff.GetFloat("_Ripe"), snuff.GetFloat("_Fade"), lantern.GetFloat("_Fade")), Is.EqualTo((1f, 1f, 1f)));
            Assert.That(seed.GetFloat("_Ripe"), Is.EqualTo(29.5f / 60f).Within(0.02f));

            Play(33); // the seed has a sixtieth of a second left
            Assert.That(_scene.Area(1).Left, Is.InRange(0.001f, 0.1f));
            Assert.That(seed.GetFloat("_Fade"), Is.EqualTo(_scene.Area(1).Left / FieldView.FadeSeconds).Within(1e-4f));
            Play(2);
            Assert.That((_view.Circles, _view.CircleAt(2).Shown, _view.CirclesMade), Is.EqualTo((2, false, 3)), "gone, and its object kept for the next");
        }

        [Test]
        public void A_raised_wall_stands_where_it_stops_people_with_its_side_along_the_top_and_goes_down()
        {
            Assert.That(_world.Terrain.Raise(null, new Vec2(20f, 10f), new Vec2(0.6f, 0.8f), 6f, 1f, _world.Tick + 30, TeamId.Team2), Is.True);
            Assert.That(_world.Terrain.Raise(null, new Vec2(30f, 10f), new Vec2(1f, 0f), 5f, 1f, _world.Tick + 9, TeamId.Team1), Is.True);
            foreach (Vec2 at in new[] { new Vec2(28f, 8f), new Vec2(28f, 12f) }) Spawn(TeamId.Team2, at);
            Play(1);
            Assert.That((_view.Blocks, _view.Missiles, _view.Circles), Is.EqualTo((2, 0, 0)));
            FieldView.Block mine = _view.BlockAt(0), theirs = _view.BlockAt(1);
            Transform stone = mine.Stone.transform;
            float Top() => stone.TransformPoint(0f, 1f, 0f).y;
            float low = FieldView.RaisedHeight * FieldView.SunkShare;
            Assert.That(Top(), Is.EqualTo(low).Within(1e-4f), "it stops people already");
            Play(1);
            float half = Top();
            Assert.That(half, Is.InRange(low + 0.05f, FieldView.RaisedHeight * 0.8f), "coming up");
            for (int k = 0; k < 4; k++) // the stone's four corners on the ground are the sim's
            {
                Vec2 corner = _world.Terrain.Corner(0, k);
                float best = float.MaxValue;
                foreach (float x in new[] { -0.5f, 0.5f })
                    foreach (float z in new[] { -0.5f, 0.5f }) best = Mathf.Min(best, Vec2.Distance(MapSpace.ToSim(stone.TransformPoint(x, 0f, z)), corner));
                Assert.That(best, Is.LessThan(0.02f), $"corner {k}");
            }
            Bounds foot = mine.Foot.bounds;
            Assert.That(foot.min.y >= 0f && foot.max.y < 0.1f && foot.size.x * foot.size.z > mine.Stone.localBounds.size.x, Is.True, "an edge on the ground");
            Assert.That(mine.Stone.sharedMaterial.name, Is.EqualTo(PalaceGrounds.Things));
            Assert.That((mine.Foot.sharedMaterial, theirs.Foot.sharedMaterial), Is.EqualTo((mine.Cap.sharedMaterial, theirs.Cap.sharedMaterial)));
            Assert.That((mine.Cap.sharedMaterial.color, theirs.Cap.sharedMaterial.color), Is.EqualTo((_materials.Team1!.color, _materials.Team2!.color)), "the own side blue");

            Play(5); // a fifteenth of a second left
            Assert.That(theirs.Stone.transform.TransformPoint(0f, 1f, 0f).y, Is.InRange(low, FieldView.RaisedHeight * 0.6f), "going down");
            Play(2);
            Assert.That(Top(), Is.EqualTo(FieldView.RaisedHeight).Within(1e-4f), "all of it");
            float strip = mine.Cap.bounds.max.y;
            Assert.That(strip, Is.InRange(FieldView.RaisedHeight * RaisedWallShapes.WalkAt - 0.03f, FieldView.RaisedHeight - 0.2f), "on the walk, under the battlements");
            Assert.That(Vector3.Scale(mine.Cap.transform.localScale, new Vector3(1f, 0f, 0f)).x, Is.LessThan(0.3f), "a strip, not a lid");
            _world.Terrain.Expire(null, _world.Tick + 3);
            Play(1);
            Assert.That((_view.Blocks, mine.Shown, theirs.Shown), Is.EqualTo((1, true, false)));
        }

        /// <summary>What is drawn is what stops people: no stone outside the sim's wall, and none much inside it; at every length there is.</summary>
        [Test]
        public void The_stones_fill_the_wall_they_stand_for_and_no_more()
        {
            foreach (string id in new[] { "brakka.raise_wall", "brakka.collapse", "spell.fallen_stones" })
            {
                RaiseWallEffect wall = System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<RaiseWallEffect>(Content.Abilities.Get(id).Effects));
                Assert.That(wall.Thickness.At(1) < FieldView.LooseBelow, Is.EqualTo(id == "spell.fallen_stones"), id);
                for (int rank = 1; rank <= Mathf.Max(1, wall.Length.Length); rank++)
                    Assert.That(wall.Length.At(rank) / RaisedWallShapes.StonesFor(wall.Length.At(rank)), Is.InRange(0.6f, 1.05f), $"{id} {rank}: stones as long as stones are");
            }
            float trunk = System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<RaiseWallEffect>(Content.Abilities.Get("odo.timber").Effects)).Thickness.At(1);
            Assert.That((trunk, trunk < FieldView.TrunkBelow), Is.EqualTo((0.7f, true)));
            var shapes = new List<Mesh> { RaisedWallShapes.Heap(), RaisedWallShapes.Trunk() };
            foreach (int stones in new[] { 3, 5, 7, 9 }) shapes.Add(RaisedWallShapes.Masonry(stones));
            foreach (Mesh shape in shapes)
            {
                Vector3 least = Vector3.one * 9f, most = -least;
                foreach (Vector3 v in shape.vertices) (least, most) = (Vector3.Min(least, v), Vector3.Max(most, v));
                string said = $"{shape.name}: {least} to {most}, {shape.vertexCount} corners";
                Assert.That(least.x >= -0.5001f && least.z >= -0.5001f && most.x <= 0.5001f && most.z <= 0.5001f, Is.True, said);
                Assert.That(least.x < -0.46f && least.z < -0.46f && most.x > 0.46f && most.z > 0.46f, Is.True, said);
                Assert.That((least.y, most.y), Is.EqualTo((0f, 1f)).Using<(float, float)>((a, b) => Mathf.Abs(a.Item1 - b.Item1) + Mathf.Abs(a.Item2 - b.Item2) < 1e-3f ? 0 : 1), said);
                Assert.That(shape.vertexCount, Is.LessThan(1500), said);
                Object.DestroyImmediate(shape);
            }
        }

        [Test]
        public void Fallen_stones_are_a_heap_with_no_strip_and_a_block_used_again_has_what_it_needs()
        {
            void Raise(float thickness, bool cloth) => Assert.That(_world.Terrain.Raise(null, new Vec2(20f, 10f), new Vec2(1f, 0f), 3f, thickness, _world.Tick + 9, TeamId.Team2, cloth), Is.True);
            Raise(0.8f, false);
            Play(1);
            FieldView.Block b = _view.BlockAt(0);
            Assert.That((b.Shape.sharedMesh.name, b.Cap.enabled, b.Foot.enabled), Is.EqualTo(("Fallen stones", false, true)));
            foreach ((float thickness, bool cloth, string name) in new[] { (0.4f, true, "Curtain"), (1f, false, "Raised wall"), (0.8f, false, "Fallen stones"), (0.7f, false, "Felled trunk") })
            {
                _world.Terrain.Expire(null, _world.Tick + 99);
                Raise(thickness, cloth);
                Play(1);
                Assert.That((_view.Blocks, b.Shape.sharedMesh.name, b.Cap.enabled, b.Foot.enabled), Is.EqualTo((1, name, name == "Curtain" || name == "Raised wall", !cloth)));
                if (thickness == 0.7f) Assert.That(b.Stone.transform.localScale.y, Is.EqualTo(FieldView.TrunkHeight));
            }
        }

        [Test]
        public void A_curtain_hangs_in_folds_where_the_sim_has_it_and_soot_is_darkness()
        {
            Assert.That(_world.Terrain.Raise(null, new Vec2(20f, 10f), new Vec2(1f, 0f), 5f, 0.4f, _world.Tick + 30, TeamId.Team2, cloth: true), Is.True);
            Assert.That(_world.Terrain.Raise(null, new Vec2(30f, 10f), new Vec2(1f, 0f), 5f, 1f, _world.Tick + 9, TeamId.Team1), Is.True);
            foreach (Vec2 at in new[] { new Vec2(18f, 8f), new Vec2(28f, 8f) }) Spawn(TeamId.Team2, at);
            foreach (var effect in Content.Abilities.Get("corvin.soot").Effects) effect.Apply(new EffectContext(_world, _mine, 1, _mine.Position, _mine));
            Play(2);
            FieldView.Block curtain = _view.BlockAt(0), stone = _view.BlockAt(1);
            Assert.That((curtain.Shape.sharedMesh.name, stone.Shape.sharedMesh.name), Is.EqualTo(("Curtain", "Raised wall")));
            Assert.That(curtain.Stone.sharedMaterial.color, Is.EqualTo(FieldView.Rgb(FieldView.CurtainColour)));
            Bounds hung = curtain.Stone.bounds;
            Assert.That((hung.size.z > 4.9f || hung.size.x > 4.9f, Mathf.Min(hung.size.x, hung.size.z) < 0.45f), Is.EqualTo((true, true)), "as long and as thin as it stops shots");
            Assert.That(_view.CircleAt(0).Material.GetFloat("_Kind"), Is.EqualTo(FieldView.IsDark));
        }

        [Test]
        public void Kinds_share_a_material_and_objects_are_used_again()
        {
            var seen = new HashSet<Material>();
            for (int round = 0; round < 3; round++)
            {
                for (int i = 0; i < 4; i++) _world.Projectiles.SpawnHoming(i % 2 == 0 ? _mine : _theirs, i % 2 == 0 ? _theirs : _mine, 14f, DamageType.Physical, 1f);
                Play(3);
                Assert.That(_view.Missiles, Is.EqualTo(4));
                for (int i = 0; i < 4; i++) seen.Add(_view.MissileAt(i).Renderer.sharedMaterial);
                Play(20);
                Assert.That(_view.Missiles, Is.Zero);
            }
            Assert.That((seen.Count, _view.MissilesMade), Is.EqualTo((2, 4)));
        }

        [Test]
        public void The_shaders_work_and_the_drop_is_closed_and_faces_out()
        {
            Cast("vesper.wick_bolt", _mine, new Vec2(14f, 10f));
            Cast("vesper.snuff", _mine, new Vec2(14f, 12f));
            Play(2);
            Material missile = _view.MissileAt(0).Renderer.sharedMaterial, circle = _view.CircleAt(0).Material;
            Assert.That((missile.shader.name, circle.shader.name), Is.EqualTo(("HollowCrown/Missile", "HollowCrown/Area")));
            Assert.That((missile.shader.isSupported, circle.shader.isSupported), Is.EqualTo((true, true)));
            Assert.That(circle.renderQueue, Is.LessThan(Resources.Load<Material>(AimView.MaterialName).renderQueue), "the aim lies over it");
            foreach (Renderer r in _view.Root.GetComponentsInChildren<Renderer>(true))
            {
                Assert.That(r.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
                Assert.That(r.GetComponent<Collider>(), Is.Null);
            }

            Mesh drop = _view.MissileAt(0).Object.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(drop.bounds.min.z, Is.EqualTo(-FieldView.Tail).Within(1e-4f));
            Assert.That((drop.bounds.max.z, drop.bounds.max.x), Is.EqualTo((1f, 1f)).Using<(float, float)>((a, b) => Mathf.Abs(a.Item1 - b.Item1) + Mathf.Abs(a.Item2 - b.Item2) < 1e-3f ? 0 : 1));
            Vector3[] vertices = drop.vertices, normals = drop.normals;
            int[] triangles = drop.triangles;
            int faces = 0;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                Vector3 face = Vector3.Cross(b - a, c - a); // clockwise seen from the front, as Unity has it
                if (face.magnitude < 1e-5f) continue; // at the tips
                faces++;
                Assert.That(Vector3.Dot(face.normalized, normals[triangles[i]] + normals[triangles[i + 1]] + normals[triangles[i + 2]]), Is.GreaterThan(0.5f), $"face {i / 3}");
            }
            Assert.That(faces, Is.EqualTo(160), "9 bands of 10, two of them to a point");
        }

        [Test]
        public void Drawing_allocates_nothing()
        {
            Cast("vesper.wick_bolt", _mine, new Vec2(14f, 10f));
            Cast("vesper.snuff", _theirs, new Vec2(14f, 12f));
            _world.Projectiles.SpawnHoming(_theirs, _mine, 14f, DamageType.Physical, 1f);
            Play(3);
            void Frames()
            {
                for (int i = 0; i < 100; i++) _view.Apply(_scene);
            }
            Frames();
            Assert.That((_view.Missiles, _view.Circles), Is.EqualTo((2, 1)));
            Assert.That(Frames, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
            Assert.Throws<ArgumentNullException>(() => _view.Apply(null!));
            Assert.Throws<ArgumentNullException>(() => _ = new FieldView(null, null!));
        }
    }
}
