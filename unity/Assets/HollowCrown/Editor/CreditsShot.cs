using HollowCrown.Client;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.Editor
{
    /// <summary>What others made, with the licence that has the longest lines (tools/unity.sh shot choose).</summary>
    public static class CreditsShot
    {
        public static void Draw(RenderTexture target)
        {
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                var page = new CreditsPage(ContentSource.Licences);
                page.Choose(Widest(page));
                var view = new CreditsView(document.rootVisualElement, page);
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

        private static int Widest(CreditsPage page)
        {
            (int row, int width) = (0, 0);
            for (int i = 0; i < page.Count; i++)
                foreach (string line in page[i].Text)
                    if (line.Length > width) (row, width) = (i, line.Length);
            return row;
        }
    }
}
