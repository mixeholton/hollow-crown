using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// What flies and what lies on the ground (tools/unity.sh shot, field.png): every ability that launches or leaves
    /// something, made by its own effects in a world of its own and seen through Team 1's snapshots. The left half is
    /// Team 1's, the right half Team 2's.
    /// </summary>
    public static class FieldShot
    {
        private static readonly (string Ability, float X, float Y)[] Laid =
        {
            ("vesper.snuff", 5f, 8f), ("quill.glyph_of_fire", 11.5f, 8.5f), ("quill.glyph_of_binding", 11.5f, 3.5f), ("rook.caltrops", 6f, 1.5f),
            ("sorrel.seed", 16.5f, 6f), ("sorrel.bramble", 15f, 1f),
        };

        private static readonly string[] Launched =
            { "mordaunt.shackle", "quill.blot", "vesper.wick_bolt", "ilse.piercing_arrow", "rook.bolt", "sorrel.thornwhip" };

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            var world = new World(32, seed: 1);
            var match = new Match(world, new ISimSystem[] { new ProjectileSystem() });
            var wire = new WireContent(content);
            var history = new SnapshotHistory();
            foreach (int side in new[] { 1, -1 })
            {
                TeamId team = side > 0 ? TeamId.Team1 : TeamId.Team2;
                Unit caster = Spawn(world, team, new Vec2(110f - side * 2f, 60f));
                Unit friend = Spawn(world, team, new Vec2(110f - side * 3f, 67f));
                Unit foe = Spawn(world, side > 0 ? TeamId.Team2 : TeamId.Team1, new Vec2(110f - side * 9f, 67f));
                foreach ((string ability, float x, float y) in Laid)
                    Cast(content, world, caster, ability, new Vec2(110f - side * x, 54f + y));
                for (int i = 0; i < Launched.Length; i++)
                {
                    caster.Position = new Vec2(110f - side * (2f + 2.6f * i), 64.5f);
                    Cast(content, world, caster, Launched[i], caster.Position + new Vec2(-side * 0.4f, 1f));
                }
                world.Projectiles.SpawnHoming(friend, foe, 14f, DamageType.Physical, 1f);
            }
            for (int t = 0; t < 6; t++)
            {
                match.Step();
                history.Capture(world, TeamId.Team1, wire);
            }
            var interpolator = new SnapshotInterpolator();
            interpolator.Update(history, (uint)world.Tick, world.Tick - 0.5);
            var units = new UnitScene(new UnitLooks(content, wire));
            units.Update(interpolator);
            var field = new FieldScene(new EffectLooks(content, wire));
            field.Update(interpolator, units, null);

            var root = new GameObject("Field shot");
            using (var view = new FieldView(root.transform, materials))
            {
                view.Apply(field);
                PlayerCamera.Look(camera, new Vec2(110f, 63f));
                shoot(1920, 1080, "field.png");
            }
            Object.DestroyImmediate(root);
        }

        private static Unit Spawn(World world, TeamId team, Vec2 at)
        {
            Unit u = world.Units.Spawn(team, at, 0.5f);
            u.Stats.SetBase(StatId.MaxHealth, 1000f);
            u.RestoreFullHealth();
            return u;
        }

        private static void Cast(GameContent content, World world, Unit caster, string ability, Vec2 at)
        {
            foreach (IEffect effect in content.Abilities.Get(ability).Effects)
                if (effect is SpawnProjectileEffect || effect is SpawnAreaEffect || effect is GlyphEffect)
                    effect.Apply(new EffectContext(world, caster, 1, at, caster));
        }
    }
}
