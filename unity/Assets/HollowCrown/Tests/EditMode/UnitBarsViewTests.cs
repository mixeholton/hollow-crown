using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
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
    /// The bars over the units (M6 HUD d): in a match of bots seen by the player's camera, every living unit on screen
    /// has its one bar over its head and nothing else has. What a bar says is <see cref="UnitBar"/>'s, tested with the
    /// sim.
    /// </summary>
    public class UnitBarsViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private GameObject _eye = null!;
        private Camera _camera = null!;
        private InputActionMap _keys = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _view = null!;
        private UnitBarsView _bars = null!;

        private MatchSession _session = null!;
        private BotDriver _driver = null!;
        private readonly SnapshotInterpolator _interpolator = new SnapshotInterpolator();
        private SnapshotHistory _history = null!;
        private UnitScene _scene = null!;
        private Unit _me = null!;

        [SetUp]
        public void Build()
        {
            _eye = new GameObject("Eye");
            _camera = _eye.AddComponent<Camera>();
            _camera.aspect = 16f / 9f;
            _keys = ControlBindings.CreateDefault();
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(1920, 1080, 0);
            _settings.targetTexture = _target;
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _bars = new UnitBarsView(_view.Screen);

            MatchConfig config = MatchConfig.Standard(3, 5);
            _session = MatchFactory.Create(Content, config);
            _driver = new BotDriver(_session.World, BotMatch.Utilities(_session, Content, config));
            _history = new SnapshotHistory();
            _scene = new UnitScene(new UnitLooks(Content, Wire));
            _me = _session.Team1[0];
            Play(1);
            var hud = new OwnHud(Content, Wire);
            var snapshot = new Snapshot();
            snapshot.Capture(_session.World, TeamId.Team1, Wire);
            hud.Update(snapshot, _me.Id);
            _view.Apply(hud);
        }

        [TearDown]
        public void Free()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Dispose();
            Object.DestroyImmediate(_eye);
        }

        private void Play(int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                _driver.Think();
                _session.Match.Step();
            }
            _history.Capture(_session.World, TeamId.Team1, Wire);
            _interpolator.Update(_history, (uint)_session.World.Tick, _session.World.Tick);
            _scene.Update(_interpolator);
        }

        private void Draw()
        {
            RuntimePanels.Layout();
            _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1);
        }

        private int BarOf(UnitId id)
        {
            int found = -1;
            for (int b = 0; b < _bars.Count; b++)
            {
                if (_bars.UnitAt(b) != id) continue;
                Assert.That(found, Is.EqualTo(-1), "one bar a unit");
                found = b;
            }
            return found;
        }

        [Test]
        public void Before_the_first_layout_there_are_none_and_they_lie_under_the_panel()
        {
            _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1);
            Assert.That(_bars.Count, Is.Zero);
            Assert.That(_view.Screen.IndexOf(_bars.Layer), Is.Zero);
        }

        /// <summary>What has been left on somebody stands over their bar, in a row, and goes with it.</summary>
        [Test]
        public void Marks_stand_in_a_row_over_the_bar_of_whom_they_are_on()
        {
            Unit foe = _session.Team2[0];
            (_me.Position, foe.Position) = (new Vec2(108f, 64f), new Vec2(110f, 64f));
            PlayerCamera.Look(_camera, new Vec2(109f, 64f));
            Play(3);
            var view = new MarksView(_bars);
            var marks = new MarksScene();
            void Show()
            {
                Play(1);
                Draw();
                Assert.That(_history.TryGet((uint)_session.World.Tick, out Snapshot newest), Is.True);
                marks.Update(newest, _session.World.Tick);
                view.Apply(marks);
            }
            Show();
            Assert.That(view.Count, Is.Zero);
            foreach (string id in new[] { "ysolt.foretell", "lambert.mark_the_hour" })
                foreach (var effect in Content.Abilities.Get(id).Effects)
                    effect.Apply(new HollowCrown.Sim.Abilities.EffectContext(_session.World, _me, 1, foe.Position, foe));
            Show();
            Assert.That(view.Count, Is.EqualTo(2));
            MarksView.Badge first = view.At(0), second = view.At(1);
            Rect bar = _bars.FrameAt(BarOf(foe.Id));
            Assert.That((first.Kind, second.Kind, first.HasPicture, second.HasPicture), Is.EqualTo((MarkKind.Prophecy, MarkKind.Hour, true, true)));
            Assert.That(second.style.translate.value.x.value - first.style.translate.value.x.value, Is.EqualTo(MarksView.Side + MarksView.Gap).Within(1.01f));
            Assert.That((first.style.translate.value.x.value + second.style.translate.value.x.value + MarksView.Side) / 2f, Is.EqualTo(bar.center.x).Within(1.5f), "over its middle");
            Assert.That(first.style.translate.value.y.value + MarksView.Side + MarksView.Foot, Is.LessThan(bar.y));
            foe.Position = new Vec2(160f, 64f); // off the screen
            Show();
            Assert.That((view.Count, first.style.display.value), Is.EqualTo((0, DisplayStyle.None)));
        }

        /// <summary>The names stand over the bar, a person's over the Claimant's, and what is left on somebody over both; an enemy's level says how it stands to one's own.</summary>
        [Test]
        public void Over_a_Claimants_bar_is_who_it_is_and_who_plays_them_and_an_enemys_level_against_ones_own()
        {
            Unit friend = _session.Team1[1], foe = _session.Team2[0], other = _session.Team2[2];
            (_me.Position, friend.Position, foe.Position, other.Position) = (new Vec2(108f, 64f), new Vec2(105f, 66f), new Vec2(111f, 62f), new Vec2(111f, 67f));
            HollowCrown.Sim.Economy.EconomySystem.GrantExperience(_me, HollowCrown.Sim.Economy.Progression.TotalExperienceFor(4));
            HollowCrown.Sim.Economy.EconomySystem.GrantExperience(friend, HollowCrown.Sim.Economy.Progression.TotalExperienceFor(9));
            HollowCrown.Sim.Economy.EconomySystem.GrantExperience(foe, HollowCrown.Sim.Economy.Progression.TotalExperienceFor(6));
            PlayerCamera.Look(_camera, new Vec2(108f, 64f));
            _driver = new BotDriver(_session.World, new IBot[0]);
            Play(3);
            var names = new SeatNames(3) { [TeamId.Team1, 0] = "Søren", [TeamId.Team2, 0] = "Bo" };
            var (hud, score, snapshot) = (new OwnHud(Content, Wire), new ScoreHud(Content, Wire), new Snapshot());
            snapshot.Capture(_session.World, TeamId.Team1, Wire);
            hud.Update(snapshot, _me.Id);
            score.Update(snapshot, _me.Id, names);
            Draw();
            _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1, hud, score);
            BarWords Of(Unit u)
            {
                Rect frame = _bars.FrameAt(BarOf(u.Id));
                for (int i = 0; i < _bars.LevelCount; i++)
                    if (_bars.Words(i).Root.style.translate.value.x.value == frame.x && _bars.Words(i).Root.style.translate.value.y.value == frame.y) return _bars.Words(i);
                throw new AssertionException("no words on " + u.Archetype);
            }
            (string, string, string, string) Said(Unit u) => (Of(u).Player.text, Of(u).Name.text, Of(u).Level.text, Of(u).Lead.text);
            string Name(Unit u) => HudText.ShortName(Content.Claimants.Get(u.Archetype).Name);
            Assert.That(Said(_me), Is.EqualTo(("Søren", Name(_me), "4", "")));
            Assert.That(Said(friend), Is.EqualTo(("", Name(friend), "9", "")), "a bot has its Claimant's name alone, and friends are not measured");
            Assert.That(Said(foe), Is.EqualTo(("Bo", Name(foe), "6", "+2")));
            Assert.That(Said(other), Is.EqualTo(("", Name(other), "1", "-3")));
            Assert.That(Of(foe).Level.style.color.value, Is.Not.EqualTo(Of(friend).Level.style.color.value));
            Assert.That(Of(other).Level.style.color.value, Is.Not.EqualTo(Of(friend).Level.style.color.value));
            Assert.That((_bars.FrameAt(BarOf(foe.Id)).y - _bars.TopAt(BarOf(foe.Id)), _bars.FrameAt(BarOf(other.Id)).y - _bars.TopAt(BarOf(other.Id))), Is.EqualTo((2f * BarWords.LineHeight, BarWords.LineHeight)));
            RuntimePanels.Layout();
            Rect bar = _bars.FrameAt(BarOf(foe.Id));
            Assert.That((Of(foe).Name.worldBound.yMax <= bar.yMin + 0.5f, Of(foe).Player.worldBound.yMax <= Of(foe).Name.worldBound.yMin + 0.5f, Of(foe).Lead.worldBound.xMax <= bar.xMin + 0.5f), Is.EqualTo((true, true, true)));
            foreach (Label label in new[] { Of(foe).Name, Of(foe).Player, Of(friend).Level, Of(other).Lead })
                Assert.That(label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x, Is.LessThan(label.worldBound.width), label.text);
            Assert.That(() => _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1, hud, score), Is.Not.AllocatingGCMemory());

            _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1);
            Assert.That(Said(foe), Is.EqualTo(("", "", "6", "")), "nothing is known without them");
            Assert.That(_bars.TopAt(BarOf(foe.Id)), Is.EqualTo(_bars.FrameAt(BarOf(foe.Id)).y));
        }

        /// <summary>A Levy wounded to just what the player's blow does is marked, one with a little more is not, nor any with no player.</summary>
        [Test]
        public void Whom_the_next_blow_kills_is_marked()
        {
            Play(2520); // the first waves are at each other soon
            var hud = new OwnHud(Content, Wire);
            var snapshot = new Snapshot();
            snapshot.Capture(_session.World, TeamId.Team1, Wire);
            hud.Update(snapshot, _me.Id);
            float blow = hud.Stat(HollowCrown.Sim.Stats.StatId.AttackDamage) + 15f;
            Unit? weak = null, strong = null, own = null;
            void Choose(Unit u)
            {
                if (u.Archetype != "levy.footman" || u.Health < 200f || !_session.World.CanSee(TeamId.Team1, u)) return;
                if (u.Team == TeamId.Team1) own ??= u;
                else if (weak == null) weak = u;
                else strong ??= u;
            }
            for (int tries = 0; tries < 40 && (weak == null || strong == null || own == null); tries++)
            {
                weak = strong = own = null;
                Play(30);
                foreach (Unit u in _session.World.Units) Choose(u);
            }
            void Wound(Unit u, float left) => _session.World.Combat.Deal(null, u, HollowCrown.Sim.Combat.DamageType.True, u.Health - left);
            Wound(weak!, Mathf.Floor(blow));
            Wound(strong!, Mathf.Floor(blow) + 1f);
            Wound(own!, 1f);
            _history = new SnapshotHistory();
            _history.Capture(_session.World, TeamId.Team1, Wire);
            _interpolator.Update(_history, (uint)_session.World.Tick, _session.World.Tick);
            _scene.Update(_interpolator);
            RuntimePanels.Layout();
            int seen = 0;
            foreach ((Unit unit, bool marked) in new[] { (weak!, true), (strong!, false), (own!, true) })
            {
                PlayerCamera.Look(_camera, unit.Position);
                _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1, hud);
                int bar = BarOf(unit.Id);
                Assert.That(bar, Is.Not.Negative, $"{unit.Team}'s has a bar");
                seen++;
                Assert.That(_bars.MarkedAt(bar), Is.EqualTo(marked), $"{unit.Team} with {unit.Health} against {blow}");
                _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1);
                Assert.That(_bars.MarkedAt(BarOf(unit.Id)), Is.False);
            }
            Assert.That(seen, Is.EqualTo(3));
        }

        /// <summary>The Sawyers have two heads: a bar over each, and level and mana over the first alone.</summary>
        [Test]
        public void Another_body_of_the_player_has_a_smaller_bar_of_its_own()
        {
            MatchConfig config = MatchConfig.Standard(1, 5);
            (config.Team1, config.Team2) = (new[] { "claimant.odo" }, new[] { "claimant.grael" });
            _session = MatchFactory.Create(Content, config);
            _driver = new BotDriver(_session.World, new IBot[0]);
            _history = new SnapshotHistory();
            _me = _session.Team1[0];
            Unit fen = _me.BodyAt(1)!;
            fen.Position = _me.Position + new Vec2(3f, 0f);
            Play(1);
            PlayerCamera.Look(_camera, _me.Position);
            Draw();
            int first = BarOf(_me.Id), other = BarOf(fen.Id);
            Assert.That((first >= 0, other >= 0), Is.EqualTo((true, true)));
            Assert.That((_bars.FrameAt(first).width, _bars.FrameAt(other).width), Is.EqualTo((UnitBarsView.FrameSize(UnitKind.Claimant).x, UnitBarsView.OtherSize.x)));
            Assert.That(_bars.FrameAt(other).height, Is.EqualTo(UnitBarsView.OtherSize.y).Within(0.01f));
            Assert.That(_bars.LevelCount, Is.EqualTo(1));
        }

        /// <summary>Her enemy sees two bars that are one like the other, level and all; she sees which is her own.</summary>
        [Test]
        public void A_likeness_has_the_bar_of_a_Claimant_to_her_enemies_and_a_smaller_one_to_her()
        {
            MatchConfig config = MatchConfig.Standard(1, 5);
            (config.Team1, config.Team2) = (new[] { "claimant.sidony" }, new[] { "claimant.grael" });
            _session = MatchFactory.Create(Content, config);
            _driver = new BotDriver(_session.World, new IBot[0]);
            _history = new SnapshotHistory();
            Unit her = _me = _session.Team1[0], foe = _session.Team2[0];
            foe.Position = her.Position + new Vec2(4f, 0f);
            Play(1);
            Likenesses.Call(_session.World, her, 1, 600);
            her.BodyAt(1)!.Position = her.Position + new Vec2(-3f, 0f);
            Play(2);
            PlayerCamera.Look(_camera, her.Position);
            Draw();
            Assert.That((_bars.FrameAt(BarOf(her.Id)).width, _bars.FrameAt(BarOf(her.BodyAt(1)!.Id)).width), Is.EqualTo((UnitBarsView.FrameSize(UnitKind.Claimant).x, UnitBarsView.OtherSize.x)));

            var theirs = new Snapshot();
            theirs.Capture(_session.World, TeamId.Team2, Wire);
            var history = new SnapshotHistory();
            history.Capture(_session.World, TeamId.Team2, Wire);
            var now = new SnapshotInterpolator();
            now.Update(history, (uint)_session.World.Tick, _session.World.Tick);
            var scene = new UnitScene(new UnitLooks(Content, Wire));
            scene.Update(now);
            var score = new ScoreHud(Content, Wire);
            score.Update(theirs, foe.Id, new SeatNames(1) { [TeamId.Team1, 0] = "Ann" });
            _bars.Apply(scene, _camera, foe.Id, TeamId.Team2, null, score);
            int named = 0;
            for (int i = 0; i < _bars.LevelCount; i++) if (_bars.Words(i).Player.text == "Ann" && _bars.Words(i).Name.text == "Sidony") named++;
            Assert.That(named, Is.EqualTo(2), "both by the same names");
            foreach (UnitId id in new[] { her.Guise, her.BodyAt(1)!.Guise })
            {
                Rect frame = _bars.FrameAt(BarOf(id));
                Assert.That((frame.width, frame.height), Is.EqualTo((UnitBarsView.FrameSize(UnitKind.Claimant).x, UnitBarsView.FrameSize(UnitKind.Claimant).y)));
            }
            Assert.That(_bars.LevelCount, Is.EqualTo(3));
        }

        /// <summary>The first of two keys shows by the player's own bar what it took in hand, until the second.</summary>
        [Test]
        public void What_the_Cook_has_in_hand_stands_by_her_bar()
        {
            MatchConfig config = MatchConfig.Standard(1, 5);
            (config.Team1, config.Team2) = (new[] { "claimant.ursel" }, new[] { "claimant.grael" });
            _session = MatchFactory.Create(Content, config);
            _driver = new BotDriver(_session.World, new IBot[0]);
            _history = new SnapshotHistory();
            _me = _session.Team1[0];
            Play(1);
            PlayerCamera.Look(_camera, _me.Position);
            var snapshot = new Snapshot();
            snapshot.Capture(_session.World, TeamId.Team1, Wire);
            var hud = new OwnHud(Content, Wire);
            hud.Update(snapshot, _me.Id);
            Draw();
            void Apply(int begun)
            {
                hud.Begun = begun;
                _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1, hud);
            }
            Apply(-1);
            Assert.That(_bars.Held.Shown, Is.False);
            for (int key = 0; key < 3; key++)
            {
                Apply(key);
                Assert.That((_bars.Held.Shown, _bars.Held.Root.Picture), Is.EqualTo((true, Picture.Of(_me.Abilities[key].Definition!.Id))));
            }
            Rect bar = _bars.FrameAt(BarOf(_me.Id));
            Vector3 at = _bars.Held.Root.style.translate.value.x.value * Vector3.right;
            Assert.That(at.x + HeldBadge.Side, Is.LessThan(bar.x).And.GreaterThan(bar.x - 20f), "beside it, and over nothing of it");
            Assert.That(() => Apply(2), Is.Not.AllocatingGCMemory());
            Apply(-1);
            Assert.That(_bars.Held.Shown, Is.False);
        }

        [Test]
        public void Every_living_unit_on_screen_has_its_bar_over_its_head()
        {
            var seen = new Dictionary<UnitKind, int>();
            int off = 0, fallen = 0;
            Vec2 camp = _session.World.Camps[0].Position; // no bot of three a side need be there in five minutes
            _session.World.Lanterns.Add(TeamId.Team1, camp, 6f, 5 * 60 * 30);
            for (int second = 0; second < 5 * 60; second += 2)
            {
                if (second % 60 == 30) _session.World.Combat.Deal(null, _session.Team1[1], HollowCrown.Sim.Combat.DamageType.True, 1e7f); // so that some lie
                Play(60);
                Unit eye = _session.Team1[second / 2 % 3];
                PlayerCamera.Look(_camera, second % 20 == 0 ? _session.Team2[0].Position : second % 20 == 10 ? camp : eye.Position);
                Draw();
                int shown = 0;
                for (int i = 0; i < _scene.Count; i++)
                {
                    SceneUnit u = _scene[i];
                    int bar = BarOf(u.Id);
                    if (u.Dead)
                    {
                        fallen++;
                        Assert.That(bar, Is.EqualTo(-1));
                        continue;
                    }
                    if (u.Kind == UnitKind.Device && u.Health >= 1f)
                    {
                        Assert.That(bar, Is.EqualTo(-1), "a candle nobody has struck needs none");
                        continue;
                    }
                    // Unity's own projection, against the view's.
                    Vector3 p = _camera.WorldToViewportPoint(MapSpace.ToWorld(u.Position, UnitBarsView.Height(u, _scene.Looks)));
                    Vector2 size = UnitBarsView.FrameSize(u.Kind);
                    var foot = new Vector2(p.x * 1920f, (1f - p.y) * 1080f);
                    bool on = p.z > 0f && foot.x > -size.x / 2f && foot.x < 1920f + size.x / 2f && foot.y > 0f && foot.y < 1080f + size.y;
                    if (!on)
                    {
                        off++;
                        Assert.That(bar, Is.EqualTo(-1), $"{u.Kind} at {foot}");
                        continue;
                    }
                    shown++;
                    Assert.That(bar, Is.GreaterThanOrEqualTo(0), $"{u.Kind} at {foot}");
                    Rect r = _bars.FrameAt(bar);
                    Assert.That(Vector2.Distance(new Vector2(r.center.x, r.yMax), foot), Is.LessThan(0.5f));
                    Assert.That((r.width, r.height), Is.EqualTo((size.x, size.y)));
                    seen[u.Kind] = seen.TryGetValue(u.Kind, out int n) ? n + 1 : 1;
                }
                Assert.That(_bars.Count, Is.EqualTo(shown), "and no other");
            }
            foreach (UnitKind kind in new[] { UnitKind.Claimant, UnitKind.Levy, UnitKind.Monster, UnitKind.Structure })
                Assert.That(seen.ContainsKey(kind), Is.True, kind.ToString());
            Assert.That((off > 0, fallen > 0), Is.EqualTo((true, true)));
        }

        [Test]
        public void Claimants_lie_on_top_with_their_level_and_the_players_own_topmost()
        {
            int most = 0;
            for (int second = 0; second < 4 * 60; second += 5)
            {
                Play(150);
                PlayerCamera.Look(_camera, _me.Position);
                Draw();
                bool claimants = false;
                int level = 0;
                for (int b = 0; b < _bars.Count; b++)
                {
                    SceneUnit u = _scene[_scene.Find(_bars.UnitAt(b))];
                    if (claimants) Assert.That(u.Kind, Is.EqualTo(UnitKind.Claimant), "nothing over them");
                    if (u.Kind != UnitKind.Claimant) continue;
                    claimants = true;
                    Label label = _bars.Level(level++);
                    Assert.That(label.text, Is.EqualTo(u.Level.ToString()));
                    VisualElement root = _bars.Words(level - 1).Root;
                    Assert.That((root.style.display.value, label.parent), Is.EqualTo((DisplayStyle.Flex, root)));
                    Assert.That((root.style.translate.value.x.value, root.style.translate.value.y.value), Is.EqualTo((_bars.FrameAt(b).x, _bars.FrameAt(b).y)));
                }
                Assert.That(_bars.LevelCount, Is.EqualTo(level));
                for (int rest = level; rest < 10; rest++) Assert.That(_bars.Words(rest).Root.style.display.value, Is.EqualTo(DisplayStyle.None));
                if (!_me.IsDead) Assert.That(_bars.UnitAt(_bars.Count - 1), Is.EqualTo(_me.Id));
                most = Mathf.Max(most, level);
            }
            Assert.That(most, Is.GreaterThan(1));
        }

        [Test]
        public void A_bar_stands_over_what_is_drawn()
        {
            for (int a = 1; a < _scene.Looks.Count; a++)
            {
                UnitLook look = _scene.Looks[a];
                if (look.Kind != UnitKind.Structure)
                    Assert.That(UnitBarsView.Height(new SceneUnit { Kind = look.Kind, Archetype = a, Radius = look.Radius }, _scene.Looks), Is.GreaterThan(look.Kind == UnitKind.Claimant ? UnitViews.ClaimantHeight * look.Size + CrownView.WornTop : look.Height), $"{look.Id}, and the Crown worn fits under it");
            }
            int bulwarks = 0, thrones = 0;
            for (int a = 0; a < _scene.Looks.Count; a++)
            {
                if (_scene.Looks[a].Kind != UnitKind.Structure) continue;
                bool throne = _scene.Looks[a].Id == "throne";
                if (throne) thrones++;
                else bulwarks++;
                Vector3 at = new Vector3(80f, 0f, 55f);
                PlayerCamera.Look(_camera, MapSpace.ToSim(at));
                float radius = _scene.Looks[a].Radius, top = throne ? MapGreybox.ThroneHeight : MapGreybox.BulwarkHeight;
                float bar = UnitBarsView.Height(new SceneUnit { Kind = UnitKind.Structure, Archetype = a, Radius = radius }, _scene.Looks);
                float foot = _camera.WorldToViewportPoint(at + Vector3.up * bar).y;
                Assert.That(foot, Is.GreaterThan(_camera.WorldToViewportPoint(at + Vector3.up * top + Vector3.forward * radius).y), "past the far rim of its top");
            }
            Assert.That((bulwarks, thrones), Is.EqualTo((4, 1)));
        }

        [Test]
        public void A_player_sees_the_own_side_in_the_same_colour_on_either_team()
        {
            GreyboxMaterials whole = GreyboxMaterials.CreateDefault();
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            {
                GreyboxMaterials seen = whole.SeenBy(team);
                Assert.That(seen.ForTeam(team), Is.SameAs(whole.Team1));
                Assert.That(seen.ForTeam(team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1), Is.SameAs(whole.Team2));
                Assert.That(seen.ForTeam(TeamId.Neutral), Is.SameAs(whole.Neutral));
                Assert.That(seen.All, Is.EquivalentTo(whole.All));
                Assert.That((seen.Ground, seen.Wall, seen.Brush, seen.Lane, seen.Objective), Is.EqualTo((whole.Ground, whole.Wall, whole.Brush, whole.Lane, whole.Objective)));
            }
            foreach (Material? m in whole.All) Object.DestroyImmediate(m);
        }

        [Test]
        public void A_frame_allocates_nothing()
        {
            Play(90 * 30);
            PlayerCamera.Look(_camera, _me.Position);
            Draw();
            Draw();
            Assert.That(_bars.Count, Is.GreaterThan(0));
            Assert.That(() => _bars.Apply(_scene, _camera, _me.Id, TeamId.Team1), Is.Not.AllocatingGCMemory());
        }
    }
}
