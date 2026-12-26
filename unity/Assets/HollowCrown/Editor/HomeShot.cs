using System;
using System.IO;
using HollowCrown.Client;
using HollowCrown.Sim.Bots;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>The page to open and join private matches on, with a match to come back to and a code half typed (tools/unity.sh shot choose).</summary>
    public static class HomeShot
    {
        public static void Draw(RenderTexture target)
        {
            string folder = Path.Combine(Application.temporaryCachePath, "home-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                File.WriteAllText(SeatMemory.OfLobby(folder, "here", 1).File, "here\n1f\nWXKPT");
                var page = new HomePage(SeatMemory.OfLobby(folder, "here", 1));
                page.Ask(BotTier.Easy);
                foreach (char c in "bcd") page.Type(c);
                page.Tell("No match has this code. It is mistyped, or the match is over: ask your friend for it again");
                var view = new HomeView(document.rootVisualElement, page);
                view.Apply();
                RuntimePanels.Draw();
                RuntimePanels.Draw();
            }
            finally
            {
                Directory.Delete(folder, true);
                Object.DestroyImmediate(document.gameObject);
                Object.DestroyImmediate(settings);
            }
        }
    }
}
