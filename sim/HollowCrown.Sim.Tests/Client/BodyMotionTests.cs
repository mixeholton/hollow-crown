using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Bodies without a model: legs that keep to the ground, a blow on time, and the bits the shader reads.</summary>
public class BodyMotionTests
{
    private const double Frame = 1.0 / 60;

    private static SceneUnit At(float x, float radius = 0.45f) => new() { Position = new Vec2(x, 10f), Radius = radius };

    private static SceneUnit Striking(float age, float windup, ActKind act = ActKind.Attack) => new() { Radius = 0.45f, Act = act, ActAge = age, ActWindup = windup };

    private static BodyMotion Walk(float speed, int frames, double frame = Frame, float radius = 0.45f)
    {
        var motion = new BodyMotion();
        for (int i = 0; i <= frames; i++) motion.Update(At((float)(speed * i * frame), radius), 5.0 + i * frame);
        return motion;
    }

    private static float Struck(SceneUnit u)
    {
        var motion = new BodyMotion();
        motion.Update(u, 1.0);
        return motion.Strike;
    }

    [Test]
    public void The_legs_go_round_with_the_ground_covered_whatever_the_frame_rate()
    {
        float stride = BodyMotion.Stride(0.45f);
        Assert.That(stride, Is.InRange(1f, 2f), "two steps of a small person");
        Assert.That(BodyMotion.Stride(1.6f), Is.GreaterThan(2f * stride), "a giant's are longer");
        foreach (double frame in new[] { 1.0 / 30, 1.0 / 60, 1.0 / 144 })
        {
            float metres = 1.75f * stride;
            BodyMotion motion = Walk(3f, (int)Math.Round(metres / 3.0 / frame), frame);
            Assert.That(motion.Phase, Is.EqualTo(0.75f).Within(0.05f), $"{1 / frame:0} frames a second");
            Assert.That(motion.Swing, Is.EqualTo(1f));
        }
    }

    [Test]
    public void The_swing_grows_with_the_speed_and_dies_away_when_it_stops()
    {
        Assert.That(Walk(0f, 60).Swing, Is.Zero);
        Assert.That(Walk(BodyMotion.FullSwingSpeed * 0.5f, 60).Swing, Is.EqualTo(0.5f).Within(0.01f));
        Assert.That(Walk(1f, 1).Swing, Is.EqualTo((float)(Frame / BodyMotion.SwingSeconds)).Within(1e-3f), "not all at once");

        BodyMotion motion = Walk(3f, 60);
        float phase = motion.Phase, x = 3f;
        var swings = new List<float>();
        for (int i = 1; i <= 12; i++)
        {
            motion.Update(At(x), 6.0 + i * Frame);
            swings.Add(motion.Swing);
        }
        Assert.That(swings, Is.Ordered.Descending);
        Assert.That(swings[0], Is.InRange(0.8f, 0.95f));
        Assert.That(swings[^1], Is.Zero);
        Assert.That(motion.Phase, Is.EqualTo(phase), "and no foot moves on");
    }

    [Test]
    public void Nobody_walks_who_is_thrown_or_jumps_and_the_same_frame_twice_is_one()
    {
        BodyMotion motion = Walk(3f, 60);
        float phase = motion.Phase;
        SceneUnit jumped = At(80f), thrown = At(84f), on = At(84f + 3f * (float)Frame);
        jumped.Snapped = true;
        thrown.Stunned = true;
        motion.Update(jumped, 6.0 + Frame);
        motion.Update(thrown, 6.0 + 2 * Frame);
        Assert.That(motion.Phase, Is.EqualTo(phase));
        Assert.That(motion.Swing, Is.LessThan(1f));
        motion.Update(on, 6.0 + 3 * Frame);
        Assert.That(motion.Phase, Is.EqualTo((phase + 3f * (float)Frame / BodyMotion.Stride(0.45f)) % 1f).Within(1e-3f), "and walks on from where it landed");
        float swing = motion.Swing;
        phase = motion.Phase;
        motion.Update(on, 6.0 + 3 * Frame);
        Assert.That((motion.Phase, motion.Swing), Is.EqualTo((phase, swing)));
        Assert.That(float.IsFinite(motion.Swing), Is.True);
    }

    [Test]
    public void Another_unit_begins_standing_and_not_with_a_leap_from_where_the_last_one_was()
    {
        BodyMotion motion = Walk(3f, 60);
        motion.Update(Striking(0.2f, 0.2f), 6.5);
        motion.Reset();
        Assert.That((motion.Phase, motion.Swing, motion.Strike), Is.EqualTo((0f, 0f, 0f)));
        motion.Update(At(120f), 7.0);
        Assert.That((motion.Phase, motion.Swing), Is.EqualTo((0f, 0f)));
    }

    [Test]
    public void A_blow_draws_back_and_lands_exactly_when_the_wind_up_ends()
    {
        foreach (float windup in new[] { 0.2f, 0.45f, 1.1f })
        {
            Assert.That(Struck(Striking(0f, windup)), Is.Zero);
            Assert.That(Struck(Striking(windup * BodyMotion.DrawShare, windup)), Is.EqualTo(-1f).Within(1e-3f), "all the way back");
            Assert.That(Struck(Striking(windup * 0.99f, windup)), Is.InRange(0.95f, 1f));
            Assert.That(Struck(Striking(windup, windup)), Is.EqualTo(1f));
            Assert.That(Struck(Striking(windup + BodyMotion.RecoverSeconds * 0.5f, windup)), Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(Struck(Striking(windup + 5f, windup)), Is.Zero, "an old one is over");
            float last = 0f;
            for (float age = 0f; age < windup + 0.4f; age += 1f / 240)
            {
                float now = Struck(Striking(age, windup));
                Assert.That(Math.Abs(now - last), Is.LessThan(0.2f), $"no jump at {age}");
                last = now;
            }
        }
    }

    [Test]
    public void What_comes_at_once_strikes_at_once_and_a_channel_or_a_stun_does_not()
    {
        Assert.That(Struck(Striking(0f, 0f, ActKind.Cast)), Is.EqualTo(1f));
        Assert.That(Struck(Striking(0.1f, 0.2f, ActKind.Cast)), Is.LessThan(0f));
        foreach (ActKind act in new[] { ActKind.None, ActKind.Recall, ActKind.Claim }) Assert.That(Struck(Striking(0f, 0f, act)), Is.Zero, $"{act}");
        SceneUnit stunned = Striking(0.2f, 0.2f);
        stunned.Stunned = true;
        Assert.That(Struck(stunned), Is.Zero);
    }

    /// <summary>As the shader reads it.</summary>
    private static (float Phase, float Swing, float Strike, float Flash, bool Pale) Read(uint bits) =>
        ((bits & 255) / 256f, ((bits >> 8) & 255) / 255f, ((int)(bits << 8) >> 24) / 127f, ((bits >> 24) & 31) / 31f, (bits >> 29 & 1) != 0);

    [Test]
    public void The_bits_say_all_of_it_and_none_means_as_painted()
    {
        Assert.That(new BodyMotion().Pack(0f, false), Is.Zero);
        var random = new Pcg32(7, 1);
        var motion = new BodyMotion();
        float x = 0f;
        for (int i = 0; i < 3000; i++)
        {
            x += random.NextFloat() * 0.08f;
            SceneUnit u = Striking(random.NextFloat() * 0.8f, 0.4f, random.NextFloat() < 0.8f ? ActKind.Attack : ActKind.None);
            u.Position = new Vec2(x, 0f);
            motion.Update(u, i * Frame);
            float flash = random.NextFloat() * 1.5f - 0.2f;
            bool pale = random.NextFloat() < 0.5f;
            var read = Read(motion.Pack(flash, pale));
            Assert.That(read.Phase, Is.EqualTo(motion.Phase).Within(1 / 255f));
            Assert.That(read.Swing, Is.EqualTo(motion.Swing).Within(1 / 500f));
            Assert.That(read.Strike, Is.EqualTo(motion.Strike).Within(1 / 250f));
            Assert.That(read.Flash, Is.EqualTo(Math.Clamp(flash, 0f, 1f)).Within(1 / 60f));
            Assert.That(read.Pale, Is.EqualTo(pale));
        }
    }

    [Test]
    public void It_allocates_nothing()
    {
        var motion = new BodyMotion();
        uint sum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            motion.Update(At(i * 0.05f), i * Frame);
            sum += motion.Pack(0.5f, false);
        }
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(500), $"{sum}");
    }
}
