using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>The page at the end of a match of half an hour (tools/unity.sh shot choose).</summary>
    public static class ReportShot
    {
        /// <summary>The player's own: the third of Team 1.</summary>
        public static readonly UnitId Me = new UnitId(2, 1);

        private static readonly string[] Who = { "brakka", "mordaunt", "vesper", "ilse", "sorrel", "grael", "kesh", "quill", "rook", "wren" };
        /// <summary>Level, kills, deaths, assists; harm to Claimants and to buildings, taken, healed, gold, last hits.</summary>
        private static readonly int[][] Did =
        {
            new[] { 16, 4, 6, 14, 14210, 3890, 31877, 6240, 11240, 151 }, new[] { 15, 7, 5, 9, 18904, 2107, 24630, 8112, 11873, 96 },
            new[] { 17, 11, 4, 8, 27655, 1460, 12208, 0, 13420, 188 }, new[] { 16, 9, 3, 7, 24318, 9724, 9876, 1204, 14105, 214 }, new[] { 13, 1, 7, 19, 6120, 640, 14022, 12877, 8460, 22 },
            new[] { 16, 3, 7, 10, 12760, 2210, 36410, 2875, 10380, 139 }, new[] { 15, 8, 8, 4, 21066, 980, 19544, 3310, 11702, 88 },
            new[] { 16, 6, 6, 8, 23907, 1105, 13250, 0, 11954, 176 }, new[] { 15, 7, 5, 5, 20483, 5218, 11093, 960, 12630, 203 }, new[] { 13, 1, 6, 16, 5230, 310, 12411, 14986, 7985, 18 },
        };

        /// <summary>The server's message.</summary>
        /// <param name="most">With the highest numbers a message can hold, and everybody with six pieces.</param>
        public static byte[] Message(GameContent content, WireContent wire, MatchResult result, bool most, string? all = null)
        {
            var w = new BitWriter(new byte[4096]);
            w.WriteBits((uint)MessageType.MatchReport, 8);
            w.WriteRanged((int)result, 0, (int)MatchResult.Draw);
            w.WriteVarUInt((uint)(1692 * SimInfo.TicksPerSecond));
            w.WriteRanged(Who.Length, 0, MatchScore.MaxSeats);
            for (int i = 0; i < Who.Length; i++)
            {
                w.WriteBool(true);
                w.WriteRanged(i, 0, CommandCodec.UnitIndexLimit - 1);
                w.WriteVarUInt(1);
                w.WriteRanged(i < 5 ? 1 : 2, 1, 2);
                w.WriteVarUInt((uint)wire.ArchetypeIndex(all ?? "claimant." + Who[i]));
                w.WriteRanged(most ? 18 : Did[i][0], 0, MatchReport.MaxLevel);
                for (int k = 1; k < 4; k++) w.WriteRanged(most ? 188 : Did[i][k], 0, PublicScore.MaxCount);
                for (int k = 4; k < 10; k++) w.WriteRanged(most ? Quantize.MaxWhole : Did[i][k], 0, Quantize.MaxWhole);
                for (int s = 0; s < Inventory.Slots; s++) w.WriteVarUInt(most || s < 4 + i % 3 ? (uint)(1 + (11 + 7 * i + 5 * s) % content.Regalia.Count) : 0u);
            }
            var message = new byte[w.ByteCount];
            Buffer.BlockCopy(w.Buffer, 0, message, 0, message.Length);
            return message;
        }

        /// <summary>What a player of Team 1 is told.</summary>
        public static ReportHud Told(GameContent content, WireContent wire, MatchResult result, bool most, string? all = null)
        {
            byte[] message = Message(content, wire, result, most, all);
            MatchReport report = MatchReport.TryRead(new BitReader(message, message.Length), wire) ?? throw new InvalidOperationException("no report");
            var hud = new ReportHud(content, wire);
            var names = new SeatNames(5) { [TeamId.Team1, 0] = "Søren Æblekind", [TeamId.Team1, 2] = "Ann", [TeamId.Team2, 4] = "WWWWWWWWWWWWWWWW" };
            hud.Update(report, Me, TeamId.Team1, 0, names);
            hud.Update(report, Me, TeamId.Team1, ReportHud.After, names);
            return hud;
        }

        public static void Draw(GameContent content, RenderTexture target)
        {
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                var view = new ReportView(document.rootVisualElement, Told(content, new WireContent(content), MatchResult.Team1Won, most: false), "Back to the start");
                view.Offer();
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
