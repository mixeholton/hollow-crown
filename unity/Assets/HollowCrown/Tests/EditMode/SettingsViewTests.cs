using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>M10: the settings as they are laid out and clicked, and the colours of the sides one can choose. What the page does is tested with the client.</summary>
    public class SettingsViewTests
    {
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;

        [SetUp]
        public void SetUp()
        {
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _settings.targetTexture = _target = new RenderTexture(1920, 1080, 0);
        }

        [TearDown]
        public void TearDown()
        {
            SideColours.Use(false);
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
        }

        private static void Fits(VisualElement screen, List<VisualElement> boxes)
        {
            Rect whole = screen.worldBound;
            Assert.That((whole.width, whole.height), Is.EqualTo((1920f, 1080f)));
            for (int i = 0; i < boxes.Count; i++)
            {
                Assert.That(boxes[i].worldBound.width > 0f && whole.Contains(boxes[i].worldBound.min) && whole.Contains(boxes[i].worldBound.max), Is.True, i.ToString());
                for (int j = 0; j < i; j++) Assert.That(boxes[i].worldBound.Overlaps(boxes[j].worldBound), Is.False, $"{i} and {j}");
            }
            screen.Query<Label>().ForEach(label =>
            {
                Rect parent = label.parent.worldBound;
                Assert.That(label.worldBound.xMin >= parent.xMin - 0.5f && label.worldBound.xMax <= parent.xMax + 0.5f && label.worldBound.yMax <= parent.yMax + 0.5f, Is.True, label.text);
            });
        }

        [Test]
        public void Every_setting_has_its_line_and_its_arrows_and_says_what_it_does()
        {
            var page = new SettingsPage(new GameSettings(), KeyPress.NameOf);
            var view = new SettingsView(_document.rootVisualElement, page, "Leave the match");
            void Draw()
            {
                view.Apply();
                RuntimePanels.Layout();
            }
            Draw();
            var boxes = new List<VisualElement> { view.Choices, view.Keys, view.Back, view.Reset, view.Leave };
            for (int i = 0; i < GameSettings.Count; i++)
            {
                var setting = (Setting)i;
                Rect words = view.Row(setting)[0].worldBound;
                Assert.That(words.xMax, Is.LessThan(view.Less(setting).worldBound.xMin), setting.ToString());
                for (int choice = 0; choice < GameSettings.ChoicesOf(setting); choice++)
                {
                    page.Settings[setting] = choice;
                    page.Turn(false);
                    Draw();
                    Assert.That(view.Value(setting).text, Is.EqualTo(page.Settings.ChoiceOf(setting)));
                    Vector2 needs = view.Value(setting).MeasureTextSize(view.Value(setting).text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    Assert.That(needs.x, Is.LessThan(view.More(setting).worldBound.xMin - view.Less(setting).worldBound.xMax), view.Value(setting).text);
                }
                view.Point(words.center);
                Draw();
                Assert.That(view.Message.text, Is.EqualTo(GameSettings.Explain(setting)));
                Assert.That(view.Message.worldBound.yMax, Is.LessThan(view.Back.worldBound.yMin), "it has room for all of it");
                boxes.Add(view.Row(setting));
            }
            page.Reset();
            Draw();
            boxes.Add(view.Message);
            Fits(view.Screen, boxes);

            Assert.That(view.Click(view.More(Setting.Colours).worldBound.center), Is.EqualTo(SettingsWay.Stay));
            view.Click(view.More(Setting.Colours).worldBound.center); // there is no third
            Assert.That(page.Settings.ClearColours, Is.True);
            view.Click(view.Less(Setting.Loudness).worldBound.center);
            Draw();
            Assert.That((view.Value(Setting.Loudness).text, view.More(Setting.Colours).resolvedStyle.opacity), Is.EqualTo(("70 %", 0.3f)));
            Assert.That((view.Click(view.Back.worldBound.center), view.Click(view.Leave.worldBound.center), view.Click(Vector2.one)), Is.EqualTo((SettingsWay.Back, SettingsWay.Leave, SettingsWay.Stay)));
            view.Click(view.Reset.worldBound.center);
            Assert.That(page.Settings.ClearColours, Is.False);
        }

        [Test]
        public void Every_key_has_its_box_and_a_click_asks_for_another()
        {
            var page = new SettingsPage(new GameSettings(), KeyPress.NameOf);
            var view = new SettingsView(_document.rootVisualElement, page);
            void Click(Vector2 at)
            {
                view.Click(at);
                view.Apply();
                RuntimePanels.Layout();
            }
            view.Apply();
            RuntimePanels.Layout();
            Vector2 first = view.More(Setting.Colours).worldBound.center;
            Click(view.Keys.worldBound.center);
            var boxes = new List<VisualElement> { view.Choices, view.Keys, view.Back, view.Reset };
            for (int i = 0; i < KeyTable.All.Count; i++) boxes.Add(view.KeyBox(i));
            for (int i = 0; i < KeyTable.Abilities; i++) boxes.Add(view.CastBox(i));
            Fits(view.Screen, boxes);
            Assert.That((view.KeyWords(0).text, view.CastWords(0).text, view.Leave.resolvedStyle.display), Is.EqualTo(("Q", "key, then click", DisplayStyle.None)));
            Click(first);
            Assert.That(page.Settings.ClearColours, Is.False, "what is on the other side cannot be clicked");

            Click(view.KeyBox(3).worldBound.center);
            Assert.That((page.Asking, view.KeyWords(3).text), Is.EqualTo((3, "...")));
            page.Press("<Keyboard>/q");
            view.Apply();
            Assert.That((view.KeyWords(3).text, view.KeyWords(0).text, view.Message.text), Is.EqualTo(("Q", "R", "Q was on: First ability. That is on R now.")));
            Click(view.KeyBox(3).worldBound.center);
            Click(Vector2.one);
            Assert.That((page.Asking, view.KeyWords(3).text), Is.EqualTo((-1, "Q")), "a click elsewhere is no key");
            for (int i = 0; i < 3; i++)
            {
                Click(view.CastBox(7).worldBound.center);
                Assert.That(view.CastWords(7).worldBound.width, Is.LessThan(view.CastBox(7).worldBound.width));
            }
            Click(view.CastBox(7).worldBound.center);
            Assert.That((page.Settings.Cast(7), view.CastWords(7).text), Is.EqualTo((CastMode.QuickWithIndicator, "on letting go")));
        }

        [Test]
        public void A_long_name_of_a_key_stays_on_its_ability()
        {
            var settings = new GameSettings();
            settings.SetKey(0, "<Mouse>/backButton");
            settings.SetKey(6, "<Keyboard>/space");
            using InputActionMap keys = ControlBindings.CreateDefault(settings);
            var hud = new OwnHudView(_document.rootVisualElement, keys);
            RuntimePanels.Layout();
            foreach (int slot in new[] { 0, 6 })
            {
                Label key = hud.Ability(slot).Key;
                Vector2 needs = key.MeasureTextSize(key.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                Assert.That((key.text.Length > 2, needs.x < hud.Ability(slot).Root.style.width.value.value), Is.EqualTo((true, true)), key.text);
            }
        }

        // ---------------- The colours of the sides ----------------

        /// <summary>What light is left to whom, in linear colour: Machado, Oliveira and Fernandes 2009, each kind at its strongest.</summary>
        private static readonly (string Whose, float[] Sees)[] Eyes =
        {
            ("most", new[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f }),
            ("without red", new[] { 0.152286f, 1.052583f, -0.204868f, 0.114503f, 0.786281f, 0.099216f, -0.003882f, -0.048116f, 1.051998f }),
            ("without green", new[] { 0.367322f, 0.860646f, -0.227968f, 0.280085f, 0.672501f, 0.047413f, -0.011820f, 0.042940f, 0.968881f }),
            ("without blue", new[] { 1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f, 0.004733f, 0.691367f, 0.303900f }),
        };

        private static Vector3 Lab(Color colour, float[] sees)
        {
            Color c = colour.linear;
            float Seen(int row) => Mathf.Clamp01(sees[row] * c.r + sees[row + 1] * c.g + sees[row + 2] * c.b);
            float r = Seen(0), g = Seen(3), b = Seen(6);
            float F(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3f) : 7.787f * t + 16f / 116f;
            float x = F((0.4124f * r + 0.3576f * g + 0.1805f * b) / 0.95047f), y = F(0.2126f * r + 0.7152f * g + 0.0722f * b), z = F((0.0193f * r + 0.1192f * g + 0.9505f * b) / 1.08883f);
            return new Vector3(116f * y - 16f, 500f * (x - y), 200f * (y - z));
        }

        private static float Nearest(bool clear, float[] sees)
        {
            float least = float.MaxValue;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < i; j++)
                    least = Mathf.Min(least, Vector3.Distance(Lab((Color)SideColours.Bar((BarSide)i, clear), sees), Lab((Color)SideColours.Bar((BarSide)j, clear), sees)));
            return least;
        }

        [Test]
        public void The_clear_colours_are_far_apart_for_every_kind_of_eye()
        {
            foreach ((string whose, float[] sees) in Eyes)
            {
                Debug.Log($"the two nearest colours of the sides, to {whose}: {Nearest(false, sees):0} usual, {Nearest(true, sees):0} clear");
                Assert.That(Nearest(true, sees), Is.GreaterThan(35f), whose);
            }
            Assert.That(Nearest(false, Eyes[2].Sees), Is.LessThan(20f), "which is what they are for");
        }

        [Test]
        public void The_world_is_painted_in_the_colours_chosen_and_the_scene_keeps_its_own()
        {
            GreyboxMaterials plain = GreyboxMaterials.CreateDefault();
            Color blue = plain.Team1!.color, red = plain.Team2!.color, amber = plain.Neutral!.color;
            Assert.That((SideColours.Seen(plain, TeamId.Team1).Team2, SideColours.Enemy), Is.EqualTo((plain.Team2, UnitBarsView.Colour(BarSide.Enemy))));
            SideColours.Use(true);
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            {
                GreyboxMaterials seen = SideColours.Seen(plain, team);
                TeamId other = team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
                Assert.That((seen.SideColour(team), seen.SideColour(other), seen.SideColour(TeamId.Neutral)), Is.EqualTo((blue, (Color)SideColours.Enemy, (Color)SideColours.Neutral)));
                Assert.That(seen.ForTeam(other), Is.SameAs(SideColours.Seen(plain, team).ForTeam(other)), "made once");
            }
            Assert.That((plain.Team1.color, plain.Team2.color, plain.Neutral.color), Is.EqualTo((blue, red, amber)));
            Assert.That(SideColours.Foe, Is.EqualTo((Color)SideColours.Enemy));
            foreach (Material? material in plain.All) Object.DestroyImmediate(material);
        }
    }
}
