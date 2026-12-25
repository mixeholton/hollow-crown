using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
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
    /// One of each kind killed (tools/unity.sh shot): the back row on its way down, the middle one lying, the front one
    /// standing, half of it so weak that the player's next blow kills it (fallen.png).
    /// </summary>
    public static class FallenShot
    {
        private static readonly string[] Kinds =
        {
            "levy.footman", "levy.bowman", "levy.mangonel", "monster.wolf", "monster.stone_golem", "monster.bog_boar", "monster.gaoler_of_keys", "claimant.tobias", "claimant.agnes",
        };

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<string, Action<RenderTexture>> shoot)
        {
            MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
            World world = session.World;
            var wire = new WireContent(content);
            var looks = new UnitLooks(content, wire);
            var history = new SnapshotHistory();
            var hud = new OwnHud(content, wire);
            var scene = new UnitScene(looks);
            Unit me = session.Team1[0];
            var middle = new Vec2(110f, 62f);
            me.Position = middle + new Vec2(0f, -1f);
            List<Unit> Row(float up)
            {
                var row = new List<Unit>();
                float x = -11f;
                foreach (string id in Kinds)
                {
                    float wide = id == "monster.gaoler_of_keys" ? 2.2f : id == "monster.stone_golem" ? 1.5f : 1.1f;
                    x += wide;
                    Unit u = world.Units.Spawn(id.StartsWith("monster.", StringComparison.Ordinal) ? TeamId.Neutral : TeamId.Team2, middle + new Vec2(x, up), 0.45f);
                    x += wide;
                    u.Archetype = id;
                    u.Role = id.StartsWith("claimant.", StringComparison.Ordinal) ? UnitRole.Claimant : UnitRole.Expendable;
                    u.Stats.SetBase(StatId.MaxHealth, 300);
                    u.RestoreFullHealth();
                    u.Facing = new Vec2(0.4f, -0.92f);
                    row.Add(u);
                }
                return row;
            }
            List<Unit> back = Row(8.5f), lying = Row(5f), front = Row(1.5f);
            for (int i = 0; i < front.Count; i += 2) world.Combat.Deal(null, front[i], DamageType.True, 250f);

            var root = new GameObject("Fallen");
            using (var units = new UnitViews(root.transform, materials))
            {
                var deaths = new Match(world, new ISimSystem[] { new DeathSystem(), new Sim.Vision.VisionSystem() }); // nobody walks or strikes
                void Frame(double now)
                {
                    deaths.Step();
                    Snapshot s = history.Capture(world, TeamId.Team1, wire);
                    hud.Update(s, me.Id);
                    var moment = new SnapshotInterpolator();
                    moment.Update(history, (uint)world.Tick, world.Tick);
                    scene.Update(moment);
                    units.Apply(scene, now);
                }
                void Kill(List<Unit> row)
                {
                    foreach (Unit u in row) world.Combat.Deal(null, u, DamageType.True, 1e6f);
                }
                Frame(0);
                Frame(0.03);
                Kill(lying);
                Frame(1);
                Kill(back);
                Frame(3);
                Frame(3 + 0.75 * Topple.TopplesSeconds);
                PlayerCamera.Look(camera, middle + new Vec2(0f, 3f));
                shoot("fallen.png", target =>
                {
                    camera.aspect = target.width / (float)target.height;
                    HudShot.Overlay(target, hud, (view, _) =>
                    {
                        var bars = new UnitBarsView(view.Screen);
                        RuntimePanels.Layout();
                        bars.Apply(scene, camera, me.Id, TeamId.Team1, hud);
                    });
                    camera.ResetAspect();
                });
            }
            Object.DestroyImmediate(root);
        }
    }
}
