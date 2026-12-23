using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>The greybox's materials, one per kind of thing; assets in the scene, made by the editor's setup.</summary>
    [Serializable]
    public sealed class GreyboxMaterials
    {
        public Material? Ground, Wall, Brush, Lane, Team1, Team2, Neutral, Objective;

        public Material?[] All => new[] { Ground, Wall, Brush, Lane, Team1, Team2, Neutral, Objective };

        /// <summary>
        /// The same materials as a player of <paramref name="team"/> sees them: the own side in Team 1's colour (blue)
        /// and the other in Team 2's (red), whichever team it is, as the bars over the units have it.
        /// </summary>
        public GreyboxMaterials SeenBy(TeamId team) => new GreyboxMaterials
        {
            Ground = Ground, Wall = Wall, Brush = Brush, Lane = Lane, Neutral = Neutral, Objective = Objective,
            Team1 = team == TeamId.Team2 ? Team2 : Team1,
            Team2 = team == TeamId.Team2 ? Team1 : Team2,
        };

        public Material? ForTeam(TeamId team) => team == TeamId.Team1 ? Team1 : team == TeamId.Team2 ? Team2 : Neutral;

        /// <summary>A side's colour as this player sees it.</summary>
        public Color SideColour(TeamId team)
        {
            Material? material = ForTeam(team);
            return material != null ? material.color : Color.white;
        }

        /// <summary>Plain URP Lit materials in the greybox colours: for tests and the editor (a player build uses the assets).</summary>
        public static GreyboxMaterials CreateDefault()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit is not in this build");
            Material Make(string name, Color colour) => new Material(shader) { name = name, color = colour };
            var m = new GreyboxMaterials();
            foreach ((string name, Color colour) in Palette) m.Set(name, Make(name, colour));
            return m;
        }

        /// <summary>The greybox colours by material name.</summary>
        public static readonly (string Name, Color Colour)[] Palette =
        {
            ("Ground", new Color(0.36f, 0.40f, 0.33f)),
            ("Wall", new Color(0.52f, 0.50f, 0.48f)),
            ("Brush", new Color(0.16f, 0.42f, 0.18f)),
            ("Lane", new Color(0.62f, 0.55f, 0.42f)),
            ("Team1", new Color(0.20f, 0.42f, 0.85f)),
            ("Team2", new Color(0.82f, 0.25f, 0.22f)),
            ("Neutral", new Color(0.80f, 0.40f, 0.14f)),
            ("Objective", new Color(0.90f, 0.80f, 0.25f)),
        };

        public void Set(string name, Material material)
        {
            switch (name)
            {
                case "Ground": Ground = material; break;
                case "Wall": Wall = material; break;
                case "Brush": Brush = material; break;
                case "Lane": Lane = material; break;
                case "Team1": Team1 = material; break;
                case "Team2": Team2 = material; break;
                case "Neutral": Neutral = material; break;
                case "Objective": Objective = material; break;
                default: throw new ArgumentException($"no greybox material '{name}'", nameof(name));
            }
        }
    }

    /// <summary>
    /// The map drawn from its content, the same JSON the server runs on (M6 greybox): ground inside the boundary,
    /// walls as blocks, brush as low blocks, lanes as bands along their waypoints, and the fixed places: team spawns,
    /// structure footprints, camps and objectives. No navmesh: the sim builds its own grid from the same walls.
    /// The static parts are one mesh each (a draw call apiece); the places are small named pieces, for the views
    /// that come later to find. Built once; <see cref="Destroy"/> frees the meshes.
    /// </summary>
    public static class MapGreybox
    {
        public const float WallHeight = 3f;
        public const float BrushHeight = 0.8f;
        /// <summary>Drawn width of a lane: the sim's lanes are lines (waypoints), so this is the view's choice.</summary>
        public const float LaneWidth = 5f;
        public const float LaneLift = 0.02f;
        public const float PlaceLift = 0.04f;
        public const float BulwarkHeight = HollowCrown.Client.UnitLooks.BulwarkHeight;
        public const float ThroneHeight = HollowCrown.Client.UnitLooks.ThroneHeight;
        public const float CampRadius = 2.5f;
        public const float ObjectiveRadius = 3f;

        public static GameObject Build(GameContent content, Transform? parent, GreyboxMaterials materials)
        {
            MapDefinition map = content.Map;
            var root = new GameObject($"Map {map.Id}");
            root.transform.SetParent(parent, false);

            var ground = new MeshData();
            ground.AddFlat(map.Boundary, 0f);
            Piece(root.transform, "Ground", ground, materials.Ground);

            var walls = new MeshData();
            foreach (Vec2[] wall in map.Walls) walls.AddPrism(wall, 0f, WallHeight);
            Piece(root.transform, "Walls", walls, materials.Wall);

            var brush = new MeshData();
            foreach (Vec2[] patch in map.Brush) brush.AddPrism(patch, 0f, BrushHeight);
            Piece(root.transform, "Brush", brush, materials.Brush);

            var lanes = new MeshData();
            foreach (Lane lane in map.Lanes) lanes.AddStrip(lane.Waypoints, LaneWidth, LaneLift);
            Piece(root.transform, "Lanes", lanes, materials.Lane);

            Transform spawns = Group(root.transform, "Spawns");
            foreach (TeamSpawn spawn in map.Spawns)
            {
                var disc = new MeshData();
                disc.AddDisc(spawn.Position, spawn.Radius, PlaceLift);
                Piece(spawns, $"Spawn {spawn.Team}", disc, materials.ForTeam(spawn.Team));
            }

            Transform structures = Group(root.transform, "Structures");
            foreach (StructurePlacement s in map.Structures)
            {
                bool throne = s.Kind == StructureKind.Throne;
                float radius = content.Structures.Get(throne ? "throne" : $"bulwark.tier{s.Tier}").Radius;
                var body = new MeshData();
                body.AddCylinder(s.Position, radius, 0f, throne ? ThroneHeight : BulwarkHeight);
                Piece(structures, StructureName(s), body, materials.ForTeam(s.Team));
            }

            Transform camps = Group(root.transform, "Camps");
            foreach (CampPlacement camp in map.Camps)
            {
                var disc = new MeshData();
                disc.AddDisc(camp.Position, CampRadius, PlaceLift);
                Piece(camps, $"Camp {camp.Id}", disc, materials.Neutral);
            }

            Transform objectives = Group(root.transform, "Objectives");
            foreach (ObjectivePlacement o in map.Objectives)
            {
                var disc = new MeshData();
                disc.AddDisc(o.Position, ObjectiveRadius, PlaceLift);
                Piece(objectives, $"{o.Kind} {o.Position}", disc, materials.Objective);
            }
            return root;
        }

        public static string StructureName(StructurePlacement s) =>
            s.Kind == StructureKind.Throne ? $"Throne {s.Team}"
            : s.Lane.Length == 0 ? $"Guard {s.Team} {s.Position}" : $"Bulwark {s.Team} {s.Lane} {s.Tier}";

        /// <summary>The greybox and the meshes it made (materials are the caller's).</summary>
        public static void Destroy(GameObject root)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                DestroyObject(filter.sharedMesh);
            DestroyObject(root);
        }

        private static void DestroyObject(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            return group.transform;
        }

        private static void Piece(Transform parent, string name, MeshData data, Material? material)
        {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.AddComponent<MeshFilter>().sharedMesh = data.ToMesh(name);
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }
    }
}
