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
    /// <summary>The death recap on screen (M10). What it says is tested with the client.</summary>
    public class RecapViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static readonly WireContent Wire = new WireContent(ContentSource.Load());

        private static RecapHud Fallen(bool ordinary, out OwnHud own)
        {
            MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
            Unit me = session.Team1[2];
            session.Match.Step();
            RecapHud recap = RecapShot.Fall(Content, Wire, session, me, ordinary);
            var snapshot = new Snapshot();
            snapshot.Capture(session.World, TeamId.Team1, Wire);
            own = new OwnHud(Content, Wire);
            own.Update(snapshot, me.Id);
            return recap;
        }

        [TestCase(1920, 1080, true)]
        [TestCase(1920, 1080, false)]
        [TestCase(1024, 768, false)]
        public void It_is_on_the_screen_whole_with_a_line_for_each_and_above_the_panel(int width, int height, bool ordinary)
        {
            RecapHud recap = Fallen(ordinary, out OwnHud own);
            using InputActionMap keys = ControlBindings.CreateDefault();
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            var target = new RenderTexture(width, height, 0);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                var hud = new OwnHudView(document.rootVisualElement, keys);
                var view = new RecapView(hud.Screen);
                hud.Apply(own);
                RuntimePanels.Layout();
                Assert.That((view.Shown, view.Window.resolvedStyle.display), Is.EqualTo((false, DisplayStyle.None)));

                view.Apply(recap, covered: false);
                RuntimePanels.Layout();
                RuntimePanels.Layout();
                int lines = recap.Count + Enumerable.Range(0, recap.Count).Sum(i => recap[i].Count);
                Assert.That((view.Shown, view.Count), Is.EqualTo((true, lines)));
                if (!ordinary) Assert.That(lines, Is.GreaterThanOrEqualTo(18), "as long as it gets, or nearly");
                Assert.That((view.Title.text, view.Summary.text, view.Advice.text), Is.EqualTo((recap.Title, recap.Summary, recap.Advice)));
                Rect whole = document.rootVisualElement.worldBound, box = view.Window.worldBound;
                Assert.That(whole.Contains(box.min) && whole.Contains(box.max), Is.True, $"{box} in {whole}");
                Assert.That(box.yMax < hud.Panel.worldBound.yMin || box.xMax < hud.Panel.worldBound.xMin, Is.True, $"{box}, the panel {hud.Panel.worldBound}");
                float last = view.Advice.worldBound.yMin;
                for (int i = 0; i < lines; i++)
                {
                    RecapRow row = view.Row(i);
                    Assert.That(row.Root.worldBound.yMin, Is.GreaterThanOrEqualTo(last), "one under the other");
                    last = row.Root.worldBound.yMax - 0.5f;
                    Assert.That(row.Name.worldBound.xMax, Is.LessThanOrEqualTo(row.Hits.worldBound.xMin + 0.5f));
                    foreach (Label label in new[] { row.Name, row.Hits, row.Amount })
                    {
                        float needs = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                        Assert.That(label.contentRect.width, Is.GreaterThanOrEqualTo(needs - 1f), label.text);
                        Assert.That(box.Contains(label.worldBound.min) && box.Contains(label.worldBound.max), Is.True, label.text);
                    }
                }
                Assert.That(last, Is.LessThan(box.yMax));
                float bar = Enumerable.Range(0, 3).Sum(i => view.Share(i).worldBound.width);
                Assert.That(view.Share(1).worldBound.width / bar, Is.EqualTo(recap.Magic / (float)recap.Total).Within(0.02f));
                Assert.That(view.Share(0).worldBound.width / bar, Is.EqualTo(recap.Physical / (float)recap.Total).Within(0.02f));
                Assert.That(view.Type(2).text, Is.EqualTo("True " + recap.True));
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
        public void Who_and_with_what_stand_as_told_and_the_killing_blow_is_gold()
        {
            RecapHud recap = Fallen(ordinary: true, out _);
            var view = new RecapView(new VisualElement());
            view.Apply(recap, covered: false);
            Assert.That((view.Row(0).Name.text, view.Row(0).Amount.text), Is.EqualTo(("Quill", recap[0].Amount.ToString())));
            Assert.That(view.Row(0).Picture.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(view.Row(0).Hits.text, Does.EndWith(" %"));
            int blow = Enumerable.Range(0, view.Count).Single(i => view.Row(i).Name.text == "Final Edict: killing blow");
            Assert.That(view.Row(blow).Name.style.color.value, Is.EqualTo(OwnHudView.Gold));
            Assert.That(view.Row(blow).Picture.Picture, Is.SameAs(Picture.Of("quill.final_edict")));
            int attacks = Enumerable.Range(0, view.Count).First(i => view.Row(i).Name.text == RecapHud.Attacks);
            Assert.That((view.Row(attacks).Hits.text, view.Row(attacks).Picture.Picture != null), Is.EqualTo(("x2", true)));
        }

        [Test]
        public void It_makes_room_for_the_shop_and_the_same_again_allocates_nothing()
        {
            RecapHud recap = Fallen(ordinary: true, out _);
            var view = new RecapView(new VisualElement());
            view.Apply(recap, covered: true);
            Assert.That((view.Shown, view.Window.style.display.value), Is.EqualTo((false, DisplayStyle.None)));
            view.Apply(recap, covered: false);
            Assert.That((view.Shown, view.Window.style.display.value, view.Count > 5), Is.EqualTo((true, DisplayStyle.Flex, true)));
            view.Apply(recap, covered: true);
            Assert.That(view.Shown, Is.False);
            view.Apply(recap, covered: false);
            Assert.That(() => { view.Apply(recap, covered: false); }, Is.Not.AllocatingGCMemory());
        }
    }
}
