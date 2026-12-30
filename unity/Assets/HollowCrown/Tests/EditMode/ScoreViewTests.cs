using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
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
    /// <summary>
    /// The scoreboard, the tally and the kill feed on screen (M6 HUD f), from a real 5v5 in this process. What they say
    /// is <see cref="ScoreHud"/>'s, tested with the sim.
    /// </summary>
    public class ScoreViewTests : InputTestFixture
    {
        private const int Width = 1920, Height = 1080;

        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private InputActionMap _keys = null!;
        private ControlsDriver _driver = null!;
        private PlayerControls _controls = null!;
        private MatchSession _session = null!;
        private Unit _me = null!;
        private Snapshot _snapshot = null!;
        private OwnHud _hud = null!;
        private ScoreHud _score = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _panel = null!;
        private ShopView _shop = null!;
        private ScoreView _view = null!;
        private HudInput _input = null!;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keys = ControlBindings.CreateDefault();
            _keys.Enable();
            _driver = new ControlsDriver(_keys);
            _session = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
            _me = _session.Team1[0];
            _controls = new PlayerControls(new ClaimantKits(Content, Wire), _me.Id, TeamId.Team1);
            _snapshot = new Snapshot();
            _hud = new OwnHud(Content, Wire);
            _score = new ScoreHud(Content, Wire);
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(Width, Height, 0);
            _settings.targetTexture = _target;
            _panel = new OwnHudView(_document.rootVisualElement, _keys);
            _shop = new ShopView(_panel.Screen, _hud, _keys);
            _view = new ScoreView(_panel.Screen);
            _input = new HudInput(_panel, _shop, score: _view);
            Step();
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Disable();
            _keys.Dispose();
            base.TearDown();
        }

        private readonly SeatNames _names = new SeatNames(5) { [TeamId.Team1, 0] = "Søren", [TeamId.Team2, 1] = "WWWWWWWWWWWWWWWW" };

        private void Step(int ticks = 1)
        {
            for (int t = 0; t < ticks; t++) _session.Match.Step();
            Draw();
        }

        private void Draw()
        {
            _snapshot.Capture(_session.World, TeamId.Team1, Wire);
            Assert.That(_hud.Update(_snapshot, _me.Id), Is.True);
            _score.Update(_snapshot, _me.Id, _names);
            _panel.Apply(_hud);
            _shop.Apply(_hud);
            _view.Apply(_score);
            RuntimePanels.Layout();
        }

        private bool Frame() => _input.Frame(_driver, _controls, _hud, Width, Height);

        private void Kill(Unit? by, Unit on) => _session.World.Combat.Deal(by, on, DamageType.True, 1e6f);

        private void PointAt(Vector2 place) => Move(_mouse.position, new Vector2(place.x, Height - place.y));

        private static Color Of(BarSide side) => UnitBarsView.Colour(side);

        private static bool Up(VisualElement element) => element.resolvedStyle.display == DisplayStyle.Flex;

        [Test]
        public void The_board_is_up_while_Tab_is_held()
        {
            Frame();
            Assert.That((_view.Shown, Up(_view.Board)), Is.EqualTo((false, false)));
            Press(_keyboard.tabKey);
            Frame();
            Draw();
            Assert.That((_view.Shown, Up(_view.Board)), Is.EqualTo((true, true)));
            InputSystem.Update();
            Frame();
            Assert.That(_view.Shown, Is.True, "held");
            Release(_keyboard.tabKey);
            Frame();
            Draw();
            Assert.That((_view.Shown, Up(_view.Board)), Is.EqualTo((false, false)));
        }

        [Test]
        public void It_shows_both_teams_whole_with_scores_and_who_is_away_for_how_long()
        {
            Kill(_me, _session.Team2[1]);
            Step();
            _view.Show(true);
            Draw();
            Assert.That((_view.Total(0).text, _view.Total(1).text), Is.EqualTo(("Your team: 1", "Enemies: 0")));
            Rect board = _view.Board.worldBound;
            Assert.That(board.center.x, Is.EqualTo(_panel.Screen.worldBound.center.x).Within(1f));
            Assert.That(board.yMin > _panel.Clock.worldBound.yMax && board.yMax < Height / 2f, Is.True, $"{board}: clear of the clock and of the Claimant");
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < ScoreView.Lines; i++)
                {
                    ScoreRow row = _view.Row(team, i);
                    ScoreLine line = _score[team * 5 + i];
                    Assert.That(row.Name.text, Is.EqualTo(line.Name));
                    Assert.That(row.Score.text, Is.EqualTo($"{line.Kills} / {line.Deaths} / {line.Assists}"));
                    Assert.That((row.Level.text, row.Player.text, Up(row.Player)), Is.EqualTo((line.Level.ToString(), line.Player, line.Player.Length > 0)));
                    Assert.That(row.Name.style.color.value, Is.EqualTo(Of(line.Side)));
                    Rect r = row.Root.worldBound;
                    Assert.That(r.xMin >= board.xMin && r.xMax <= board.xMax && r.yMin >= board.yMin && r.yMax <= board.yMax, Is.True, line.Name);
                    Vector2 name = row.Name.MeasureTextSize(line.Name, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    Assert.That(name.x, Is.LessThan(row.Name.contentRect.width), line.Name + " on one line");
                }
            Assert.That((_view.Row(0, 0).Player.text, _view.Row(1, 1).Player.text, _view.Row(0, 1).Player.text), Is.EqualTo(("Søren", "WWWWWWWWWWWWWWWW", "")));
            Rect longest = _view.Row(1, 1).Player.worldBound;
            Assert.That(_view.Row(1, 1).Player.MeasureTextSize("WWWWWWWWWWWWWWWW", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.LessThan(longest.width + 40f), "it may lean a little into the next column");
            Assert.That(longest.yMin, Is.GreaterThanOrEqualTo(_view.Row(1, 1).Name.worldBound.yMax - 0.5f), "under the Claimant's");
            Assert.That((_view.Row(0, 0).Score.text, _view.Row(1, 1).Score.text), Is.EqualTo(("1 / 0 / 0", "0 / 1 / 0")));
            Assert.That((_score[0].Side, _score[1].Side, _score[5].Side), Is.EqualTo((BarSide.Own, BarSide.Ally, BarSide.Enemy)));
            Assert.That(_view.Row(1, 1).Back.text, Is.EqualTo(_score[6].RespawnSeconds + " s"));
            Assert.That(_view.Row(1, 1).Name.style.opacity.value, Is.LessThan(1f));
            Assert.That(_view.Row(1, 0).Back.text, Is.EqualTo(""));

            while (_session.Team2[1].IsDead) _session.Match.Step();
            Draw();
            Assert.That((_view.Row(1, 1).Back.text, _view.Row(1, 1).Name.style.opacity.value), Is.EqualTo(("", 1f)), "back");
        }

        /// <summary>What each carries stands in its line, and the pointer on a piece has it said under the board.</summary>
        [Test]
        public void It_shows_what_everybody_carries_and_says_what_a_piece_is()
        {
            RegaliaDefinition iron = Content.Regalia.Get("regalia.iron_band"), shoes = Content.Regalia.Get("regalia.pilgrim_boots");
            Unit mate = _session.Team1[2], enemy = _session.Team2[4];
            Assert.That(_session.World.Shop!.TryBuy(_session.World, mate, iron.Index), Is.True);
            Assert.That(_session.World.Shop!.TryBuy(_session.World, enemy, shoes.Index), Is.True);
            (_me.Position, enemy.Position) = (new Vec2(100f, 64f), new Vec2(103f, 64f));
            Press(_keyboard.tabKey);
            Frame();
            Step(6);
            PictureElement mates = _view.Row(0, 2).Pieces[0], enemies = _view.Row(1, 4).Pieces[0];
            Assert.That((mates.Picture, enemies.Picture), Is.EqualTo((Picture.Of(iron.Id), Picture.Of(shoes.Id))));
            Assert.That((_view.Row(0, 2).Pieces[1].Picture, _view.Row(0, 1).Pieces[0].Picture), Is.EqualTo(((Picture?)null, (Picture?)null)));
            foreach (int team in new[] { 0, 1 })
            {
                ScoreRow row = _view.Row(team, 0);
                Assert.That(row.Score.worldBound.xMax, Is.LessThanOrEqualTo(row.Pieces[0].worldBound.xMin));
                for (int s = 1; s < Inventory.Slots; s++) Assert.That(row.Pieces[s].worldBound.xMin, Is.GreaterThan(row.Pieces[s - 1].worldBound.xMax));
                Assert.That(row.Pieces[Inventory.Slots - 1].worldBound.xMax, Is.LessThanOrEqualTo(row.Back.worldBound.xMin));
            }

            PointAt(mates.worldBound.center);
            Frame();
            Draw();
            Assert.That((_view.Hint.Shown, _view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo((true, HudText.Name(iron.Id), ScoreHud.Words(iron, BarSide.Ally))));
            Rect hint = _view.Hint.Root.worldBound, board = _view.Board.worldBound;
            Assert.That(hint.yMin >= board.yMax && hint.xMin >= board.xMin - 1f && hint.xMax <= board.xMax + 1f, Is.True, $"{hint} under {board}");
            Assert.That(() => { _input.Frame(_driver, _controls, _hud, Width, Height); }, Is.Not.AllocatingGCMemory(), "while it rests");
            PointAt(enemies.worldBound.center);
            Frame();
            Assert.That((_view.Hint.Title.text, _view.Hint.Body.text), Is.EqualTo((HudText.Name(shoes.Id), ScoreHud.Words(shoes, BarSide.Enemy))));
            PointAt(_view.Row(0, 1).Pieces[0].worldBound.center);
            Frame();
            Assert.That(_view.Hint.Shown, Is.False, "nothing there");
            PointAt(mates.worldBound.center);
            Frame();
            Release(_keyboard.tabKey);
            Frame();
            Assert.That(_view.Hint.Shown, Is.False, "gone with the board");
        }

        /// <summary>On a narrow screen the board, at its widest, keeps clear of a kill feed at its longest.</summary>
        [Test]
        public void The_board_stands_below_a_full_feed()
        {
            for (int i = 0; i < ScoreHud.MaxFeed; i++) Kill(_me, _session.Team2[i]);
            Step();
            _view.Show(true);
            Draw();
            Assert.That(Up(_view.Feed(ScoreHud.MaxFeed - 1).Root), Is.True);
            Assert.That(_view.Board.worldBound.yMin, Is.GreaterThanOrEqualTo(_view.Feed(ScoreHud.MaxFeed - 1).Root.worldBound.yMax));
            Assert.That(_view.Board.worldBound.width, Is.LessThan(1440f), "a screen of 4:3");
        }

        [Test]
        public void The_tally_stands_on_both_sides_of_the_clock()
        {
            Kill(_me, _session.Team2[1]);
            Kill(_me, _session.Team2[2]);
            Kill(_session.Team2[0], _session.Team1[3]);
            Step();
            Assert.That((_view.OwnTally.text, _view.EnemyTally.text), Is.EqualTo(("2", "1")));
            _panel.Clock.text = "88:88"; // the clock at its widest
            RuntimePanels.Layout();
            Rect clock = _panel.Clock.worldBound, own = _view.OwnTally.worldBound, enemy = _view.EnemyTally.worldBound;
            Assert.That(own.xMax <= clock.xMin && enemy.xMin >= clock.xMax, Is.True, $"{own} {clock} {enemy}");
            Assert.That(clock.center.x - own.center.x, Is.EqualTo(enemy.center.x - clock.center.x).Within(1.5f));
        }

        [Test]
        public void The_feed_tells_who_killed_whom_and_empties_again()
        {
            Assert.That(Up(_view.Feed(0).Root), Is.False);
            _session.World.Combat.Deal(_session.Team1[2], _session.Team2[1], DamageType.True, 1f);
            Kill(_me, _session.Team2[1]);
            Step();
            Kill(null, _session.Team1[3]);
            Step();
            FeedRow kill = _view.Feed(0), fall = _view.Feed(1);
            Assert.That((kill.Killer.text, kill.Assists.text, kill.Verb.text, kill.Victim.text), Is.EqualTo((_score[0].Name, "+1", "killed", _score[6].Name)));
            Assert.That((kill.Killer.style.color.value, kill.Victim.style.color.value), Is.EqualTo((Of(BarSide.Own), Of(BarSide.Enemy))));
            Assert.That(kill.Root.style.borderTopColor.value, Is.EqualTo(OwnHudView.Gold), "the player's own");
            Assert.That(kill.Killer.worldBound.xMax <= kill.Assists.worldBound.xMin && kill.Assists.worldBound.xMax <= kill.Verb.worldBound.xMin
                && kill.Verb.worldBound.xMax <= kill.Victim.worldBound.xMin, Is.True, "read from left to right");
            Assert.That((Up(fall.Killer), Up(fall.Assists), fall.Verb.text, fall.Victim.text), Is.EqualTo((false, false, "fell", _score[3].Name)));
            Assert.That(fall.Victim.worldBound.xMax, Is.LessThanOrEqualTo(fall.Verb.worldBound.xMin));
            Assert.That(fall.Root.style.borderTopColor.value, Is.EqualTo(OwnHudView.Trim));
            Assert.That(kill.Root.worldBound.xMax, Is.EqualTo(fall.Root.worldBound.xMax).Within(1f).And.LessThan(Width), "against the right edge");
            Assert.That(kill.Root.worldBound.yMax, Is.LessThanOrEqualTo(fall.Root.worldBound.yMin));
            Assert.That(Up(_view.Feed(2).Root), Is.False);

            long second = _snapshot.Score.Recent(1).Tick;
            while (_session.World.Tick < second + ScoreHud.FeedSeconds * 30 - 1) _session.Match.Step();
            Draw();
            Assert.That((kill.Verb.text, Up(kill.Killer), Up(fall.Root)), Is.EqualTo(("fell", false, false)), "the second moves up into the first's row");
            Assert.That(kill.Victim.worldBound.xMax, Is.LessThanOrEqualTo(kill.Verb.worldBound.xMin));
            Step();
            Assert.That(Up(kill.Root), Is.False);
        }

        [Test]
        public void Orders_go_through_the_board_to_the_ground_but_no_click_reaches_the_shop_behind_it()
        {
            _view.Show(true);
            Draw();
            Rect board = _view.Board.worldBound;
            PointAt(board.center);
            Press(_keyboard.tabKey);
            Press(_mouse.rightButton);
            Assert.That(Frame(), Is.False, "one keeps walking while reading");
            Release(_mouse.rightButton);

            _shop.Show(true);
            Draw();
            int hidden = -1;
            for (int i = 0; i < Content.Regalia.Count; i++)
                if (board.Contains(_shop.Card(i).Root.worldBound.center) && _hud.Shop[i].CanBuy) hidden = i;
            Assert.That(hidden, Is.Not.EqualTo(-1), "a piece one could buy lies behind the board");
            PointAt(_shop.Card(hidden).Root.worldBound.center);
            Press(_mouse.leftButton);
            Assert.That(Frame(), Is.True);
            Assert.That(_controls.CommandCount, Is.Zero);
            Release(_mouse.leftButton);
            Release(_keyboard.tabKey);
            Press(_mouse.leftButton);
            Frame();
            Assert.That(_controls.CommandCount, Is.EqualTo(1), "the board gone, it sells again");
        }

        [Test]
        public void A_frame_without_news_allocates_nothing()
        {
            Kill(_me, _session.Team2[1]);
            Step();
            _view.Show(true);
            Draw();
            _view.Apply(_score);
            Assert.That(() => _view.Apply(_score), Is.Not.AllocatingGCMemory());
            Press(_keyboard.tabKey);
            Frame();
            Assert.That(() => { _input.Frame(_driver, _controls, _hud, Width, Height); }, Is.Not.AllocatingGCMemory());
        }
    }
}
