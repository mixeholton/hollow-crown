using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Maps
{
    /// <summary>
    /// Loads and validates a map: <c>{ "schema": 1, "id", "size": [w, h], "symmetry", "boundary", "walls", "brush",
    /// "lanes", "spawns", "structures", "camps", "objectives", "passages" }</c>. Points are <c>[x, y]</c> in metres; polygons are
    /// lists of points (either winding; stored counter-clockwise). Every problem is reported at once in a
    /// <see cref="ContentException"/>; a map that loaded is safe to build a match on.
    /// </summary>
    public static partial class MapLoader
    {
        public const int SchemaVersion = 1;

        /// <summary>A Bulwark must stand within this distance of its lane.</summary>
        public const float MaxStructureDistanceFromLane = 4f;
        /// <summary>A Bulwark on no lane guards its team's Throne, and stands no further from it than this.</summary>
        public const float MaxGuardDistanceFromThrone = 12f;

        /// <summary>How close mirrored positions must match for the symmetry check, in metres.</summary>
        public const float SymmetryTolerance = 0.01f;

        public static MapDefinition Load(string json)
        {
            JsonValue root;
            try
            {
                root = JsonReader.Parse(json);
            }
            catch (JsonException e)
            {
                throw new ContentException(new[] { e.Message });
            }

            var errors = new List<string>();
            var r = new ObjectReader(root, "map", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");

            string id = r.RequireString("id");
            Vec2 size = ReadPoint(r, r.RequireArray("size"), "size");
            if (!(size.X > 0f) || !(size.Y > 0f)) r.Error("size must be positive");
            MapSymmetry symmetry = r.OptionalEnum("symmetry", MapSymmetry.None);

            Vec2[] boundary = ReadPolygon(r, r.RequireArray("boundary"), "boundary");
            List<Vec2[]> walls = ReadPolygonList(r, "walls");
            List<Vec2[]> brush = ReadPolygonList(r, "brush");
            List<Lane> lanes = ReadLanes(r);
            List<TeamSpawn> spawns = ReadSpawns(r);
            List<StructurePlacement> structures = ReadStructures(r);
            List<CampPlacement> camps = ReadCamps(r);
            List<ObjectivePlacement> objectives = ReadObjectives(r);
            List<Passage> passages = ReadPassages(r);
            r.ReportUnknownProperties();

            var map = new MapDefinition(id, size.X, size.Y, symmetry, boundary, walls, brush, lanes, spawns, structures, camps, objectives, passages);
            if (errors.Count == 0) Validate(map, errors);
            if (errors.Count > 0) throw new ContentException(errors);
            return map;
        }

        // ------------------------------------------------------------------ reading

        private static Vec2 ReadPoint(ObjectReader r, JsonValue value, string path)
        {
            if (value.Kind != JsonKind.Array || value.Items.Count != 2 ||
                value.Items[0].Kind != JsonKind.Number || value.Items[1].Kind != JsonKind.Number)
            {
                r.Error($"{path} must be a point [x, y]");
                return Vec2.Zero;
            }
            return new Vec2((float)value.Items[0].AsNumber(), (float)value.Items[1].AsNumber());
        }

        private static Vec2 ReadPoint(ObjectReader r, IReadOnlyList<JsonValue> items, string path)
        {
            if (items.Count != 2 || items[0].Kind != JsonKind.Number || items[1].Kind != JsonKind.Number)
            {
                r.Error($"{path} must be [x, y]");
                return Vec2.Zero;
            }
            return new Vec2((float)items[0].AsNumber(), (float)items[1].AsNumber());
        }

        private static Vec2 RequirePoint(ObjectReader r, string name) => ReadPoint(r, r.RequireArray(name), name);

        private static Vec2[] ReadPoints(ObjectReader r, IReadOnlyList<JsonValue> items, string path)
        {
            var points = new Vec2[items.Count];
            for (int i = 0; i < items.Count; i++) points[i] = ReadPoint(r, items[i], $"{path}[{i}]");
            return points;
        }

        private static Vec2[] ReadPolygon(ObjectReader r, IReadOnlyList<JsonValue> items, string path)
        {
            Vec2[] polygon = ReadPoints(r, items, path);
            if (polygon.Length < 3)
            {
                r.Error($"{path} needs at least 3 points");
                return polygon;
            }
            if (!Geometry.IsSimple(polygon)) r.Error($"{path} crosses itself or repeats a point");
            if (Geometry.SignedArea2(polygon) < 0f) Array.Reverse(polygon); // store counter-clockwise
            return polygon;
        }

        private static List<Vec2[]> ReadPolygonList(ObjectReader r, string name)
        {
            var list = new List<Vec2[]>();
            if (!r.Has(name)) return list;
            IReadOnlyList<JsonValue> items = r.RequireArray(name);
            for (int i = 0; i < items.Count; i++)
            {
                string path = $"{name}[{i}]";
                if (items[i].Kind != JsonKind.Array) { r.Error($"{path} must be a list of points"); continue; }
                list.Add(ReadPolygon(r, items[i].Items, path));
            }
            return list;
        }

        private static List<Lane> ReadLanes(ObjectReader r)
        {
            var lanes = new List<Lane>();
            IReadOnlyList<JsonValue> items = r.RequireArray("lanes");
            for (int i = 0; i < items.Count; i++)
            {
                ObjectReader lr = r.Child(items[i], $"lanes[{i}]");
                string id = lr.RequireString("id");
                Vec2[] waypoints = ReadPoints(lr, lr.RequireArray("waypoints"), "waypoints");
                if (waypoints.Length < 2) lr.Error("a lane needs at least 2 waypoints");
                lr.ReportUnknownProperties();
                lanes.Add(new Lane(id, waypoints));
            }
            return lanes;
        }

        private static List<TeamSpawn> ReadSpawns(ObjectReader r)
        {
            var spawns = new List<TeamSpawn>();
            IReadOnlyList<JsonValue> items = r.RequireArray("spawns");
            for (int i = 0; i < items.Count; i++)
            {
                ObjectReader sr = r.Child(items[i], $"spawns[{i}]");
                var spawn = new TeamSpawn(sr.RequireEnum<TeamId>("team"), RequirePoint(sr, "position"), sr.RequireFloat("radius"));
                if (!(spawn.Radius > 0f)) sr.Error("radius must be positive");
                sr.ReportUnknownProperties();
                spawns.Add(spawn);
            }
            return spawns;
        }

        private static List<StructurePlacement> ReadStructures(ObjectReader r)
        {
            var structures = new List<StructurePlacement>();
            IReadOnlyList<JsonValue> items = r.RequireArray("structures");
            for (int i = 0; i < items.Count; i++)
            {
                ObjectReader sr = r.Child(items[i], $"structures[{i}]");
                StructureKind kind = sr.RequireEnum<StructureKind>("kind");
                TeamId team = sr.RequireEnum<TeamId>("team");
                string lane = kind == StructureKind.Bulwark ? sr.OptionalString("lane", "") : ""; // none: it guards the Throne
                int tier = kind == StructureKind.Bulwark ? sr.OptionalInt("tier", 0) : 0;
                if (kind == StructureKind.Bulwark && tier < 1) sr.Error("a Bulwark needs a tier of 1 or more (1 = outermost)");
                structures.Add(new StructurePlacement(kind, team, lane, tier, RequirePoint(sr, "position")));
                sr.ReportUnknownProperties();
            }
            return structures;
        }

        private static List<CampPlacement> ReadCamps(ObjectReader r)
        {
            var camps = new List<CampPlacement>();
            if (!r.Has("camps")) return camps;
            IReadOnlyList<JsonValue> items = r.RequireArray("camps");
            for (int i = 0; i < items.Count; i++)
            {
                ObjectReader cr = r.Child(items[i], $"camps[{i}]");
                var camp = new CampPlacement(cr.RequireString("id"), cr.RequireString("monster"), RequirePoint(cr, "position"),
                    cr.RequireFloat("firstSpawn"), cr.RequireFloat("respawn"));
                if (camp.FirstSpawnSeconds < 0f) cr.Error("firstSpawn cannot be negative");
                if (!(camp.RespawnSeconds > 0f)) cr.Error("respawn must be positive");
                cr.ReportUnknownProperties();
                camps.Add(camp);
            }
            return camps;
        }

        private static List<ObjectivePlacement> ReadObjectives(ObjectReader r)
        {
            var objectives = new List<ObjectivePlacement>();
            if (!r.Has("objectives")) return objectives;
            IReadOnlyList<JsonValue> items = r.RequireArray("objectives");
            for (int i = 0; i < items.Count; i++)
            {
                ObjectReader or = r.Child(items[i], $"objectives[{i}]");
                objectives.Add(new ObjectivePlacement(or.RequireEnum<ObjectiveKind>("kind"), RequirePoint(or, "position")));
                or.ReportUnknownProperties();
            }
            return objectives;
        }

        // ------------------------------------------------------------------ validation

        private static void Validate(MapDefinition map, List<string> errors)
        {
            foreach (Vec2 p in map.Boundary)
                if (p.X < 0f || p.Y < 0f || p.X > map.Width || p.Y > map.Height)
                    errors.Add($"boundary point {p} is outside the map size");

            for (int w = 0; w < map.Walls.Count; w++)
                foreach (Vec2 p in map.Walls[w])
                    if (!Geometry.Contains(map.Boundary, p)) { errors.Add($"walls[{w}] reaches outside the boundary at {p}"); break; }

            for (int b = 0; b < map.Brush.Count; b++)
                foreach (Vec2 p in map.Brush[b])
                    if (!map.IsWalkable(p)) { errors.Add($"brush[{b}] has a point {p} that is not walkable"); break; }

            ValidateLanes(map, errors);

            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            {
                int count = 0;
                foreach (TeamSpawn s in map.Spawns)
                    if (s.Team == team) count++;
                if (count != 1) errors.Add($"{team} needs exactly one spawn (found {count})");
                int thrones = 0;
                foreach (StructurePlacement s in map.Structures)
                    if (s.Team == team && s.Kind == StructureKind.Throne) thrones++;
                if (thrones != 1) errors.Add($"{team} needs exactly one Throne (found {thrones})");
            }
            foreach (TeamSpawn s in map.Spawns)
            {
                if (s.Team == TeamId.Neutral) errors.Add("spawns: a spawn must belong to Team1 or Team2");
                if (!map.IsWalkable(s.Position)) errors.Add($"spawns: {s.Team} spawn at {s.Position} is not walkable");
            }

            var structureKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (StructurePlacement s in map.Structures)
            {
                bool guard = s.Kind == StructureKind.Bulwark && s.Lane.Length == 0;
                string name = s.Kind == StructureKind.Throne ? $"{s.Team} Throne"
                    : guard ? $"{s.Team} Bulwark tier {s.Tier} of the Throne at {s.Position}" : $"{s.Team} {s.Lane} Bulwark tier {s.Tier}";
                if (s.Team == TeamId.Neutral) errors.Add($"structures: {name} must belong to Team1 or Team2");
                if (!structureKeys.Add(name)) errors.Add($"structures: duplicate {name}");
                if (!map.IsWalkable(s.Position)) errors.Add($"structures: {name} at {s.Position} is not walkable");
                if (guard && !NearItsThrone(map, s))
                    errors.Add($"structures: {name} is on no lane and more than {MaxGuardDistanceFromThrone} m from its Throne");
                if (s.Kind != StructureKind.Bulwark || guard) continue;
                Lane? lane = map.FindLane(s.Lane);
                if (lane == null) errors.Add($"structures: {name} names unknown lane \"{s.Lane}\"");
                else if (Geometry.DistanceToPolyline(s.Position, lane.Waypoints) > MaxStructureDistanceFromLane)
                    errors.Add($"structures: {name} at {s.Position} is more than {MaxStructureDistanceFromLane} m from its lane");
            }

            var campIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (CampPlacement c in map.Camps)
            {
                if (!campIds.Add(c.Id)) errors.Add($"camps: duplicate id \"{c.Id}\"");
                if (!map.IsWalkable(c.Position)) errors.Add($"camps: \"{c.Id}\" at {c.Position} is not walkable");
            }
            foreach (ObjectivePlacement o in map.Objectives)
                if (!map.IsWalkable(o.Position)) errors.Add($"objectives: {o.Kind} at {o.Position} is not walkable");

            ValidatePassages(map, errors);
            if (map.Symmetry != MapSymmetry.None) ValidateSymmetry(map, errors);
        }

        private static void ValidateLanes(MapDefinition map, List<string> errors)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (Lane lane in map.Lanes)
            {
                if (!ids.Add(lane.Id)) errors.Add($"lanes: duplicate id \"{lane.Id}\"");
                for (int i = 0; i < lane.Waypoints.Length; i++)
                    if (!map.IsWalkable(lane.Waypoints[i])) errors.Add($"lanes: \"{lane.Id}\" waypoint {i} at {lane.Waypoints[i]} is not walkable");
                for (int i = 0; i + 1 < lane.Waypoints.Length; i++)
                {
                    Vec2 a = lane.Waypoints[i], b = lane.Waypoints[i + 1];
                    for (int w = 0; w < map.Walls.Count; w++)
                        if (Geometry.SegmentCrossesPolygon(a, b, map.Walls[w]))
                            errors.Add($"lanes: \"{lane.Id}\" segment {i} ({a} to {b}) runs through walls[{w}]");
                }
            }
        }

        /// <summary>
        /// Fairness: the map's symmetry (<see cref="MapDefinition.Mirror"/>: a 180° turn about the centre, or a reflection
        /// across the vertical centre line) must map every wall, brush patch, camp and objective onto one of the same
        /// kind, every Team1 structure and spawn onto the matching Team2 one, and every lane onto a lane walked the
        /// other way (under a reflection, itself). The two teams' structures must also be listed in matching order.
        /// </summary>
        private static void ValidateSymmetry(MapDefinition map, List<string> errors)
        {
            for (int i = 0; i < map.Walls.Count; i++)
                if (!HasMirroredPolygon(map, map.Walls[i], map.Walls)) errors.Add($"symmetry: walls[{i}] has no mirrored wall");
            for (int i = 0; i < map.Brush.Count; i++)
                if (!HasMirroredPolygon(map, map.Brush[i], map.Brush)) errors.Add($"symmetry: brush[{i}] has no mirrored brush");

            foreach (Lane lane in map.Lanes)
            {
                bool found = false;
                foreach (Lane other in map.Lanes)
                    if (IsMirroredReversed(map, lane.Waypoints, other.Waypoints)) { found = true; break; }
                if (!found) errors.Add($"symmetry: lane \"{lane.Id}\" has no mirrored lane");
            }

            foreach (TeamSpawn s in map.Spawns)
            {
                bool found = false;
                foreach (TeamSpawn o in map.Spawns)
                    if (o.Team != s.Team && Near(map.Mirror(s.Position), o.Position) && o.Radius == s.Radius) found = true;
                if (!found) errors.Add($"symmetry: {s.Team} spawn has no mirrored spawn");
            }

            foreach (StructurePlacement s in map.Structures)
            {
                bool found = false;
                foreach (StructurePlacement o in map.Structures)
                {
                    if (o.Kind != s.Kind || o.Team == s.Team || o.Tier != s.Tier || !Near(map.Mirror(s.Position), o.Position)) continue;
                    // A Bulwark's mirror guards the mirrored lane.
                    if (s.Kind == StructureKind.Bulwark && !LanesMirror(map, s.Lane, o.Lane)) continue;
                    found = true;
                }
                if (!found) errors.Add($"symmetry: {s.Team} {s.Kind} {s.Lane} tier {s.Tier} at {s.Position} has no mirrored structure");
            }

            // Structures spawn in list order and target ties go to the earlier spawn (Unit.TeamSerial), so the k-th
            // Team1 structure must be the mirror of the k-th Team2 one, not merely have a mirror somewhere.
            var team1 = new List<StructurePlacement>();
            var team2 = new List<StructurePlacement>();
            foreach (StructurePlacement s in map.Structures)
                (s.Team == TeamId.Team1 ? team1 : team2).Add(s);
            for (int k = 0; k < Math.Min(team1.Count, team2.Count); k++)
            {
                StructurePlacement a = team1[k], b = team2[k];
                bool twins = a.Kind == b.Kind && a.Tier == b.Tier && Near(map.Mirror(a.Position), b.Position) &&
                             (a.Kind != StructureKind.Bulwark || LanesMirror(map, a.Lane, b.Lane));
                if (!twins)
                    errors.Add($"symmetry: structures out of order: Team1's #{k + 1} ({a.Kind} {a.Lane} tier {a.Tier} at {a.Position}) " +
                               $"and Team2's #{k + 1} ({b.Kind} {b.Lane} tier {b.Tier} at {b.Position}) are not mirror images; list them in the same order");
            }

            foreach (CampPlacement c in map.Camps)
            {
                bool found = false;
                foreach (CampPlacement o in map.Camps)
                    if (o.Monster == c.Monster && Near(map.Mirror(c.Position), o.Position) &&
                        o.FirstSpawnSeconds == c.FirstSpawnSeconds && o.RespawnSeconds == c.RespawnSeconds) found = true;
                if (!found) errors.Add($"symmetry: camp \"{c.Id}\" has no mirrored camp");
            }

            foreach (ObjectivePlacement ob in map.Objectives)
            {
                bool found = false;
                foreach (ObjectivePlacement o in map.Objectives)
                    if (o.Kind == ob.Kind && Near(map.Mirror(ob.Position), o.Position)) found = true;
                if (!found) errors.Add($"symmetry: {ob.Kind} at {ob.Position} has no mirrored {ob.Kind} (put it at the centre or add a pair)");
            }
        }

        private static bool NearItsThrone(MapDefinition map, StructurePlacement guard)
        {
            foreach (StructurePlacement s in map.Structures)
                if (s.Kind == StructureKind.Throne && s.Team == guard.Team && Vec2.Distance(s.Position, guard.Position) <= MaxGuardDistanceFromThrone) return true;
            return false;
        }

        private static bool LanesMirror(MapDefinition map, string laneA, string laneB)
        {
            if (laneA.Length == 0 && laneB.Length == 0) return true; // both guard a Throne
            Lane? a = map.FindLane(laneA), b = map.FindLane(laneB);
            return a != null && b != null && IsMirroredReversed(map, a.Waypoints, b.Waypoints);
        }

        private static bool IsMirroredReversed(MapDefinition map, Vec2[] a, Vec2[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (!Near(map.Mirror(a[i]), b[b.Length - 1 - i])) return false;
            return true;
        }

        private static bool HasMirroredPolygon(MapDefinition map, Vec2[] polygon, IReadOnlyList<Vec2[]> candidates)
        {
            foreach (Vec2[] other in candidates)
            {
                if (other.Length != polygon.Length) continue;
                bool all = true;
                foreach (Vec2 p in polygon)
                {
                    Vec2 m = map.Mirror(p);
                    bool hit = false;
                    foreach (Vec2 q in other)
                        if (Near(m, q)) { hit = true; break; }
                    if (!hit) { all = false; break; }
                }
                if (all) return true;
            }
            return false;
        }

        private static bool Near(Vec2 a, Vec2 b) => Vec2.Distance(a, b) <= SymmetryTolerance;
    }
}
