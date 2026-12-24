using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>What aiming looks like (tools/unity.sh shot, aim.png): Vesper's bolt, her snuff out of reach, Brakka's collapse, and his wall while it cools.</summary>
    public static class AimShot
    {
        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            var root = new GameObject("Aims");
            var views = new List<AimView>();
            using (var models = new UnitModels())
            {
                void Show(string claimant, int slot, Vec2 self, Vec2 aim, bool ready)
                {
                    UnitModel model = models.Take("claimant.vesper", root.transform); // the others have no body yet
                    model.Root.transform.localPosition = MapSpace.ToWorld(self);
                    model.Root.transform.localRotation = Quaternion.LookRotation(MapSpace.ToWorld(aim - self));
                    model.Apply(new ClipPose { Clip = Clip.Idle, From = Clip.Idle, Weight = 1f, Shown = true }, materials.ForTeam(TeamId.Team1)!);
                    AimPicture picture = AimPicture.At(content.Claimants.Get(claimant).Abilities[slot], 1, self, 0.35f, aim);
                    if (!ready) picture.State = AimState.NotNow;
                    var view = new AimView(root.transform);
                    view.Apply(picture);
                    views.Add(view);
                }
                Show("claimant.vesper", 0, new Vec2(101f, 65f), new Vec2(106f, 67f), true);
                Show("claimant.vesper", 2, new Vec2(100f, 61f), new Vec2(109f, 60f), true);
                Show("claimant.brakka", 3, new Vec2(114f, 65f), new Vec2(118f, 67f), true);
                Show("claimant.brakka", 2, new Vec2(116f, 60f), new Vec2(120f, 61f), false);
                PlayerCamera.Look(camera, new Vec2(110f, 64f));
                shoot(1920, 1080, "aim.png");
                foreach (AimView view in views) view.Dispose();
            }
            Object.DestroyImmediate(root);
        }
    }
}
