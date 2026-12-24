using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// The palace grounds (M7; docs/THEME.md): the map's content as earth, roads, roofless rooms and what lies about in
    /// them, from <see cref="MapDressing"/>. Cut into squares of <see cref="Tile"/> metres with at most three draws each, so
    /// the camera draws only what it sees. Built once, no script runs for it afterwards: all motion is the shader's.
    /// </summary>
    public sealed class PalaceGrounds
    {
        public const string Things = "Palace things", Ground = "Palace ground", StoneWork = "Palace stone";
        public const float Tile = 34f;
        /// <summary>How thick a room's wall is, and how high its floor lies: nobody ever gets in.</summary>
        public const float Rim = 0.8f, Floor = 0.7f;
        /// <summary>A low kerb round the grounds, just outside: the end of the world a player can walk to.</summary>
        public const float KerbHeight = 0.35f, KerbWidth = 0.5f;

        private readonly GameContent _content;
        private readonly MapDefinition _map;
        private readonly MapDressing _dressing;
        private readonly GreyboxMaterials _colours;
        private readonly List<Vector4> _lights = new List<Vector4>(); // a place and how far it shines
        private readonly List<(Vec2 A, Vec2 B)> _wallSides = new List<(Vec2, Vec2)>();
        private readonly NearbyThings _lightsBy, _wallsBy;
        private const float WallShade = 6f; // from here on a wall darkens nothing
        private readonly int _columns, _rows;
        private readonly PaintedMesh[] _things, _ground, _stone;
        private readonly float _road; // how far north the king's road runs, from Throne to Throne
        private readonly Vec2[]?[] _rooms; // within each wall
        private readonly List<(Vec2 At, float Room)>[] _spots;

        private PalaceGrounds(GameContent content, GreyboxMaterials colours)
        {
            _content = content;
            _map = content.Map;
            _colours = colours;
            _dressing = MapDressing.Build(_map);
            _columns = Mathf.CeilToInt((_map.Width + 2f * MapDressing.Surroundings) / Tile);
            _rows = Mathf.CeilToInt((_map.Height + 2f * MapDressing.Surroundings) / Tile);
            _lightsBy = new NearbyThings(_map.Width, _map.Height, MapDressing.Surroundings);
            _wallsBy = new NearbyThings(_map.Width, _map.Height, MapDressing.Surroundings);
            foreach (Vec2[] wall in _map.Walls)
                for (int i = 0; i < wall.Length; i++)
                {
                    _wallsBy.Add(_wallSides.Count, wall[i], wall[(i + 1) % wall.Length], WallShade);
                    _wallSides.Add((wall[i], wall[(i + 1) % wall.Length]));
                }
            _road = _map.Spawns[0].Position.Y;
            _rooms = new Vec2[]?[_map.Walls.Count];
            _spots = new List<(Vec2, float)>[_map.Walls.Count];
            for (int w = 0; w < _rooms.Length; w++)
            {
                _rooms[w] = Inset(_map.Walls[w]);
                _spots[w] = _rooms[w] is Vec2[] room ? Spots(room) : new List<(Vec2, float)>();
            }
            PaintedMesh[] Make()
            {
                var meshes = new PaintedMesh[_columns * _rows];
                for (int i = 0; i < meshes.Length; i++) meshes[i] = new PaintedMesh(Candlelight);
                return meshes;
            }
            (_things, _ground, _stone) = (Make(), Make(), Make());
        }

        public static GameObject Build(GameContent content, Transform? parent, GreyboxMaterials colours)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (colours == null) throw new ArgumentNullException(nameof(colours));
            var grounds = new PalaceGrounds(content, colours);
            grounds.Light();
            grounds.LayGround();
            grounds.BuildWalls();
            foreach (Dressing d in grounds._dressing.Items) PalaceProps.Paint(grounds.At(grounds._things, d.Position), d, colours.SideColour(d.Team));
            grounds.BuildPlaces();
            grounds.FillTheAir();
            return grounds.Raise(parent);
        }

        /// <summary>The grounds and the meshes they were made of.</summary>
        public static void Destroy(GameObject root)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true)) DestroyNow(filter.sharedMesh);
            DestroyNow(root);
        }

        internal static void DestroyNow(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        internal static Material Load(string name)
        {
            var material = Resources.Load<Material>(name);
            return material != null ? material : throw new InvalidOperationException($"no {name} in Resources: tools/unity.sh setup makes it");
        }

        private GameObject Raise(Transform? parent)
        {
            var root = new GameObject($"Palace {_map.Id}");
            root.transform.SetParent(parent, false);
            void Put(string name, PaintedMesh[] meshes, ShadowCastingMode shadows)
            {
                Material material = Load(name);
                for (int i = 0; i < meshes.Length; i++)
                {
                    if (meshes[i].TriangleCount == 0) continue;
                    var tile = new GameObject($"{name} {i % _columns} {i / _columns}");
                    tile.transform.SetParent(root.transform, false);
                    tile.AddComponent<MeshFilter>().sharedMesh = meshes[i].ToMesh(tile.name);
                    var renderer = tile.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = shadows;
                }
            }
            Put(Ground, _ground, ShadowCastingMode.Off);
            Put(StoneWork, _stone, ShadowCastingMode.On);
            Put(Things, _things, ShadowCastingMode.On);
            return root;
        }

        private PaintedMesh At(PaintedMesh[] tiles, Vec2 at)
        {
            int column = Mathf.Clamp((int)((at.X + MapDressing.Surroundings) / Tile), 0, _columns - 1);
            int row = Mathf.Clamp((int)((at.Y + MapDressing.Surroundings) / Tile), 0, _rows - 1);
            return tiles[row * _columns + column];
        }

        // ---- light ----

        private void Light()
        {
            void Shine(Vec2 at, float up, float reach)
            {
                _lightsBy.Add(_lights.Count, at, at, reach);
                _lights.Add(new Vector4(at.X, up, at.Y, reach));
            }
            foreach (Dressing d in _dressing.Items)
                switch (d.Kind)
                {
                    case DressingKind.Lamp: Shine(d.Position + d.Facing * 0.5f, 1.6f, 4.5f); break;
                    case DressingKind.Candles: Shine(d.Position + d.Facing * 0.2f, 0.3f, 2.6f); break;
                    case DressingKind.VigilCandle: Shine(d.Position, 0.2f, 1.25f); break;
                }
            foreach (List<(Vec2 At, float Room)> spots in _spots)
                foreach ((Vec2 at, _) in spots) Shine(at, 1.4f, 5.4f);
        }

        private float Candlelight(Vector3 at)
        {
            float sum = 0f;
            Vec2 ground = MapSpace.ToSim(at);
            foreach (int i in _lightsBy.At(ground.X, ground.Y))
            {
                Vector4 l = _lights[i];
                float x = at.x - l.x, y = at.y - l.y, z = at.z - l.z, far = (x * x + y * y + z * z) / (l.w * l.w);
                if (far < 1f) sum += (1f - far) * (1f - far) * 0.8f;
            }
            return sum;
        }

        // ---- ground ----

        private void LayGround()
        {
            int across = (int)Tile;
            for (int row = 0; row < _rows; row++)
                for (int column = 0; column < _columns; column++)
                {
                    PaintedMesh mesh = _ground[row * _columns + column];
                    mesh.PlaceInWorld();
                    int first = mesh.VertexCount;
                    for (int z = 0; z <= across; z++)
                        for (int x = 0; x <= across; x++)
                        {
                            var at = new Vec2(column * Tile + x - MapDressing.Surroundings, row * Tile + z - MapDressing.Surroundings);
                            (float toEdge, int road) = Road(at);
                            mesh.Colour = Earth(at);
                            mesh.Vertex(MapSpace.ToWorld(at), Vector3.up, new Vector4(toEdge, road, 0f, 0f));
                        }
                    for (int z = 0; z < across; z++)
                        for (int x = 0; x < across; x++)
                        {
                            int a = first + z * (across + 1) + x, b = a + across + 1;
                            mesh.Face(a, b, b + 1);
                            mesh.Face(a, b + 1, a + 1);
                        }
                }
        }

        /// <summary>Metres to the nearest road's edge (below 0 on it), and which: 0 the moat's mud, 1 the king's, 2 the orchard's.</summary>
        private (float ToEdge, int Kind) Road(Vec2 at)
        {
            float best = float.MaxValue;
            int kind = 1;
            foreach (Lane lane in _map.Lanes)
            {
                float far = Geometry.DistanceToPolyline(at, lane.Waypoints);
                if (far >= best) continue;
                best = far;
                DressingKind paved = MapDressing.RoadOf(_map, lane.Waypoints);
                kind = paved == DressingKind.Plank ? 0 : paved == DressingKind.Petals ? 2 : 1;
            }
            return (Mathf.Min(best - MapDressing.RoadHalfWidth, 20f), kind);
        }

        private Color Earth(Vec2 at)
        {
            float north = at.Y - _road;
            Color court = PalaceProps.Hex(0x5B5C50), moat = PalaceProps.Hex(0x54544E), orchard = PalaceProps.Hex(0x646548);
            Color earth = Color.Lerp(Color.Lerp(orchard, court, Mathf.SmoothStep(0f, 1f, (north + 38f) / 24f)), moat, Mathf.SmoothStep(0f, 1f, (north - 20f) / 34f));
            foreach (CampPlacement camp in _map.Camps) earth = Color.Lerp(earth, PalaceProps.Hex(0x4A4238), Near(at, camp.Position, 2f, 3.6f));
            foreach (ObjectivePlacement o in _map.Objectives) earth = Color.Lerp(earth, PalaceProps.Hex(0x4B4742), Near(at, o.Position, 3f, 5.5f));
            float wall = float.MaxValue;
            foreach (int i in _wallsBy.At(at.X, at.Y)) wall = Mathf.Min(wall, Geometry.DistanceToSegment(at, _wallSides[i].A, _wallSides[i].B));
            earth *= 1f - 0.42f * Mathf.Exp(-wall / 0.9f); // dark along the foot of the walls
            float beyond = 0f;
            if (!Geometry.Contains(_map.Boundary, at))
            {
                beyond = float.MaxValue;
                for (int i = 0; i < _map.Boundary.Length; i++) beyond = Mathf.Min(beyond, Geometry.DistanceToSegment(at, _map.Boundary[i], _map.Boundary[(i + 1) % _map.Boundary.Length]));
            }
            return Color.Lerp(earth, PalaceProps.Night * 0.6f, Mathf.SmoothStep(0f, 1f, beyond / 14f)); // the rest of the palace lies in the dark
        }

        private static float Near(Vec2 at, Vec2 middle, float all, float none) => Mathf.InverseLerp(none, all, Vec2.Distance(at, middle));

        // ---- stone ----

        private void BuildWalls()
        {
            for (int w = 0; w < _map.Walls.Count; w++)
            {
                Vec2[] wall = _map.Walls[w];
                PaintedMesh mesh = At(_stone, Middle(wall));
                mesh.PlaceInWorld();
                Vec2[]? room = _rooms[w];
                mesh.Colour = PalaceProps.Stone * 0.95f;
                for (int i = 0; i < wall.Length; i++) Panels(mesh, wall[i], wall[(i + 1) % wall.Length], 0f, MapDressing.WallTop);
                mesh.Colour = PalaceProps.Stone * 1.08f;
                if (room == null)
                {
                    Flat(mesh, wall, MapDressing.WallTop, 3f);
                    continue;
                }
                for (int i = 0; i < wall.Length; i++)
                {
                    int j = (i + 1) % wall.Length;
                    TopOfWall(mesh, wall[i], wall[j], room[i], room[j]);
                }
                mesh.Colour = PalaceProps.Stone * 0.8f;
                for (int i = 0; i < room.Length; i++) Panels(mesh, room[i], room[(i + 1) % room.Length], Floor, MapDressing.WallTop);
                mesh.Colour = PalaceProps.StoneDark * 0.75f;
                Flat(mesh, room, Floor, 2.2f); // in small pieces, so that the light in the middle shows on it
                for (int i = 0; i < _spots[w].Count; i++) PalacePlaces.Furnish(At(_things, _spots[w][i].At), _spots[w][i].At, w + 5 * i, _spots[w][i].Room);
            }
            Kerb();
        }

        /// <summary>Upright stone from one corner to the next, a metre at a time, so that lamps light part of it.</summary>
        private static void Panels(PaintedMesh mesh, Vec2 a, Vec2 b, float low, float high)
        {
            int across = Mathf.Max(1, Mathf.RoundToInt(Vec2.Distance(a, b))), up = Mathf.Max(1, Mathf.RoundToInt((high - low) / 0.8f));
            Vec2 step = (b - a) * (1f / across);
            for (int x = 0; x < across; x++)
                for (int y = 0; y < up; y++)
                {
                    float y0 = Mathf.Lerp(low, high, y / (float)up), y1 = Mathf.Lerp(low, high, (y + 1f) / up);
                    Vec2 p = a + step * x, q = a + step * (x + 1);
                    mesh.Quad(MapSpace.ToWorld(p, y0), MapSpace.ToWorld(p, y1), MapSpace.ToWorld(q, y1), MapSpace.ToWorld(q, y0));
                }
        }

        private static void TopOfWall(PaintedMesh mesh, Vec2 a, Vec2 b, Vec2 innerA, Vec2 innerB)
        {
            int across = Mathf.Max(1, Mathf.RoundToInt(Vec2.Distance(a, b)));
            for (int x = 0; x < across; x++)
            {
                float s = x / (float)across, t = (x + 1f) / across;
                mesh.Quad(MapSpace.ToWorld(a + (b - a) * s, MapDressing.WallTop), MapSpace.ToWorld(innerA + (innerB - innerA) * s, MapDressing.WallTop),
                    MapSpace.ToWorld(innerA + (innerB - innerA) * t, MapDressing.WallTop), MapSpace.ToWorld(a + (b - a) * t, MapDressing.WallTop));
            }
        }

        /// <param name="finest">No side of a triangle is longer than this.</param>
        private static void Flat(PaintedMesh mesh, Vec2[] polygon, float height, float finest)
        {
            var corners = new List<int>();
            MeshData.Triangulate(polygon, corners);
            for (int i = 0; i < corners.Count; i += 3) Flat(mesh, polygon[corners[i]], polygon[corners[i + 1]], polygon[corners[i + 2]], height, finest);
        }

        private static void Flat(PaintedMesh mesh, Vec2 a, Vec2 b, Vec2 c, float height, float finest)
        {
            float ab = Vec2.Distance(a, b), bc = Vec2.Distance(b, c), ca = Vec2.Distance(c, a), longest = Mathf.Max(ab, Mathf.Max(bc, ca));
            if (longest <= finest)
            {
                mesh.Triangle(MapSpace.ToWorld(a, height), MapSpace.ToWorld(b, height), MapSpace.ToWorld(c, height));
                return;
            }
            if (longest == bc) (a, b, c) = (b, c, a);
            else if (longest == ca) (a, b, c) = (c, a, b);
            Vec2 half = (a + b) * 0.5f;
            Flat(mesh, a, half, c, height, finest);
            Flat(mesh, half, b, c, height, finest);
        }

        /// <summary>
        /// The room inside a wall's outline, which may be bent: its sides moved in by the rim. Null if that leaves nowhere
        /// two metres wide, or if the two sides of a narrow part would meet.
        /// </summary>
        public static Vec2[]? Inset(Vec2[] wall)
        {
            int n = wall.Length;
            float turn = Geometry.SignedArea2(wall) > 0f ? 1f : -1f;
            var room = new Vec2[n];
            for (int i = 0; i < n; i++)
            {
                Vec2 before = (wall[i] - wall[(i + n - 1) % n]).Normalized, after = (wall[(i + 1) % n] - wall[i]).Normalized;
                Vec2 inA = new Vec2(-before.Y, before.X) * turn, inB = new Vec2(-after.Y, after.X) * turn;
                float share = 1f + inA.X * inB.X + inA.Y * inB.Y;
                if (share < 0.05f) return null; // as sharp as a needle
                room[i] = wall[i] + (inA + inB) * (Rim / share); // both sides moved in by the rim meet here
            }
            for (int i = 0; i < n; i++)
            {
                Vec2 a = room[i], b = room[(i + 1) % n], was = wall[(i + 1) % n] - wall[i], now = b - a;
                if (now.X * was.X + now.Y * was.Y <= 0f) return null; // turned round
                int parts = Mathf.CeilToInt(now.Length / 0.5f);
                for (int p = 0; p < parts; p++)
                {
                    Vec2 at = a + now * (p / (float)parts);
                    if (!Geometry.Contains(wall, at) || ToOutline(wall, at) < Rim - 0.01f) return null;
                }
            }
            return Spots(room).Count > 0 ? room : null;
        }

        /// <summary>
        /// Where something may stand in a room, and how much room it has all round: the widest place first, then the next at
        /// some distance from it, the more the larger the room. None if it is nowhere two metres wide.
        /// </summary>
        public static List<(Vec2 At, float Room)> Spots(Vec2[] room)
        {
            const float step = 0.5f, least = 0.98f, apart = 9f;
            var all = new List<(Vec2 At, float Room)>();
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (Vec2 p in room) (x0, y0, x1, y1) = (Mathf.Min(x0, p.X), Mathf.Min(y0, p.Y), Mathf.Max(x1, p.X), Mathf.Max(y1, p.Y));
            for (float y = y0; y <= y1; y += step)
                for (float x = x0; x <= x1; x += step)
                {
                    var at = new Vec2(x, y);
                    if (!Geometry.Contains(room, at)) continue;
                    float wide = ToOutline(room, at);
                    if (wide >= least) all.Add((at, wide));
                }
            int most = 1 + (int)(Mathf.Abs(Geometry.SignedArea2(room)) / 2f / 110f);
            var spots = new List<(Vec2 At, float Room)>();
            while (spots.Count < most)
            {
                (Vec2 At, float Room) best = (Vec2.Zero, 0f);
                foreach ((Vec2 at, float wide) in all)
                {
                    bool free = wide > best.Room;
                    for (int i = 0; i < spots.Count && free; i++) free = Vec2.Distance(at, spots[i].At) >= apart;
                    if (free) best = (at, wide);
                }
                if (best.Room == 0f) break;
                spots.Add(best);
            }
            return spots;
        }

        private static float ToOutline(Vec2[] outline, Vec2 at)
        {
            float best = float.MaxValue;
            for (int i = 0; i < outline.Length; i++) best = Mathf.Min(best, Geometry.DistanceToSegment(at, outline[i], outline[(i + 1) % outline.Length]));
            return best;
        }

        private void Kerb()
        {
            float turn = Geometry.SignedArea2(_map.Boundary) > 0f ? 1f : -1f;
            for (int i = 0; i < _map.Boundary.Length; i++)
            {
                Vec2 a = _map.Boundary[i], b = _map.Boundary[(i + 1) % _map.Boundary.Length], along = (b - a).Normalized;
                Vec2 outward = new Vec2(along.Y, -along.X) * turn;
                a -= along * KerbWidth;
                b += along * KerbWidth;
                int parts = Mathf.CeilToInt(Vec2.Distance(a, b) / 4f);
                for (int p = 0; p < parts; p++)
                {
                    Vec2 from = a + (b - a) * (p / (float)parts), to = a + (b - a) * ((p + 1f) / parts);
                    PaintedMesh mesh = At(_stone, from);
                    mesh.PlaceInWorld();
                    mesh.Colour = PalaceProps.Stone * 0.85f;
                    Panels(mesh, from, to, 0f, KerbHeight);
                    mesh.Quad(MapSpace.ToWorld(from, KerbHeight), MapSpace.ToWorld(from + outward * KerbWidth, KerbHeight), MapSpace.ToWorld(to + outward * KerbWidth, KerbHeight), MapSpace.ToWorld(to, KerbHeight));
                    Panels(mesh, from + outward * KerbWidth, to + outward * KerbWidth, 0f, KerbHeight);
                }
            }
        }

        // ---- the places that matter ----

        private void BuildPlaces()
        {
            foreach (TeamSpawn spawn in _map.Spawns) PalacePlaces.Fountain(At(_things, spawn.Position), spawn.Position, spawn.Radius, _colours.SideColour(spawn.Team));
            foreach (StructurePlacement s in _map.Structures)
            {
                bool throne = s.Kind == StructureKind.Throne;
                float radius = _content.Structures.Get(throne ? "throne" : $"bulwark.tier{s.Tier}").Radius;
                PaintedMesh mesh = At(_things, s.Position);
                mesh.Place(s.Position, 0f, new Vec2(0f, -1f), 1f, 0f);
                mesh.Colour = PalaceProps.StoneDark * 0.9f;
                mesh.Ring(new Vector3(0f, 0.055f, 0f), 0f, radius + 0.7f, 24); // over the fountain, where they meet
                mesh.Colour = Color.Lerp(PalaceProps.StoneDark, _colours.SideColour(s.Team), 0.7f);
                mesh.Ring(new Vector3(0f, 0.062f, 0f), radius + 0.35f, radius + 0.5f, 24);
            }
            foreach (ObjectivePlacement o in _map.Objectives)
                if (o.Kind == ObjectiveKind.Crown) PalacePlaces.Dais(At(_things, o.Position), o.Position);
                else if (o.Kind == ObjectiveKind.Hound) PalacePlaces.Lair(At(_things, o.Position), o.Position);
                else PalacePlaces.Pit(At(_things, o.Position), o.Position);
        }

        // ---- the air ----

        /// <summary>Petals over the orchard, ash over the rest: slow, small and few, so that nothing in a fight is hidden.</summary>
        private void FillTheAir()
        {
            const float step = 5f;
            int n = 0;
            for (float y = 1f; y < _map.Height; y += step)
                for (float x = 1f; x < _map.Width; x += step, n++)
                {
                    float phase = n * 0.381966f % 1f;
                    var at = new Vec2(x + 3f * phase, y + 3f * (n * 0.7548777f % 1f));
                    if (!Geometry.Contains(_map.Boundary, at)) continue;
                    bool orchard = at.Y < _road - 19f;
                    PaintedMesh mesh = At(_things, at);
                    mesh.Place(at, 0f, new Vec2(0f, 1f), 1f, phase);
                    mesh.Colour = orchard ? PalaceProps.Rose : PalaceProps.Stone * 0.9f;
                    mesh.Mote(new Vector3(0f, 3.4f, 0f), orchard ? 0.055f : 0.022f, 3.35f, phase);
                    if (orchard) mesh.Mote(new Vector3(1.7f, 3.8f, 1.1f), 0.05f, 3.75f, phase + 0.47f);
                }
        }

        private static Vec2 Middle(Vec2[] polygon)
        {
            Vec2 sum = Vec2.Zero;
            foreach (Vec2 p in polygon) sum += p;
            return sum * (1f / polygon.Length);
        }
    }
}
