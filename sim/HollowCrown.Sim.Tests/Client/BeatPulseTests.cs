using HollowCrown.Client;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The beat as the player of Florian sees and hears it.</summary>
public class BeatPulseTests
{
    private static readonly Measure Measure = new Measure(45, 6, 3, 0.25f, null!, null!);

    [Test]
    public void It_runs_from_beat_to_beat_and_says_when_a_key_would_be_in_step()
    {
        var beat = new BeatPulse();
        Assert.That(beat.IsShown, Is.False);
        foreach ((double tick, float share, bool on) in new[] { (90.0, 0f, true), (96.0, 6 / 45f, true), (96.9, 6.9f / 45f, false), (112.5, 0.5f, false), (128.4, 38.4f / 45f, true), (134.7, 44.7f / 45f, true) })
        {
            beat.Update(Measure, false, tick, (long)System.Math.Ceiling(tick));
            Assert.That((beat.IsShown, beat.IsOn, beat.HasMusic), Is.EqualTo((true, on, false)), $"{tick}");
            Assert.That(beat.Share, Is.EqualTo(share).Within(1e-4f));
        }
        beat.Update(Measure, true, 157.0, 157);
        Assert.That((beat.IsOn, beat.HasMusic), Is.EqualTo((true, true)));
        beat.Update(null, true, 158.0, 158);
        Assert.That((beat.IsShown, beat.IsOn, beat.HasMusic), Is.EqualTo((false, false, false)));
    }

    [Test]
    public void Each_beat_falls_once_though_the_clock_wavers_and_none_that_were_missed()
    {
        var beat = new BeatPulse();
        int Fallen(double tick)
        {
            beat.Update(Measure, false, tick, (long)tick);
            return beat.Fallen;
        }
        Assert.That((Fallen(80), Fallen(89.9), Fallen(90.1), Fallen(89.8), Fallen(90.2), Fallen(134), Fallen(135)), Is.EqualTo((0, 0, 1, 1, 1, 1, 2)));
        Assert.That((Fallen(500), Fallen(530), Fallen(541)), Is.EqualTo((2, 2, 3)), "a hitch is not made up for");
        beat.Update(null, false, 542, 542);
        Assert.That((Fallen(585), Fallen(631)), Is.EqualTo((3, 4)), "somebody else in between");
    }
}
