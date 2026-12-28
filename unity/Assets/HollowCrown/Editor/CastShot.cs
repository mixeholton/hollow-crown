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
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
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
    /// off, the walls stand; the left half is Team 1's, the right half Team 2's, seen by Team 1. casts-spells.png has the
    /// spells of one's choice the same way.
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

        private static readonly (string Claimant, string Ability, float X, float Y, float AimX, float AimY, int At)[] Spells =
        {
            ("claimant.grael", "spell.funeral_bells", 14f, 7f, 0f, 1f, 8),
            ("claimant.grael", "spell.fallen_stones", 9f, 7f, 1f, 2f, 6),
            ("claimant.grael", "spell.kings_brand", 4f, 7f, 1.4f, 0f, 6),
            ("claimant.grael", "spell.gaolers_grip", 14f, 2f, 1.4f, 0f, 4),
            ("claimant.vesper", "spell.mending_prayer", 9f, 1f, 0f, 1f, 7),
            ("claimant.vesper", "spell.second_skin", 3f, 2f, 0f, 1f, 8),
            ("claimant.vesper", "spell.candle_step", 14f, -3f, -4f, 0f, 9),
            ("claimant.vesper", "spell.riders_haste", 5f, -3f, 0f, 1f, 8),
        };

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            Draw(content, camera, materials, shoot, Casts, "casts.png");
            Draw(content, camera, materials, shoot, Spells, "casts-spells.png");
        }

        private static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot,
            (string Claimant, string Ability, float X, float Y, float AimX, float AimY, int At)[] given, string name)
        {
            var world = new World(64, seed: 1);
            var match = new Match(world, new ISimSystem[]
            {
                new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem(), new TerrainSystem(),
            });
            var wire = new WireContent(content);
            var shop = new Shop(content.Map, content.Regalia, content.Spells);
            var history = new SnapshotHistory();
            var ready = new (Unit Caster, int Slot, Vec2 Aim, UnitId Target, int At)[given.Length * 2];
            int made = 0;
            foreach (int side in new[] { -1, 1 })
                foreach (var (claimant, ability, x, y, aimX, aimY, at) in given)
                {
                    TeamId team = side < 0 ? TeamId.Team1 : TeamId.Team2;
                    ClaimantDefinition who = content.Claimants.Get(claimant);
                    Unit caster = Spawn(world, who, team, new Vec2(110f + side * x, 61f + y));
                    Vec2 aim = caster.Position + new Vec2(side * aimX, aimY);
                    int slot = 0;
                    while (slot < who.KitCount && who.Kit(slot).Id != ability) slot++;
                    if (slot >= who.Abilities.Length && slot < who.KitCount) slot += AbilitySlots.FirstPair - who.Abilities.Length;
                    else if (slot == who.KitCount)
                    {
                        int spell = 0;
                        while (content.Spells[spell].Id != ability) spell++;
                        Vec2 at_ = caster.Position;
                        caster.Position = shop.ShopOf(team);
                        shop.TryChoose(caster, SpellCatalogue.Code(spell, 0));
                        caster.Position = at_;
                        slot = SpellCatalogue.FirstSlot;
                    }
                    AbilityDefinition cast = caster.Abilities[slot].Definition!;
                    UnitId target = UnitId.None;
                    if (cast.Targeting.Type == TargetingType.Unit)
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
                shoot(1920, 1080, name);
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
