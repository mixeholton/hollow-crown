using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M7: the palace grounds' dressing never says something else than the match does.</summary>
public class MapDressingTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly MapDefinition Map = Content.Map;
    private static readonly MapDressing Dressed = MapDressing.Build(Map);
    private static readonly NavGrid Grid = NavGrid.Build(Map);

    private static IEnumerable<Dressing> Of(DressingKind kind) => Dressed.Items.Where(d => d.Kind == kind);
    private static bool InBrush(Vec2 p) => Map.Brush.Any(b => Geometry.Contains(b, p));

    private static float ToWall(Vec2 p) => Map.Walls.Min(w => ToOutline(w, p));
    private static float ToEdge(Vec2 p) => ToOutline(Map.Boundary, p);
    private static float ToOutline(Vec2[] polygon, Vec2 p) =>
        Enumerable.Range(0, polygon.Length).Min(i => Geometry.DistanceToSegment(p, polygon[i], polygon[(i + 1) % polygon.Length]));

    [Test]
    public void There_is_some_of_everything_and_not_too_much()
    {
        foreach (DressingKind kind in Enum.GetValues<DressingKind>())
        {
            int count = Of(kind).Count();
            TestContext.Out.WriteLine($"{kind}: {count}");
            Assert.That(count, Is.InRange(4, 4000), kind.ToString());
        }
        Assert.That(Dressed.Items.Count, Is.LessThan(10240), "the list never grows");
        foreach (Dressing d in Dressed.Items)
        {
            Assert.That(d.Facing.Length, Is.EqualTo(1f).Within(1e-4f), d.Kind.ToString());
            Assert.That(d.Phase, Is.InRange(0f, 1f));
            Assert.That(d.Scale, Is.InRange(0.5f, 1.2f));
            Assert.That(d.Foot, Is.GreaterThanOrEqualTo(0f));
        }
    }

    /// <summary>The first rule: nothing a player walks through looks like something that stops people.</summary>
    [Test]
    public void Where_people_walk_nothing_is_higher_than_a_knee_but_the_tall_grass()
    {
        foreach (Dressing d in Dressed.Items)
        {
            if (!Grid.IsOpen(d.Position) || d.Kind == DressingKind.TallGrass) continue;
            Assert.That(d.Top, Is.LessThanOrEqualTo(MapDressing.LowTop), $"{d.Kind} at {d.Position}");
        }
    }

    [Test]
    public void What_is_high_stands_against_a_wall_on_one_or_beyond_the_grounds()
    {
        foreach (Dressing d in Dressed.Items.Where(d => d.Top > MapDressing.LowTop && d.Kind != DressingKind.TallGrass))
        {
            if (d.Foot >= MapDressing.WallTop) Assert.That(Map.Walls.Any(w => Geometry.Contains(w, d.Position)), Is.True, $"{d.Kind} on a wall");
            else if (Geometry.Contains(Map.Boundary, d.Position)) Assert.That(ToWall(d.Position), Is.LessThan(NavGrid.DefaultClearance), $"{d.Kind} at a wall");
            else
            {
                Assert.That(d.Kind, Is.AnyOf(DressingKind.Tree, DressingKind.Arch));
                Assert.That(ToEdge(d.Position), Is.GreaterThan(1.9f * d.Scale), "an arch is that wide to either side: none of it inside");
            }
        }
    }

    /// <summary>Who sees tall grass is hidden in it, and who is hidden sees tall grass: to a third of a metre.</summary>
    [Test]
    public void The_tall_grass_is_the_brush_all_of_it_and_nothing_else()
    {
        Vec2[] clumps = Of(DressingKind.TallGrass).Select(d => d.Position).ToArray();
        Assert.That(clumps.All(InBrush), Is.True);
        foreach (Vec2[] patch in Map.Brush)
        {
            float left = patch.Min(p => p.X), right = patch.Max(p => p.X), low = patch.Min(p => p.Y), high = patch.Max(p => p.Y);
            for (float x = left; x <= right; x += 0.1f)
                for (float y = low; y <= high; y += 0.1f)
                {
                    var p = new Vec2(x, y);
                    if (!Geometry.Contains(patch, p)) continue;
                    float near = clumps.Min(c => Vec2.Distance(c, p));
                    if (near > 0.55f) Assert.Fail($"bare brush at {p}: {near} m to the next clump");
                }
        }
        foreach (Dressing d in Of(DressingKind.Grass)) Assert.That(InBrush(d.Position), Is.False, "nothing low where the tall stands");
    }

    /// <summary>What a wall hid behind it before, 3 m high, and nothing more.</summary>
    [Test]
    public void Nothing_hides_ground_people_fight_on_that_the_walls_did_not()
    {
        foreach (Dressing d in Dressed.Items)
        {
            if (d.Top <= MapDressing.LowTop || d.Kind == DressingKind.TallGrass) continue;
            if (Geometry.Contains(Map.Boundary, d.Position))
            {
                Assert.That(d.Top, Is.LessThanOrEqualTo(MapDressing.WallHeight + 1e-4f), $"{d.Kind} at {d.Position}");
                continue;
            }
            for (float up = 0f; up <= d.Top; up += 0.25f)
            {
                var behind = new Vec2(d.Position.X, d.Position.Y + up * MapDressing.HiddenPerMetre);
                Assert.That(Geometry.Contains(Map.Boundary, behind), Is.False, $"{d.Kind} at {d.Position}, {d.Top} m, over {behind}");
            }
        }
    }

    [Test]
    public void Both_halves_look_alike_with_the_sides_colours_changed()
    {
        var all = Dressed.Items.ToDictionary(d => (d.Kind, d.Position));
        Assert.That(all.Count, Is.EqualTo(Dressed.Items.Count), "no two of a kind in one place");
        int still = 0;
        foreach (Dressing d in Dressed.Items)
        {
            Vec2 across = Map.Mirror(Map.Mirror(Map.Mirror(d.Position)));
            Dressing twin = all.TryGetValue((d.Kind, across), out Dressing exact) ? exact :
                Dressed.Items.First(o => o.Kind == d.Kind && Vec2.Distance(o.Position, across) < 1e-3f);
            Assert.That(Vec2.Distance(twin.Facing, Map.MirrorOffset(d.Facing)), Is.LessThan(1e-4f));
            Assert.That((twin.Scale, twin.Foot), Is.EqualTo((d.Scale, d.Foot)));
            Assert.That(twin.Team, Is.EqualTo(d.Team == TeamId.Team1 ? TeamId.Team2 : d.Team == TeamId.Team2 ? TeamId.Team1 : TeamId.Neutral));
            if (twin.Phase == d.Phase) still++;
        }
        Assert.That(still, Is.LessThan(20), "but they do not sway as one");
    }

    [Test]
    public void Only_banners_bear_a_side_and_only_near_its_base()
    {
        foreach (Dressing d in Dressed.Items.Where(d => d.Team != TeamId.Neutral))
        {
            Assert.That(d.Kind, Is.EqualTo(DressingKind.Banner));
            Assert.That(d.Team, Is.EqualTo(d.Position.X < Map.Width / 2 ? TeamId.Team1 : TeamId.Team2));
        }
        foreach (TeamId side in new[] { TeamId.Team1, TeamId.Team2, TeamId.Neutral })
            Assert.That(Of(DressingKind.Banner).Count(d => d.Team == side), Is.GreaterThanOrEqualTo(4), side.ToString());
    }

    [Test]
    public void Banners_and_lamps_hang_out_from_a_side_the_player_sees()
    {
        foreach (Dressing d in Of(DressingKind.Banner).Concat(Of(DressingKind.Lamp)))
        {
            Assert.That(d.Facing.Y, Is.LessThan(0.5f), "the camera looks north");
            Assert.That(ToWall(d.Position), Is.LessThan(0.2f));
            Assert.That(Map.Walls.Any(w => Geometry.Contains(w, d.Position - d.Facing * 0.3f)), Is.True, "the wall is behind it");
            Assert.That(Map.IsWalkable(d.Position + d.Facing * 0.3f), Is.True, "and air before it");
            Assert.That(d.Foot, Is.GreaterThan(0.4f));
            Assert.That(d.Top, Is.LessThan(MapDressing.WallTop));
        }
    }

    [Test]
    public void The_roads_are_told_apart_and_the_places_that_matter_are_kept_clear()
    {
        foreach (Dressing d in Of(DressingKind.Flagstone)) Assert.That(Geometry.DistanceToPolyline(d.Position, Map.FindLane("kings_road")!.Waypoints), Is.LessThan(2.6f));
        foreach (Dressing d in Of(DressingKind.Plank)) Assert.That(Geometry.DistanceToPolyline(d.Position, Map.FindLane("moat")!.Waypoints), Is.LessThan(2.6f));
        Vec2[] orchard = Map.FindLane("orchard")!.Waypoints;
        Assert.That(Of(DressingKind.Petals).Count(d => Geometry.DistanceToPolyline(d.Position, orchard) < 2.6f), Is.GreaterThan(100));
        Assert.That(Of(DressingKind.Petals).All(d => d.Position.Y < Map.Centre.Y), Is.True, "the queen's trees are in the south");
        foreach (Dressing d in Of(DressingKind.Grass)) Assert.That(Map.Lanes.Min(l => Geometry.DistanceToPolyline(d.Position, l.Waypoints)), Is.GreaterThan(2.6f));

        DressingKind[] ground = { DressingKind.Grass, DressingKind.Flagstone, DressingKind.Plank, DressingKind.Petals };
        foreach (Dressing d in Dressed.Items.Where(d => ground.Contains(d.Kind)))
        {
            foreach (StructurePlacement s in Map.Structures)
                Assert.That(Vec2.Distance(d.Position, s.Position), Is.GreaterThan(Content.Structures.Get(s.Kind == StructureKind.Throne ? "throne" : $"bulwark.tier{s.Tier}").Radius));
            foreach (TeamSpawn s in Map.Spawns) Assert.That(Vec2.Distance(d.Position, s.Position), Is.GreaterThan(s.Radius));
        }
    }

    [Test]
    public void Each_thing_lies_where_it_belongs()
    {
        foreach (Dressing d in Dressed.Items.Where(d => d.Foot < MapDressing.WallTop && Geometry.Contains(Map.Boundary, d.Position)))
            Assert.That(Map.Walls.Any(w => Geometry.Contains(w, d.Position)), Is.False, $"{d.Kind} stuck in a wall at {d.Position}");
        foreach (Dressing d in Of(DressingKind.VigilCandle)) Assert.That(ToObjective(d.Position, ObjectiveKind.Crown), Is.InRange(3f, 3.5f));
        foreach (Dressing d in Of(DressingKind.Chain)) Assert.That(ToObjective(d.Position, ObjectiveKind.Gaoler), Is.InRange(3.3f, 3.9f));
        foreach (Dressing d in Of(DressingKind.Bones))
            Assert.That(ToObjective(d.Position, ObjectiveKind.Hound) < 5f ? 3f : Map.Camps.Min(c => Vec2.Distance(c.Position, d.Position)), Is.InRange(2.4f, 3.4f));
        Assert.That(Of(DressingKind.Bones).Count(d => ToObjective(d.Position, ObjectiveKind.Hound) is > 3.3f and < 3.9f), Is.GreaterThan(5), "what the Hound has gnawed");
        Assert.That(Of(DressingKind.Tree).All(d => d.Position.Y < Map.Centre.Y) && Of(DressingKind.Arch).All(d => d.Position.Y > Map.Centre.Y), Is.True, "the orchard is in the south, the halls in the north");
        int teeth = Map.Walls.Sum(w => Enumerable.Range(0, w.Length).Sum(i => (int)(Vec2.Distance(w[i], w[(i + 1) % w.Length]) / 1.3f)));
        Assert.That(Of(DressingKind.Merlon).Count() / (float)teeth, Is.InRange(0.65f, 0.9f), "some have fallen");
    }

    private static float ToObjective(Vec2 p, ObjectiveKind kind) => Map.Objectives.Where(o => o.Kind == kind).Min(o => Vec2.Distance(o.Position, p));

    [Test]
    public void The_same_map_is_dressed_the_same_everywhere()
    {
        MapDressing again = MapDressing.Build(Map);
        Assert.That(again.Items, Is.EqualTo(Dressed.Items));
        Assert.Throws<ArgumentNullException>(() => MapDressing.Build(null!));
    }
}
