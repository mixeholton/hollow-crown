using System;
using HollowCrown.Client;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// Every model in the game's own light, for a look without playing (tools/unity.sh shot): model-*.png has one in each of
    /// its clips, close by, the first of each side in front; model-*-play.png the same as a player sees them. roster.png has
    /// all of them side by side, each as big as the content says.
    /// </summary>
    public static class ModelShot
    {
        private static readonly Vec2 Middle = new Vec2(110f, 64f);

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            Together(content, camera, materials, shoot);
            foreach (string id in ClipSet.ByUnit.Keys)
            {
                ClipSet set = ClipSet.ByUnit[id];
                string name = "model-" + id.Substring(id.LastIndexOf('.') + 1);
                var root = new GameObject(name);
                using (var models = new UnitModels())
                {
                    for (int i = 0; i < ClipSet.Count; i++)
                    {
                        UnitModel model = models.Take(id, root.transform);
                        float across = (i % 6 - 2.5f) * 2.6f + (i >= 6 ? 1.3f : 0f), away = i >= 6 ? 3f : 0f;
                        model.Root.transform.localPosition = MapSpace.ToWorld(new Vec2(Middle.X + across, Middle.Y + away));
                        model.Root.transform.localRotation = Quaternion.Euler(0f, i >= 6 ? 180f : 160f, 0f); // towards the camera
                        model.Root.transform.localScale = Vector3.one * Size(content, id);
                        var clip = (Clip)i;
                        float blow = set[clip].Blow;
                        model.Apply(new ClipPose { Clip = clip, From = clip, Weight = 1f, Shown = true, Time = blow > 0f ? blow : set[clip].Length * (clip == Clip.Death ? 1f : 0.3f) },
                            materials.ForTeam(i % 2 == 0 ? TeamId.Team1 : TeamId.Team2)!);
                    }
                    PlayerCamera.Look(camera, Middle);
                    shoot(1920, 1080, name + "-play.png");
                    float field = camera.fieldOfView;
                    camera.transform.position = MapSpace.ToWorld(new Vec2(Middle.X, Middle.Y - 11f), 5.5f);
                    camera.transform.LookAt(MapSpace.ToWorld(new Vec2(Middle.X, Middle.Y + 1f), 1f));
                    camera.fieldOfView = 42f;
                    shoot(1920, 1080, name + ".png");
                    camera.fieldOfView = field;
                }
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>As big as the content says, a Claimant or one more body of somebody.</summary>
        private static float Size(GameContent content, string id)
        {
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                ClaimantDefinition who = content.Claimants[i];
                if (who.Id == id) return who.Size;
                if (who.Bodies == null) continue;
                foreach (BodyDefinition body in who.Bodies.Others)
                    if (body.Id == id) return body.Size;
            }
            throw new ArgumentException($"nobody is {id}", nameof(id));
        }

        private static void Together(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            const int row = 10;
            var root = new GameObject("roster");
            using (var models = new UnitModels())
            {
                int i = 0;
                foreach (string id in ClipSet.ByUnit.Keys)
                {
                    UnitModel model = models.Take(id, root.transform);
                    model.Root.transform.localPosition = MapSpace.ToWorld(new Vec2(Middle.X + (i % row - (row - 1) * 0.5f) * 1.6f, Middle.Y + i / row * 2.1f - 1.5f));
                    model.Root.transform.localRotation = Quaternion.Euler(0f, 165f, 0f);
                    model.Root.transform.localScale = Vector3.one * Size(content, id);
                    model.Apply(new ClipPose { Clip = Clip.Idle, From = Clip.Idle, Weight = 1f, Shown = true }, materials.ForTeam(i++ % 2 == 0 ? TeamId.Team1 : TeamId.Team2)!);
                }
                float field = camera.fieldOfView;
                camera.transform.position = MapSpace.ToWorld(new Vec2(Middle.X, Middle.Y - 13f), 9f);
                camera.transform.LookAt(MapSpace.ToWorld(new Vec2(Middle.X, Middle.Y + 1f), 0.8f));
                camera.fieldOfView = 40f;
                shoot(1920, 1080, "roster.png");
                camera.fieldOfView = field;
            }
            Object.DestroyImmediate(root);
        }
    }
}
