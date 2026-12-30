using System;
using System.Collections.Generic;
using System.IO;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client
{
    /// <summary>M10: what the player can set, how it is kept, and the page it is set on.</summary>
    public class GameSettingsTests
    {
        private string _folder = "";

        [SetUp]
        public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), "hc-settings-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static int Entry(string action) => KeyTable.IndexOf(action);

        private GameSettings Written(string text)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, GameSettings.FileName), text);
            return GameSettings.Load(_folder);
        }

        [Test]
        public void At_first_the_game_is_as_it_was_before_it_could_be_set()
        {
            var s = new GameSettings();
            Assert.That((s.Volume, s.SoundShare, s.MusicShare), Is.EqualTo((0.64f, 1f, 1f)).Within(1e-6f));
            Assert.That((s.ClearColours, s.FrameRate, s.WorldScale, s.Windowed), Is.EqualTo((false, 0, 1f, false)));
            Assert.That((s.CameraLocked, s.PanSpeed, s.Shakes, s.QuickAttackMove), Is.EqualTo((false, 1f, true, false)));
            for (int slot = 0; slot < KeyTable.Abilities; slot++) Assert.That(s.Cast(slot), Is.EqualTo(CastMode.Normal));
            for (int i = 0; i < KeyTable.All.Count; i++) Assert.That(s.Key(i), Is.EqualTo(KeyTable.All[i].Path));
        }

        [Test]
        public void Every_key_is_there_once_and_can_be_given_away()
        {
            var keys = new HashSet<string>();
            var words = new HashSet<string>();
            for (int i = 0; i < KeyTable.All.Count; i++)
            {
                KeyEntry entry = KeyTable.All[i];
                Assert.That(keys.Add(entry.Path) && words.Add(entry.Words), Is.True, entry.Action);
                Assert.That(KeyTable.Usable(entry.Path), Is.EqualTo(entry.Path), entry.Action);
                Assert.That(KeyTable.IndexOf(entry.Action), Is.EqualTo(i));
                if (i < KeyTable.Abilities) Assert.That(entry.Action, Is.EqualTo("Ability" + i));
            }
            Assert.That(KeyTable.IndexOf("Order"), Is.EqualTo(-1));
        }

        [TestCase("<Keyboard>/k", "<Keyboard>/k")]
        [TestCase("<Keyboard>/leftShift", "<Keyboard>/shift")]
        [TestCase("<Keyboard>/rightShift", "<Keyboard>/shift")]
        [TestCase("<Keyboard>/leftCtrl", "<Keyboard>/ctrl")]
        [TestCase("<Keyboard>/rightCtrl", "<Keyboard>/ctrl")]
        [TestCase("<Keyboard>/leftAlt", "<Keyboard>/alt")]
        [TestCase("<Keyboard>/rightAlt", "<Keyboard>/alt")]
        [TestCase("<Mouse>/middleButton", "<Mouse>/middleButton")]
        [TestCase("<Mouse>/forwardButton", "<Mouse>/forwardButton")]
        [TestCase("<Mouse>/backButton", "<Mouse>/backButton")]
        [TestCase("<Mouse>/leftButton", null)]
        [TestCase("<Mouse>/rightButton", null)]
        [TestCase("<Keyboard>/escape", null)]
        [TestCase("<Keyboard>/leftMeta", null)]
        [TestCase("<Keyboard>/rightMeta", null)]
        [TestCase("<Keyboard>/contextMenu", null)]
        [TestCase("<Keyboard>/printScreen", null)]
        [TestCase("<Gamepad>/start", null)]
        [TestCase("<Keyboard>/", null)]
        [TestCase("<Keyboard>/a/b", null)]
        [TestCase("q", null)]
        public void The_keys_that_can_be_given_away(string pressed, string? written) => Assert.That(KeyTable.Usable(pressed), Is.EqualTo(written));

        [Test]
        public void A_key_that_is_taken_changes_places()
        {
            var s = new GameSettings();
            Assert.That(s.SetKey(Entry("Stop"), "<Keyboard>/k"), Is.EqualTo(-1), "it was free");
            Assert.That((s.Version, s.KeysVersion), Is.EqualTo((1, 1)));
            Assert.That(s.SetKey(Entry("Ability0"), "<Keyboard>/k"), Is.EqualTo(Entry("Stop")));
            Assert.That((s.Key(Entry("Ability0")), s.Key(Entry("Stop"))), Is.EqualTo(("<Keyboard>/k", "<Keyboard>/q")));
            Assert.That(s.SetKey(Entry("Ability0"), "<Keyboard>/k"), Is.EqualTo(-1), "its own");
            Assert.That((s.Version, s.KeysVersion), Is.EqualTo((2, 2)));
            Assert.That(() => s.SetKey(0, "<Keyboard>/escape"), Throws.ArgumentException);
            Assert.That(() => s.SetKey(0, "<Keyboard>/leftCtrl"), Throws.ArgumentException);
        }

        [Test]
        public void A_choice_stays_within_what_there_is_and_counts_only_when_it_changes()
        {
            var s = new GameSettings();
            for (int i = 0; i < GameSettings.Count; i++)
            {
                var setting = (Setting)i;
                Assert.That(GameSettings.WordsOf(setting) + GameSettings.Explain(setting), Is.Not.Empty);
                s[setting] = -3;
                Assert.That(s[setting], Is.Zero);
                s[setting] = 99;
                Assert.That(s[setting], Is.EqualTo(GameSettings.ChoicesOf(setting) - 1));
                int version = s.Version;
                s[setting] = 99;
                Assert.That(s.Version, Is.EqualTo(version));
                Assert.That(s.ChoiceOf(setting), Is.Not.Empty);
            }
            Assert.That((s.Volume, s.ClearColours, s.FrameRate, s.WorldScale, s.Windowed), Is.EqualTo((1f, true, -1, 0.5f, true)));
            Assert.That((s.CameraLocked, s.PanSpeed, s.Shakes, s.QuickAttackMove, s.KeysVersion), Is.EqualTo((true, 2f, true, true, 0)));
            Assert.That((s.HudScale, new GameSettings().HudScale), Is.EqualTo((1.2f, 1f)));
            s[Setting.EdgePan] = 0;
            Assert.That(s.PanSpeed, Is.Zero);
            s[Setting.Frames] = 1;
            Assert.That((s.FrameRate, s.ChoiceOf(Setting.Frames)), Is.EqualTo((60, "60")));
            s[Setting.Sounds] = 5;
            Assert.That((s.SoundShare, s.ChoiceOf(Setting.Sounds)), Is.EqualTo((0.25f, "50 %")));
        }

        [Test]
        public void Every_choice_with_a_number_does_what_it_says()
        {
            var s = new GameSettings();
            for (int i = 1; i < GameSettings.ChoicesOf(Setting.Frames) - 1; i++)
            {
                s[Setting.Frames] = i;
                Assert.That(s.FrameRate.ToString(), Is.EqualTo(s.ChoiceOf(Setting.Frames)));
            }
            for (int i = 0; i < GameSettings.ChoicesOf(Setting.Sharpness); i++)
            {
                s[Setting.Sharpness] = i;
                Assert.That($"{MathF.Round(s.WorldScale * 100f)} %", Is.EqualTo(s.ChoiceOf(Setting.Sharpness)));
            }
            for (int i = 0; i < GameSettings.ChoicesOf(Setting.HudSize); i++)
            {
                s[Setting.HudSize] = i;
                Assert.That($"{MathF.Round(s.HudScale * 100f)} %", Is.EqualTo(s.ChoiceOf(Setting.HudSize)));
            }
            for (int i = 0; i < GameSettings.ChoicesOf(Setting.PanSpeed); i++)
            {
                s[Setting.PanSpeed] = i;
                Assert.That($"{MathF.Round(s.PanSpeed * 100f)} %", Is.EqualTo(s.ChoiceOf(Setting.PanSpeed)));
            }
        }

        [Test]
        public void Music_comes_back_as_loud_as_it_was()
        {
            var s = new GameSettings();
            s[Setting.Music] = 3;
            s.ToggleMusic();
            Assert.That(s.MusicShare, Is.Zero);
            s.ToggleMusic();
            Assert.That(s[Setting.Music], Is.EqualTo(3));
        }

        [Test]
        public void They_are_there_again_the_next_time()
        {
            var s = GameSettings.Load(_folder);
            for (int i = 0; i < GameSettings.Count; i++) s[(Setting)i] = 1 - s[(Setting)i];
            s[Setting.Loudness] = 4;
            s.SetCast(2, CastMode.Quick);
            int version = s.Version;
            s.SetCast(2, CastMode.Quick);
            Assert.That(s.Version, Is.EqualTo(version), "it was that already");
            s.SetCast(7, CastMode.QuickWithIndicator);
            s.SetKey(Entry("Ability0"), "<Keyboard>/w"); // and so W is on Q
            s.SetKey(Entry("Ability1"), "<Keyboard>/e"); // a ring of three
            s.SetKey(Entry("Shop"), "<Mouse>/middleButton");
            s.Save();
            var again = GameSettings.Load(_folder);
            for (int i = 0; i < GameSettings.Count; i++) Assert.That(again[(Setting)i], Is.EqualTo(s[(Setting)i]), ((Setting)i).ToString());
            for (int i = 0; i < KeyTable.Abilities; i++) Assert.That(again.Cast(i), Is.EqualTo(s.Cast(i)));
            for (int i = 0; i < KeyTable.All.Count; i++) Assert.That(again.Key(i), Is.EqualTo(s.Key(i)), KeyTable.All[i].Action);
            Assert.That((again.Key(0), again.Key(1), again.Key(2)), Is.EqualTo(("<Keyboard>/w", "<Keyboard>/e", "<Keyboard>/q")));
        }

        [Test]
        public void The_name_is_kept_and_who_has_none_is_a_guest()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hc-name-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var settings = new GameSettings(folder);
                Assert.That((settings.Name, settings.Called), Is.EqualTo(("", "Guest")));
                Assert.That(settings.Save(), Is.True);
                Assert.That(GameSettings.Load(folder).Name, Is.Empty);
                settings.Name = " Søren <3 ";
                Assert.That((settings.Name, settings.Called), Is.EqualTo(("Søren 3", "Søren 3")));
                settings.Save();
                Assert.That(GameSettings.Load(folder).Called, Is.EqualTo("Søren 3"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, GameSettings.FileName), "name =  By  Hand=yes\n");
                Assert.That(GameSettings.Load(folder).Name, Is.EqualTo("By Handyes"));
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
            }
        }

        [Test]
        public void A_file_that_makes_no_sense_costs_only_what_makes_none()
        {
            GameSettings s = Written("Music = 3\r\nLoudness = loud\nColours = 7\nShake = -1\nnothing\n = 2\nSharpness=2\n"
                + "cast.Ability1 = Quick\ncast.Ability2 = 9\ncast.Stop = Quick\ncast.Nobody = Quick\n"
                + "key.Stop = <Keyboard>/escape\nkey.Shop = <Keyboard>/k\nkey.Recall = <Keyboard>/k\nkey.Nobody = <Keyboard>/m\nkey.Score = rubbish\n");
            Assert.That((s[Setting.Music], s[Setting.Loudness], s[Setting.Colours], s[Setting.Shake], s[Setting.Sharpness]), Is.EqualTo((3, 8, 0, 1, 2)));
            Assert.That((s.Cast(1), s.Cast(2)), Is.EqualTo((CastMode.Quick, CastMode.Normal)));
            Assert.That((s.Key(Entry("Stop")), s.Key(Entry("Score"))), Is.EqualTo(("<Keyboard>/s", "<Keyboard>/tab")));
            var held = new HashSet<string>();
            for (int i = 0; i < KeyTable.All.Count; i++) Assert.That(held.Add(s.Key(i)), Is.True, "a key asked for twice is on one thing");
            Assert.That(s.Key(Entry("Recall")), Is.EqualTo("<Keyboard>/k"));
        }

        [Test]
        public void Without_a_file_or_a_folder_the_game_goes_on()
        {
            Assert.That(GameSettings.Load(_folder)[Setting.Loudness], Is.EqualTo(8));
            Assert.That(Directory.Exists(_folder), Is.False, "looking makes nothing");
            Assert.That(new GameSettings().Save(), Is.True);
            Directory.CreateDirectory(Path.Combine(_folder, GameSettings.FileName)); // a folder where the file should be
            GameSettings s = GameSettings.Load(_folder);
            Assert.That(new SettingsPage(s, path => path).Message, Is.Empty);
            Assert.That((s.Save(), s.Unkept), Is.EqualTo((false, true)));
            Assert.That(new SettingsPage(s, path => path).Message, Is.EqualTo(SettingsPage.Unkept));
            Directory.Delete(Path.Combine(_folder, GameSettings.FileName));
            Assert.That((s.Save(), s.Unkept), Is.EqualTo((true, false)));
        }

        [Test]
        public void The_page_asks_for_a_key_and_says_what_it_was_on()
        {
            var page = new SettingsPage(new GameSettings(), path => path.Substring(path.IndexOf('/') + 1).ToUpperInvariant());
            page.Turn(keys: true);
            page.Press("<Keyboard>/k");
            Assert.That((page.OnKeys, page.Asking, page.Settings.KeysVersion), Is.EqualTo((true, -1, 0)), "nothing was asked for");
            int stop = Entry("Stop");
            page.Ask(stop);
            Assert.That((page.Asking, page.Message), Is.EqualTo((stop, "Press the key for: Stop. Escape leaves it as it is.")));
            int version = page.Version;
            page.Press("<Keyboard>/leftMeta");
            Assert.That((page.Asking, page.Version > version), Is.EqualTo((stop, true)), "it goes on asking");
            Assert.That(page.Message, Does.StartWith("That key cannot be used"));
            page.Press("<Keyboard>/leftShift");
            Assert.That((page.Asking, page.Message, page.KeyName(stop)), Is.EqualTo((-1, "", "SHIFT")));
            page.Ask(0);
            page.Press("<Keyboard>/shift");
            Assert.That(page.Message, Is.EqualTo("SHIFT was on: Stop. That is on Q now."));
            page.Ask(1);
            page.Forget();
            Assert.That((page.Asking, page.Message), Is.EqualTo((-1, "")));
            page.Ask(1);
            page.Turn(keys: false);
            Assert.That((page.OnKeys, page.Asking), Is.EqualTo((false, -1)));
        }

        [Test]
        public void The_page_goes_through_the_choices_and_back_to_the_first()
        {
            var page = new SettingsPage(new GameSettings(), path => path);
            Assert.That((page.MayStep(Setting.Colours, -1), page.MayStep(Setting.Colours, 1)), Is.EqualTo((false, true)));
            int version = page.Version;
            page.Step(Setting.Colours, 1);
            Assert.That((page.Settings.ClearColours, page.Version > version), Is.EqualTo((true, true)));
            Assert.That((page.MayStep(Setting.Colours, -1), page.MayStep(Setting.Colours, 1)), Is.EqualTo((true, false)));
            var seen = new List<CastMode>();
            for (int i = 0; i < 4; i++)
            {
                seen.Add(page.Settings.Cast(3));
                page.TurnCast(3);
            }
            Assert.That(seen, Is.EqualTo(new[] { CastMode.Normal, CastMode.QuickWithIndicator, CastMode.Quick, CastMode.Normal }));
            Assert.That(page.Settings.CastWords(3), Is.EqualTo("on letting go"));
            page.Settings.SetKey(0, "<Keyboard>/k");
            page.Reset();
            Assert.That((page.Settings.ClearColours, page.Settings.Cast(3), page.Settings.Key(0)), Is.EqualTo((false, CastMode.QuickWithIndicator, "<Keyboard>/k")), "the other side stays");
            page.Step(Setting.Music, -1);
            page.Turn(keys: true);
            page.Reset();
            Assert.That((page.Settings[Setting.Music], page.Settings.Cast(3), page.Settings.Key(0)), Is.EqualTo((9, CastMode.Normal, "<Keyboard>/q")));
        }

        [Test]
        public void The_camera_goes_as_fast_as_it_is_told_and_not_at_all_when_it_is_not_to()
        {
            float Far(float speed)
            {
                var rig = new CameraRig(new Vec2(-500f, -500f), new Vec2(500f, 500f)) { PanSpeed = speed };
                rig.Frame(0.02f, Vec2.Zero, false, Vec2.Zero, true);
                for (int i = 0; i < 100; i++) rig.Frame(0.02f, new Vec2(1f, 0f), false, Vec2.Zero, true);
                return rig.Focus.X;
            }
            Assert.That(Far(0f), Is.Zero);
            Assert.That(Far(2f), Is.EqualTo(2f * Far(1f)).Within(0.01f));
        }
    }
}
