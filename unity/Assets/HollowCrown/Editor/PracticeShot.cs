using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// A practice match as its player sees it (tools/unity.sh shot practice): the dummies brought to them, three seconds
    /// after the first blow and with no cooldowns (practice.png).
    /// </summary>
    public static class PracticeShot
    {
        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<string, Action<RenderTexture>> shoot)
        {
            MatchSession session = PracticeGround.Create(content, MatchConfig.Standard(3, 3));
            World world = session.World;
            Unit me = session.Team1[0];
            var wire = new WireContent(content);
            var history = new SnapshotHistory();
            var hud = new OwnHud(content, wire);
            var practice = new PracticeHud();
            var scene = new UnitScene(new UnitLooks(content, wire));
            var root = new GameObject("Practice");
            using (var units = new UnitViews(root.transform, materials))
            {
                void Frame()
                {
                    Snapshot s = history.Capture(world, TeamId.Team1, wire);
                    hud.Update(s, me.Id);
                    practice.Update(s, me.Id);
                    var moment = new SnapshotInterpolator();
                    moment.Update(history, (uint)world.Tick, world.Tick);
                    scene.Update(moment);
                    units.Apply(scene, world.Tick * SimInfo.SecondsPerTick);
                }
                foreach (PracticeAsk ask in new[] { PracticeAsk.LastLevel, PracticeAsk.Gold, PracticeAsk.CooldownsOff, PracticeAsk.Gather }) session.World.Practice!.Grant(world, me, (int)ask);
                for (int t = 0; t < 105; t++)
                {
                    session.Match.Step();
                    if (t == 10 || t == 40 || t == 70) world.Combat.Deal(me, session.Team2[t / 30], DamageType.True, 310f + 4f * t);
                    Frame();
                }
                PlayerCamera.Look(camera, me.Position);
                shoot("practice.png", target =>
                {
                    camera.aspect = target.width / (float)target.height;
                    HudShot.Overlay(target, hud, (view, keys) =>
                    {
                        var bars = new UnitBarsView(view.Screen);
                        var panel = new PracticeView(view.Screen, keys);
                        RuntimePanels.Layout();
                        bars.Apply(scene, camera, me.Id, TeamId.Team1, hud);
                        panel.Apply(practice, away: false);
                    });
                    camera.ResetAspect();
                });
            }
            Object.DestroyImmediate(root);
        }
    }
}
