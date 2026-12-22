using HollowCrown.View;
using UnityEditor;
using UnityEngine;

namespace HollowCrown.Editor
{
    /// <summary>
    /// How the models that art/blender makes come into the project: a unit's file is Resources/Models/&lt;content id&gt;.fbx,
    /// its clips are sampled by hand (<see cref="UnitModel"/>), and its surfaces take the materials made here by name.
    /// </summary>
    public sealed class ModelImport : AssetPostprocessor
    {
        private const string Folder = HudSetup.Folder + "/" + UnitModels.Folder + "/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder, System.StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.bakeAxisConversion = false; // baked, it looks the other way
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importConstraints = false;
            importer.isReadable = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; // for their names
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
        }

        public override uint GetVersion() => 2;
    }

    /// <summary>The materials every model shares (docs/THEME.md §5), made or refreshed by <see cref="ProjectSetup.Run"/>.</summary>
    public static class ModelSetup
    {
        public static void Ensure()
        {
            string folder = HudSetup.Folder + "/" + UnitModels.Folder;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(HudSetup.Folder, UnitModels.Folder);
            Make(folder, UnitModels.Body, Color.white, Color.black, 1f);
            Make(folder, UnitModels.Glow, new Color(0.35f, 0.18f, 0.05f), new Color(1f, 0.71f, 0.33f), 0f); // candlelight
            AssetDatabase.SaveAssets();
            Debug.Log($"Hollow Crown: model materials set up ({folder})");
        }

        private static void Make(string folder, string name, Color colour, Color glow, float painted)
        {
            string path = $"{folder}/{name}.mat";
            Shader shader = Shader.Find("HollowCrown/Painted");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", colour);
            material.SetColor("_Glow", glow);
            material.SetFloat("_Painted", painted);
            EditorUtility.SetDirty(material);
        }
    }
}
