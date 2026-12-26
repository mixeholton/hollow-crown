using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;

namespace HollowCrown.Editor
{
    /// <summary>
    /// Walls raised during a match with people before and behind them (tools/unity.sh shot walls): walls.png as a player
    /// sees them, walls-near.png close by. From the left: Brakka's own, an enemy's, two of the own side beside each other,
    /// and in front Fallen Stones of both sides, one wall coming up and one going down.
    /// </summary>
    public static class WallShot
    {
        private const int Ticks = 20;

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            var world = new World(32, seed: 1);
            var match = new Match(world, Array.Empty<ISimSystem>());
            var wire = new WireContent(content);
            var history = new SnapshotHistory();
            void Stand(string who, TeamId team, float x, float y) => ClaimantSetup.Spawn(world, content.Claimants.Get(who), team, new Vec2(110f + x, 61f + y)).RestoreFullHealth();
            void Raise(float x, float y, Vec2 facing, float length, float thickness, int ticks, TeamId team) =>
                world.Terrain.Raise(null, new Vec2(110f + x, 61f + y), facing.Normalized, length, thickness, world.Tick + ticks, team);
            Stand("claimant.brakka", TeamId.Team1, -10f, 1f);
            Stand("claimant.mordaunt", TeamId.Team2, -6.8f, 3f);
            Stand("claimant.kesh", TeamId.Team2, -1f, 5.1f);
            Stand("claimant.vesper", TeamId.Team1, -1f, 2.4f);
            Stand("claimant.quill", TeamId.Team2, 9.5f, 4f);
            Stand("claimant.sorrel", TeamId.Team1, 4f, 4f);
            Raise(-8.4f, 2.5f, new Vec2(1f, 0.1f), 7f, 1f, 200, TeamId.Team1);
            Raise(-1f, 3.8f, new Vec2(0f, 1f), 5f, 1f, 200, TeamId.Team2);
            Raise(6f, 3f, new Vec2(1f, -0.3f), 7f, 1f, 200, TeamId.Team1);
            Raise(7.3f, 2.7f, new Vec2(1f, -0.3f), 8f, 1f, 200, TeamId.Team1);
            Raise(-4f, -2f, new Vec2(0.4f, 1f), 3f, 0.8f, 200, TeamId.Team1);
            Raise(1.5f, -2f, new Vec2(1f, 0.6f), 3f, 0.8f, 200, TeamId.Team2);
            Raise(-0.5f, -4.8f, new Vec2(0.2f, 1f), 5f, 1f, Ticks + 4, TeamId.Team2);
            var interpolator = new SnapshotInterpolator();
            var units = new UnitScene(new UnitLooks(content, wire));
            var field = new FieldScene(new EffectLooks(content, wire));
            var root = new GameObject("Wall shot");
            using var bodies = new UnitViews(root.transform, materials);
            using var view = new FieldView(root.transform, materials);
            for (int t = 0; t < Ticks; t++)
            {
                if (t == Ticks - 3) Raise(0.5f, -7f, new Vec2(-0.2f, 1f), 6f, 1f, 200, TeamId.Team1);
                match.Step();
                history.Capture(world, TeamId.Team1, wire);
                history.TryGet((uint)world.Tick, out Snapshot newest);
                interpolator.Update(history, (uint)world.Tick, world.Tick - 0.5);
                units.Update(interpolator);
                field.Update(interpolator, units, newest);
                bodies.Apply(units, t * SimInfo.SecondsPerTick); // each tick, for who has just come is said only once
                view.Apply(field);
            }
            PlayerCamera.Look(camera, new Vec2(110f, 62f));
            shoot(1920, 1080, "walls.png");
            camera.transform.position += camera.transform.forward * 13f;
            shoot(1920, 1080, "walls-near.png");
        }
    }
}
