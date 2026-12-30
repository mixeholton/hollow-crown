using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>The page at the end of a match on screen (M10). What it says is tested with the client.</summary>
    public class ReportViewTests : InputTestFixture
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture? _target;

        public override void Setup()
        {
            base.Setup();
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            if (_target != null) Object.DestroyImmediate(_target);
            base.TearDown();
        }

        private void Size(int width, int height) => _settings.targetTexture = _target = new RenderTexture(width, height, 0);

        private static string Longest()
        {
            string longest = "";
            int most = 0;
            for (int i = 0; i < Content.Claimants.Count; i++)
                if (HudText.ShortName(Content.Claimants[i].Name).Length > most) (most, longest) = (HudText.ShortName(Content.Claimants[i].Name).Length, Content.Claimants[i].Id);
            return longest;
        }

        [TestCase(1920, 1080, false)]
        [TestCase(1920, 1080, true)]
        [TestCase(1024, 768, true)]
        public void Everything_is_on_it_whole_and_nothing_stands_on_anything_else(int width, int height, bool most)
        {
            Size(width, height);
            var view = new ReportView(_document.rootVisualElement, ReportShot.Told(Content, Wire, MatchResult.Team1Won, most, most ? Longest() : null), "Back to the start");
            view.Offer();
            view.Regret.style.display = DisplayStyle.Flex;
            RuntimePanels.Layout();
            RuntimePanels.Layout();
            Rect whole = view.Screen.worldBound;
            Assert.That(view.Count, Is.EqualTo(10));
            Label[] words = view.Screen.Query<Label>().ToList().Where(l => l.text.Length > 0).ToArray();
            Assert.That(words.Length, Is.GreaterThan(100));
            foreach (Label label in words)
            {
                float needs = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                Assert.That(label.contentRect.width, Is.GreaterThanOrEqualTo(needs - 1f), label.text);
                Assert.That(whole.Contains(label.worldBound.min) && whole.Contains(label.worldBound.max - Vector2.one), Is.True, label.text);
            }
            VisualElement[] parts = words.Cast<VisualElement>().Concat(Enumerable.Range(0, 10).SelectMany(i => view.Of(i).Pieces)).ToArray();
            for (int a = 0; a < parts.Length; a++)
                for (int b = a + 1; b < parts.Length; b++)
                    Assert.That(Inner(parts[a]).Overlaps(Inner(parts[b])), Is.False, $"{(parts[a] as Label)?.text} on {(parts[b] as Label)?.text}");
            Rect mine = view.Of(2).Root.worldBound;
            foreach (PictureElement piece in view.Of(2).Pieces)
                Assert.That(piece.worldBound.yMin > mine.yMin + 2f && piece.worldBound.yMax < mine.yMax - 2f && piece.worldBound.xMax < mine.xMax - 2f, Is.True, "within the gold edge");
            Rect last = view.Of(9).Root.worldBound;
            Assert.That(last.yMax, Is.LessThan(view.Watch.worldBound.yMin));
            Assert.That(whole.yMax, Is.GreaterThan(view.Watch.worldBound.yMax));
        }

        private static Rect Inner(VisualElement element)
        {
            Rect r = element.worldBound;
            return new Rect(r.x + 0.5f, r.y + 0.5f, Mathf.Max(0f, r.width - 1f), Mathf.Max(0f, r.height - 1f));
        }

        [Test]
        public void It_says_what_it_is_told_with_the_best_in_gold()
        {
            ReportHud told = ReportShot.Told(Content, Wire, MatchResult.Team2Won, most: false);
            var view = new ReportView(_document.rootVisualElement, told, "Leave the game");
            Assert.That((view.Title.text, view.Detail.text, view.Own.text, view.Enemy.text), Is.EqualTo(("Defeat", "Your Throne has fallen after 28:12", told.Own, told.Enemy)));
            for (int i = 0; i < 10; i++)
            {
                ReportLineView line = view.Of(i);
                Assert.That((line.Name.text, line.Level.text, line.Score.text), Is.EqualTo((told[i].Name, told[i].Level, told[i].Score)));
                Assert.That(line.Player.text, Is.EqualTo(i == 0 ? "Søren Æblekind" : i == 2 ? "Ann" : i == 9 ? "WWWWWWWWWWWWWWWW" : ""));
                for (int c = 0; c < ReportRow.Columns; c++)
                {
                    Assert.That(line.Numbers[c].text, Is.EqualTo(told[i][(ReportColumn)c]));
                    Assert.That(line.Numbers[c].style.color.value == OwnHudView.Gold, Is.EqualTo(told[i].IsBest((ReportColumn)c)), $"{line.Name.text} {(ReportColumn)c}");
                }
                for (int s = 0; s < Inventory.Slots; s++)
                    Assert.That(line.Pieces[s].Picture, Is.SameAs(told[i].Regalia(s).Length > 0 ? Picture.Of(told[i].Regalia(s)) : null));
                Assert.That((line.Root.style.borderTopWidth.value > 0f, line.Root.style.borderTopColor.value == OwnHudView.Gold), Is.EqualTo((true, i == 2)), "the player's own");
            }
            Assert.That(Enumerable.Range(0, 10).Count(i => view.Of(i).Numbers[(int)ReportColumn.Damage].style.color.value == OwnHudView.Gold), Is.EqualTo(1));
        }

        [Test]
        public void It_opens_when_there_is_something_to_say_and_a_click_says_the_way()
        {
            Size(1920, 1080);
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            var holder = new GameObject("Holder");
            using var door = new ReportDoor(holder.transform, "Back to the start", watches: true);
            try
            {
                var nothing = new ReportHud(Content, Wire);
                Assert.That((door.Frame(nothing, kept: true, unkept: false, 1920, 1080), door.IsOpen, holder.transform.childCount), Is.EqualTo((false, false, 0)));
                ReportHud told = ReportShot.Told(Content, Wire, MatchResult.Team1Won, most: false);
                Assert.That((door.Frame(told, kept: false, unkept: false, 1920, 1080), door.IsOpen, door.Way), Is.EqualTo((true, true, ReportWay.Stay)));
                UIDocument document = holder.GetComponentInChildren<UIDocument>();
                Assert.That(document.sortingOrder, Is.GreaterThan(0f), "over the match's");
                document.panelSettings = _settings;
                RuntimePanels.Layout();
                ReportView view = door.View!;
                Assert.That(Click(view.Leave), Is.EqualTo(ReportWay.Leave));
                Assert.That((view.MayWatch, view.Watch.resolvedStyle.display), Is.EqualTo((false, DisplayStyle.None)), "it is not on the shelf yet");
                Assert.That(Click(view.Title), Is.EqualTo(ReportWay.Stay));

                door.Frame(told, kept: true, unkept: false, 1920, 1080);
                RuntimePanels.Layout();
                Assert.That((view == door.View, view.MayWatch, view.Watch.worldBound.Overlaps(view.Leave.worldBound)), Is.EqualTo((true, true, false)));
                Assert.That((Click(view.Watch), Click(view.Leave)), Is.EqualTo((ReportWay.Watch, ReportWay.Leave)));
                door.Frame(told, kept: true, unkept: false, 1920, 1080);
                Assert.That(door.Way, Is.EqualTo(ReportWay.Stay), "once");
            }
            finally
            {
                door.Dispose();
                Assert.That(holder.transform.childCount, Is.Zero);
                Object.DestroyImmediate(holder);
            }

            ReportWay Click(VisualElement box)
            {
                Vector2 at = box.worldBound.center;
                Rect whole = door.View!.Screen.worldBound;
                Set(mouse.position, new Vector2(at.x / whole.width * 1920f, (1f - at.y / whole.height) * 1080f));
                Press(mouse.leftButton);
                door.Frame(ReportShot.Told(Content, Wire, MatchResult.Team1Won, most: false), door.View.MayWatch, false, 1920, 1080);
                ReportWay way = door.Way;
                Release(mouse.leftButton);
                return way;
            }
        }

        [Test]
        public void Without_a_page_to_go_back_to_nobody_is_offered_the_match_again()
        {
            var holder = new GameObject("Holder");
            using (var door = new ReportDoor(holder.transform, "Leave the game", watches: false))
            {
                door.Frame(ReportShot.Told(Content, Wire, MatchResult.Draw, most: false), kept: true, unkept: false, 1920, 1080);
                Assert.That((door.IsOpen, door.View!.MayWatch, door.View.Title.text, door.View.Regret.style.display.value), Is.EqualTo((true, false, "Draw", DisplayStyle.None)));
                door.Frame(ReportShot.Told(Content, Wire, MatchResult.Draw, most: false), kept: false, unkept: true, 1920, 1080);
                Assert.That(door.View.Regret.style.display.value, Is.EqualTo(DisplayStyle.Flex), "it could not be saved");
            }
            Object.DestroyImmediate(holder);
        }
    }
}
