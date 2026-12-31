using System;
using System.IO;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// The greybox scene (M6): a <see cref="MapView"/> with its material assets, an overview camera and a sun; first
    /// in the build. Made or refreshed by <see cref="ProjectSetup.Run"/>; the map itself is drawn at play from the
    /// content, so the scene never holds a stale copy.
    /// </summary>
    public static class GreyboxScene
    {
        public const string MaterialFolder = ProjectSetup.Folder + "/Greybox";
        public const string ScenePath = "Assets/HollowCrown/Scenes/Greybox.unity";
        /// <summary>Above the map's south edge, looking north over the whole 160 × 110 m map.</summary>
        public static readonly Vector3 OverviewPosition = new Vector3(110f, 178f, -48f);
        public static readonly Vector3 OverviewTarget = new Vector3(110f, 0f, 78f);

        public static GreyboxMaterials EnsureMaterials()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(ProjectSetup.Folder, "Greybox");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var materials = new GreyboxMaterials();
            foreach ((string name, Color colour) in GreyboxMaterials.Palette)
            {
                string path = $"{MaterialFolder}/{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                material.color = colour;
                EditorUtility.SetDirty(material);
                materials.Set(name, material);
            }
            return materials;
        }

        public static void Ensure()
        {
            GreyboxMaterials materials = EnsureMaterials();
            string folder = Path.GetDirectoryName(ScenePath)!.Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/HollowCrown", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.95f;
            light.color = new Color(0.80f, 0.86f, 1f); // a cold evening; what is warm is the household's own light
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.40f, 0.50f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.28f, 0.33f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.15f, 0.15f);

            var cameraObject = new GameObject("Overview Camera") { tag = "MainCamera" };
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 400f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
            cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraObject.transform.position = OverviewPosition;
            cameraObject.transform.LookAt(OverviewTarget);

            var mapObject = new GameObject("Map");
            mapObject.AddComponent<MapView>().Materials = materials;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (!scenes.Any(s => s.path == ScenePath))
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(scenes).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Hollow Crown: greybox scene saved ({ScenePath}, {GreyboxMaterials.Palette.Length} materials)");
        }

        /// <summary>
        /// The greybox scene drawn through its camera into unity/Logs/greybox.png, and as a player sees Team 1's
        /// fountain and the map's middle (greybox-fountain.png, greybox-middle.png), for a look without opening the
        /// editor (tools/unity.sh shot; needs a GPU, so not with -nographics).
        /// </summary>
        public static void Shot()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindAnyObjectByType<MapView>();
            GameContent content = ContentSource.Load();
            view.Build(content);
            Camera camera = Camera.main;
            var wire = new WireContent(content);
            var root = new GameObject("Structures");
            var structures = new StructuresView(root.transform, view.Materials, new UnitLooks(content, wire));
            var known = new ClientMatchView(content, wire, TeamId.Team1);
            structures.Apply(known, 0);
            var passages = new PassagesView(root.transform, view.Materials, content.Map);
            known.News.SetBulwark(content.Map.KeeperOf(content.Map.Passages[2]), false); // one shut, to see it so
            passages.Apply(known.News);
            Shot(camera, 1600, 1000, "greybox.png");
            PlayerCamera.Look(camera, new Vec2(5f, 64f));
            Shot(camera, 1920, 1080, "greybox-fountain.png");
            PlayerCamera.Look(camera, content.Map.Passages[0].Exit);
            Shot(camera, 1920, 1080, "greybox-passage.png");
            PlayerCamera.Look(camera, new Vec2(40f, 104f));
            Shot(camera, 1920, 1080, "greybox-moat.png");
            PlayerCamera.Look(camera, new Vec2(66f, 22f));
            Shot(camera, 1920, 1080, "greybox-orchard.png");
            PlayerCamera.Look(camera, new Vec2(110f, 112f));
            Shot(camera, 1920, 1080, "greybox-pit.png");
            passages.Dispose();
            structures.Dispose(); // a fight has its own
            Object.DestroyImmediate(root);
            Choosing(camera, content, view.Materials);
            Shot(camera, 1920, 1080, "shop.png", target => HudShot.Draw(content, target, shop: true));
            Shot(camera, 1920, 1080, "says-vesper.png", target => HudShot.Draw(content, target, rests: 3, who: "claimant.vesper"));
            Shot(camera, 1920, 1080, "says-kesh.png", target => HudShot.Draw(content, target, rests: 2, who: "claimant.kesh"));
            Shot(camera, 1920, 1080, "says-nature.png", target => HudShot.Draw(content, target, rests: -1, who: "claimant.tobias"));
            Shot(camera, 1920, 1080, "says-trait.png", target => HudShot.Draw(content, target, rests: -3, who: "claimant.osric"));
            Shot(camera, 1920, 1080, "says-stats.png", target => HudShot.Draw(content, target, rests: -2));
            Shot(camera, 1800, PictureShot.Height(content, 1800), "pictures.png", target => PictureShot.Draw(content, target));
            Shot(camera, 1920, 1080, "notice.png", target => HudShot.Draw(content, target, notice: true));
            HudShot.Hound(content, camera, view.Materials, over => Shot(camera, 1920, 1080, "hound.png", over));
            HudShot.Fight(content, camera, view.Materials, false, over => Shot(camera, 1920, 1080, "bars.png", over));
            HudShot.Fight(content, camera, view.Materials, true, over => Shot(camera, 1920, 1080, "score.png", over));
            ModelShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            BodyShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            AimShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            FallenShot.Draw(content, camera, view.Materials, (name, over) => Shot(camera, 1920, 1080, name, over));
            CrownShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            TowerShot.Draw(content, camera, view.Materials, (name, over) => Shot(camera, 1920, 1080, name, over));
            FieldShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            CastShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            WallShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            SawShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            LikenessShot.Draw(content, camera, view.Materials, (width, height, name, over) => Shot(camera, width, height, name, over));
            PracticeShot.Draw(content, camera, view.Materials, (name, over) => Shot(camera, 1920, 1080, name, over));
            MoteShot.Draw(content, camera, view.Materials, (width, height, name) => Shot(camera, width, height, name));
            PlayerCamera.Look(camera, new Vec2(110f, 64f));
            Shot(camera, 1920, 1080, "greybox-middle.png");
            Cost(camera, "the middle");
            PlayerCamera.Look(camera, new Vec2(66f, 22f));
            Cost(camera, "the orchard");
            view.Clear();
        }

        /// <summary>The page to choose a Claimant on alone (tools/unity.sh shot choose): looked at a painted body, and at a model.</summary>
        public static void ShotChoosing()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindAnyObjectByType<MapView>();
            Choosing(Camera.main, ContentSource.Load(), view.Materials);
        }

        /// <summary>The walls raised during a match alone (tools/unity.sh shot walls).</summary>
        public static void ShotWalls() => Alone((content, camera, materials) => WallShot.Draw(content, camera, materials, (width, height, name) => Shot(camera, width, height, name)));

        /// <summary>The Sawyers alone (tools/unity.sh shot saw).</summary>
        public static void ShotSaw() => Alone((content, camera, materials) => SawShot.Draw(content, camera, materials, (width, height, name) => Shot(camera, width, height, name)));

        /// <summary>The Court Painter and her likenesses alone (tools/unity.sh shot likeness).</summary>
        public static void ShotLikeness() => Alone((content, camera, materials) => LikenessShot.Draw(content, camera, materials, (width, height, name, over) => Shot(camera, width, height, name, over)));

        /// <summary>Those who are about to be elsewhere, alone (tools/unity.sh shot journey).</summary>
        public static void ShotJourney() => Alone((content, camera, materials) => JourneyShot.Draw(content, camera, materials, (width, height, name) => Shot(camera, width, height, name)));

        /// <summary>A practice match alone (tools/unity.sh shot practice).</summary>
        public static void ShotPractice() => Alone((content, camera, materials) => PracticeShot.Draw(content, camera, materials, (name, over) => Shot(camera, 1920, 1080, name, over)));

        private static void Alone(Action<GameContent, Camera, GreyboxMaterials> draw)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var view = Object.FindAnyObjectByType<MapView>();
            GameContent content = ContentSource.Load();
            view.Build(content);
            draw(content, Camera.main, view.Materials);
            view.Clear();
        }

        private static void Choosing(Camera camera, GameContent content, GreyboxMaterials materials)
        {
            Shot(camera, 1920, 1080, "hud.png", target => HudShot.Draw(content, target));
            Shot(camera, 1920, 1080, "two-keys.png", target => HudShot.Draw(content, target, who: "claimant.ursel"));
            Shot(camera, 1920, 1080, "two-bodies.png", target => HudShot.Draw(content, target, rests: -3, who: "claimant.odo"));
            foreach (string id in new[] { "claimant.wilmot", "claimant.vesper", "claimant.ursel" })
                Shot(camera, 1920, 1080, $"choose-{id.Substring(id.IndexOf('.') + 1)}.png", target => ChooseShot.Draw(content, materials, target, id));
            Shot(camera, 1920, 1080, "choose-races.png", target => ChooseShot.Draw(content, materials, target, "claimant.griselda", list => list.Order(ChooseSort.Race)));
            Shot(camera, 1440, 1080, "choose-4-3.png", target => ChooseShot.Draw(content, materials, target, "claimant.wilmot"));
            Shot(camera, 1920, 1080, "choose-asked.png", target => ChooseShot.Draw(content, materials, target, "claimant.mabel", list =>
            {
                list.Order(ChooseSort.Difficulty);
                list.Toggle((int)HollowCrown.Sim.Claimants.ClaimantRole.Support);
                foreach (char c in "healer") list.Type(c);
            }));
            foreach ((int width, string name, float wanted) in new[] { (1920, "hud-120.png", 1.2f), (1920, "hud-80.png", 0.8f), (1440, "hud-4-3.png", 1f) })
                HudShot.Hound(content, camera, materials, over => Shot(camera, width, 1080, name, over), wanted);
            Shot(camera, 1920, 1080, "home.png", HomeShot.Draw);
            Shot(camera, 1920, 1080, "matches.png", MatchesShot.Draw);
            Shot(camera, 1920, 1080, "credits.png", CreditsShot.Draw);
            Shot(camera, 1920, 1080, "settings.png", target => SettingsShot.Draw(target, keys: false));
            Shot(camera, 1920, 1080, "recap.png", target => RecapShot.Draw(content, target));
            Shot(camera, 1920, 1080, "report.png", target => ReportShot.Draw(content, target));
            Shot(camera, 1920, 1080, "keys.png", target => SettingsShot.Draw(target, keys: true));
        }

        /// <summary>Logs what one picture costs at 1920 x 1080, drawing and all: many in a row, and the last one read back.</summary>
        private static void Cost(Camera camera, string what)
        {
            const int frames = 300;
            var target = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            void Wait()
            {
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // the card has to be done with everything before it
                RenderTexture.active = previous;
            }
            RenderPipeline.SubmitRenderRequest(camera, request);
            Wait();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < frames; i++) RenderPipeline.SubmitRenderRequest(camera, request);
            Wait();
            Debug.Log($"Hollow Crown: {what} costs {watch.Elapsed.TotalMilliseconds / frames:0.00} ms a picture at 1920 x 1080 ({SystemInfo.graphicsDeviceName})");
            Object.DestroyImmediate(pixel);
            target.Release();
            Object.DestroyImmediate(target);
        }

        private static void Shot(Camera camera, int width, int height, string name, System.Action<RenderTexture>? over = null)
        {
            var target = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            // The editor draws a stand-in while a shader compiles in the background: compile now, and draw twice.
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            for (int pass = 0; pass < 2; pass++)
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
                else
                {
                    camera.targetTexture = target;
                    camera.Render();
                    camera.targetTexture = null;
                }
            }
            over?.Invoke(target);
            ShaderUtil.allowAsyncCompilation = async;
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", name));
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
            Debug.Log($"Hollow Crown: greybox shot saved ({path})");
        }
    }
}
