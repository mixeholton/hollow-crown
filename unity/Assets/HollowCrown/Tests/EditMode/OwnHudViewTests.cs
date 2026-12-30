using System;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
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
    /// <summary>
    /// The player's panel on screen (M6 HUD b): what it writes for a Claimant in a real match, where it stands on
    /// screens of several shapes, that a frame without news allocates nothing. What the values mean is
    /// <see cref="OwnHud"/>'s, tested with the sim.
    /// </summary>
    public class OwnHudViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private MatchSession _session = null!;
        private Unit _me = null!;
        private Snapshot _snapshot = null!;
        private OwnHud _hud = null!;
        private InputActionMap _keys = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _view = null!;

        [SetUp]
        public void Build()
        {
            _session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _me = _session.Team1[0];
            _snapshot = new Snapshot();
            _hud = new OwnHud(Content, Wire);
            _keys = ControlBindings.CreateDefault();
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            Size(1920, 1080);
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _session.Match.Step();
        }

        [TearDown]
        public void Free()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Dispose();
        }

        private void Size(int width, int height)
        {
            RenderTexture? before = _target;
            _target = new RenderTexture(width, height, 0);
            _settings.targetTexture = _target;
            if (before != null)
            {
                before.Release();
                Object.DestroyImmediate(before);
            }
        }

        private void Show(Action<ClaimantPrivate>? change = null, double now = 0d)
        {
            _snapshot.Capture(_session.World, TeamId.Team1, Wire);
            change?.Invoke(_snapshot.Private(0));
            Assert.That(_hud.Update(_snapshot, _me.Id), Is.True);
            _view.Apply(_hud, now);
        }

        private static bool Displayed(VisualElement element) => element.style.display != DisplayStyle.None;
        private static bool Plus(AbilityButton button) => button.Level.style.visibility == Visibility.Visible;
        private static Color Veil(AbilityButton button) => button.Veil.style.backgroundColor.value;
        private static Color Edge(VisualElement element) => element.style.borderTopColor.value;

        [Test]
        public void At_the_start_it_shows_the_Claimant_with_its_abilities_to_learn()
        {
            Assert.That(Displayed(_view.Screen), Is.False, "nothing before the first snapshot");
            _view.Apply(_hud);
            Assert.That((Displayed(_view.Screen), _view.Shown), Is.EqualTo((false, false)));
            Show();
            Assert.That((Displayed(_view.Screen), _view.Shown), Is.EqualTo((true, true)));
            Assert.That(_view.LevelText.text, Is.EqualTo("1"));
            Assert.That(_view.HealthText.text, Is.EqualTo($"{_hud.Health} / {_hud.MaxHealth}"));
            Assert.That(_view.ResourceText.text, Is.EqualTo($"{_hud.Resource} / {_hud.MaxResource}"));
            Assert.That(_view.GoldText.text, Is.EqualTo($"{_me.Gold} gold"));
            Assert.That(_view.Clock.text, Is.EqualTo("0:00"));
            Assert.That(_view.HealthFill.style.scale.value.value.x, Is.EqualTo(1f));
            Assert.That(Displayed(_view.Channel), Is.False);
            string[] keys = { "Q", "W", "E", "R", "D", "F", "1", "2" };
            for (int s = 0; s < SpellCatalogue.FirstSlot; s++)
            {
                AbilityButton b = _view.Ability(s);
                Assert.That(b.Key.text, Is.EqualTo(keys[s]));
                Assert.That(Displayed(b.Root), Is.True, $"slot {s}");
                Assert.That(Plus(b), Is.EqualTo(s < 3), $"slot {s}: one point, and no ultimate yet");
                Assert.That(b.Picture.Picture, Is.Not.Null.And.SameAs(Picture.Of(_me.Abilities[s].Definition!.Id)));
                Assert.That(Veil(b), Is.EqualTo(AbilityButton.Unlearned));
                for (int i = 0; i < b.Pips.Length; i++)
                    Assert.That(Displayed(b.Pips[i]), Is.EqualTo(i < _me.Abilities[s].Definition!.MaxRank), $"slot {s}, rank {i + 1}");
            }
        }

        /// <summary>On the panel's edge: whom one plays and what one is called, and for seven seconds what a level gave.</summary>
        [Test]
        public void It_says_who_one_is_and_what_a_level_gave()
        {
            string me = HudText.ShortName(Content.Claimants.Get(_me.Archetype).Name);
            Show(now: 1d);
            Assert.That(_view.Who.text, Is.EqualTo(me));
            _hud.Player = "WWWWWWWWWWWWWWWW";
            Show(now: 2d);
            Assert.That(_view.Who.text, Is.EqualTo(me + "  |  WWWWWWWWWWWWWWWW"));
            RuntimePanels.Layout();
            Rect panel = _view.Panel.worldBound, who = _view.Who.worldBound;
            Assert.That(who.xMin >= panel.xMin && who.xMax <= panel.xMax && who.yMax <= panel.yMin + 3f && who.yMin > panel.yMin - 70f, Is.True, $"{who} on {panel}");
            Color usual = _view.Who.style.color.value;
            HollowCrown.Sim.Economy.EconomySystem.GrantExperience(_me, HollowCrown.Sim.Economy.Progression.TotalExperienceFor(3));
            _session.Match.Step();
            Show(now: 10d);
            Assert.That(_view.Who.text, Is.EqualTo(StatsText.Gain(_hud.Claimant!, 1, 3)));
            Assert.That(_view.Who.style.color.value, Is.Not.EqualTo(usual));
            RuntimePanels.Layout();
            Assert.That(_view.Who.worldBound.Overlaps(_view.Ability(0).Level.worldBound), Is.False, "the points to spend come with it");
            Show(now: 16.9);
            Assert.That(_view.Who.text, Does.StartWith("Level 3: +"));
            Show(now: 17d);
            Assert.That((_view.Who.text, _view.Who.style.color.value), Is.EqualTo((me + "  |  WWWWWWWWWWWWWWWW", usual)));
            Assert.That(() => _view.Apply(_hud, 18d), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void The_places_for_spells_stand_empty_until_one_is_chosen_and_say_where_to_get_it()
        {
            int first = SpellCatalogue.FirstSlot;
            Show();
            for (int s = first; s < KeyTable.Abilities; s++)
            {
                Assert.That((Displayed(_view.Ability(s).Root), _view.Ability(s).Key.text, Plus(_view.Ability(s))), Is.EqualTo((true, (s - first + 1).ToString(), false)));
                Assert.That(_view.Ability(s).Picture.Picture, Is.Null);
            }
            RuntimePanels.Layout();
            _view.Point(_view.Ability(first).Root.worldBound.center, _hud);
            Assert.That(_view.Hint.Body.text, Does.Contain("shop"));
            Assert.That(_session.World.Shop!.TryChoose(_me, SpellCatalogue.Code(1, 1)), Is.True);
            Show();
            Assert.That(_view.Ability(first + 1).Picture.Picture, Is.Not.Null.And.SameAs(Picture.Of(Content.Spells[1].Id)));
            Assert.That(Displayed(_view.Ability(first).Root), Is.True);
        }

        [Test]
        public void What_is_carried_shows_how_many_are_left_and_is_veiled_when_none_is()
        {
            AbilityButton b = _view.Ability(DeviceCatalogue.FirstSlot);
            Color[] Pips() => new[] { b.Pips[0].style.backgroundColor.value, b.Pips[1].style.backgroundColor.value };
            Show();
            Assert.That(Veil(b), Is.EqualTo(AbilityButton.Unlearned));
            Assert.That(Pips(), Is.EqualTo(new[] { OwnHudView.NoRank, OwnHudView.NoRank }));
            _me.Abilities.Learn(DeviceCatalogue.FirstSlot);
            Show();
            Assert.That(Veil(b), Is.EqualTo(AbilityButton.NoVeil));
            Assert.That(Pips(), Is.EqualTo(new[] { OwnHudView.Gold, OwnHudView.NoRank }));
            Assert.That(b.Root.style.width.value.value, Is.LessThan(_view.Ability(0).Root.style.width.value.value), "told from an ability");
            Assert.That(Plus(b), Is.False, "no point is spent on it");
        }

        [Test]
        public void An_ability_shows_its_rank_its_wait_and_whether_it_can_be_cast()
        {
            AbilityButton b = _view.Ability(0);
            _me.Abilities.Learn(0);
            Show();
            Assert.That(Edge(b.Root), Is.EqualTo(OwnHudView.Gold), "ready");
            Assert.That(b.Pips[0].style.backgroundColor.value, Is.EqualTo(OwnHudView.Gold));
            Assert.That(b.Pips[1].style.backgroundColor.value, Is.EqualTo(OwnHudView.NoRank));
            Assert.That(b.Cost.text, Is.EqualTo(_hud.Ability(0).Cost.ToString()));
            Assert.That((b.Sweep.Share, b.Seconds.text, Veil(b)), Is.EqualTo((0f, "", AbilityButton.NoVeil)));

            Show(p => p.CooldownTicks[0] = 3_000);
            Show(p => p.CooldownTicks[0] = 1_500);
            Assert.That(b.Sweep.Share, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(b.Seconds.text, Is.EqualTo("50"));
            Assert.That((Edge(b.Root), Veil(b)), Is.EqualTo((OwnHudView.Trim, AbilityButton.Cooling)));
            Show(p => p.CooldownTicks[0] = 12);
            Assert.That(b.Seconds.text, Is.EqualTo("0.4"));

            _me.AddResource(-1e6f);
            Assert.That(b.Flash.style.opacity.value, Is.Zero);
            Show(now: 20d);
            Assert.That((b.Sweep.Share, b.Seconds.text), Is.EqualTo((0f, "")), "over");
            Assert.That(b.Flash.style.opacity.value, Is.GreaterThan(0.5f), "it is back: seen from the corner of the eye");
            Show(now: 20d + AbilityButton.FlashSeconds / 2f);
            Assert.That(b.Flash.style.opacity.value, Is.InRange(0.2f, 0.5f));
            Show(now: 21d);
            Assert.That(b.Flash.style.opacity.value, Is.Zero);
            Assert.That(Veil(b), Is.EqualTo(AbilityButton.Lacking));
            Assert.That(_view.ResourceFill.style.scale.value.value.x, Is.EqualTo(0f));
            _me.RestoreFullResource();
            Show(p => p.Displaced = true);
            Assert.That(Veil(b), Is.EqualTo(AbilityButton.Barred));
            Show();
            Assert.That(Veil(b), Is.EqualTo(AbilityButton.NoVeil));
        }

        [Test]
        public void Level_gold_Regalia_shield_and_clock_follow()
        {
            int gold = _me.Gold;
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Content.Regalia.Get("regalia.pilgrim_boots").Index), Is.True);
            _me.Shields.Add(default, _hud.MaxHealth + 65f, _session.World.Tick + 900);
            EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(6));
            for (int t = 0; t < 75 * 30; t++) _session.Match.Step();
            Show();
            Assert.That(_view.LevelText.text, Is.EqualTo(_me.Stats.Level.ToString()));
            Assert.That(_view.LevelRing.Share, Is.EqualTo(_hud.LevelShare));
            Assert.That(Plus(_view.Ability(3)), Is.True, "the ultimate at 6");
            Assert.That(_view.Clock.text, Is.EqualTo("1:15"));
            Assert.That(_view.GoldText.text, Is.EqualTo($"{_me.Gold} gold"));
            Assert.That(_me.Gold, Is.Not.EqualTo(gold));
            Assert.That((_view.Regalia(0).Picture, _view.Regalia(1).Picture), Is.EqualTo((Picture.Of("regalia.pilgrim_boots"), (Picture?)null)));
            Assert.That(_view.Regalia(0).Picture, Is.Not.Null);
            Assert.That(Edge(_view.Regalia(0)), Is.EqualTo(OwnHudView.Gold));
            Assert.That(_session.World.Shop!.TrySell(_me, 0), Is.True);
            _me.Shields.Add(default, 100f, _session.World.Tick + 900);
            Show();
            Assert.That(_view.Regalia(0).Picture, Is.Null);
            Assert.That(_view.ShieldFill.style.scale.value.value.x, Is.EqualTo(100f / _hud.MaxHealth).Within(1e-5f));
        }

        [Test]
        public void A_channel_has_its_bar_and_the_fallen_see_when_they_are_back()
        {
            _session.World.Commands.Enqueue(Command.Recall(_me.Id));
            _session.Match.Step();
            Show();
            for (int t = 0; t < 30; t++) _session.Match.Step();
            Show();
            Assert.That(Displayed(_view.Channel), Is.True);
            Assert.That(_view.ChannelText.text, Is.EqualTo("Recalling"));
            Assert.That(_view.ChannelFill.style.scale.value.value.x, Is.EqualTo(_hud.ChannelShare).And.GreaterThan(0.1f));

            _session.World.Combat.Deal(null, _me, DamageType.True, 1e7f);
            _session.Match.Step();
            _session.Match.Step();
            Show();
            Assert.That(Displayed(_view.Channel), Is.False);
            Assert.That(_view.HealthText.text, Does.Match(@"^Fallen: back in \d+$"));
            Assert.That(_view.HealthFill.style.scale.value.value.x, Is.EqualTo(0f));
            for (int t = 0; t < 7 * 30; t++) _session.Match.Step();
            Show();
            Assert.That(_view.HealthText.text, Is.EqualTo($"{_hud.Health} / {_hud.MaxHealth}"));
        }

        /// <summary>16:9 small and large, 16:10 and an ultrawide: at the foot, in the middle, whole, as high in every one.</summary>
        [TestCase(1920, 1080)]
        [TestCase(1280, 720)]
        [TestCase(2560, 1600)]
        [TestCase(3440, 1440)]
        public void It_stands_at_the_foot_of_any_screen_and_a_click_on_it_is_known(int width, int height)
        {
            Size(width, height);
            Show();
            RuntimePanels.Layout();
            Rect screen = _view.Screen.worldBound, panel = _view.Panel.worldBound;
            Assert.That(screen.height, Is.EqualTo(1080f).Within(1f), "laid out for 1080 lines, then scaled");
            Assert.That(screen.width, Is.EqualTo(1080f * width / height).Within(2f));
            Assert.That(panel.yMax, Is.EqualTo(screen.yMax).Within(1f));
            Assert.That(panel.center.x, Is.EqualTo(screen.center.x).Within(1f));
            Assert.That(panel.width, Is.InRange(1000f, 1200f));
            Assert.That(panel.height, Is.InRange(130f, 200f), "at most a fifth of the screen");
            foreach (VisualElement part in new VisualElement[] { _view.LevelText, _view.HealthText, _view.ResourceText, _view.GoldText, _view.Regalia(5), _view.Next.Icon, _view.Next.Left, _view.Ability(0).Root, _view.Ability(3).Root, _view.Ability(7).Root })
            {
                Rect r = part.worldBound;
                Assert.That(r.xMin >= panel.xMin && r.xMax <= panel.xMax && r.yMin >= panel.yMin && r.yMax <= panel.yMax, Is.True, $"{r} in {panel}");
                Assert.That(r.width * r.height, Is.GreaterThan(100f));
            }

            Assert.That(_view.Regalia(2).worldBound.y, Is.EqualTo(_view.Regalia(0).worldBound.y), "three a row");
            Assert.That(_view.Regalia(3).worldBound.y, Is.GreaterThan(_view.Regalia(0).worldBound.yMax));
            Assert.That(_view.Next.Root.worldBound.xMin, Is.GreaterThan(_view.Regalia(2).worldBound.xMax), "beside them");
            Rect button = _view.Ability(0).Root.worldBound, picture = _view.Ability(0).Picture.worldBound;
            Assert.That(picture.width, Is.EqualTo(button.width - 4f).Within(1.5f), "whole, inside its edge");
            Assert.That(picture.height, Is.EqualTo(button.height - 4f).Within(1.5f));

            float scale = height / 1080f, top = panel.height * scale, half = panel.width * scale / 2f;
            Assert.That(OnPanel(width / 2f, 1f), Is.True);
            Assert.That(OnPanel(width / 2f, top - 3f), Is.True);
            Assert.That(OnPanel(width / 2f, top + 3f), Is.False);
            Assert.That(OnPanel(width / 2f - half + 3f, 5f), Is.True);
            Assert.That(OnPanel(width / 2f - half - 3f, 5f), Is.False);
            Assert.That(_view.TryPlace(new Vector2(width / 2f, 1f), 0f, 0f, out _), Is.False);

            bool OnPanel(float x, float y) => _view.TryPlace(new Vector2(x, y), width, height, out Vector2 at) && _view.Panel.worldBound.Contains(at);
        }

        private void Purse(int gold)
        {
            typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(_me, gold);
            Show();
        }

        /// <summary>The owner's note of 2026-12-29: better visible what is next, without opening the shop.</summary>
        [Test]
        public void The_piece_to_buy_next_stands_beside_those_held_with_what_is_wanting()
        {
            Purse(100);
            RuntimePanels.Layout();
            RegaliaDefinition goal = _hud.Advice.Build[0];
            NextView next = _view.Next;
            Assert.That((Displayed(next.Root), next.Icon.Picture, next.Left.text), Is.EqualTo((true, Picture.Of(goal.Id), $"-{goal.Cost - 100}")));
            Assert.That(next.Fill.style.scale.value.value.x, Is.EqualTo(100f / goal.Cost).Within(1e-5f));
            _view.Point(next.Icon.worldBound.center, _hud);
            Assert.That((_view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo(("Next: " + HudText.Name(goal.Id), HudText.Stats(goal) + "\n\n" + _hud.Next.Words())));
            Purse(goal.Cost - 1);
            Assert.That((next.Left.text, next.Icon.style.opacity.value < 1f), Is.EqualTo(("-1", true)));
            Purse(goal.Cost);
            Assert.That((next.Left.text, next.Fill.style.scale.value.value.x, next.Icon.style.opacity.value), Is.EqualTo(("ready", 1f, 1f)));
            _view.Point(next.Icon.worldBound.center, _hud);
            Assert.That(_view.Hint.Body.text, Does.EndWith("go and buy it."), "told anew with the pointer on it");
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, goal.Index), Is.True);
            Show();
            Assert.That((next.Icon.Picture, next.Left.text), Is.EqualTo((Picture.Of(_hud.Advice.Build[1].Id), "-" + _hud.Next.Left)));
        }

        [Test]
        public void A_piece_that_has_healed_shows_the_seconds_until_it_may_again()
        {
            Purse(3000);
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Content.Regalia.Get("regalia.last_ember").Index), Is.True);
            Show();
            Assert.That((_view.Grown(0).text, _view.Regalia(0).style.opacity.value == 0.55f), Is.EqualTo(("", false)));
            Show(p => p.RallyTicks = 61);
            Assert.That((_view.Grown(0).text, _view.Regalia(0).style.opacity.value), Is.EqualTo(("3", 0.55f)));
            Show(p => p.RallyTicks = 1);
            Assert.That(_view.Grown(0).text, Is.EqualTo("1"));
            Show();
            Assert.That((_view.Grown(0).text, _view.Regalia(0).style.opacity.value), Is.EqualTo(("", 1f)));
        }

        [Test]
        public void A_piece_that_grows_shows_how_often_it_has()
        {
            Unit purse = _session.World.Units.Spawn(TeamId.Team2, new Vec2(110f, 64f), 0.4f);
            purse.Role = UnitRole.Expendable;
            purse.GoldBounty = 2600;
            purse.Stats.SetBase(StatId.MaxHealth, 100f);
            purse.RestoreFullHealth();
            _session.World.Combat.Deal(_me, purse, DamageType.True, 1e7f);
            _session.Match.Step();
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Content.Regalia.Get("regalia.lasting_taper").Index), Is.True);
            Show();
            Assert.That((_view.Grown(0).text, _view.Grown(1).text), Is.EqualTo(("0", "")));
            for (int t = 0; t < 2 * 60 * 30; t++) _session.Match.Step();
            Show();
            RuntimePanels.Layout();
            Assert.That(_view.Grown(0).text, Is.EqualTo("2"));
            _view.Point(_view.Regalia(0).worldBound.center, _hud);
            Assert.That(_view.Hint.Body.text, Does.Contain("So far 2 times: +8 ability power"));
            Assert.That(_session.World.Shop!.TrySell(_me, 0), Is.True);
            Show();
            Assert.That(_view.Grown(0).text, Is.EqualTo(""));
        }

        [Test]
        public void What_the_pointer_rests_on_is_said_over_the_panel()
        {
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Content.Regalia.Get("regalia.pilgrim_boots").Index), Is.True);
            Show();
            RuntimePanels.Layout();
            Assert.That(Displayed(_view.Hint.Root), Is.False);
            for (int s = 0; s < 4; s++)
            {
                AbilityButton b = _view.Ability(s);
                _view.Point(b.Root.worldBound.center, _hud);
                RuntimePanels.Layout();
                Assert.That((_view.Hint.Shown, Displayed(_view.Hint.Root)), Is.EqualTo((true, true)));
                Assert.That(_view.Hint.Title.text, Is.EqualTo(HudText.Name(_me.Abilities[s].Definition!.Id)));
                Assert.That(_view.Hint.Body.text, Is.EqualTo(AbilityText.Of(_me.Abilities[s].Definition!, 0, _hud.Stats)));
                Assert.That(_view.Hint.Root.worldBound.center.x, Is.EqualTo(b.Root.worldBound.center.x).Within(1.5f));
                Assert.That(_view.Hint.Root.worldBound.yMax, Is.LessThan(_view.Panel.worldBound.yMin));
            }
            _me.Abilities.Learn(0);
            _view.Point(_view.Ability(0).Root.worldBound.center, _hud);
            Show();
            _view.Point(_view.Ability(0).Root.worldBound.center, _hud);
            Assert.That(_view.Hint.Body.text, Does.StartWith("Rank 1 of 5"), "learned with the pointer on it");
            _view.Point(_view.Regalia(0).worldBound.center, _hud);
            Assert.That((_view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo(("Pilgrim Boots", HudText.Stats(Content.Regalia.Get("regalia.pilgrim_boots")))));
            _view.Point(_view.Ability(0).Root.worldBound.center, _hud);
            string before = _view.Hint.Body.text;
            _me.Stats.SetBase(StatId.AttackDamage, 500f);
            _me.Stats.SetBase(StatId.AbilityPower, 500f);
            Show();
            _view.Point(_view.Ability(0).Root.worldBound.center, _hud);
            Assert.That(_view.Hint.Body.text, Is.Not.EqualTo(before).And.EqualTo(AbilityText.Of(_me.Abilities[0].Definition!, 1, _hud.Stats)), "stronger with the pointer on it");
            _view.Point(_view.LevelRing.worldBound.center, _hud);
            Assert.That((_view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo((_hud.Claimant!.Name, StatsText.Nature(_hud.Claimant))));
            _view.Point(_view.Stats.Root.worldBound.center, _hud);
            Assert.That((_view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo(("Your stats", StatsText.Meaning(_hud.Stats))));
            foreach (Vector2 rests in new[] { _view.LevelRing.worldBound.center, _view.Stats.Root.worldBound.center, _view.Regalia(0).worldBound.center })
            {
                _view.Point(rests, _hud);
                Assert.That(() => _view.Point(rests, _hud), Is.Not.AllocatingGCMemory());
            }
            _view.Point(_view.Regalia(1).worldBound.center, _hud);
            Assert.That((_view.Hint.Shown, Displayed(_view.Hint.Root)), Is.EqualTo((false, false)), "an empty place");
            _view.Point(_view.Ability(0).Root.worldBound.center, _hud);
            Vector2 on = _view.Ability(0).Root.worldBound.center;
            Assert.That(() => _view.Point(on, _hud), Is.Not.AllocatingGCMemory());
            _view.Point(null, _hud);
            Assert.That(_view.Hint.Shown, Is.False);
        }

        /// <summary>Who has something besides the four abilities has a picture for it on the ring, with its words; the others have none.</summary>
        [TestCase("claimant.osric", "Hot iron")]
        [TestCase("claimant.hedda", "The last skin")]
        [TestCase("claimant.brakka", "")]
        public void What_the_Claimant_can_by_nature_has_a_picture_on_the_ring(string who, string name)
        {
            _session = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { who }, Team2 = new[] { "claimant.quill" } });
            _me = _session.Team1[0];
            Show();
            RuntimePanels.Layout();
            PictureElement icon = _view.Trait.Icon;
            Assert.That(Displayed(icon), Is.EqualTo(name.Length > 0));
            if (name.Length > 0)
            {
                Assert.That(icon.Picture, Is.Not.Null.And.SameAs(Picture.Of(TraitText.PictureOf(_hud.Claimant!))));
                Rect at = icon.worldBound;
                Assert.That(at.width, Is.EqualTo(TraitView.Size).Within(1f));
                Assert.That(at.xMax, Is.LessThan(_view.Ability(0).Root.worldBound.xMin), "beside the first ability");
                Assert.That(at.yMin, Is.GreaterThan(_view.Panel.worldBound.yMin), "on the panel");
                Assert.That(at.Overlaps(_view.Stats.Root.worldBound), Is.False);
                _view.Point(at.center, _hud);
                RuntimePanels.Layout();
                Assert.That((_view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo((name, TraitText.Words(_hud.Claimant!))));
                Assert.That(_view.Hint.Root.worldBound.yMin, Is.GreaterThanOrEqualTo(0f), "all of it on the screen");
                Vector2 rests = at.center;
                Assert.That(() => _view.Point(rests, _hud), Is.Not.AllocatingGCMemory());
            }
            _view.Point(_view.LevelRing.worldBound.center, _hud);
            Assert.That((_view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo((_hud.Claimant!.Name, StatsText.Nature(_hud.Claimant))));
        }

        /// <summary>A gold button that beats over every ability that may be levelled, and the points left under the level.</summary>
        [Test]
        public void Points_to_spend_are_not_to_be_missed()
        {
            EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(3));
            Show();
            AbilityButton b = _view.Ability(0);
            Assert.That(_view.Points.text, Is.EqualTo("3 points"));
            RuntimePanels.Layout();
            Rect plus = b.Level.worldBound, picture = b.Root.worldBound;
            Assert.That(plus.width * plus.height, Is.GreaterThan(1500f), "a button, not a letter");
            Assert.That(plus.yMax, Is.LessThanOrEqualTo(picture.yMin), "it hides nothing of the ability");
            Assert.That(plus.center.x, Is.EqualTo(picture.center.x).Within(1f));
            Assert.That(_view.LevelAt(plus.center), Is.Zero);
            Assert.That(_view.Points.worldBound.yMax, Is.LessThanOrEqualTo(_view.Panel.worldBound.yMax));

            float least = float.MaxValue, most = 0f;
            for (int f = 0; f <= 66; f++)
            {
                Show(now: 10d + f / 60d);
                least = Mathf.Min(least, b.Level.style.scale.value.value.x);
                most = Mathf.Max(most, b.Level.style.scale.value.value.x);
            }
            Assert.That((least, most), Is.EqualTo((1f, 1f + AbilityButton.Beat)).Using<(float, float)>((x, y) => Mathf.Abs(x.Item1 - y.Item1) + Mathf.Abs(x.Item2 - y.Item2) < 0.01f ? 0 : 1));

            Spend(0);
            Spend(1);
            Assert.That(_view.Points.text, Is.EqualTo("1 point"));
            Spend(2);
            Assert.That((_view.Points.text, Plus(b), b.Level.style.scale.value.value.x), Is.EqualTo(("", false, 1f)), "all spent: gone, and still");

            void Spend(int slot)
            {
                _session.World.Commands.Enqueue(Command.LevelUp(_me.Id, slot));
                _session.Match.Step();
                Show(now: 12.3d);
            }
        }

        [Test]
        public void The_own_stats_stand_on_the_panel_and_follow()
        {
            Show();
            for (int c = 0; c < 2; c++)
            {
                Assert.That(_view.Stats.Names(c).text, Is.EqualTo(StatsText.Names[c]));
                Assert.That(_view.Stats.Values(c).text, Is.EqualTo(StatsText.Values(c, _me.Stats.Get)));
            }
            _me.Stats.SetBase(StatId.Armor, 123f);
            _me.Stats.SetBase(StatId.ResourceRegen, 4.5f);
            Show();
            Assert.That(_view.Stats.Values(0).text, Does.Contain("\n123\n"));
            Assert.That(_view.Stats.Values(1).text, Does.EndWith("\n4.5"));
        }

        /// <summary>M10: over the panel, clear of the + and of the channel's bar, whole on every screen; and the button shakes.</summary>
        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void Why_a_key_did_nothing_stands_over_the_panel_and_its_button_shakes(int width, int height)
        {
            Size(width, height);
            _session.World.Commands.Enqueue(Command.Recall(_me.Id));
            _session.Match.Step();
            Show();
            RuntimePanels.Layout();
            Rect bar = _view.Panel.worldBound;
            Assert.That((_view.Why.Shown, _view.Why.Label.style.visibility.value), Is.EqualTo((false, Visibility.Hidden)));
            var keys = new PlayerControls(new ClaimantKits(Content, Wire), _me.Id, TeamId.Team1);
            keys.Frame(Wire.ArchetypeIndex(_me.Archetype), _me.Position, true, _me.Position, Pointed.None);
            var said = new System.Collections.Generic.List<string>();
            foreach (int slot in new[] { 3, 0, DeviceCatalogue.FirstSlot, SpellCatalogue.FirstSlot })
            {
                keys.AbilityDown(slot, false);
                _hud.Why.Hear(keys, _hud);
                double now = 10d + 5d * said.Count;
                Show(now: now);
                RuntimePanels.Layout();
                said.Add(_view.Why.Label.text);
                Rect words = _view.Why.Label.worldBound, screen = _view.Screen.worldBound;
                Assert.That((_view.Why.Shown, _view.Why.Label.text), Is.EqualTo((true, _hud.Why.Text)));
                Assert.That(words.xMin > screen.xMin && words.xMax < screen.xMax && words.width > 100f, Is.True, $"{words} in {screen}");
                Assert.That(words.center.x, Is.EqualTo(screen.center.x).Within(1.5f));
                Assert.That(words.yMax, Is.LessThan(_view.Channel.worldBound.yMin).And.LessThan(_view.Ability(0).Level.worldBound.yMin));
                Assert.That(_view.Panel.worldBound, Is.EqualTo(bar), "nothing moves for it");
                Show(now: now + 0.25 * AbilityButton.ShakeSeconds);
                for (int s = 0; s < AbilitySlots.Count; s++)
                    Assert.That(_view.Ability(s).Root.style.translate.value.x.value, s == slot ? Is.Not.Zero : (NUnit.Framework.Constraints.Constraint)Is.Zero, $"{slot}: {s}");
                Assert.That(() => _view.Apply(_hud, now + 0.25 * AbilityButton.ShakeSeconds), Is.Not.AllocatingGCMemory());
                Show(now: now + 1d);
                Assert.That(_view.Ability(slot).Root.style.translate.value.x.value, Is.Zero, "still again");
            }
            Assert.That(said, Is.Unique);
            _session.World.Commands.Enqueue(Command.Stop(_me.Id));
            for (int t = 0; t < 60; t++) _session.Match.Step();
            Show();
            _hud.Why.Hear(keys, _hud);
            Show();
            RuntimePanels.Layout();
            Assert.That((_view.Why.Shown, _view.Why.Label.style.visibility.value), Is.EqualTo((false, Visibility.Hidden)));
            Assert.That(_view.Why.Label.worldBound.yMax, Is.LessThan(_view.Ability(0).Level.worldBound.yMin), "without the bar too");
        }

        private void As(string claimant)
        {
            _session = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { claimant }, Team2 = new[] { "claimant.grael" } });
            _me = _session.Team1[0];
            _session.Match.Step();
        }

        /// <summary>Ursel makes a third thing of two keys: under the keys stands what each two make, and with one pressed each key shows what it would finish.</summary>
        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void What_two_keys_make_stands_under_them_and_a_begun_one_changes_the_keys(int width, int height)
        {
            Size(width, height);
            Show();
            Assert.That(Displayed(_view.Pairs), Is.False, "nobody else has any");
            RuntimePanels.Layout();
            float usual = _view.Panel.worldBound.height;
            As("claimant.ursel");
            for (int s = 0; s < 3; s++) _me.Abilities.Learn(s);
            _me.Abilities.Learn(0);
            EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(6));
            Show(p => p.CooldownTicks[9] = 90);
            RuntimePanels.Layout();
            Rect panel = _view.Panel.worldBound;
            Assert.That(Displayed(_view.Pairs), Is.True);
            Assert.That(panel.height - usual, Is.EqualTo(53f).Within(4f));
            string[] keys = { "Q W", "Q E", "W E" };
            for (int i = 0; i < keys.Length; i++)
            {
                AbilityButton b = _view.Ability(AbilitySlots.FirstPair + i);
                Rect box = b.Root.worldBound;
                Assert.That((b.Key.text, b.Picture.Picture), Is.EqualTo((keys[i], Picture.Of(_me.Abilities[AbilitySlots.FirstPair + i].Definition!.Id))));
                Assert.That(Plus(b), Is.False, "it takes no point");
                Assert.That(box.center.x, Is.EqualTo(_view.Ability(i).Root.worldBound.center.x).Within(4f), "under one of the three keys");
                Assert.That(b.Key.worldBound.xMax, Is.LessThan(box.xMax), "its keys have room");
                Assert.That(box.yMin, Is.GreaterThan(_view.Ability(0).Pips[0].worldBound.yMax));
                Assert.That(b.Pips[0].worldBound.yMax, Is.LessThan(_view.HealthText.worldBound.yMin));
                Assert.That(box.xMin >= panel.xMin && box.xMax <= panel.xMax, Is.True);
                _view.Point(box.center, _hud);
                Assert.That(_view.Hint.Title.text, Is.EqualTo(HudText.Name(_me.Abilities[AbilitySlots.FirstPair + i].Definition!.Id)));
            }
            Assert.That(_view.Ability(9).Seconds.text, Is.EqualTo("3"));

            _hud.Begun = 1;
            Show();
            foreach ((int key, int slot) in new[] { (0, 8), (1, 1), (2, 10), (3, 3) })
                Assert.That(_view.Ability(key).Picture.Picture, Is.SameAs(Picture.Of(_me.Abilities[slot].Definition!.Id)), $"key {key}");
            Assert.That((Edge(_view.Ability(1).Root), Edge(_view.Ability(0).Root)), Is.EqualTo((AbilityButton.Lit, OwnHudView.Gold)));
            Assert.That((Wide(_view.Ability(1)), Wide(_view.Ability(0))), Is.EqualTo(((AbilityButton.LitWidth, AbilityButton.LitScale), (2f, 1f))), "it stands out");
            Assert.That((Plus(_view.Ability(0)), Plus(_view.Ability(1))), Is.EqualTo((true, true)), "the + stays the key's own");
            Assert.That(_view.LevelAt(_view.Ability(0).Level.worldBound.center), Is.Zero);
            _view.Point(_view.Ability(0).Root.worldBound.center, _hud);
            Assert.That(_view.Hint.Title.text, Is.EqualTo("Fat in the Fire"));
            Assert.That(() => _view.Apply(_hud), Is.Not.AllocatingGCMemory());

            _hud.Begun = -1;
            Show();
            Assert.That(_view.Ability(0).Picture.Picture, Is.SameAs(Picture.Of(_me.Abilities[0].Definition!.Id)));
            Assert.That(Edge(_view.Ability(1).Root), Is.EqualTo(OwnHudView.Gold));
            Assert.That(Wide(_view.Ability(1)), Is.EqualTo((2f, 1f)));
        }

        private static (float, float) Wide(AbilityButton button) => (button.Root.style.borderLeftWidth.value, button.Root.style.scale.value.value.x);

        /// <summary>Two bodies with a health each: two bars side by side with the names on them, as long as their shares; nobody else has a second.</summary>
        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void Bodies_with_a_health_each_have_a_bar_each(int width, int height)
        {
            Size(width, height);
            Show();
            BodyBars bars = _view.Healths;
            Assert.That((Displayed(bars[0].Root), Displayed(bars[1].Root), bars[0].Text.text), Is.EqualTo((true, false, $"{_hud.Health} / {_hud.MaxHealth}")));
            As("claimant.odo");
            Unit fen = _me.BodyAt(1)!;
            _session.World.Combat.Deal(null, fen, HollowCrown.Sim.Combat.DamageType.True, 100f);
            fen.Shields.Add(default, 50f, _session.World.Tick + 900);
            Show();
            RuntimePanels.Layout();
            Assert.That((Displayed(bars[0].Root), Displayed(bars[1].Root), Displayed(bars[2].Root)), Is.EqualTo((true, true, false)));
            Assert.That(bars[0].Text.text, Is.EqualTo($"Odo  {_hud.Body(0).Health} / {_hud.Body(0).MaxHealth}"));
            Assert.That(bars[1].Text.text, Is.EqualTo($"Fen  {_hud.Body(1).Health} / {_hud.Body(1).MaxHealth}"));
            Assert.That(_hud.Body(1).Health, Is.LessThan(_hud.Body(1).MaxHealth - 90));
            Assert.That(bars[1].Fill.style.scale.value.value.x, Is.EqualTo(_hud.Body(1).HealthShare).Within(0.001f));
            Assert.That((bars[0].Shield.style.scale.value.value.x, bars[1].Shield.style.scale.value.value.x > 0.05f), Is.EqualTo((0f, true)));
            Rect one = bars[0].Root.worldBound, two = bars[1].Root.worldBound;
            Assert.That(one.xMax, Is.LessThan(two.xMin));
            Assert.That(one.width / two.width, Is.EqualTo(_me.HealthShare / fen.HealthShare).Within(0.05f));
            Assert.That(_hud.Stat(StatId.MaxHealth), Is.EqualTo(_me.Stats.Get(StatId.MaxHealth)).Within(1.5f), "the texts reckon with the whole stat");
            Assert.That(() => _view.Apply(_hud), Is.Not.AllocatingGCMemory());
        }

        /// <summary>Which of the Sawyers the clicks are for stands under the keys, with the two that change it.</summary>
        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void Whoever_has_two_bodies_reads_which_of_them_is_led(int width, int height)
        {
            Size(width, height);
            Show();
            Assert.That(Displayed(_view.Bodies.Root), Is.False, "nobody else has any");
            As("claimant.odo");
            Show();
            RuntimePanels.Layout();
            BodiesRow row = _view.Bodies;
            Assert.That((Displayed(row.Root), row.Body(0).text, row.Body(1).text, Displayed(row.Body(2))), Is.EqualTo((true, "Odo", "Fen", false)));
            Assert.That(row.Keys.text, Is.EqualTo("C: the other   X: all"));
            Rect panel = _view.Panel.worldBound, box = row.Root.worldBound;
            Assert.That(box.xMin >= panel.xMin && box.xMax <= panel.xMax && box.yMin >= panel.yMin && box.yMax <= panel.yMax, Is.True, $"{box} in {panel}");
            Assert.That(box.yMin, Is.GreaterThan(_view.Ability(0).Pips[0].worldBound.yMax - 1f));
            Assert.That(box.yMax, Is.LessThan(_view.HealthText.worldBound.yMin + 1f));
            foreach ((int led, bool odo, bool fen) in new[] { (0, true, true), (2, false, true), (1, true, false) })
            {
                _hud.Led = led;
                _view.Apply(_hud);
                Assert.That((row.IsLit(0), row.IsLit(1)), Is.EqualTo((odo, fen)));
                Assert.That((Edge(row.Body(0)), Edge(row.Body(1))), Is.EqualTo((odo ? OwnHudView.Gold : OwnHudView.Trim, fen ? OwnHudView.Gold : OwnHudView.Trim)));
            }
            Assert.That(() => _view.Apply(_hud), Is.Not.AllocatingGCMemory());
        }

        /// <summary>Sidony's row is there only while a likeness is: the names of those that are, and herself.</summary>
        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void The_row_comes_and_goes_with_the_likenesses(int width, int height)
        {
            Size(width, height);
            As("claimant.sidony");
            Show();
            BodiesRow row = _view.Bodies;
            Assert.That(Displayed(row.Root), Is.False, "nobody but her");
            Likenesses.Call(_session.World, _me, 1, 600);
            Show();
            RuntimePanels.Layout();
            Assert.That((Displayed(row.Root), row.Body(0).text, row.Body(1).text, Displayed(row.Body(2))), Is.EqualTo((true, "Sidony", "her likeness", false)));
            Likenesses.Call(_session.World, _me, 1, 600);
            Show();
            RuntimePanels.Layout();
            Assert.That((Displayed(row.Body(2)), row.Body(2).text), Is.EqualTo((true, "her second likeness")));
            Rect panel = _view.Panel.worldBound, box = row.Root.worldBound;
            Assert.That(box.xMin >= panel.xMin && box.xMax <= panel.xMax, Is.True, $"{box} in {panel}");
            Assert.That(Displayed(_view.Healths[1].Root), Is.False, "one health in the panel: her own");
            foreach (int body in new[] { 1, 2 }) _session.World.Combat.Deal(null, _me.BodyAt(body)!, HollowCrown.Sim.Combat.DamageType.True, 1e6f);
            _session.Match.Step();
            Show();
            Assert.That(Displayed(row.Root), Is.False);
            Assert.That(() => _view.Apply(_hud), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void A_frame_without_news_allocates_nothing()
        {
            _me.Abilities.Learn(0);
            Show(p => p.CooldownTicks[0] = 100);
            _view.Apply(_hud);
            Assert.That(() => _view.Apply(_hud), Is.Not.AllocatingGCMemory());
        }
    }
}
