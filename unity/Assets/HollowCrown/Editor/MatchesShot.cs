using System;
using System.IO;
using HollowCrown.Client;
using HollowCrown.Sim;
using HollowCrown.Sim.Replays;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>The list of the matches one has played, eleven of them, one from an older version of the game (tools/unity.sh shot choose).</summary>
    public static class MatchesShot
    {
        private static readonly string[] Who = { "vesper", "grael", "rook", "nell", "kesh", "quill", "wren", "maud", "bram", "ysolt", "piers" };

        public static void Draw(RenderTexture target)
        {
            string folder = Path.Combine(Application.temporaryCachePath, "matches-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Sim.Setup.GameContent content = ContentSource.Load();
            for (int i = 0; i < Who.Length; i++)
            {
                using FileStream file = File.Create(Path.Combine(folder, FormattableString.Invariant($"2026-12-{10 + i:00}_{14 + i % 8}{7 + 4 * i:00}09_1-1.hcr")));
                new Replay
                {
                    ContentFingerprint = content.Fingerprint + (i == 7 ? 1UL : 0UL), Team1 = new[] { "claimant." + Who[i] }, Team2 = new[] { "claimant.rook" },
                    EndTick = (1500 + 97 * i) * SimInfo.TicksPerSecond, Result = i % 3 == 1 ? MatchResult.Team2Won : MatchResult.Team1Won,
                }.Write(file);
            }
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                var page = new MatchesPage(new MatchShelf(folder), content);
                page.Open(3);
                var view = new MatchesView(document.rootVisualElement, page);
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
