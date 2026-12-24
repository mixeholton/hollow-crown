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
    /// Where casts land (tools/unity.sh shot, casts.png): the back row's still wind up, the front row's have just gone
    /// off, the walls stand; the left half is Team 1's, the right half Team 2's, seen by Team 1.
    /// </summary>
    public static class CastShot
    {
        /// <param name="At">Ticks into the scene that it is cast.</param>
        private static readonly (string Claimant, string Ability, float X, float Y, float AimX, float AimY, int At)[] Casts =
        {
            ("claimant.quill", "quill.final_edict", 4f, 8f, 1f, 1f, 0),
            ("claimant.mordaunt", "mordaunt.execution", 11f, 8f, 1.4f, 0f, 3),
            ("claimant.brakka", "brakka.collapse", 5f, -1f, 0f, 1f, 1),
            ("claimant.wren", "wren.sanctuary", 12f, 1f, 0f, 1f, 5),
            ("claimant.kesh", "kesh.knife_flurry", 1.8f, 3f, 0f, 1f, 9),
            ("claimant.brakka", "brakka.raise_wall", 16f, 3f, 1f, 3f, 3),
        };

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            var world = new World(64, seed: 1);
            var match = new Match(world, new ISimSystem[]
            {
                new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem(), new TerrainSystem(),
            });
            var wire = new WireContent(content);
            var history = new SnapshotHistory();
            var ready = new (Unit Caster, int Slot, Vec2 Aim, UnitId Target, int At)[Casts.Length * 2];
            int made = 0;
            foreach (int side in new[] { -1, 1 })
                foreach (var (claimant, ability, x, y, aimX, aimY, at) in Casts)
                {
                    TeamId team = side < 0 ? TeamId.Team1 : TeamId.Team2;
                    ClaimantDefinition who = content.Claimants.Get(claimant);
                    Unit caster = Spawn(world, who, team, new Vec2(110f + side * x, 61f + y));
                    Vec2 aim = caster.Position + new Vec2(side * aimX, aimY);
                    int slot = 0;
                    while (who.Abilities[slot].Id != ability) slot++;
                    UnitId target = UnitId.None;
                    if (who.Abilities[slot].Targeting.Type == TargetingType.Unit)
                        target = Spawn(world, content.Claimants.Get("claimant.grael"), team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1, aim).Id;
                    ready[made++] = (caster, slot, aim, target, at);
                }
            const int ticks = 13;
            for (int t = 0; t < ticks; t++)
            {
                foreach (var (caster, slot, aim, target, at) in ready)
                    if (at == t) world.Commands.Enqueue(Command.Cast(caster.Id, slot, aim, target));
                match.Step();
                history.Capture(world, TeamId.Team1, wire);
            }
            var interpolator = new SnapshotInterpolator();
            interpolator.Update(history, (uint)world.Tick, world.Tick - 0.5);
            var units = new UnitScene(new UnitLooks(content, wire));
            units.Update(interpolator);
            var looks = new EffectLooks(content, wire);
            var field = new FieldScene(looks);
            var casts = new CastScene(looks);
            history.TryGet((uint)world.Tick, out Snapshot newest);
            field.Update(interpolator, units, newest);
            casts.Update(interpolator, units, newest);
            for (int i = 0; i < casts.Count; i++) Debug.Log($"Hollow Crown: cast {looks[casts[i].Ability].Ability} {casts[i].Team} wound up {casts[i].Windup:0.00}, age {casts[i].Age:0.00}");

            var root = new GameObject("Cast shot");
            using (var bodies = new UnitViews(root.transform, materials))
            using (var ground = new FieldView(root.transform, materials))
            using (var landing = new CastGroundView(root.transform, materials, looks))
            {
                bodies.Apply(units, 0);
                ground.Apply(field);
                landing.Apply(casts);
                PlayerCamera.Look(camera, new Vec2(110f, 63f));
                shoot(1920, 1080, "casts.png");
            }
            Object.DestroyImmediate(root);
        }

        private static Unit Spawn(World world, ClaimantDefinition who, TeamId team, Vec2 at)
        {
            Unit u = ClaimantSetup.Spawn(world, who, team, at);
            for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.RestoreFullResource();
            return u;
        }
    }
}
