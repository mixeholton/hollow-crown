using System;
using System.IO;
using System.Reflection;
using HollowCrown.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.Editor
{
    /// <summary>
    /// The HUD's panel settings (M6 HUD b), made or refreshed by <see cref="ProjectSetup.Run"/>: laid out for
    /// 1920 × 1080 and scaled with the screen's height, so a wide screen shows more map and not a bigger panel.
    /// </summary>
    public static class HudSetup
    {
        public const string Folder = "Assets/HollowCrown/Resources";
        public const string PanelPath = Folder + "/" + OwnHudView.PanelName + ".asset";
        public const string ThemePath = ProjectSetup.Folder + "/HudTheme.tss";

        public static void Ensure()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/HollowCrown", "Resources");
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme == null) throw new FileNotFoundException(ThemePath);
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 1f;
            EditorUtility.SetDirty(panel);
            foreach (string name in new[] { AimView.MaterialName, FieldView.MissileMaterial, FieldView.AreaMaterial, CastGroundView.MaterialName, JourneysView.MaterialName, MoteView.MaterialName })
            {
                string path = $"{Folder}/{name}.mat"; // in Resources, or a build would leave its shader out
                if (AssetDatabase.LoadAssetAtPath<Material>(path) == null) AssetDatabase.CreateAsset(new Material(Shader.Find("HollowCrown/" + name)), path);
            }
            string[] surfaces = { PalaceGrounds.Things, PalaceGrounds.Ground, PalaceGrounds.StoneWork };
            for (int surface = 0; surface < surfaces.Length; surface++)
            {
                string path = $"{Folder}/{surfaces[surface]}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("HollowCrown/Palace")), path);
                material.SetFloat("_Surface", surface);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Hollow Crown: HUD panel set up ({PanelPath})");
        }
    }

    /// <summary>
    /// Runs the UI Toolkit panels by hand, outside play mode, for a test that measures one and a shot that draws one.
    /// Unity keeps these calls to itself, so they go by name; only the editor uses them.
    /// </summary>
    public static class RuntimePanels
    {
        private static readonly Type Utility =
            typeof(UIDocument).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility", true)!;

        /// <summary>Styles and layout of every panel, brought up to date.</summary>
        public static void Layout() => Call("UpdatePanels");

        /// <summary>Draws the panels that have a target texture into it.</summary>
        public static void Draw()
        {
            Layout();
            Call("RepaintPanels");
            Call("RenderOffscreenPanels");
        }

        private static void Call(string name)
        {
            MethodInfo method = Utility.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new MissingMethodException(Utility.FullName, name);
            ParameterInfo[] parameters = method.GetParameters();
            var arguments = new object?[parameters.Length];
            for (int i = 0; i < arguments.Length; i++)
                arguments[i] = parameters[i].ParameterType.IsValueType ? Activator.CreateInstance(parameters[i].ParameterType) : null;
            method.Invoke(null, arguments);
        }
    }
}
