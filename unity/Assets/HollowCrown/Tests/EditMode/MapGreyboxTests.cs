using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The map greybox (M6) drawn from content/maps: checked against the sim's own reading of the same map, so the
    /// walls a player sees are the walls the server paths around.
    /// </summary>
    public class MapGreyboxTests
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
            _root = MapGreybox.Build(Content, null, _materials);
        }

        [TearDown]
        public void Free()
        {
            if (_root != null) MapGreybox.Destroy(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        // --- triangulation ---

        private static readonly Vec2[] Concave =
        {
            new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 4), new Vec2(4, 4), new Vec2(4, 10), new Vec2(0, 10),
        };

        private static IEnumerable<Vec2[]> Polygons()
        {
            foreach (Vec2[] wall in Map.Walls) yield return wall;
            foreach (Vec2[] patch in Map.Brush) yield return patch;
            yield return Map.Boundary;
            yield return Concave;
            yield return Concave.Reverse().ToArray();
            yield return new[] { new Vec2(0, 0), new Vec2(5, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) };
            yield return MeshData.Circle(new Vec2(3, 4), 2.5f, 24);
            // A comb: many reflex corners.
            var comb = new List<Vec2> { new Vec2(0, 0), new Vec2(20, 0) };
            for (int i = 10; i > 0; i--)
            {
                comb.Add(new Vec2(i * 2, 6));
                comb.Add(new Vec2(i * 2 - 1, 6));
                comb.Add(new Vec2(i * 2 - 1, 2));
                comb.Add(new Vec2(i * 2 - 2, 2));
            }
            yield return comb.ToArray();
        }

        [Test]
        public void Each_polygon_is_cut_into_counter_clockwise_triangles_covering_it_exactly_once()
        {
            var triangles = new List<int>();
            int checkedPolygons = 0;
            foreach (Vec2[] polygon in Polygons())
            {
                triangles.Clear();
                MeshData.Triangulate(polygon, triangles);
                Assert.That(triangles.Count % 3, Is.EqualTo(0));
                float area = 0f;
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    Vec2 a = polygon[triangles[i]], b = polygon[triangles[i + 1]], c = polygon[triangles[i + 2]];
                    float twice = Geometry.Cross(a, b, c);
                    Assert.That(twice, Is.GreaterThan(0f), "counter-clockwise, not degenerate");
                    Vec2 centroid = new Vec2((a.X + b.X + c.X) / 3f, (a.Y + b.Y + c.Y) / 3f);
                    Assert.That(Geometry.Contains(polygon, centroid), Is.True, "inside the polygon");
                    area += twice * 0.5f;
                }
                float expected = Math.Abs(Geometry.SignedArea2(polygon)) * 0.5f;
                Assert.That(area, Is.EqualTo(expected).Within(expected * 1e-5f), "the polygon's area, no more, no less");
                checkedPolygons++;
            }
            Assert.That(checkedPolygons, Is.EqualTo(Map.Walls.Count + Map.Brush.Count + 6));
        }

        [Test]
        public void A_polygon_that_crosses_itself_is_refused()
        {
            Vec2[] bowTie = { new Vec2(0, 0), new Vec2(4, 4), new Vec2(4, 0), new Vec2(0, 4) };
            Assert.Throws<ArgumentException>(() => MeshData.Triangulate(bowTie, new List<int>()));
            Assert.Throws<ArgumentException>(() => MeshData.Triangulate(new[] { new Vec2(0, 0), new Vec2(1, 1) }, new List<int>()));
        }

        // --- the map as drawn against the map as the sim reads it ---

        private Mesh MeshOf(string path)
        {
            Transform piece = _root.transform.Find(path);
            Assert.That(piece, Is.Not.Null, path);
            return piece.GetComponent<MeshFilter>().sharedMesh;
        }

        /// <summary>The faces of a mesh lying flat at a height, as triangles in the sim's plane.</summary>
        private static List<(Vec2 A, Vec2 B, Vec2 C)> FlatAt(Mesh mesh, float height)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            var flat = new List<(Vec2, Vec2, Vec2)>();
            for (int i = 0; i < t.Length; i += 3)
                if (v[t[i]].y == height && v[t[i + 1]].y == height && v[t[i + 2]].y == height)
                    flat.Add((MapSpace.ToSim(v[t[i]]), MapSpace.ToSim(v[t[i + 1]]), MapSpace.ToSim(v[t[i + 2]])));
            return flat;
        }

        private static bool Covered(List<(Vec2 A, Vec2 B, Vec2 C)> faces, Vec2 p)
        {
            foreach ((Vec2 a, Vec2 b, Vec2 c) in faces)
            {
                float d1 = Geometry.Cross(a, b, p), d2 = Geometry.Cross(b, c, p), d3 = Geometry.Cross(c, a, p);
                bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(negative && positive)) return true;
            }
            return false;
        }

        /// <summary>Every half metre over the map, off the quarter-metre points the content draws from.</summary>
        private static IEnumerable<Vec2> Samples()
        {
            for (float x = 0.231f; x < Map.Width; x += 0.5f)
            for (float y = 0.293f; y < Map.Height; y += 0.5f)
                yield return new Vec2(x, y);
        }

        [Test]
        public void The_walls_stand_where_the_sim_blocks_and_nowhere_else()
        {
            List<(Vec2, Vec2, Vec2)> tops = FlatAt(MeshOf("Walls"), MapGreybox.WallHeight);
            int blocked = 0, wrong = 0;
            foreach (Vec2 p in Samples())
            {
                if (!Geometry.Contains(Map.Boundary, p)) continue; // beyond the grounds there is nothing
                bool solid = !Map.IsWalkable(p);
                if (solid) blocked++;
                if (Covered(tops, p) != solid) wrong++;
            }
            Assert.That(blocked, Is.GreaterThan(1000), "the map has walls");
            Assert.That(wrong, Is.EqualTo(0), $"of {blocked} blocked samples");
        }

        [Test]
        public void Brush_grows_where_the_map_has_brush_and_the_ground_covers_the_boundary()
        {
            List<(Vec2, Vec2, Vec2)> tops = FlatAt(MeshOf("Brush"), MapGreybox.BrushHeight);
            List<(Vec2, Vec2, Vec2)> ground = FlatAt(MeshOf("Ground"), 0f);
            int inBrush = 0, wrong = 0, groundWrong = 0;
            foreach (Vec2 p in Samples())
            {
                bool brush = Map.Brush.Any(b => Geometry.Contains(b, p));
                if (brush) inBrush++;
                if (Covered(tops, p) != brush) wrong++;
                if (Covered(ground, p) != Geometry.Contains(Map.Boundary, p)) groundWrong++;
            }
            Assert.That(inBrush, Is.GreaterThan(100));
            Assert.That(wrong, Is.EqualTo(0), $"of {inBrush} brush samples");
            Assert.That(groundWrong, Is.EqualTo(0));
        }

        [Test]
        public void Every_lane_is_drawn_along_its_waypoints_at_its_width()
        {
            Mesh mesh = MeshOf("Lanes");
            List<(Vec2, Vec2, Vec2)> band = FlatAt(mesh, MapGreybox.LaneLift);
            float half = MapGreybox.LaneWidth * 0.5f;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Lane lane in Map.Lanes)
            {
                for (int i = 0; i + 1 < lane.Waypoints.Length; i++)
                {
                    Vec2 a = lane.Waypoints[i], b = lane.Waypoints[i + 1];
                    Vec2 side = new Vec2(-(b - a).Y, (b - a).X).Normalized * (half - 0.05f);
                    for (float s = 0.005f; s < 1f; s += 0.01f)
                    {
                        Vec2 p = a + (b - a) * s;
                        Assert.That(Covered(band, p), Is.True, $"{lane.Id} at {p}");
                        Assert.That(Covered(band, p + side) && Covered(band, p - side), Is.True, $"{lane.Id} is {MapGreybox.LaneWidth} m wide at {p}");
                    }
                }
                foreach (Vec2 w in lane.Waypoints)
                {
                    minX = Math.Min(minX, w.X); minY = Math.Min(minY, w.Y);
                    maxX = Math.Max(maxX, w.X); maxY = Math.Max(maxY, w.Y);
                }
            }
            Bounds bounds = mesh.bounds;
            // No further out than half the width from the waypoints' box.
            Assert.That(bounds.min.x, Is.InRange(minX - half - 1e-3f, minX));
            Assert.That(bounds.max.x, Is.InRange(maxX, maxX + half + 1e-3f));
            Assert.That(bounds.min.z, Is.InRange(minY - half - 1e-3f, minY));
            Assert.That(bounds.max.z, Is.InRange(maxY, maxY + half + 1e-3f));
        }

        [Test]
        public void Every_face_shows_its_front_along_its_normal()
        {
            int faces = 0;
            foreach (MeshFilter filter in _root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                Vector3[] v = mesh.vertices, n = mesh.normals;
                int[] t = mesh.triangles;
                Assert.That(n.Length, Is.EqualTo(v.Length), filter.name);
                for (int i = 0; i < t.Length; i += 3)
                {
                    // Unity's face normal (as RecalculateNormals takes it) for its clockwise front.
                    Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    Assert.That(Vector3.Dot(face, n[t[i]]), Is.GreaterThan(0f), $"{filter.name} triangle {i / 3}");
                    faces++;
                }
            }
            Assert.That(faces, Is.GreaterThan(500));
        }

        [Test]
        public void The_wall_sides_face_out_of_the_walls()
        {
            Mesh mesh = MeshOf("Walls");
            Vector3[] v = mesh.vertices, n = mesh.normals;
            int[] t = mesh.triangles;
            int sides = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 normal = n[t[i]];
                if (normal.y != 0f) continue;
                Vector3 centre = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                Vec2 inside = MapSpace.ToSim(centre - normal * 0.05f), outside = MapSpace.ToSim(centre + normal * 0.05f);
                Assert.That(Map.Walls.Any(w => Geometry.Contains(w, inside)), Is.True, $"behind side {i / 3}");
                Assert.That(Map.Walls.Count(w => Geometry.Contains(w, outside)) <
                            Map.Walls.Count(w => Geometry.Contains(w, inside)), Is.True, $"in front of side {i / 3}");
                sides++;
            }
            Assert.That(sides, Is.EqualTo(Map.Walls.Sum(w => w.Length) * 2));
        }

        [Test]
        public void Every_spawn_structure_camp_and_objective_stands_at_its_place()
        {
            foreach (StructurePlacement s in Map.Structures)
            {
                string name = MapGreybox.StructureName(s);
                Transform piece = _root.transform.Find($"Structures/{name}");
                Assert.That(piece, Is.Not.Null, name);
                bool throne = s.Kind == StructureKind.Throne;
                float radius = Content.Structures.Get(throne ? "throne" : $"bulwark.tier{s.Tier}").Radius;
                AssertDisc(piece, s.Position, radius, name);
                Assert.That(piece.GetComponent<MeshFilter>().sharedMesh.bounds.max.y,
                    Is.EqualTo(throne ? MapGreybox.ThroneHeight : MapGreybox.BulwarkHeight));
                Assert.That(piece.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(_materials.ForTeam(s.Team)), name);
            }
            Assert.That(_root.transform.Find("Structures").childCount, Is.EqualTo(Map.Structures.Count));
            Assert.That(Map.Structures.Count(s => s.Team == TeamId.Team1), Is.EqualTo(Map.Structures.Count / 2));

            foreach (TeamSpawn spawn in Map.Spawns)
            {
                Transform piece = _root.transform.Find($"Spawns/Spawn {spawn.Team}");
                AssertDisc(piece, spawn.Position, spawn.Radius, spawn.Team.ToString());
                Assert.That(piece.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(_materials.ForTeam(spawn.Team)));
            }
            foreach (CampPlacement camp in Map.Camps)
                AssertDisc(_root.transform.Find($"Camps/Camp {camp.Id}"), camp.Position, MapGreybox.CampRadius, camp.Id);
            foreach (ObjectivePlacement o in Map.Objectives)
                AssertDisc(_root.transform.Find($"Objectives/{o.Kind} {o.Position}"), o.Position, MapGreybox.ObjectiveRadius, o.Kind.ToString());
            Assert.That(_root.transform.Find("Spawns").childCount, Is.EqualTo(Map.Spawns.Count));
            Assert.That(_root.transform.Find("Camps").childCount, Is.EqualTo(Map.Camps.Count));
            Assert.That(_root.transform.Find("Objectives").childCount, Is.EqualTo(Map.Objectives.Count));
        }

        private static void AssertDisc(Transform piece, Vec2 centre, float radius, string what)
        {
            Assert.That(piece, Is.Not.Null, what);
            Bounds b = piece.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(b.center.x, Is.EqualTo(centre.X).Within(1e-3f), what);
            Assert.That(b.center.z, Is.EqualTo(centre.Y).Within(1e-3f), what);
            Assert.That(b.extents.x, Is.EqualTo(radius).Within(1e-3f), what);
            Assert.That(b.extents.z, Is.EqualTo(radius).Within(1e-3f), what);
        }

        [Test]
        public void The_static_map_is_four_draws_and_every_piece_has_its_material()
        {
            foreach (string piece in new[] { "Ground", "Walls", "Brush", "Lanes" })
                Assert.That(_root.transform.Find(piece).GetComponents<MeshRenderer>(), Has.Length.EqualTo(1), piece);
            MeshRenderer[] all = _root.GetComponentsInChildren<MeshRenderer>();
            Assert.That(all, Has.Length.EqualTo(4 + Map.Spawns.Count + Map.Structures.Count + Map.Camps.Count + Map.Objectives.Count));
            Assert.That(all.Select(r => r.sharedMaterial), Has.None.Null);
            Assert.That(_root.transform.Find("Walls").GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(_materials.Wall));
            Assert.That(_root.transform.Find("Brush").GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(_materials.Brush));
        }

        [Test]
        public void Destroying_the_greybox_frees_its_meshes()
        {
            Mesh[] meshes = _root.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh).ToArray();
            Assert.That(meshes, Has.None.Null);
            MapGreybox.Destroy(_root);
            Assert.That(_root == null, Is.True, "the greybox is gone");
            Assert.That(meshes.All(m => m == null), Is.True, "every mesh it made is gone");
        }

        // --- the scene ---

        [Test]
        public void The_greybox_scene_is_first_in_the_build_and_draws_the_map_from_content()
        {
            const string path = "Assets/HollowCrown/Scenes/Greybox.unity";
            EditorBuildSettingsScene first = EditorBuildSettings.scenes.FirstOrDefault();
            Assert.That(first?.path, Is.EqualTo(path));
            Assert.That(first!.enabled, Is.True);

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                MapView view = roots.Select(r => r.GetComponent<MapView>()).Single(v => v != null);
                Assert.That(view.Built, Is.Null, "the scene keeps no copy of the map: it is drawn from content at play");
                Assert.That(view.transform.childCount, Is.EqualTo(0));
                foreach (Material? m in view.Materials.All)
                {
                    Assert.That(m, Is.Not.Null);
                    Assert.That(AssetDatabase.Contains(m), Is.True, $"{m!.name} is an asset");
                    Assert.That(m.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                }
                Camera camera = roots.Select(r => r.GetComponent<Camera>()).Single(c => c != null);
                Assert.That(camera.CompareTag("MainCamera"), Is.True);
                Light sun = roots.Select(r => r.GetComponent<Light>()).Single(l => l != null);
                Assert.That(sun.type, Is.EqualTo(LightType.Directional));

                // What the camera sees from the start, on a 16:9 screen: the whole map.
                camera.aspect = 16f / 9f;
                view.Build(Content);
                Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(camera);
                foreach (Vec2 corner in Map.Boundary)
                    Assert.That(GeometryUtility.TestPlanesAABB(frustum, new Bounds(MapSpace.ToWorld(corner), Vector3.one * 0.1f)), Is.True,
                        $"the corner {corner} is in view");
                view.Clear();
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
