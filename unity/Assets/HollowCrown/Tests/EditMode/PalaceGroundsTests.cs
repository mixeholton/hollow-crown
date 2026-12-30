using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The palace grounds as painted (M7): the picture must say the same as the sim, so what is painted is checked vertex
    /// by vertex against where people walk. Where things stand is <see cref="MapDressing"/>'s, tested with the sim.
    /// </summary>
    public class PalaceGroundsTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static MapDefinition Map => Content.Map;

        private GreyboxMaterials _materials = null!;
        private GameObject _root = null!;

        [SetUp]
        public void Build()
        {
            _materials = GreyboxMaterials.CreateDefault();
            _root = PalaceGrounds.Build(Content, null, _materials);
        }

        [TearDown]
        public void Free()
        {
            if (_root != null) PalaceGrounds.Destroy(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private static float ToWall(Vec2 at)
        {
            float best = float.MaxValue;
            foreach (Vec2[] w in Map.Walls)
                for (int i = 0; i < w.Length; i++) best = Mathf.Min(best, Geometry.DistanceToSegment(at, w[i], w[(i + 1) % w.Length]));
            return best;
        }

        [Test]
        public void Nothing_painted_where_people_walk_stands_higher_than_a_knee_but_the_grass_that_hides()
        {
            var points = new List<Vector3>();
            var more = new List<Vector4>();
            int high = 0, grass = 0;
            foreach (MeshFilter filter in _root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.name.StartsWith(PalaceGrounds.Ground, StringComparison.Ordinal)) continue;
                filter.sharedMesh.GetVertices(points);
                filter.sharedMesh.GetUVs(0, more);
                for (int i = 0; i < points.Count; i++)
                {
                    bool floats = more[i].z != 0f && Mathf.RoundToInt(more[i].w) == (int)PaintedMotion.Mote;
                    if (floats || points[i].y <= MapDressing.LowTop + 0.02f) continue;
                    Vec2 at = MapSpace.ToSim(points[i]);
                    if (!Map.IsWalkable(at) || Edge(Map.Boundary, at) < 0.01f) continue; // the kerb begins where the grounds end
                    high++;
                    if (ToWall(at) < 0.75f) continue; // flat against a wall, where nobody can stand
                    if (Map.Brush.Any(b => Geometry.Contains(b, at) || Edge(b, at) < 0.5f)) grass++;
                    else Assert.Fail($"{filter.name}: something {points[i].y} m high at {at}, where people walk");
                }
            }
            Assert.That(grass, Is.GreaterThan(1000));
            Assert.That(high, Is.GreaterThan(grass), "and what hangs on the walls");
        }

        private static float Edge(Vec2[] patch, Vec2 at)
        {
            float best = float.MaxValue;
            for (int i = 0; i < patch.Length; i++) best = Mathf.Min(best, Geometry.DistanceToSegment(at, patch[i], patch[(i + 1) % patch.Length]));
            return best;
        }

        [Test]
        public void Every_kind_of_thing_is_no_higher_than_it_says()
        {
            foreach (DressingKind kind in Enum.GetValues(typeof(DressingKind)))
                for (int n = 0; n < 20; n++)
                {
                    var mesh = new PaintedMesh(_ => 0f);
                    PalaceProps.Paint(mesh, new Dressing(kind, Vec2.Zero, 0f, new Vec2(0f, 1f), 1f, n / 20f), Color.blue);
                    Assert.That(mesh.TriangleCount, Is.InRange(1, 900), $"{kind}");
                    Mesh made = mesh.ToMesh("one");
                    Assert.That(made.vertices.Max(v => v.y), Is.LessThanOrEqualTo(MapDressing.HeightOf(kind) + 0.03f), $"{kind} {n}");
                    Object.DestroyImmediate(made);
                }
        }

        [Test]
        public void The_walls_stand_where_the_sim_has_them()
        {
            var stone = new List<Vector3>();
            foreach (MeshFilter filter in _root.GetComponentsInChildren<MeshFilter>())
                if (filter.name.StartsWith(PalaceGrounds.StoneWork, StringComparison.Ordinal)) stone.AddRange(filter.sharedMesh.vertices);
            foreach (Vec2[] wall in Map.Walls)
                foreach (Vec2 corner in wall)
                    foreach (float height in new[] { 0f, MapDressing.WallTop })
                        Assert.That(stone.Any(v => Vector3.Distance(v, MapSpace.ToWorld(corner, height)) < 0.01f), Is.True, $"a corner at {corner}, {height} m up");
            foreach (Vector3 v in stone)
                if (Map.IsWalkable(MapSpace.ToSim(v)) && v.y > PalaceGrounds.KerbHeight) Assert.That(ToWall(MapSpace.ToSim(v)), Is.LessThan(0.01f));
        }

        [Test]
        public void It_is_a_few_draws_a_tile_built_in_a_moment_and_no_script_runs_for_it()
        {
            MeshRenderer[] all = _root.GetComponentsInChildren<MeshRenderer>();
            int columns = Mathf.CeilToInt((Map.Width + 2f * MapDressing.Surroundings) / PalaceGrounds.Tile), rows = Mathf.CeilToInt((Map.Height + 2f * MapDressing.Surroundings) / PalaceGrounds.Tile);
            Assert.That(all, Has.Length.LessThanOrEqualTo(3 * columns * rows));
            Assert.That(all.Select(r => r.sharedMaterial.shader.name), Has.All.EqualTo("HollowCrown/Palace"));
            Assert.That(all.Select(r => r.sharedMaterial.shader.isSupported), Has.All.True);
            Assert.That(all.Select(r => r.sharedMaterial.GetFloat("_Surface")).Distinct().OrderBy(s => s), Is.EqualTo(new[] { 0f, 1f, 2f }));
            Assert.That(_root.GetComponentsInChildren<MonoBehaviour>(), Is.Empty);
            long triangles = _root.GetComponentsInChildren<MeshFilter>().Sum(f => (long)f.sharedMesh.GetIndexCount(0) / 3);
            var watch = Stopwatch.StartNew();
            GameObject again = PalaceGrounds.Build(Content, null, _materials);
            watch.Stop();
            PalaceGrounds.Destroy(again);
            var dressed = Stopwatch.StartNew();
            MapDressing.Build(Map);
            Debug.Log($"palace grounds: {all.Length} draws, {triangles} triangles, built in {watch.ElapsedMilliseconds} ms, {dressed.ElapsedMilliseconds} of them to dress the map");
            Assert.That(triangles, Is.LessThan(900_000));
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(5000));
        }

        [Test]
        public void What_is_loose_moves_and_what_is_stone_does_not()
        {
            var moves = new HashSet<PaintedMotion>();
            var more = new List<Vector4>();
            foreach (MeshFilter filter in _root.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.name.StartsWith(PalaceGrounds.Things, StringComparison.Ordinal))
                {
                    if (!filter.name.StartsWith(PalaceGrounds.StoneWork, StringComparison.Ordinal)) continue;
                    filter.sharedMesh.GetUVs(0, more);
                    Assert.That(more.All(m => m.z == 0f), Is.True, filter.name);
                    continue;
                }
                filter.sharedMesh.GetUVs(0, more);
                foreach (Vector4 m in more)
                    if (m.z != 0f) moves.Add((PaintedMotion)Mathf.RoundToInt(m.w));
            }
            Assert.That(moves, Is.SupersetOf(new[] { PaintedMotion.Wind, PaintedMotion.Flame, PaintedMotion.Mote, PaintedMotion.Bird }));
        }

        [Test]
        public void A_player_sees_the_own_sides_colours_on_the_own_half_on_either_team()
        {
            GameObject across = PalaceGrounds.Build(Content, null, _materials.SeenBy(TeamId.Team2));
            Color32 own = _materials.SideColour(TeamId.Team1);
            foreach (TeamSpawn spawn in Map.Spawns)
            {
                Assert.That(Painted(_root, spawn.Position, own), Is.EqualTo(spawn.Team == TeamId.Team1));
                Assert.That(Painted(across, spawn.Position, own), Is.EqualTo(spawn.Team == TeamId.Team2));
            }
            PalaceGrounds.Destroy(across);
        }

        /// <summary>Whether something in this colour lies within a fountain's reach of the place.</summary>
        private static bool Painted(GameObject root, Vec2 place, Color32 colour)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Vector3[] at = filter.sharedMesh.vertices;
                Color32[] is_ = filter.sharedMesh.colors32;
                for (int i = 0; i < at.Length; i++)
                    if (is_[i].r == colour.r && is_[i].g == colour.g && is_[i].b == colour.b && Vec2.Distance(MapSpace.ToSim(at[i]), place) < 5f) return true;
            }
            return false;
        }

        [Test]
        public void A_room_is_inside_its_walls_and_only_where_there_is_one()
        {
            int rooms = 0;
            foreach (Vec2[] wall in Map.Walls)
            {
                Vec2[]? room = PalaceGrounds.Inset(wall);
                if (room == null) continue;
                rooms++;
                foreach (Vec2 corner in room)
                {
                    Assert.That(Geometry.Contains(wall, corner), Is.True);
                    Assert.That(ToWall(corner), Is.GreaterThan(PalaceGrounds.Rim - 0.02f));
                }
                List<(Vec2 At, float Room)> spots = PalaceGrounds.Spots(room);
                Assert.That(spots, Is.Not.Empty);
                foreach ((Vec2 at, float wide) in spots) Assert.That(ToWall(at), Is.EqualTo(wide + PalaceGrounds.Rim).Within(0.7f));
            }
            Assert.That(rooms, Is.GreaterThanOrEqualTo(Map.Walls.Count - 8), "a lid of bare stone is the exception: the four walls of the two keeps, and four more");
            Vec2[] Box(float w, float h) => new[] { new Vec2(0f, 0f), new Vec2(w, 0f), new Vec2(w, h), new Vec2(0f, h) };
            Assert.That(PalaceGrounds.Inset(Box(3.7f, 3.7f)), Is.Not.Null);
            Assert.That(PalaceGrounds.Inset(Box(3.5f, 9f)), Is.Null, "under two metres within");
            Assert.That(PalaceGrounds.Inset(new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 4), new Vec2(4, 4), new Vec2(4, 10), new Vec2(0, 10) }), Has.Length.EqualTo(6), "bent inwards");
            Assert.That(PalaceGrounds.Inset(new[] { new Vec2(0, 0), new Vec2(9, 0), new Vec2(9, 9), new Vec2(8, 9), new Vec2(8, 4), new Vec2(0, 4) }), Is.Null, "a tail thinner than two rims");
            Assert.That(PalaceGrounds.Spots(Box(30f, 5f)), Has.Count.EqualTo(2));
        }

        [Test]
        public void Destroying_the_grounds_frees_their_meshes()
        {
            Mesh[] meshes = _root.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).ToArray();
            Assert.That(meshes, Has.None.Null);
            PalaceGrounds.Destroy(_root);
            Assert.That(_root == null, Is.True);
            Assert.That(meshes.All(m => m == null), Is.True);
        }
    }
}
