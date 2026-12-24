using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>The Hollow Crown (tools/unity.sh shot): on the dais (crown-lies.png), worn as a player sees it (crown-worn.png), and both close by.</summary>
    public static class CrownShot
    {
        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
            var wire = new WireContent(content);
            var history = new SnapshotHistory();
            var scene = new UnitScene(new UnitLooks(content, wire));
            MatchNews news = new ClientMatchView(content, wire, TeamId.Team1).News;
            Unit me = session.Team1[0];
            var at = new Vec2(110f, 64f);
            var root = new GameObject("Crown");
            using (var units = new UnitViews(root.transform, materials))
            using (var crown = new CrownView(root.transform))
            {
                me.Position = at - new Vec2(0f, 2.5f);
                session.Match.Step();
                history.Capture(session.World, TeamId.Team1, wire);
                var moment = new SnapshotInterpolator();
                moment.Update(history, (uint)session.World.Tick, session.World.Tick);
                scene.Update(moment);
                units.Apply(scene, 0);
                units.Apply(scene, 1);
                news.SetCrown(CrownStatus.OnGround, at, TeamId.Neutral, UnitId.None);
                crown.Apply(news, scene, 1.4);
                PlayerCamera.Look(camera, at);
                shoot(1920, 1080, "crown-lies.png");
                Near(camera, at, 0.9f, () => shoot(1200, 900, "crown-lies-near.png"));
                news.SetCrown(CrownStatus.Carried, at, TeamId.Team1, me.Id);
                crown.Apply(news, scene, 1.4);
                shoot(1920, 1080, "crown-worn.png");
                Near(camera, me.Position, 2f, () => shoot(1200, 900, "crown-worn-near.png"));
            }
            Object.DestroyImmediate(root);
        }

        private static void Near(Camera camera, Vec2 at, float height, Action shoot)
        {
            Vector3 place = camera.transform.position;
            Quaternion turn = camera.transform.rotation;
            float field = camera.fieldOfView;
            camera.transform.position = MapSpace.ToWorld(at - new Vec2(0f, 4.2f), height + 2.4f);
            camera.transform.LookAt(MapSpace.ToWorld(at, height));
            camera.fieldOfView = 32f;
            shoot();
            camera.fieldOfView = field;
            camera.transform.SetPositionAndRotation(place, turn);
        }
    }
}
