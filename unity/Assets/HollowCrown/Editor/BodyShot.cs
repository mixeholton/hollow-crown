using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>Every body painted in code (<see cref="BodyShapes"/>), close by and as a player sees it (tools/unity.sh shot): bodies-*.png.</summary>
    public static class BodyShot
    {
        private static readonly Vec2 Middle = new Vec2(110f, 64f);

        public static void Draw(GameContent content, Camera camera, GreyboxMaterials materials, Action<int, int, string> shoot)
        {
            var looks = new UnitLooks(content, new WireContent(content));
            List<string> claimants = new List<string>(), levies = new List<string>(), monsters = new List<string>(), great = new List<string>(), devices = new List<string>(), guards = new List<string>();
            for (int a = 1; a < looks.Count; a++)
            {
                UnitLook look = looks[a];
                if (look.Kind == UnitKind.Claimant && !ClipSet.ByUnit.ContainsKey(look.Id)) claimants.Add(look.Id);
                else if (look.Kind == UnitKind.Levy) levies.Add(look.Id);
                else if (look.Id.StartsWith("guard.")) guards.AddRange(new[] { look.Id, look.Id, "levy.footman" }); // both sides', and a Levy for its size
                else if (look.Kind == UnitKind.Monster) (look.Height >= 2.2f ? great : monsters).Add(look.Id);
                else if (look.Kind == UnitKind.Device) devices.Add(look.Id);
            }
            var root = new GameObject("Bodies");
            using (var views = new UnitViews(root.transform, materials))
            {
                const int row = 8; // as many as the close picture is wide
                for (int from = 0; from < claimants.Count; from += row)
                    Row(root, views, claimants.GetRange(from, Math.Min(row, claimants.Count - from)), $"claimants-{from / row + 1}", 1.75f, camera, shoot, 0u);
                Row(root, views, monsters, "monsters", 3.1f, camera, shoot, 0u);
                Row(root, views, great, "great", 3.3f, camera, shoot, 0u);
                Row(root, views, guards, "guards", 2.6f, camera, shoot, 0u);
                devices.AddRange(devices); // both sides' in turn, a Levy beside them for their size
                devices.Add("levy.footman");
                Row(root, views, devices, "devices", 1.1f, camera, shoot, 0u);
                // Standing, two halves of a step, drawn back, at the blow, hurt, hidden.
                var states = new[] { 0u, 255u << 8 | 64u, 255u << 8 | 192u, 129u << 16, 127u << 16, 31u << 24, 1u << 29 };
                Row(root, views, levies, "levies", 1.5f, camera, shoot, states);
            }
            Object.DestroyImmediate(root);
        }

        private static void Row(GameObject root, UnitViews views, List<string> ids, string name, float apart, Camera camera, Action<int, int, string> shoot, params uint[] states)
        {
            var made = new List<GameObject>();
            for (int i = 0; i < ids.Count; i++)
                for (int s = 0; s < states.Length; s++)
                {
                    int column = states.Length > 1 ? s : i, columns = states.Length > 1 ? states.Length : ids.Count;
                    float across = (column - (columns - 1) * 0.5f) * apart, away = states.Length > 1 ? i * 1.9f - 1f : 0f;
                    TeamId team = ids[i].StartsWith("monster.") ? TeamId.Neutral : column % 2 == 0 ? TeamId.Team1 : TeamId.Team2;
                    var body = new GameObject(ids[i]);
                    body.transform.SetParent(root.transform, false);
                    body.transform.localPosition = MapSpace.ToWorld(new Vec2(Middle.X + across, Middle.Y + away));
                    body.transform.localRotation = Quaternion.Euler(0f, 155f, 0f);
                    Mesh mesh = views.Body(ids[i], team);
                    body.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer renderer = body.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = views.Painted;
                    renderer.SetShaderUserValue(states[s]);
                    made.Add(body);
                    if (s == 0) Debug.Log($"Hollow Crown: body {ids[i]}: {mesh.triangles.Length / 3} triangles");
                }
            PlayerCamera.Look(camera, Middle);
            shoot(1920, 1080, $"bodies-{name}-play.png");
            float field = camera.fieldOfView;
            camera.transform.position = MapSpace.ToWorld(new Vec2(Middle.X, Middle.Y - 11f), 7f);
            camera.transform.LookAt(MapSpace.ToWorld(Middle, 0.9f));
            camera.fieldOfView = name == "levies" || name == "guards" ? 30f : name == "great" ? 60f : 42f;
            shoot(1920, 1080, $"bodies-{name}.png");
            camera.fieldOfView = field;
            foreach (GameObject body in made) Object.DestroyImmediate(body);
        }
    }
}
