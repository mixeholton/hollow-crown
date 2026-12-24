using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Maps
{
    /// <summary>The servants' passages of a map: read, and refused where they could not work.</summary>
    public static partial class MapLoader
    {
        private static List<Passage> ReadPassages(ObjectReader r)
        {
            var passages = new List<Passage>();
            if (!r.Has("passages")) return passages;
            IReadOnlyList<JsonValue> items = r.RequireArray("passages");
            for (int i = 0; i < items.Count; i++)
            {
                ObjectReader pr = r.Child(items[i], $"passages[{i}]");
                passages.Add(new Passage(pr.RequireEnum<TeamId>("team"), pr.RequireString("lane"), RequirePoint(pr, "door"), RequirePoint(pr, "exit")));
                pr.ReportUnknownProperties();
            }
            return passages;
        }

        private static void ValidatePassages(MapDefinition map, List<string> errors)
        {
            foreach (Passage p in map.Passages)
            {
                string name = $"passages: {p.Team}'s to \"{p.Lane}\"";
                if (!map.IsWalkable(p.Door)) errors.Add($"{name}: its door at {p.Door} is not walkable");
                if (!map.IsWalkable(p.Exit)) errors.Add($"{name}: its exit at {p.Exit} is not walkable");
                foreach (TeamSpawn s in map.Spawns)
                    if (Vec2.Distance(s.Position, p.Door) < s.Radius + Passage.DoorRadius) errors.Add($"{name}: its door is in a fountain");
                bool kept = false;
                foreach (StructurePlacement s in map.Structures)
                    kept |= s.Kind == StructureKind.Bulwark && p.IsKeptBy(s.Team, s.Lane, s.Tier) && Vec2.Distance(s.Position, p.Exit) <= Passage.MaxExitDistance;
                if (!kept) errors.Add($"{name}: no Bulwark of tier {Passage.KeeperTier} keeps it within {Passage.MaxExitDistance} m of its exit");
                bool twin = map.Symmetry == MapSymmetry.None;
                foreach (Passage o in map.Passages)
                    twin |= o.Team != p.Team && Near(map.Mirror(p.Door), o.Door) && Near(map.Mirror(p.Exit), o.Exit);
                if (!twin) errors.Add($"symmetry: {name} has no mirrored passage");
            }
        }
    }
}
