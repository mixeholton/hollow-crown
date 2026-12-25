using HollowCrown.Client;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowCrown.View
{
    /// <summary>What of the settings Unity has to be told: pictures a second, the world's sharpness, the window, and the sides' colours.</summary>
    public static class ScreenSettings
    {
        /// <summary>In the editor only the colours: the rest would change the project.</summary>
        public static void Apply(GameSettings settings)
        {
            SideColours.Use(settings.ClearColours);
            if (Application.isEditor) return;
            QualitySettings.vSyncCount = settings.FrameRate == 0 ? 1 : 0;
            Application.targetFrameRate = settings.FrameRate > 0 ? settings.FrameRate : -1;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset world) world.renderScale = settings.WorldScale;
        }

        /// <summary>The whole screen or three quarters of it. Not told each time: a game may be started in a window of its own.</summary>
        public static void Fill(bool windowed)
        {
            if (Application.isEditor || Application.isBatchMode) return;
            int width = Display.main.systemWidth, height = Display.main.systemHeight;
            if (windowed) Screen.SetResolution(width * 3 / 4, height * 3 / 4, FullScreenMode.Windowed);
            else Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
        }
    }
}
