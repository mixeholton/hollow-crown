using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// The Sawyers with somebody between them (tools/unity.sh shot saw), saw.png and saw-near.png. From the left: Team 1's,
    /// both led, their saw waiting; Team 1's as it cuts; Team 2's as the trunk comes down.
    /// </summary>
    public static class SawShot
    {
        private const int Crosscut = 0, Timber = 3;

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            var world = new World(32, seed: 1);
            var match = new Match(world, new ISimSystem[] { new StatusSystem(), new CommandSystem(), new BodySystem(), new CastingSystem(), new TerrainSystem() });
            Unit Pair(TeamId team, float x, float y, float fenX, float fenY)
            {
                Unit odo = Spawn(world, content, "claimant.odo", team, x, y), fen = odo.BodyAt(1)!;
                fen.Position = new Vec2(110f + fenX, 61f + fenY);
                (odo.Facing, fen.Facing) = ((fen.Position - odo.Position).Normalized, (odo.Position - fen.Position).Normalized);
                return odo;
            }
            Unit mine = Pair(TeamId.Team1, -11.5f, 0f, -7.5f, 4.5f), cuts = Pair(TeamId.Team1, -3f, 2.5f, 3f, 2.5f), fells = Pair(TeamId.Team2, 7f, 5.5f, 11.5f, -0.5f);
            Spawn(world, content, "claimant.kesh", TeamId.Team2, -9.5f, 2.3f);
            Spawn(world, content, "claimant.quill", TeamId.Team2, 0f, 2.6f);
            Spawn(world, content, "claimant.vesper", TeamId.Team1, 9.2f, 2.4f);

            var wire = new WireContent(content);
            var looks = new EffectLooks(content, wire);
            var history = new SnapshotHistory();
            var interpolator = new SnapshotInterpolator();
            var units = new UnitScene(new UnitLooks(content, wire));
            var casts = new CastScene(looks);
            var field = new FieldScene(looks);
            var arcs = new ArcScene(content, wire);
            var marks = new MarksScene();
            var leads = new PlayerControls(new ClaimantKits(content, wire), mine.Id, TeamId.Team1);
            var root = new GameObject("Saw shot");
            using (var bodies = new UnitViews(root.transform, materials))
            using (var ground = new FieldView(root.transform, materials))
            using (var landing = new CastGroundView(root.transform, materials, looks))
            using (var saws = new ArcsView(root.transform, materials))
            using (var rings = new MeantView(root.transform, materials))
            {
                const int ticks = 30;
                for (int t = 0; t < ticks; t++)
                {
                    if (t == ticks - 9) world.Commands.Enqueue(Command.Cast(cuts.Id, Crosscut, cuts.Position));
                    if (t == ticks - 18) world.Commands.Enqueue(Command.Cast(fells.Id, Timber, fells.Position));
                    match.Step();
                    history.Capture(world, TeamId.Team1, wire);
                    history.TryGet((uint)world.Tick, out Snapshot newest);
                    interpolator.Update(history, (uint)world.Tick, world.Tick - 0.5);
                    units.Update(interpolator);
                    casts.Update(interpolator, units, newest);
                    field.Update(interpolator, units, newest);
                    marks.Update(newest, world.Tick);
                    arcs.Update(units, casts, marks);
                    leads.Frame(units, true, mine.Position);
                    bodies.Apply(units, t * SimInfo.SecondsPerTick);
                }
                ground.Apply(field);
                landing.Apply(casts);
                saws.Apply(arcs);
                rings.Apply(units, -1, leads);
                PlayerCamera.Look(camera, new Vec2(110f, 62f));
                shoot(1920, 1080, "saw.png");
                camera.transform.position += camera.transform.forward * 9f;
                shoot(1920, 1080, "saw-near.png");
            }
            Object.DestroyImmediate(root);
        }

        private static Unit Spawn(World world, GameContent content, string who, TeamId team, float x, float y)
        {
            Unit u = ClaimantSetup.Spawn(world, content.Claimants.Get(who), team, new Vec2(110f + x, 61f + y));
            for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.Stats.SetBase(StatId.MaxHealth, 5000);
            u.RestoreFullResource();
            u.RestoreFullHealth();
            return u;
        }
    }
}
