using HollowCrown.Client;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client
{
    public sealed class HudFitTests
    {
        private const float Panel = 1114f, Map = 372f, Margin = 12f;

        private static HudFit Fit(float wanted, float screen) => HudFit.Of(wanted, screen, Panel, Map, Margin);

        [TestCase(1920f, 0.8f, 0.8f)]
        [TestCase(1920f, 1f, 1f)]
        [TestCase(1920f, 1.2f, 1.2f)]
        [TestCase(2580f, 1.2f, 1.2f)]
        [TestCase(1440f, 1.2f, 0.9448f)]
        [TestCase(1440f, 1f, 0.9448f)]
        [TestCase(1440f, 0.9f, 0.9f)]
        [TestCase(1350f, 1f, 0.8843f)]
        public void It_is_as_large_as_asked_or_as_fits_and_the_panel_never_touches_the_map(float screen, float wanted, float scale)
        {
            HudFit fit = Fit(wanted, screen);
            Assert.That(fit.Scale, Is.EqualTo(scale).Within(0.0001f));
            float left = (screen - Panel * fit.Scale) / 2f + fit.Aside, right = left + Panel * fit.Scale, map = screen - Margin - Map * fit.Scale;
            Assert.That(map - right, Is.GreaterThanOrEqualTo(HudFit.Gap - 0.01f));
            Assert.That(left, Is.GreaterThanOrEqualTo(Margin - 0.01f));
        }

        [Test]
        public void The_panel_leaves_the_middle_only_as_far_as_it_must()
        {
            Assert.That((Fit(0.8f, 1920f).Aside, Fit(1f, 1920f).Aside, Fit(1.2f, 2580f).Aside), Is.EqualTo((0f, 0f, 0f)));
            Assert.That(Fit(1.2f, 1920f).Aside, Is.EqualTo(-178.8f).Within(0.01f));
            Assert.That(Fit(1.1f, 1920f).Aside, Is.EqualTo(-85.9f).Within(0.01f));
        }

        [Test]
        public void What_is_not_laid_out_yet_changes_nothing()
        {
            foreach (float none in new[] { 0f, float.NaN })
                foreach (HudFit fit in new[] { HudFit.Of(1.1f, none, Panel, Map, Margin), HudFit.Of(1.1f, 1000f, none, Map, Margin), HudFit.Of(1.1f, 1000f, Panel, none, Margin) })
                    Assert.That((fit.Scale, fit.Aside), Is.EqualTo((1.1f, 0f)));
        }
    }
}
