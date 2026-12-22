using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowCrown.Editor
{
    /// <summary>
    /// The project's render settings, made once and kept (docs/BLUEPRINT.md §1, M6): one URP pipeline asset and its
    /// Forward+ renderer under Assets/HollowCrown/Settings, the default pipeline and the pipeline of every quality level;
    /// the HUD's panel settings (<see cref="HudSetup"/>) and the greybox scene.
    /// Idempotent: <c>Unity -batchmode -projectPath unity -executeMethod HollowCrown.Editor.ProjectSetup.Run -quit</c>
    /// (tools/unity.sh setup).
    /// </summary>
    public static class ProjectSetup
    {
        public const string Folder = "Assets/HollowCrown/Settings";
        public const string PipelinePath = Folder + "/HollowCrownURP.asset";
        public const string RendererPath = Folder + "/HollowCrownRenderer.asset";

        [MenuItem("Hollow Crown/Project Setup")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/HollowCrown", "Settings");
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            // Forward+ (docs/BLUEPRINT.md §1): many lights for ability effects without a per-object light limit.
            renderer.renderingMode = RenderingMode.ForwardPlus;
            EditorUtility.SetDirty(renderer);
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
            Debug.Log($"Hollow Crown: URP set up ({PipelinePath}, {QualitySettings.names.Length} quality levels)");
            HudSetup.Ensure();
            ModelSetup.Ensure();
            GreyboxScene.Ensure();
        }
    }
}
