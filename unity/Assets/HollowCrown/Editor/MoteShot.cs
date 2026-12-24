using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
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
    /// What flies about (tools/unity.sh shot): motes-vesper.png, her four abilities each caught just after it goes off, and
    /// motes-others.png, one ability of six other trades.
    /// </summary>
    public static class MoteShot
    {
        private readonly struct Turn
        {
            public readonly string Ability;
            public readonly Vec2 From, Aim;
            /// <summary>The tick it is cast.</summary>
            public readonly int At;
            public Turn(string ability, float x, float y, float aimX, float aimY, int at) => (Ability, From, Aim, At) = (ability, new Vec2(x, y), new Vec2(aimX, aimY), at);
        }

        private const int Ticks = 40;

        private static readonly Turn[] Vesper =
        {
            new Turn("vesper.wick_bolt", -9f, 5f, 8f, 0f, Ticks - 9),
            new Turn("vesper.lantern", -9f, -4f, 0f, 1f, Ticks - 6),
            new Turn("vesper.snuff", 3f, 6f, 5f, 0f, Ticks - 7),
            new Turn("vesper.lights_out", 5f, -3f, 0f, 0f, Ticks - 7),
        };

        private static readonly Turn[] Others =
        {
            new Turn("brakka.collapse", -10f, 6f, 3f, 0f, Ticks - 14),
            new Turn("quill.final_edict", 0f, 7f, 3f, 0f, Ticks - 21),
            new Turn("sorrel.dead_queens_garden", 10f, 5f, 0f, 0f, Ticks - 26),
            new Turn("ysolt.solar_wind", -9f, -4f, 0f, 0f, Ticks - 5),
            new Turn("quill.blot", -3f, -4f, 6f, 0f, Ticks - 8),
            new Turn("blaise.kings_silence", 9f, -5f, 0f, 0f, Ticks - 14),
        };

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            Draw(content, camera, materials, Vesper, () => shoot(1920, 1080, "motes-vesper.png"));
            Draw(content, camera, materials, Others, () => shoot(1920, 1080, "motes-others.png"));
        }

        private static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Turn[] turns, Action shoot)
        {
            var middle = new Vec2(110f, 63f);
            var world = new World(64, seed: 1);
            var match = new Match(world, new ISimSystem[]
            {
                new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem(), new TerrainSystem(),
            });
            var wire = new WireContent(content);
            var looks = new EffectLooks(content, wire);
            var history = new SnapshotHistory();
            var interpolator = new SnapshotInterpolator();
            var units = new UnitScene(new UnitLooks(content, wire));
            var field = new FieldScene(looks);
            var casts = new CastScene(looks);
            var hits = new HitScene();
            var motes = new MoteScene(looks);
            var casters = new Unit[turns.Length];
            var slots = new int[turns.Length];
            for (int i = 0; i < turns.Length; i++)
            {
                ClaimantDefinition who = content.Claimants.Get("claimant." + turns[i].Ability.Substring(0, turns[i].Ability.IndexOf('.')));
                casters[i] = ClaimantSetup.Spawn(world, who, TeamId.Team1, middle + turns[i].From);
                for (int slot = 0; slot < 4; slot++) casters[i].Abilities.Learn(slot);
                casters[i].Stats.SetBase(StatId.MaxResource, 5000);
                casters[i].RestoreFullResource();
                while (who.Abilities[slots[i]].Id != turns[i].Ability) slots[i]++;
                Unit foe = ClaimantSetup.Spawn(world, content.Claimants.Get("claimant.grael"), TeamId.Team2, casters[i].Position + (turns[i].Aim.LengthSquared > 0f ? turns[i].Aim : new Vec2(1.8f, 0f)));
                foe.Archetype = "claimant.grael";
            }
            for (int t = 0; t < Ticks; t++)
            {
                for (int i = 0; i < turns.Length; i++)
                    if (turns[i].At == t) world.Commands.Enqueue(Command.Cast(casters[i].Id, slots[i], casters[i].Position + turns[i].Aim, UnitId.None));
                match.Step();
                history.Capture(world, TeamId.Team1, wire);
                for (int half = 0; half < 2; half++) // sixty frames a second
                {
                    if (!interpolator.Update(history, (uint)world.Tick, world.Tick - 2 + 0.5 * half)) continue;
                    units.Update(interpolator);
                    history.TryGet((uint)world.Tick, out Snapshot newest);
                    field.Update(interpolator, units, newest);
                    casts.Update(interpolator, units, newest);
                    hits.Update(interpolator, units, newest, casters[0].Id);
                    motes.Update(interpolator, units, field, casts, hits, middle);
                }
            }
            Debug.Log($"Hollow Crown: {motes.Count} motes");
            var root = new GameObject("Mote shot");
            var standing = new UnitScene(new UnitLooks(content, wire)); // a body is made for whom the scene says has just come
            standing.Update(interpolator);
            using (var bodies = new UnitViews(root.transform, materials))
            using (var ground = new FieldView(root.transform, materials))
            using (var landing = new CastGroundView(root.transform, materials, looks))
            using (var flying = new MoteView(root.transform))
            {
                bodies.Apply(standing, 0);
                ground.Apply(field);
                landing.Apply(casts);
                flying.Apply(motes);
                PlayerCamera.Look(camera, middle);
                shoot();
            }
            Object.DestroyImmediate(root);
        }
    }
}
