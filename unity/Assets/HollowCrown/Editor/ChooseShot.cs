using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>The page a Claimant is chosen on, drawn while friends and enemies choose too (tools/unity.sh shot).</summary>
    public static class ChooseShot
    {
        private sealed class Nowhere : IClientTransport
        {
            public void Send(byte[] data, int count, bool reliable) { }
        }

        /// <summary>A session at that point of a gathering: the player's seat is Team 1's first.</summary>
        public static ClientSession Session(GameContent content, Action<Choosing, WireContent> set, IClientTransport? transport = null)
        {
            var wire = new WireContent(content);
            var session = new ClientSession(wire, transport ?? new Nowhere(), TeamId.Team1, 0);
            session.OnConnected();
            var said = new Choosing();
            said.Reset(5);
            said[TeamId.Team1, 0].Held = true;
            set(said, wire);
            var bytes = new byte[Choosing.MaxBytes];
            var writer = new BitWriter(bytes);
            said.Write(writer);
            session.OnReceived(bytes, writer.ByteCount);
            if (session.State != ClientState.Choosing) throw new InvalidOperationException($"it is {session.State}");
            return session;
        }

        /// <param name="looked">Whom the player looks at, a Claimant's id.</param>
        /// <param name="ask">What the player has sorted, asked for and typed.</param>
        public static void Draw(GameContent content, GreyboxMaterials materials, RenderTexture target, string looked, Action<ChooseList>? ask = null)
        {
            ClientSession session = Session(content, (said, wire) =>
            {
                said.Seconds = 42;
                said.Room = 1234567;
                said[TeamId.Team1, 0].Claimant = wire.ArchetypeIndex(looked);
                said[TeamId.Team1, 3] = new ChoosingSeat { Held = true, Claimant = wire.ArchetypeIndex("claimant.wren"), Ready = true };
                said[TeamId.Team2, 1] = new ChoosingSeat { Held = true, Claimant = wire.ArchetypeIndex("claimant.rook") };
            });
            var root = new GameObject("Choosing");
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            document.panelSettings = settings;
            InputActionMap keys = ControlBindings.CreateDefault();
            using (var views = new UnitViews(root.transform, materials))
            using (var portraits = new ClaimantPortraits(root.transform, views, materials.ForTeam(TeamId.Team1)!, TeamId.Team1))
            {
                var wire = new WireContent(content);
                var page = new ChoosePage(content, wire);
                var view = new ChooseView(document.rootVisualElement, page, portraits, new UnitLooks(content, wire), keys);
                page.Update(session);
                ask?.Invoke(page.List);
                do view.Apply(0.4); while (!view.IsWhole);
                RuntimePanels.Draw();
                view.Apply(0.4);
                RuntimePanels.Draw();
                view.Dispose();
            }
            keys.Dispose();
            Object.DestroyImmediate(document.gameObject);
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(root);
        }
    }
}
