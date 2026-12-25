using System.IO;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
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
    /// <summary>The events' strip and the announcements on screen. What they say is <see cref="EventsHud"/>'s, tested with the sim.</summary>
    public class EventsViewTests
    {
        /// <summary>As the game's, with the Hound at 3 s, the Gaoler at 6 s and the Crown at 9 s.</summary>
        private static GameContent Soon()
        {
            return GameContent.Load(relative =>
            {
                string text = File.ReadAllText(Path.Combine(ContentSource.Folder, relative));
                if (relative == "objectives/crown.json") return text.Replace("\"spawnSeconds\": 1200", "\"spawnSeconds\": 9");
                return relative != "monsters/camps.json" ? text : text.Replace("\"firstSpawn\": 600", "\"firstSpawn\": 6").Replace("\"firstSpawn\": 300", "\"firstSpawn\": 3");
            });
        }

        private sealed class Rig : System.IDisposable
        {
            public readonly MatchSession Session;
            public readonly OwnHudView Hud;
            public readonly ScoreView Score;
            public readonly EventsView View;
            public readonly EventsHud Events;
            private readonly WireContent _wire;
            private readonly Snapshot _snapshot = new Snapshot();
            private readonly ClientMatchView _match;
            private readonly OwnHud _own;
            private readonly ScoreHud _score;
            private readonly InputActionMap _keys = ControlBindings.CreateDefault();
            private readonly UIDocument _document = OwnHudView.CreateDocument(null);
            private readonly PanelSettings _settings;
            private readonly RenderTexture _target;

            public Rig(int width = 1920, int height = 1080)
            {
                GameContent content = Soon();
                Session = MatchFactory.Create(content, MatchConfig.Standard(5, 3));
                _wire = new WireContent(content);
                _match = new ClientMatchView(content, _wire, TeamId.Team1);
                _own = new OwnHud(content, _wire);
                _score = new ScoreHud(content, _wire);
                Events = new EventsHud(content, _wire);
                _settings = Object.Instantiate(_document.panelSettings);
                _document.panelSettings = _settings;
                _target = new RenderTexture(width, height, 0);
                _settings.targetTexture = _target;
                Hud = new OwnHudView(_document.rootVisualElement, _keys);
                Score = new ScoreView(Hud.Screen);
                View = new EventsView(Hud.Screen);
                Make(GreatMonster.Hound, 0);
                Make(GreatMonster.Gaoler, 1);
                Run(0f);
            }

            /// <summary>Takes the one in that pit, or the next, for one of this kind.</summary>
            public void Make(GreatMonster which, int kind)
            {
                CampState pit = Session.World.Camps.Find(c => c.Great == which);
                typeof(CampState).GetProperty(nameof(CampState.Kind))!.SetValue(pit, kind);
            }

            public void Run(float seconds)
            {
                for (long until = Session.World.Tick + 1 + (long)(seconds * 30f); Session.World.Tick < until;)
                {
                    Session.Match.Step();
                    _snapshot.Capture(Session.World, TeamId.Team1, _wire);
                    _match.Update(_snapshot);
                    Events.Update(_match);
                }
                _own.Update(_snapshot, Session.Team1[0].Id);
                _score.Update(_snapshot, Session.Team1[0].Id);
                Hud.Apply(_own);
                Score.Apply(_score);
                View.Apply(Events, Score.Shown);
                RuntimePanels.Layout();
            }

            public void Kill(GreatMonster which, Unit by)
            {
                CampState pit = Session.World.Camps.Find(c => c.Great == which);
                Assert.That(Session.World.Units.TryGet(pit.Members[0], out Unit? monster), Is.True);
                Session.World.Combat.Deal(by, monster!, DamageType.True, 1e7f);
            }

            public void Dispose()
            {
                Object.DestroyImmediate(_document.gameObject);
                Object.DestroyImmediate(_settings);
                _target.Release();
                Object.DestroyImmediate(_target);
                _keys.Dispose();
            }
        }

        private static bool Up(VisualElement element) => element.resolvedStyle.display == DisplayStyle.Flex;

        [Test]
        public void The_strip_counts_down_and_says_what_is_here_and_who_has_what()
        {
            using var rig = new Rig();
            Assert.That((rig.View.Cell(0).Name.text, rig.View.Cell(0).Time.text), Is.EqualTo(("Gaoler of Lashes", "0:06")));
            Assert.That((rig.View.Cell(1).Name.text, rig.View.Cell(1).Time.text), Is.EqualTo(("Ember Hound", "0:03")));
            Assert.That((rig.View.Cell(2).Name.text, rig.View.Cell(2).Time.text), Is.EqualTo(("Crown", "0:09")));
            Assert.That((Up(rig.View.Cell(1).Own), Up(rig.View.Cell(1).Enemy), rig.View.Speaks), Is.EqualTo((false, false, false)));
            rig.Run(3f);
            Assert.That((rig.View.Cell(1).Time.text, rig.View.Cell(1).Time.resolvedStyle.color), Is.EqualTo(("here", PalaceProps.Candlelight)));
            Assert.That((rig.View.Title.text, Up(rig.View.Said)), Is.EqualTo(("The Ember Hound is awake", true)));
            rig.Run(6f);
            Assert.That((rig.View.Cell(2).Time.text, rig.View.Cell(2).Time.resolvedStyle.color), Is.EqualTo(("here", OwnHudView.Gold)));
            rig.Run(12f); // everything said
            Assert.That((rig.View.Speaks, Up(rig.View.Said)), Is.EqualTo((false, false)));

            rig.Kill(GreatMonster.Hound, rig.Session.Team1[0]);
            rig.Kill(GreatMonster.Gaoler, rig.Session.Team2[0]);
            rig.Run(0f);
            Assert.That((rig.View.Cell(1).Own.text, Up(rig.View.Cell(1).Own), Up(rig.View.Cell(1).Enemy)), Is.EqualTo(("×1", true, false)));
            Assert.That((rig.View.Cell(0).Enemy.text, Up(rig.View.Cell(0).Own), Up(rig.View.Cell(0).Enemy)), Is.EqualTo(("3:00", false, true)));
            Assert.That((rig.View.Title.text, rig.View.Title.resolvedStyle.color), Is.EqualTo(("The enemy has killed the Gaoler of Lashes", (Color)UnitBarsView.EnemyColour)));
        }

        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void It_all_stands_clear_of_the_clock_the_feed_and_the_board(int width, int height)
        {
            using var rig = new Rig(width, height);
            rig.Session.World.Combat.Deal(rig.Session.Team2[0], rig.Session.Team1[1], DamageType.True, 1e6f); // a line in the feed
            rig.Run(10f);
            Rect whole = rig.Hud.Screen.worldBound;
            string longest = "";
            for (int s = 0; s < 14; s++) // the Hound, the Gaoler and the Crown, which has the most to say
            {
                if (rig.View.Speaks)
                {
                    Rect said = rig.View.Said.worldBound, strip = rig.View.Strip.worldBound;
                    if (rig.View.Detail.text.Length > longest.Length) longest = rig.View.Detail.text;
                    Assert.That(said.center.x, Is.EqualTo(whole.center.x).Within(1f));
                    Assert.That(said.yMin, Is.GreaterThanOrEqualTo(strip.yMax), "under the strip");
                    Assert.That(said.yMax, Is.LessThan(200f), "over the fight, not in it");
                    Assert.That(said.Overlaps(rig.Score.FeedList.worldBound), Is.False, "beside the feed");
                    foreach (Label label in new[] { rig.View.Title, rig.View.Detail })
                        Assert.That(said.xMin <= label.worldBound.xMin && said.xMax >= label.worldBound.xMax && said.yMax >= label.worldBound.yMax, Is.True, label.text);
                    float needs = rig.View.Title.MeasureTextSize(rig.View.Title.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                    Assert.That(rig.View.Title.contentRect.width, Is.GreaterThanOrEqualTo(needs - 1f), rig.View.Title.text);
                }
                Rect events = rig.View.Strip.worldBound;
                Assert.That(events.yMin, Is.GreaterThanOrEqualTo(rig.Hud.Clock.worldBound.yMax), "under the clock");
                Assert.That(events.yMin, Is.GreaterThanOrEqualTo(rig.Score.OwnTally.worldBound.yMax), "and the tallies");
                Assert.That(events.Overlaps(rig.Score.FeedList.worldBound), Is.False);
                rig.Run(1f);
            }
            Assert.That(longest, Does.StartWith("Stand on it for"));
            rig.Score.Show(true);
            rig.Run(0f);
            Assert.That(rig.View.Strip.worldBound.yMax, Is.LessThan(rig.Score.Board.worldBound.yMin));
            rig.Kill(GreatMonster.Hound, rig.Session.Team1[0]);
            rig.Run(0f);
            Assert.That(Up(rig.View.Said), Is.False, "the board is read in peace");
            rig.Score.Show(false);
            rig.Run(0f);
            Assert.That(rig.View.Title.text, Is.EqualTo("The Ember Hound follows your team"));
        }

        [Test]
        public void A_frame_without_a_change_allocates_nothing()
        {
            using var rig = new Rig();
            rig.Run(3f);
            Assert.That(() =>
            {
                for (int i = 0; i < 100; i++) rig.View.Apply(rig.Events);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
