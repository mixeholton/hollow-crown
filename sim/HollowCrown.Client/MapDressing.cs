using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// What stands on a map beside its walls (M7), worked out from the map the sim runs on, so that the picture can never
    /// say something else than the match: what looks as if it stopped you stands only where nobody can walk (against a wall,
    /// on top of one, beyond the grounds), and where people walk nothing is higher than <see cref="LowTop"/>, except the
    /// tall grass, which is exactly the sim's brush. Nothing hides ground behind it that its wall did not hide. The two
    /// halves are mirrored like the map. The same map gives the same dressing on every computer. Made once.
    /// </summary>
    public sealed class MapDressing
    {
        /// <summary>The highest thing on ground people walk on: over the feet, under the knees.</summary>
        public const float LowTop = 0.25f;
        /// <summary>A wall is this high, and its battlement up to <see cref="WallHeight"/>.</summary>
        public const float WallTop = 2.5f, WallHeight = 3f;
        /// <summary>Half the width of the road drawn along a lane.</summary>
        public const float RoadHalfWidth = 2.5f;
        /// <summary>How far beyond the grounds the palace goes on; the camera sees no farther than about this.</summary>
        public const float Surroundings = 22f;
        /// <summary>
        /// Ground hidden behind something, in metres for each metre of its height, at the top of the player's picture, where
        /// it is seen flattest: 56 degrees down in the middle, 36 there (PlayerCamera).
        /// </summary>
        public const float HiddenPerMetre = 1.38f;

        private readonly MapDefinition _map;
        private readonly bool _mirrored;
        private readonly List<Dressing> _items = new List<Dressing>(10240);

        private MapDressing(MapDefinition map)
        {
            _map = map;
            _mirrored = map.Symmetry == MapSymmetry.Reflection;
        }

        public IReadOnlyList<Dressing> Items => _items;

        /// <summary>The height of a piece of the usual size, in metres.</summary>
        public static float HeightOf(DressingKind kind) => kind switch
        {
            DressingKind.Grass => 0.2f,
            DressingKind.TallGrass => 0.85f,
            DressingKind.Flagstone => 0.03f,
            DressingKind.Plank => 0.04f,
            DressingKind.Petals => 0.02f,
            DressingKind.Rubble => 0.2f,
            DressingKind.Candles => 0.45f,
            DressingKind.Lamp => 0.55f,
            DressingKind.Banner => 1.7f,
            DressingKind.Merlon => WallHeight - WallTop,
            DressingKind.Raven => 0.3f,
            DressingKind.VigilCandle => 0.2f,
            DressingKind.Chain => 0.08f,
            DressingKind.Bones => 0.12f,
            DressingKind.Tree => 5f,
            DressingKind.Arch => 6f,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        public static MapDressing Build(MapDefinition map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var dressing = new MapDressing(map);
            dressing.DressWalls();
            dressing.DressRoads();
            dressing.DressGround();
            dressing.DressBrush();
            dressing.DressPlaces();
            dressing.DressSurroundings();
            return dressing;
        }

        /// <summary>One stream of chance for each part, so that a change to one leaves the others as they were.</summary>
        private static Pcg32 Chance(ulong part) => new Pcg32(0x484F4C4C4F57UL, part);

        /// <summary>The piece, and its mirror image on the other half; on a mirrored map only the west half is worked out.</summary>
        private void Add(DressingKind kind, Vec2 at, float foot, Vec2 facing, float scale, Pcg32 chance, TeamId team = TeamId.Neutral)
        {
            float phase = chance.NextFloat(), other = chance.NextFloat();
            if (!_mirrored)
            {
                _items.Add(new Dressing(kind, at, foot, facing, scale, phase, team));
                return;
            }
            const float middle = 0.3f; // its image would stand in it
            if (at.X > _map.Width * 0.5f - middle) return;
            TeamId across = team == TeamId.Team1 ? TeamId.Team2 : team == TeamId.Team2 ? TeamId.Team1 : team;
            _items.Add(new Dressing(kind, at, foot, facing, scale, phase, team));
            _items.Add(new Dressing(kind, _map.Mirror(at), foot, _map.MirrorOffset(facing), scale, other, across));
        }

        private static Vec2 AnyWay(Pcg32 chance)
        {
            double angle = 2.0 * Math.PI * chance.NextFloat();
            return new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle));
        }

        // ---- walls ----

        private void DressWalls()
        {
            Pcg32 teeth = Chance(1), hung = Chance(2), foot = Chance(3), birds = Chance(4);
            foreach (Vec2[] wall in _map.Walls)
            {
                float turn = Geometry.SignedArea2(wall) > 0f ? 1f : -1f;
                for (int i = 0; i < wall.Length; i++)
                {
                    Vec2 a = wall[i], b = wall[(i + 1) % wall.Length];
                    float length = Vec2.Distance(a, b);
                    if (length < 1f) continue;
                    Vec2 along = (b - a) * (1f / length), outward = new Vec2(along.Y, -along.X) * turn;
                    Battlement(wall, a, along, outward, length, teeth);
                    HangOn(a, along, outward, length, hung);
                    LayAtFoot(a, along, outward, length, foot);
                }
                Vec2 perch = Perch(wall, birds.NextInt(wall.Length), turn);
                if (birds.NextFloat() < 0.6f && Geometry.Contains(wall, perch)) Add(DressingKind.Raven, perch, WallTop, AnyWay(birds), 1f, birds);
            }
        }

        /// <summary>On top of a wall, in from one of its corners. The wall may be bent, so its middle can lie outside it.</summary>
        private static Vec2 Perch(Vec2[] wall, int corner, float turn)
        {
            Vec2 at = wall[corner], before = (at - wall[(corner + wall.Length - 1) % wall.Length]).Normalized, after = (wall[(corner + 1) % wall.Length] - at).Normalized;
            Vec2 inward = new Vec2(-before.Y - after.Y, before.X + after.X) * turn;
            return inward.LengthSquared > 0f ? at + inward.Normalized * 0.6f : at; // on the rim, not over the room within
        }

        private void Battlement(Vec2[] wall, Vec2 a, Vec2 along, Vec2 outward, float length, Pcg32 chance)
        {
            const float step = 1.3f, inset = 0.3f;
            int teeth = Math.Max(1, (int)(length / step));
            for (int t = 0; t < teeth; t++)
            {
                bool fallen = chance.NextFloat() < 0.22f;
                float size = chance.Range(0.55f, 1f);
                if (fallen) continue;
                Vec2 at = a + along * (length * (t + 0.5f) / teeth) - outward * inset;
                if (Geometry.Contains(wall, at)) Add(DressingKind.Merlon, at, WallTop, outward, size, chance); // a sharp corner has no room for one
            }
        }

        /// <summary>Banners and lamps by turns, on the sides the player sees: the camera always looks north.</summary>
        private void HangOn(Vec2 a, Vec2 along, Vec2 outward, float length, Pcg32 chance)
        {
            const float step = 3f, off = 0.12f;
            if (outward.Y > 0.5f) return;
            int places = (int)(length / step);
            for (int p = 0; p < places; p++)
            {
                Vec2 at = a + along * (length * (p + 0.5f) / places) + outward * off;
                bool banner = p % 2 == places / 2 % 2, there = chance.NextFloat() < 0.85f;
                float size = chance.Range(0.85f, 1f);
                if (!there || !OnGrounds(at)) continue;
                if (banner) Add(DressingKind.Banner, at, WallTop - 0.1f - HeightOf(DressingKind.Banner) * size, outward, size, chance, SideAt(at));
                else Add(DressingKind.Lamp, at, 1.5f, outward, size, chance);
            }
        }

        private void LayAtFoot(Vec2 a, Vec2 along, Vec2 outward, float length, Pcg32 chance)
        {
            const float step = 1.6f;
            for (float s = step * 0.5f; s < length; s += step)
            {
                // So close that nobody walks there, along a slanted wall either: the grid's cells are square.
                float what = chance.NextFloat(), size = chance.Range(0.7f, 1f), off = chance.Range(0.18f, 0.24f);
                Vec2 at = a + along * (s + chance.Range(-0.4f, 0.4f)) + outward * off;
                if (what > 0.5f || !OnGrounds(at)) continue;
                Add(what < 0.16f ? DressingKind.Candles : DressingKind.Rubble, at, 0f, outward, size, chance);
            }
        }

        // ---- ground ----

        private void DressRoads()
        {
            Pcg32 chance = Chance(5);
            for (int lane = 0; lane < _map.Lanes.Count; lane++)
            {
                DressingKind kind = RoadOf(_map, _map.Lanes[lane].Waypoints);
                Vec2[] way = _map.Lanes[lane].Waypoints;
                float along = kind == DressingKind.Plank ? 0.9f : 1.25f, across = kind == DressingKind.Plank ? 5f : 1.25f;
                float kept = kind == DressingKind.Petals ? 0.3f : kind == DressingKind.Plank ? 0.55f : 0.7f;
                for (int i = 0; i + 1 < way.Length; i++)
                {
                    float length = Vec2.Distance(way[i], way[i + 1]);
                    Vec2 ahead = (way[i + 1] - way[i]) * (1f / length), side = new Vec2(-ahead.Y, ahead.X);
                    int rows = (int)(length / along), columns = (int)(2f * RoadHalfWidth / across);
                    for (int r = 0; r < rows; r++)
                        for (int c = 0; c < columns; c++)
                        {
                            bool there = chance.NextFloat() < kept;
                            float size = chance.Range(0.75f, 1f), lean = chance.Range(-0.12f, 0.12f);
                            Vec2 at = way[i] + ahead * (length * (r + 0.5f + chance.Range(-0.1f, 0.1f)) / rows)
                                + side * ((c + 0.5f) * across - RoadHalfWidth + chance.Range(-0.1f, 0.1f));
                            if (there && IsBare(at)) Add(kind, at, 0f, (ahead + side * lean).Normalized, size, chance);
                        }
                }
            }
        }

        /// <summary>What a road is made of: slabs in the middle, planks on the northern one, petals on the southern.</summary>
        public static DressingKind RoadOf(MapDefinition map, Vec2[] way)
        {
            float north = -way[0].Y; // of the line between the lane's two ends, which lie by the Thrones
            foreach (Vec2 p in way) north += p.Y / way.Length;
            float apart = map.Height * 0.1f;
            return north > apart ? DressingKind.Plank : north < -apart ? DressingKind.Petals : DressingKind.Flagstone;
        }

        private void DressGround()
        {
            const float step = 1.6f;
            Pcg32 chance = Chance(6);
            for (float y = step * 0.5f; y < _map.Height; y += step)
                for (float x = step * 0.5f; x < _map.Width; x += step)
                {
                    var at = new Vec2(x + chance.Range(-0.7f, 0.7f), y + chance.Range(-0.7f, 0.7f));
                    float what = chance.NextFloat(), size = chance.Range(0.6f, 1.2f);
                    if (what > 0.42f || !IsBare(at) || !_map.IsWalkable(at) || OnRoad(at, 0.2f) || InBrush(at)) continue;
                    // More petals the closer to the queen's trees, in the south.
                    bool petals = what < 0.18f * (1f - at.Y / (_map.Height * 0.4f));
                    Add(petals ? DressingKind.Petals : DressingKind.Grass, at, 0f, AnyWay(chance), size, chance);
                }
        }

        private void DressBrush()
        {
            const float step = 0.57f, edge = 0.18f;
            Pcg32 chance = Chance(7);
            foreach (Vec2[] patch in _map.Brush)
            {
                (Vec2 low, Vec2 high) = Bounds(patch);
                int columns = (int)Math.Ceiling((high.X - low.X - 2f * edge) / step), rows = (int)Math.Ceiling((high.Y - low.Y - 2f * edge) / step);
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= columns; c++)
                    {
                        // To the very edge: what looks like grass is brush, and what is brush looks like grass.
                        var at = new Vec2(low.X + edge + (high.X - low.X - 2f * edge) * c / columns, low.Y + edge + (high.Y - low.Y - 2f * edge) * r / rows);
                        at += new Vec2(chance.Range(-0.1f, 0.1f), chance.Range(-0.1f, 0.1f));
                        float size = chance.Range(0.75f, 1.05f);
                        if (Geometry.Contains(patch, at) && !BySlant(patch, at)) Add(DressingKind.TallGrass, at, 0f, AnyWay(chance), size, chance);
                    }
                HedgeSlants(patch, step, edge, chance);
            }
        }

        private static bool IsSlanted(Vec2 way) => Math.Min(Math.Abs(way.X), Math.Abs(way.Y)) >= 0.05f * way.Length;

        /// <summary>So near a slanted side that the row along it covers it.</summary>
        private static bool BySlant(Vec2[] patch, Vec2 at)
        {
            for (int i = 0; i < patch.Length; i++)
            {
                Vec2 a = patch[i], b = patch[(i + 1) % patch.Length];
                if (IsSlanted(b - a) && Geometry.DistanceToSegment(at, a, b) < 0.36f) return true;
            }
            return false;
        }

        /// <summary>Rows and columns leave gaps along a slanted side: a row of its own there.</summary>
        private void HedgeSlants(Vec2[] patch, float step, float edge, Pcg32 chance)
        {
            float turn = Geometry.SignedArea2(patch) > 0f ? 1f : -1f;
            for (int i = 0; i < patch.Length; i++)
            {
                Vec2 a = patch[i], way = patch[(i + 1) % patch.Length] - a;
                if (!IsSlanted(way)) continue;
                Vec2 inward = new Vec2(-way.Y, way.X).Normalized * turn;
                int clumps = (int)Math.Ceiling(way.Length / (0.8f * step));
                for (int c = 0; c < clumps; c++)
                {
                    Vec2 at = a + way * ((c + 0.5f + chance.Range(-0.1f, 0.1f)) / clumps) + inward * edge;
                    float size = chance.Range(0.75f, 1.05f);
                    if (Geometry.Contains(patch, at)) Add(DressingKind.TallGrass, at, 0f, AnyWay(chance), size, chance);
                }
            }
        }

        private void DressPlaces()
        {
            Pcg32 chance = Chance(8);
            foreach (ObjectivePlacement place in _map.Objectives)
            {
                bool crown = place.Kind == ObjectiveKind.Crown;
                DressingKind round = crown ? DressingKind.VigilCandle : place.Kind == ObjectiveKind.Gaoler ? DressingKind.Chain : DressingKind.Bones;
                Ring(round, place.Position, crown ? 3.2f : 3.6f, crown ? 18 : 10, 0.15f, chance);
            }
            foreach (CampPlacement camp in _map.Camps) Ring(DressingKind.Bones, camp.Position, 2.9f, 7, 0.5f, chance);
        }

        private void Ring(DressingKind kind, Vec2 centre, float radius, int count, float loose, Pcg32 chance)
        {
            for (int i = 0; i < count; i++)
            {
                double angle = 2.0 * Math.PI * (i + 0.5 + loose * (chance.NextFloat() - 0.5f)) / count;
                var outward = new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle));
                Vec2 at = centre + outward * (radius + loose * chance.Range(-0.6f, 0.6f));
                float size = chance.Range(0.8f, 1.2f);
                if (_map.IsWalkable(at)) Add(kind, at, 0f, outward, size, chance);
            }
        }

        // ---- beyond the grounds ----

        private void DressSurroundings()
        {
            const float step = 4.5f, gap = 2.6f; // half an arch, and a little
            Pcg32 chance = Chance(9);
            for (float y = -Surroundings; y < _map.Height + Surroundings; y += step)
                for (float x = -Surroundings; x < _map.Width + Surroundings; x += step)
                {
                    var at = new Vec2(x + chance.Range(0f, 3f), y + chance.Range(0f, 3f));
                    float what = chance.NextFloat(), size = chance.Range(0.7f, 1.15f);
                    DressingKind kind = at.Y < _map.Height * 0.5f ? DressingKind.Tree : DressingKind.Arch;
                    if (what > (kind == DressingKind.Tree ? 0.7f : 0.4f)) continue;
                    float hides = HeightOf(kind) * size * HiddenPerMetre;
                    if (!StandsBeyond(at, gap, hides)) continue;
                    Add(kind, at, 0f, kind == DressingKind.Arch ? new Vec2(0f, -1f) : AnyWay(chance), size, chance);
                }
        }

        /// <summary>Whether something there is off the grounds, near enough to be seen, and hides none of them behind it.</summary>
        private bool StandsBeyond(Vec2 at, float gap, float hides)
        {
            float far = ToEdge(at);
            if (far < gap || far > Surroundings) return false;
            for (float up = 0f; up < hides + gap; up += 0.5f)
                if (Geometry.Contains(_map.Boundary, new Vec2(at.X, at.Y + up))) return false;
            return true;
        }

        private float ToEdge(Vec2 at)
        {
            Vec2[] edge = _map.Boundary;
            float best = float.MaxValue;
            for (int i = 0; i < edge.Length; i++) best = Math.Min(best, Geometry.DistanceToSegment(at, edge[i], edge[(i + 1) % edge.Length]));
            return best;
        }

        // ---- where ----

        /// <summary>Inside the grounds and in no wall: what hangs on one wall must not be stuck in another.</summary>
        private bool OnGrounds(Vec2 at) => _map.IsWalkable(at);

        /// <summary>No fountain, structure, camp or objective there: their own ground is kept clear.</summary>
        private bool IsBare(Vec2 at)
        {
            foreach (TeamSpawn spawn in _map.Spawns)
                if (Vec2.Distance(at, spawn.Position) < spawn.Radius + 0.5f) return false;
            foreach (StructurePlacement s in _map.Structures)
                if (Vec2.Distance(at, s.Position) < (s.Kind == StructureKind.Throne ? 3.5f : 2.2f)) return false;
            foreach (ObjectivePlacement o in _map.Objectives)
                if (Vec2.Distance(at, o.Position) < 4.2f) return false;
            foreach (CampPlacement camp in _map.Camps)
                if (Vec2.Distance(at, camp.Position) < 3.4f) return false;
            return true;
        }

        private bool OnRoad(Vec2 at, float margin)
        {
            foreach (Lane lane in _map.Lanes)
                if (Geometry.DistanceToPolyline(at, lane.Waypoints) < RoadHalfWidth + margin) return true;
            return false;
        }

        private bool InBrush(Vec2 at)
        {
            foreach (Vec2[] patch in _map.Brush)
                if (Geometry.Contains(patch, at)) return true;
            return false;
        }

        /// <summary>Whose banners hang there: the nearer base's, but nobody's in the fifth of the map between them.</summary>
        private TeamId SideAt(Vec2 at)
        {
            float to1 = float.MaxValue, to2 = float.MaxValue;
            foreach (TeamSpawn spawn in _map.Spawns)
            {
                float far = Vec2.Distance(at, spawn.Position);
                if (spawn.Team == TeamId.Team1) to1 = Math.Min(to1, far);
                else if (spawn.Team == TeamId.Team2) to2 = Math.Min(to2, far);
            }
            float between = _map.Width * 0.2f;
            return to1 + between < to2 ? TeamId.Team1 : to2 + between < to1 ? TeamId.Team2 : TeamId.Neutral;
        }

        private static Vec2 Middle(Vec2[] polygon)
        {
            Vec2 sum = Vec2.Zero;
            foreach (Vec2 p in polygon) sum += p;
            return sum * (1f / polygon.Length);
        }

        private static (Vec2 Low, Vec2 High) Bounds(Vec2[] polygon)
        {
            Vec2 low = polygon[0], high = polygon[0];
            foreach (Vec2 p in polygon)
            {
                low = new Vec2(Math.Min(low.X, p.X), Math.Min(low.Y, p.Y));
                high = new Vec2(Math.Max(high.X, p.X), Math.Max(high.Y, p.Y));
            }
            return (low, high);
        }
    }
}
