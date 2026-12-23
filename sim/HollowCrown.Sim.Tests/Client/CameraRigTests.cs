using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Tests.Setup;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 camera: the ground point the player looks at.</summary>
public class CameraRigTests
{
    private const float Frame = 1f / 60;
    private const float Walk = 3.5f;
    private static readonly Vec2 Start = new Vec2(40f, 50f), East = new Vec2(1f, 0f);

    private static CameraRig Rig(bool locked = true)
    {
        var rig = new CameraRig(Vec2.Zero, new Vec2(160f, 110f)) { Locked = locked };
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        return rig;
    }

    [Test]
    public void It_starts_on_the_own_Claimant_locked_or_not_and_before_it_nowhere()
    {
        foreach (bool locked in new[] { true, false })
        {
            var rig = new CameraRig(Vec2.Zero, new Vec2(160f, 110f));
            Assert.That(rig.Locked, Is.False, "free, unless the player locks it: the first playtest");
            rig.Locked = locked;
            rig.Frame(Frame, East, true, null, false);
            Assert.That(rig.IsPlaced, Is.False);
            rig.Frame(Frame, Vec2.Zero, false, Start, true);
            Assert.That(rig.IsPlaced, Is.True);
            Assert.That(rig.Cut, Is.True);
            Assert.That(rig.Focus, Is.EqualTo(Start));
            rig.Frame(Frame, Vec2.Zero, false, Start, true);
            Assert.That(rig.Cut, Is.False);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_look_holds_against_everything_and_after_it_a_locked_camera_goes_back(bool locked)
    {
        CameraRig rig = Rig(locked);
        Vec2 far = new Vec2(120f, 20f);
        for (int f = 0; f < 10; f++) rig.Frame(Frame, East, false, Start, true); // panning, if it is free
        for (int f = 0; f < 5; f++)
        {
            rig.Look(far);
            rig.Frame(f == 4 ? 0f : Frame, East, true, Start, true);
            Assert.That((rig.Focus, rig.Cut), Is.EqualTo((far, true)), "against pan, lock and centre, in a frame of no time too");
        }
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        Assert.That(rig.Focus, Is.EqualTo(locked ? Start : far), "no coasting on from the pan before it");
        rig.Look(new Vec2(-5f, 200f));
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        Assert.That(rig.Focus, Is.EqualTo(new Vec2(0f, 110f)), "kept to the map");
        rig.Look(new Vec2(float.NaN, 1f));
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        Assert.That(rig.Focus, Is.EqualTo(locked ? Start : new Vec2(0f, 110f)), "nowhere is no look");
    }

    [Test]
    public void A_look_near_the_own_Claimant_glides_back()
    {
        CameraRig rig = Rig();
        rig.Frame(Frame, Vec2.Zero, false, Start, true); // following
        rig.Look(Start + new Vec2(8f, 0f));
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        float last = rig.Focus.X;
        for (int f = 0; f < 60; f++)
        {
            rig.Frame(Frame, Vec2.Zero, false, Start, true);
            if (f == 0) Assert.That(rig.Focus.X - Start.X, Is.EqualTo(8f * MathF.Exp(-Frame / CameraRig.FollowSeconds)).Within(1e-3f), "as behind one who stood still, not one who ran 8 m");
            Assert.That(rig.Cut, Is.False);
            Assert.That(last - rig.Focus.X, Is.InRange(0f, 1.5f));
            last = rig.Focus.X;
        }
        Assert.That(Vec2.Distance(rig.Focus, Start), Is.LessThan(0.01f));
    }

    [Test]
    public void The_pan_starts_and_stops_softly_and_runs_at_its_speed()
    {
        CameraRig rig = Rig(false);
        float last = rig.Focus.X, before = 0f;
        for (int f = 0; f < 60; f++)
        {
            rig.Frame(Frame, East, false, Start, true);
            float step = rig.Focus.X - last;
            Assert.That(step, Is.GreaterThanOrEqualTo(before - 1e-4f), $"frame {f} never slower than the last");
            if (f == 0) Assert.That(step, Is.LessThan(0.2f * CameraRig.PanMetresPerSecond * Frame), "no jolt");
            if (f == 11) Assert.That(step, Is.GreaterThan(0.9f * CameraRig.PanMetresPerSecond * Frame), "at speed in a fifth of a second");
            before = step;
            last = rig.Focus.X;
        }
        Assert.That(before, Is.EqualTo(CameraRig.PanMetresPerSecond * Frame).Within(1e-3f));
        Assert.That(rig.Focus.Y, Is.EqualTo(Start.Y));
        for (int f = 0; f < 60; f++) rig.Frame(Frame, Vec2.Zero, false, Start, true);
        Assert.That(rig.Focus.X - last, Is.EqualTo(CameraRig.PanMetresPerSecond * CameraRig.PanSeconds).Within(0.05f), "coasts out two metres");
        last = rig.Focus.X;
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        Assert.That(rig.Focus.X, Is.EqualTo(last).Within(1e-4f));
    }

    /// <summary>The same places whatever the frame rate: a second of panning, coasting and following at 30 to 240 fps.</summary>
    [TestCase(30)]
    [TestCase(144)]
    [TestCase(240)]
    public void The_frame_rate_changes_nothing(int fps)
    {
        Vec2 Play(int rate, bool locked)
        {
            CameraRig rig = Rig(locked);
            for (int f = 1; f <= rate; f++)
            {
                Vec2 target = Start + new Vec2(0f, Walk * f / rate);
                rig.Frame(1f / rate, f <= rate / 2 ? new Vec2(0.6f, 0.8f) : Vec2.Zero, false, target, true);
            }
            return rig.Focus;
        }
        Assert.That(Vec2.Distance(Play(fps, false), Play(60, false)), Is.LessThan(0.01f));
        Assert.That(Vec2.Distance(Play(fps, true), Play(60, true)), Is.LessThan(0.01f));
    }

    [Test]
    public void Locked_it_follows_a_walk_without_a_shudder_even_when_frames_are_uneven()
    {
        CameraRig rig = Rig();
        var random = new Random(3);
        Vec2 target = Start;
        for (int f = 0; f < 600; f++)
        {
            float seconds = 0.004f + 0.03f * (float)random.NextDouble();
            target += new Vec2(Walk * seconds, 0f);
            rig.Frame(seconds, East * -1f, false, target, true); // the pointer at an edge pans nothing
            if (f > 60) Assert.That(target.X - rig.Focus.X, Is.EqualTo(Walk * CameraRig.FollowSeconds).Within(0.002f), "it stands still on the screen");
        }
        for (int f = 0; f < 90; f++) rig.Frame(Frame, Vec2.Zero, false, target, true);
        Assert.That(Vec2.Distance(rig.Focus, target), Is.LessThan(0.001f), "and is centred when it stops");
    }

    [Test]
    public void Centre_held_follows_and_let_go_stays()
    {
        CameraRig rig = Rig(false);
        for (int f = 0; f < 15; f++) rig.Frame(Frame, East, false, Start, true);
        float away = rig.Focus.X - Start.X;
        Assert.That(away, Is.InRange(4f, CameraRig.CutMetres));
        rig.Frame(Frame, East, true, Start, true);
        Assert.That(rig.Cut, Is.False);
        Assert.That(rig.Focus.X - Start.X, Is.InRange(0.5f * away, away), "a glide from near by");
        for (int f = 0; f < 60; f++) rig.Frame(Frame, East, true, Start, true);
        Assert.That(Vec2.Distance(rig.Focus, Start), Is.LessThan(0.02f));
        Vec2 left = rig.Focus;
        for (int f = 0; f < 30; f++) rig.Frame(Frame, Vec2.Zero, false, Start + new Vec2(0f, 0.1f * f), true);
        Assert.That(rig.Focus, Is.EqualTo(left), "no speed kept from before, and no following");
        rig.Frame(Frame, Vec2.Zero, true, Start + new Vec2(0f, 4f), true);
        Assert.That(rig.Focus.Y - Start.Y, Is.EqualTo(4f * (1f - MathF.Exp(-Frame / CameraRig.FollowSeconds))).Within(0.01f), "held again: from here, whatever it did meanwhile");
    }

    [Test]
    public void From_far_away_it_cuts_instead_of_racing_over_the_map()
    {
        CameraRig rig = Rig();
        Vec2 fountain = new Vec2(4f, 55f);
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        rig.Frame(Frame, Vec2.Zero, false, fountain, true);
        Assert.That(rig.Focus, Is.EqualTo(fountain), "a recall");
        Assert.That(rig.Cut, Is.True);
        rig.Frame(Frame, Vec2.Zero, false, fountain, true);
        Assert.That(rig.Focus, Is.EqualTo(fountain));
        Assert.That(rig.Cut, Is.False);
        rig.Frame(Frame, Vec2.Zero, false, fountain + new Vec2(CameraRig.CutMetres - 1f, 0f), true);
        Assert.That(rig.Cut, Is.False, "a dash is glided after");
        rig.Frame(Frame, Vec2.Zero, false, new Vec2(150f, 112f), true);
        Assert.That(rig.Cut, Is.True);
        Assert.That(rig.Focus, Is.EqualTo(new Vec2(150f, 110f)), "no farther than the map");
    }

    [Test]
    public void While_its_Claimant_is_dead_a_locked_camera_pans_and_the_respawn_brings_it_back()
    {
        CameraRig rig = Rig();
        for (int f = 0; f < 60; f++) rig.Frame(Frame, East, false, Start, false);
        Assert.That(rig.Focus.X, Is.GreaterThan(Start.X + 25f));
        for (int f = 0; f < 3; f++) rig.Frame(Frame, Vec2.Zero, true, Start, false);
        Assert.That(rig.Focus, Is.EqualTo(Start), "centre shows where it fell");
        Vec2 fountain = new Vec2(4f, 55f);
        rig.Frame(Frame, Vec2.Zero, false, fountain, true);
        Assert.That(rig.Focus, Is.EqualTo(fountain));
    }

    [Test]
    public void A_free_camera_goes_along_when_its_Claimant_is_suddenly_elsewhere()
    {
        CameraRig rig = Rig(false);
        for (int f = 0; f < 60; f++) rig.Frame(Frame, East, false, Start, true); // looking at another lane
        Vec2 looked = rig.Focus, fountain = new Vec2(4f, 55f);
        rig.Frame(Frame, East, false, Start + new Vec2(CameraRig.CutMetres - 1f, 0f), true);
        Assert.That((rig.Cut, rig.Focus.X > looked.X), Is.EqualTo((false, true)), "a dash is not worth it");
        rig.Frame(Frame, East, false, fountain, true);
        Assert.That((rig.Focus, rig.Cut), Is.EqualTo((fountain, true)), "a recall");
        rig.Frame(Frame, Vec2.Zero, false, fountain, true);
        Assert.That((rig.Focus, rig.Cut), Is.EqualTo((fountain, false)), "once, and no speed from the pan before");

        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        rig.Look(new Vec2(120f, 20f));
        rig.Frame(Frame, Vec2.Zero, false, Start, false);
        rig.Frame(Frame, Vec2.Zero, false, null, false);
        rig.Frame(Frame, Vec2.Zero, false, fountain, false);
        Assert.That(rig.Focus, Is.EqualTo(new Vec2(120f, 20f)), "the dead are left where they are");
        rig.Frame(Frame, Vec2.Zero, false, Start, false);
        rig.Frame(Frame, Vec2.Zero, false, fountain, true);
        Assert.That(rig.Focus, Is.EqualTo(fountain), "back from the dead");
        rig.Frame(Frame, Vec2.Zero, false, null, false);
        rig.Frame(Frame, Vec2.Zero, false, Start, true);
        Assert.That(rig.Focus, Is.EqualTo(Start), "not drawn for a frame in between");
    }

    [Test]
    public void Without_its_Claimant_it_stays_and_pans()
    {
        CameraRig rig = Rig();
        rig.Frame(Frame, Vec2.Zero, true, null, false);
        Assert.That(rig.Focus, Is.EqualTo(Start));
        rig.Frame(Frame, East, true, null, false);
        Assert.That(rig.Focus.X, Is.GreaterThan(Start.X));
    }

    [Test]
    public void It_stops_at_the_maps_edge_and_leaves_it_at_once()
    {
        CameraRig rig = Rig(false);
        var up = new Vec2(0.6f, 0.8f);
        for (int f = 0; f < 600; f++) rig.Frame(Frame, up, false, Start, true);
        Assert.That(rig.Focus, Is.EqualTo(new Vec2(160f, 110f)));
        rig.Frame(Frame, new Vec2(-0.6f, -0.8f), false, Start, true);
        Assert.That(rig.Focus.X, Is.LessThan(160f), "no speed stored against the edge");
        Assert.That(rig.Focus.Y, Is.LessThan(110f));
        for (int f = 0; f < 600; f++) rig.Frame(Frame, up * -1f, false, Start, true);
        Assert.That(rig.Focus, Is.EqualTo(Vec2.Zero));
        rig.Locked = true;
        for (int f = 0; f < 600; f++) rig.Frame(Frame, Vec2.Zero, false, new Vec2(-3f, 5f), true);
        Assert.That(rig.Focus.X, Is.Zero, "a follow too");
    }

    [Test]
    public void A_long_frame_never_throws_it()
    {
        CameraRig rig = Rig(false);
        for (int f = 0; f < 60; f++) rig.Frame(Frame, East, false, Start, true);
        float from = rig.Focus.X;
        rig.Frame(2f, East, false, Start, true);
        Assert.That(rig.Focus.X - from, Is.EqualTo(CameraRig.PanMetresPerSecond * CameraRig.MaxFrameSeconds).Within(0.01f));
        rig.Locked = true;
        for (int f = 0; f < 60; f++) rig.Frame(Frame, Vec2.Zero, false, rig.Focus, true);
        Vec2 at = rig.Focus;
        rig.Frame(0f, East, false, at + East, true);
        Assert.That(rig.Focus, Is.EqualTo(at), "no time, no move");
        rig.Frame(-1f, East, false, at + East, true);
        Assert.That(rig.Focus, Is.EqualTo(at));
    }

    [Test]
    public void The_content_maps_bounds()
    {
        CameraRig rig = CameraRig.For(MatchFactoryTests.Content().Map);
        Assert.That(rig.Min, Is.EqualTo(Vec2.Zero));
        Assert.That(rig.Max, Is.EqualTo(new Vec2(160f, 110f)));
    }

    // ---------------------------------------------------------------- the screen's edges (y up, as Unity's)

    [TestCase(960f, 540f, 0f, 0f)]
    [TestCase(0f, 540f, -1f, 0f)]
    [TestCase(10f, 540f, -1f, 0f)]
    [TestCase(11f, 540f, 0f, 0f)]
    [TestCase(1919f, 540f, 1f, 0f)]
    [TestCase(1908f, 540f, 0f, 0f)]
    [TestCase(1909f, 540f, 1f, 0f)] // eleven pixels at each edge
    [TestCase(960f, 0f, 0f, -1f)]
    [TestCase(960f, 1079f, 0f, 1f)]
    [TestCase(960f, 1068f, 0f, 0f)]
    [TestCase(960f, 1069f, 0f, 1f)]
    [TestCase(1920f, 1080f, 0.70710677f, 0.70710677f)] // the very corner: as fast as an edge, not faster
    [TestCase(-1f, 540f, 0f, 0f)] // off the window: on another screen
    [TestCase(1921f, 540f, 0f, 0f)]
    [TestCase(0f, -1f, 0f, 0f)]
    [TestCase(0f, 1081f, 0f, 0f)]
    [TestCase(float.NaN, 0f, 0f, 0f)]
    public void The_pointer_at_an_edge_pans_that_way(float x, float y, float panX, float panY)
    {
        Vec2 pan = CameraRig.EdgePan(x, y, 1920f, 1080f);
        Assert.That(pan.X, Is.EqualTo(panX).Within(1e-6f));
        Assert.That(pan.Y, Is.EqualTo(panY).Within(1e-6f));
    }

    [Test]
    public void No_screen_no_pan()
    {
        Assert.That(CameraRig.EdgePan(0f, 0f, 0f, 0f), Is.EqualTo(Vec2.Zero));
    }

    [Test]
    public void It_allocates_nothing()
    {
        CameraRig rig = Rig();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int f = 0; f < 200; f++) rig.Frame(Frame, CameraRig.EdgePan(f, 0f, 1920f, 1080f), f % 20 == 0, Start, f % 50 > 10);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
