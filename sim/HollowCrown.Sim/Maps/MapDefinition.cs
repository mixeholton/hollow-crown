using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Maps
{
    public enum MapSymmetry : byte
    {
        /// <summary>No fairness check.</summary>
        None,
        /// <summary>A 180° turn about the centre maps the map onto itself with the teams swapped.</summary>
        Point,
        /// <summary>
        /// A reflection across the vertical centre line maps the map onto itself with the teams swapped, and every lane
        /// onto itself walked the other way. Fair when both teams send a role to the same lane (bots do, §6.1): the
        /// two halves of every lane, and the jungle beside them, are equal.
        /// </summary>
        Reflection,
    }

    public enum StructureKind : byte { Bulwark, Throne }

    public enum ObjectiveKind : byte
    {
        /// <summary>The Hollow Crown's dais (BLUEPRINT §13).</summary>
        Crown,
        /// <summary>A pit the Gaoler, the siege objective, appears in.</summary>
        Gaoler,
        /// <summary>A pit the King's Hound, whose gift lasts, appears in.</summary>
        Hound,
    }

    /// <summary>A road from Team1's base to Team2's base that Levies walk.</summary>
    public sealed class Lane
    {
        public Lane(string id, Vec2[] waypoints)
        {
            Id = id;
            Waypoints = waypoints;
        }

        public string Id { get; }
        /// <summary>From Team1's end to Team2's end; Team2's Levies walk it backwards.</summary>
        public Vec2[] Waypoints { get; }
    }

    public readonly struct TeamSpawn
    {
        public readonly TeamId Team;
        public readonly Vec2 Position;
        /// <summary>The fountain: Claimants appear and heal inside it.</summary>
        public readonly float Radius;

        public TeamSpawn(TeamId team, Vec2 position, float radius)
        {
            Team = team;
            Position = position;
            Radius = radius;
        }
    }

    public readonly struct StructurePlacement
    {
        public readonly StructureKind Kind;
        public readonly TeamId Team;
        /// <summary>Lane id for a Bulwark on a lane; empty for one that guards the Throne, and for the Throne.</summary>
        public readonly string Lane;
        /// <summary>1 = outermost Bulwark; 0 for the Throne.</summary>
        public readonly int Tier;
        public readonly Vec2 Position;

        public StructurePlacement(StructureKind kind, TeamId team, string lane, int tier, Vec2 position)
        {
            Kind = kind;
            Team = team;
            Lane = lane;
            Tier = tier;
            Position = position;
        }
    }

    public readonly struct CampPlacement
    {
        public readonly string Id;
        /// <summary>Unit id of the monster group (defined with the jungle in M3).</summary>
        public readonly string Monster;
        public readonly Vec2 Position;
        public readonly float FirstSpawnSeconds;
        public readonly float RespawnSeconds;

        public CampPlacement(string id, string monster, Vec2 position, float firstSpawnSeconds, float respawnSeconds)
        {
            Id = id;
            Monster = monster;
            Position = position;
            FirstSpawnSeconds = firstSpawnSeconds;
            RespawnSeconds = respawnSeconds;
        }
    }

    public readonly struct ObjectivePlacement
    {
        public readonly ObjectiveKind Kind;
        public readonly Vec2 Position;

        public ObjectivePlacement(ObjectiveKind kind, Vec2 position)
        {
            Kind = kind;
            Position = position;
        }
    }

    /// <summary>
    /// Everything static about a map, loaded once from JSON by <see cref="MapLoader"/> (docs/BLUEPRINT.md §8).
    /// Metres; +X east, +Y north. Walls are solid; everything inside the boundary and outside walls is walkable.
    /// The navigation mesh is generated from the walls, never authored, so it cannot go stale.
    /// </summary>
    public sealed class MapDefinition
    {
        internal MapDefinition(string id, float width, float height, MapSymmetry symmetry, Vec2[] boundary,
            IReadOnlyList<Vec2[]> walls, IReadOnlyList<Vec2[]> brush, IReadOnlyList<Lane> lanes, IReadOnlyList<TeamSpawn> spawns,
            IReadOnlyList<StructurePlacement> structures, IReadOnlyList<CampPlacement> camps, IReadOnlyList<ObjectivePlacement> objectives, IReadOnlyList<Passage> passages)
        {
            Passages = passages;
            Id = id;
            Width = width;
            Height = height;
            Symmetry = symmetry;
            Boundary = boundary;
            Walls = walls;
            Brush = brush;
            Lanes = lanes;
            Spawns = spawns;
            Structures = structures;
            Camps = camps;
            Objectives = objectives;
        }

        public string Id { get; }
        public float Width { get; }
        public float Height { get; }
        public MapSymmetry Symmetry { get; }
        public Vec2 Centre => new Vec2(Width * 0.5f, Height * 0.5f);
        /// <summary>Outer edge of the walkable area, counter-clockwise.</summary>
        public Vec2[] Boundary { get; }
        /// <summary>Solid obstacles, each counter-clockwise. May overlap.</summary>
        public IReadOnlyList<Vec2[]> Walls { get; }
        /// <summary>Tall grass: walkable, blocks vision from outside (fog of war, M3).</summary>
        public IReadOnlyList<Vec2[]> Brush { get; }
        public IReadOnlyList<Lane> Lanes { get; }
        public IReadOnlyList<TeamSpawn> Spawns { get; }
        public IReadOnlyList<StructurePlacement> Structures { get; }
        public IReadOnlyList<CampPlacement> Camps { get; }
        public IReadOnlyList<ObjectivePlacement> Objectives { get; }
        /// <summary>The ways out of the bases; none on a small map.</summary>
        public IReadOnlyList<Passage> Passages { get; }

        /// <summary>Which Bulwark keeps a passage, counted among the map's Bulwarks alone, as the news lists them; −1 if none does.</summary>
        public int KeeperOf(Passage passage)
        {
            int bulwark = 0;
            for (int i = 0; i < Structures.Count; i++)
            {
                StructurePlacement s = Structures[i];
                if (s.Kind != StructureKind.Bulwark) continue;
                if (passage.IsKeptBy(s.Team, s.Lane, s.Tier)) return bulwark;
                bulwark++;
            }
            return -1;
        }

        /// <summary>Inside the boundary and not inside any wall.</summary>
        public bool IsWalkable(Vec2 p)
        {
            if (!Geometry.Contains(Boundary, p)) return false;
            for (int i = 0; i < Walls.Count; i++)
                if (Geometry.Contains(Walls[i], p)) return false;
            return true;
        }

        /// <summary>
        /// Where the map's symmetry takes <paramref name="p"/>: across the vertical centre line for
        /// <see cref="MapSymmetry.Reflection"/>, otherwise a 180° turn about the centre.
        /// </summary>
        public Vec2 Mirror(Vec2 p) =>
            Symmetry == MapSymmetry.Reflection ? new Vec2(Width - p.X, p.Y) : new Vec2(Width - p.X, Height - p.Y);

        /// <summary>The same for an offset (a direction, not a place).</summary>
        public Vec2 MirrorOffset(Vec2 offset) =>
            Symmetry == MapSymmetry.Reflection ? new Vec2(-offset.X, offset.Y) : new Vec2(-offset.X, -offset.Y);

        public Lane? FindLane(string id)
        {
            for (int i = 0; i < Lanes.Count; i++)
                if (Lanes[i].Id == id) return Lanes[i];
            return null;
        }
    }
}
