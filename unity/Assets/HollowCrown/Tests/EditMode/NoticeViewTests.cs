using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>The client's own messages on screen (M7). Which one when is tested with the client.</summary>
    public class NoticeViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private sealed class Nowhere : IClientTransport
        {
            public void Send(byte[] data, int count, bool reliable) { }
        }

        private static ClientSession Session() => new ClientSession(new WireContent(Content), new Nowhere(), TeamId.Team1, 0);

        private static ClientNotice Of(ClientSession session) => ClientNotice.Of(new ClientLink(Content, session), 0);

        /// <summary>Those a session without a server can come to, the longest texts among them.</summary>
        private static List<ClientNotice> Notices()
        {
            ClientSession session = Session();
            var notices = new List<ClientNotice> { Of(session) };
            session.OnDisconnected(null, 0);
            notices.Add(Of(session));
            foreach (ConnectTrouble trouble in new[] { ConnectTrouble.NoAddress, ConnectTrouble.NoSocket })
            {
                session = Session();
                session.OnFailed(trouble);
                notices.Add(Of(session));
            }
            notices.Add(ClientNotice.Broken);
            foreach (RefusalReason reason in Enum.GetValues(typeof(RefusalReason)).Cast<RefusalReason>().Where(r => r != RefusalReason.None))
            {
                var bytes = new byte[8];
                var w = new BitWriter(bytes);
                new Refusal { Reason = reason }.Write(w);
                session = Session();
                session.OnDisconnected(bytes, w.ByteCount);
                notices.Add(Of(session));
            }
            return notices;
        }

        /// <summary>One that is let in, and waits for the others.</summary>
        private static ClientLink Waiting()
        {
            ClientSession session = Session();
            session.OnConnected();
            var bytes = new byte[Welcome.MaxBytes];
            var w = new BitWriter(bytes);
            new Welcome { Claimant = new UnitId(1, 1), Token = 1 }.Write(w);
            session.OnReceived(bytes, w.ByteCount);
            return new ClientLink(Content, session);
        }

        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void Every_notice_is_on_the_screen_whole_and_clear_of_the_board_and_the_panel(int width, int height)
        {
            using InputActionMap keys = ControlBindings.CreateDefault();
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            var target = new RenderTexture(width, height, 0);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                VisualElement root = document.rootVisualElement;
                var hud = new OwnHudView(root, keys);
                var view = new NoticeView(root);
                RuntimePanels.Layout();
                Assert.That((view.Shown, view.Box.resolvedStyle.display, hud.Screen.resolvedStyle.display),
                    Is.EqualTo((false, DisplayStyle.None, DisplayStyle.None)), "nothing to say, and no match yet");

                foreach (ClientNotice notice in Notices())
                {
                    view.Apply(notice);
                    RuntimePanels.Layout();
                    Assert.That((view.Shown, view.Title.text, view.Detail.text, view.Escape.text), Is.EqualTo((true, notice.Title, notice.Detail, "Escape: leave the game")));
                    Assert.That(view.Title.worldBound.height, Is.GreaterThan(20f), "drawn though the HUD is not");
                    Rect whole = root.worldBound, box = view.Box.worldBound;
                    Assert.That(whole.Contains(box.min) && whole.Contains(box.max), Is.True, $"{notice.Detail}: {box} in {whole}");
                    Assert.That(box.center.x, Is.EqualTo(whole.center.x).Within(1f));
                    foreach (Label label in new[] { view.Title, view.Detail, view.Escape })
                    {
                        if (label.text.Length == 0) continue;
                        Assert.That(box.Contains(label.worldBound.min) && box.Contains(label.worldBound.max), Is.True, label.text);
                        float needs = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                        Assert.That(label.contentRect.width, Is.GreaterThanOrEqualTo(needs - 1f), label.text);
                    }
                    Assert.That(view.Detail.resolvedStyle.display, Is.EqualTo(notice.Detail.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None));
                }

                view.Apply(ClientNotice.Of(Waiting(), 0));
                Assert.That((view.Shown, view.Escape.style.display.value), Is.EqualTo((true, DisplayStyle.None)), "there Escape does what it does in a match");
                view.Apply(ClientNotice.Broken);

                // In a match the end stands between the board, should Tab be held, and the player's panel.
                MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
                session.Match.Step();
                var wire = new WireContent(Content);
                var snapshot = new Snapshot();
                snapshot.Capture(session.World, TeamId.Team1, wire);
                var own = new OwnHud(Content, wire);
                var score = new ScoreHud(Content, wire);
                own.Update(snapshot, session.Team1[0].Id);
                score.Update(snapshot, session.Team1[0].Id);
                var board = new ScoreView(hud.Screen);
                board.Show(true);
                hud.Apply(own);
                board.Apply(score);
                RuntimePanels.Layout();
                Assert.That(board.Board.worldBound.height, Is.GreaterThan(100f));
                Assert.That(view.Box.worldBound.yMin, Is.GreaterThan(board.Board.worldBound.yMax), "below the board");
                Assert.That(view.Box.worldBound.yMax, Is.LessThan(hud.Panel.worldBound.yMin), "above the panel");

                view.Apply(default);
                RuntimePanels.Layout();
                Assert.That((view.Shown, view.Box.resolvedStyle.display), Is.EqualTo((false, DisplayStyle.None)));
            }
            finally
            {
                Object.DestroyImmediate(document.gameObject);
                Object.DestroyImmediate(settings);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void The_same_notice_again_allocates_nothing()
        {
            var view = new NoticeView(new VisualElement());
            ClientNotice notice = Notices()[1];
            view.Apply(notice);
            Assert.That(() =>
            {
                for (int i = 0; i < 100; i++) view.Apply(notice);
            }, Is.Not.AllocatingGCMemory());
            view.Apply(default);
            Assert.That(() =>
            {
                for (int i = 0; i < 100; i++) view.Apply(default);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
