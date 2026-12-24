using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace HollowCrown.Tests
{
    /// <summary>The dark over what the team does not see, as the shaders get it.</summary>
    public class DarkWorldTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private MatchSession _match = null!;
        private Unit _me = null!;
        private TeamFog _fog = null!;
        private DarkWorld _dark = null!;
        private readonly Snapshot _snapshot = new Snapshot();
        private WireContent _wire = null!;

        [SetUp]
        public void Begin()
        {
            _match = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _me = _match.Team1[0];
            _wire = new WireContent(Content);
            _fog = new TeamFog(Content.Map, new UnitLooks(Content, _wire));
            _dark = new DarkWorld(Content.Map, _fog);
        }

        [TearDown]
        public void Free() => _dark.Dispose();

        /// <summary>The Claimant stands there and the team has looked.</summary>
        private void Look(Vec2 from)
        {
            _me.Position = from;
            for (int i = 0; i < 6; i++) _match.Match.Step();
            _snapshot.Capture(_match.World, TeamId.Team1, _wire);
            _fog.Update(_snapshot);
        }

        private float At(Vec2 at) => _dark.Cells.GetPixel((int)at.X, (int)at.Y).r;
        private static float Strength => Shader.GetGlobalVector(DarkWorld.PlaceId).z;
        private static readonly Vec2 Middle = new Vec2(110f, 64f), Beside = new Vec2(113.5f, 64.5f);

        [Test]
        public void What_the_team_sees_is_bright_and_the_rest_dark_from_the_first_snapshot_on()
        {
            _dark.Apply(1);
            Assert.That(Strength, Is.Zero, "no night before anything is known");
            Look(Middle);
            _dark.Apply(2);
            Assert.That(Strength, Is.EqualTo(1f));
            Assert.That(Shader.GetGlobalTexture(DarkWorld.CellsId), Is.SameAs(_dark.Cells));
            Vector4 place = Shader.GetGlobalVector(DarkWorld.PlaceId);
            Assert.That(Vector2.Distance(new Vector2(place.x * Content.Map.Width, place.y * Content.Map.Height), Vector2.one), Is.LessThan(1e-5f));
            int bright = 0;
            for (int row = 0; row < _fog.Rows; row++)
                for (int column = 0; column < _fog.Columns; column++)
                {
                    float drawn = _dark.Cells.GetPixel(column, row).r;
                    var at = new Vec2(column + 0.5f, row + 0.5f);
                    if (_fog.Sees(column, row)) Assert.That(drawn, Is.EqualTo(1f), $"{at}");
                    else if (Content.Map.IsWalkable(at)) Assert.That(drawn, Is.Zero, $"{at}");
                    if (drawn > 0f) bright++;
                }
            Assert.That(bright, Is.InRange(500, _fog.Rows * _fog.Columns / 3));
        }

        [Test]
        public void Light_goes_and_comes_in_a_quarter_of_a_second_however_long_the_frames()
        {
            Look(Middle);
            _dark.Apply(5);
            Assert.That(At(Beside), Is.EqualTo(1f));
            Look(new Vec2(5f, 64f));
            _dark.Apply(5);
            Assert.That(At(Beside), Is.EqualTo(1f), "no time has gone by");
            _dark.Apply(5 + DarkWorld.EaseSeconds / 2);
            Assert.That(At(Beside), Is.EqualTo(0.5f).Within(0.02f));
            _dark.Apply(5 + DarkWorld.EaseSeconds);
            Assert.That(At(Beside), Is.Zero);
            Look(Middle);
            _dark.Apply(9);
            Assert.That(At(Beside), Is.EqualTo(1f), "after a long frame at once");
        }

        [Test]
        public void A_wall_is_lit_a_little_way_in_from_the_ground_beside_it()
        {
            Look(new Vec2(110f, 60f)); // the wall to the south begins at 58.5
            _dark.Apply(1);
            Assert.That(Content.Map.IsWalkable(new Vec2(120.5f, 57.5f)), Is.False);
            Assert.That((At(new Vec2(120.5f, 57.5f)), At(new Vec2(120.5f, 56.5f))), Is.EqualTo((1f, 1f)));
            Assert.That(At(new Vec2(120.5f, 54.5f)), Is.Zero, "not through it");
        }

        [Test]
        public void The_next_match_begins_without_a_night_and_drawing_it_leaves_nothing_behind()
        {
            Look(Middle);
            _dark.Apply(1);
            Look(new Vec2(5f, 64f));
            _dark.Apply(1.05);
            _dark.Apply(1.08);
            Assert.That(() => { _dark.Apply(1.1); }, Is.Not.AllocatingGCMemory());
            Assert.That(At(Beside), Is.InRange(0.3f, 0.9f), "it was on its way");
            _dark.Dispose();
            Assert.That(Strength, Is.Zero);
        }
    }
}
