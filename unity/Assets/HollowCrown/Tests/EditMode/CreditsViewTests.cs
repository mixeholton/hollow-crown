using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.Tests
{
    /// <summary>What others made, as the page is laid out and clicked, with the licences the game goes out with. How it looks is for the picture (tools/unity.sh shot choose).</summary>
    public class CreditsViewTests
    {
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private CreditsPage _page = null!;
        private CreditsView _view = null!;

        [SetUp]
        public void SetUp()
        {
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _settings.targetTexture = _target = new RenderTexture(1920, 1080, 0);
            Open(ContentSource.Licences);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
        }

        private void Open(string folder)
        {
            _view?.Screen.RemoveFromHierarchy();
            _view = new CreditsView(_document.rootVisualElement, _page = new CreditsPage(folder));
            Draw();
        }

        private void Draw()
        {
            _view.Apply();
            RuntimePanels.Layout();
        }

        private bool Click(VisualElement on)
        {
            bool back = _view.Click(on.worldBound.center);
            Draw();
            return back;
        }

        private static bool Shown(VisualElement element) => element.resolvedStyle.display == DisplayStyle.Flex;

        [Test]
        public void Every_sheet_of_every_licence_has_room()
        {
            Assert.That(_page.Message, Is.Empty);
            Rect whole = _view.Screen.worldBound;
            Assert.That(_view.Row(_page.Count - 1).worldBound.yMax, Is.LessThan(_view.Back.worldBound.yMin));
            for (int i = 0; i < _page.Count; i++)
            {
                Assert.That(Click(_view.Row(i)), Is.False);
                Assert.That((_page.Chosen, _view.Name.text), Is.EqualTo((i, _page[i].Name)));
                while (true)
                {
                    Rect text = _view.Text.worldBound;
                    string where = $"{_page[i].Name}, {_view.Sheet.text}";
                    Assert.That(text.height > 10f && text.yMin >= _view.Does.worldBound.yMax && text.yMax <= _view.On.worldBound.yMin, Is.True, where);
                    Assert.That(text.xMin > _view.Row(0).worldBound.xMax && text.xMax < whole.xMax - 40f && _view.Does.worldBound.xMax < whole.xMax, Is.True, where);
                    if (!_page.MayOn) break;
                    Click(_view.On);
                }
            }
        }

        [Test]
        public void A_licence_is_turned_over_by_its_buttons_and_by_the_wheel()
        {
            Assert.That((_view.Sheet.text, Shown(_view.Row(_page.Count - 1))), Is.EqualTo(($"1 of {_page.Sheets}", true)));
            Assert.That(_page.Sheets, Is.GreaterThan(2));
            string first = _view.Text.text;
            Click(_view.On);
            Assert.That((_page.Sheet, _view.Text.text == first), Is.EqualTo((1, false)));
            Click(_view.Before);
            Assert.That(_view.Text.text, Is.EqualTo(first));
            _view.Roll(-1f);
            _view.Roll(0f);
            Assert.That(_page.Sheet, Is.EqualTo(1));
            _view.Roll(1f);
            Assert.That(_page.Sheet, Is.EqualTo(0));
        }

        [Test]
        public void What_the_pointer_rests_on_lights_up_and_back_goes_back()
        {
            Color before = _view.Row(1).resolvedStyle.borderTopColor;
            _view.Point(_view.Row(1).worldBound.center);
            Draw();
            Assert.That(_view.Row(1).resolvedStyle.borderTopColor, Is.Not.EqualTo(before));
            _view.Point(null);
            Draw();
            Assert.That(_view.Row(1).resolvedStyle.borderTopColor, Is.EqualTo(before));
            Assert.That((_view.Click(new Vector2(1900f, 20f)), Click(_view.Back)), Is.EqualTo((false, true)));
        }

        [Test]
        public void Without_its_folder_the_page_says_so_and_can_still_be_left()
        {
            Open(ContentSource.Licences + "-gone");
            Assert.That((_view.Message.text.Length > 0, Shown(_view.Row(0)), Shown(_view.On), Shown(_view.Before)), Is.EqualTo((true, false, false, false)));
            Assert.That(_view.Message.worldBound.xMax, Is.LessThan(_view.Screen.worldBound.xMax));
            Assert.That(Click(_view.Back), Is.True);
        }
    }
}
