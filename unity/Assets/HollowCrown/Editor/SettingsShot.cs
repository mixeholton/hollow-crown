using HollowCrown.Client;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.Editor
{
    /// <summary>The settings, each side, with something of each changed (tools/unity.sh shot choose).</summary>
    public static class SettingsShot
    {
        public static void Draw(RenderTexture target, bool keys)
        {
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                var page = new SettingsPage(new GameSettings(), KeyPress.NameOf);
                var view = new SettingsView(document.rootVisualElement, page, "Leave the match");
                page.Step(Setting.Colours, 1);
                page.Step(Setting.Music, -4);
                page.TurnCast(0);
                if (keys)
                {
                    page.Turn(true);
                    page.Ask(1);
                    page.Press("<Keyboard>/space");
                    page.Settings.SetKey(4, "<Mouse>/backButton");
                }
                view.Apply();
                RuntimePanels.Draw();
                if (!keys) view.Point(view.Row(Setting.Colours).worldBound.center);
                view.Apply();
                RuntimePanels.Draw();
                RuntimePanels.Draw();
            }
            finally
            {
                Object.DestroyImmediate(document.gameObject);
                Object.DestroyImmediate(settings);
            }
        }
    }
}
