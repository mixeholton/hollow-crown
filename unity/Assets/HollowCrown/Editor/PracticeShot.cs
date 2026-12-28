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
    /// after the first blow and with no cooldowns (practice.png); and the same with the tutorial's longest lesson, the shop
    /// open beside it (tutorial.png). Then the Cook with the first of two keys pressed (in-hand.png), and the Sawyers, Fen hurt and
    /// shielded (two-healths.png).
    /// </summary>
    public static class PracticeShot
    {
        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<string, Action<RenderTexture>> shoot)
        {
            Draw(content, camera, materials, shoot, null);
            Draw(content, camera, materials, shoot, "claimant.ursel");
            Draw(content, camera, materials, shoot, "claimant.odo");
        }

        private static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<string, Action<RenderTexture>> shoot, string? who)
        {
            MatchConfig config = MatchConfig.Standard(3, 3);
            if (who != null) config.Team1 = new[] { who, config.Team1[1], config.Team1[2] };
            MatchSession session = PracticeGround.Create(content, config);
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
                if (me.BodyAt(1) is Unit other)
                {
                    other.Position = me.Position + new Vec2(-6f, 2f);
                    world.Combat.Deal(null, other, DamageType.True, 0.45f * other.MaxHealth);
                    other.Shields.Add(default, 0.2f * other.MaxHealth, world.Tick + 900);
                    Frame();
                }
                if (who != null)
                {
                    if (hud.Claimant!.HasPairs) hud.Begun = 1;
                    Shoot(hud.Claimant.HasPairs ? "in-hand.png" : "two-healths.png", null);
                    Object.DestroyImmediate(root);
                    return;
                }
                Shoot("practice.png", null);
                var lessons = new Lessons(content);
                while (lessons.Now != Lesson.Bulwark) lessons.Skip();
                Shoot("tutorial.png", lessons);

                void Shoot(string file, Lessons? taught) => shoot(file, target =>
                {
                    camera.aspect = target.width / (float)target.height;
                    HudShot.Overlay(target, hud, (view, keys) =>
                    {
                        var bars = new UnitBarsView(view.Screen);
                        var panel = new PracticeView(view.Screen, keys);
                        var shop = new ShopView(view.Screen, hud, keys);
                        var lesson = new LessonsView(view.Screen, keys);
                        RuntimePanels.Layout();
                        bars.Apply(scene, camera, me.Id, TeamId.Team1, hud);
                        shop.Show(taught != null);
                        shop.Apply(hud);
                        panel.Apply(practice, away: shop.Shown);
                        lesson.Apply(taught);
                    });
                    camera.ResetAspect();
                });
            }
            Object.DestroyImmediate(root);
        }
    }
}
