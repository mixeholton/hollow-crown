using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 HUD (b): the dark part of a cooling ability's button.</summary>
public class CooldownSweepTests
{
    /// <summary>Whether the clock hand, once round from twelve clockwise, has still to pass this place.</summary>
    private static bool Ahead(double x, double y, double share)
    {
        double turn = Math.Atan2(x - 0.5, 0.5 - y) / (2 * Math.PI);
        if (turn < 0) turn += 1;
        return turn > 1 - share;
    }

    private static bool Inside(Vec2 a, Vec2 b, Vec2 c, double x, double y)
    {
        double Side(Vec2 p, Vec2 q) => (q.X - (double)p.X) * (y - p.Y) - (q.Y - (double)p.Y) * (x - p.X);
        return Side(a, b) > 0 && Side(b, c) > 0 && Side(c, a) > 0; // clockwise on a screen, y down
    }

    /// <summary>Every place of a 40 × 40 grid is dark exactly when the hand has still to pass it, in one triangle.</summary>
    [Test]
    public void It_covers_what_the_hand_has_still_to_pass()
    {
        var p = new Vec2[CooldownSweep.MaxPoints];
        for (int step = 1; step <= 100; step++)
        {
            float share = step / 100f;
            int n = CooldownSweep.Fill(share, p);
            Assert.That(n, Is.InRange(3, CooldownSweep.MaxPoints));
            for (int i = 0; i < n; i++) Assert.That((p[i].X, p[i].Y), Is.InRange((0f, 0f), (1f, 1f)), "on the button");
            for (int gx = 0; gx < 40; gx++)
                for (int gy = 0; gy < 40; gy++)
                {
                    double x = (gx + 0.47) / 40, y = (gy + 0.52) / 40;
                    int covers = 0;
                    for (int i = 1; i < n - 1; i++) if (Inside(p[0], p[i], p[i + 1], x, y)) covers++;
                    double turn = Math.Atan2(x - 0.5, 0.5 - y) / (2 * Math.PI);
                    if (Math.Abs((turn < 0 ? turn + 1 : turn) - (1 - share)) < 1e-4) continue; // on the hand itself
                    Assert.That(covers, Is.EqualTo(Ahead(x, y, share) ? 1 : 0), $"share {share}, at {x:0.000}, {y:0.000}");
                }
        }
    }

    [Test]
    public void Nothing_left_is_nothing_and_more_than_all_is_all()
    {
        var p = new Vec2[CooldownSweep.MaxPoints];
        Assert.That(CooldownSweep.Fill(0f, p), Is.Zero);
        Assert.That(CooldownSweep.Fill(-1f, p), Is.Zero);
        Assert.That(CooldownSweep.Fill(float.NaN, p), Is.Zero);
        Assert.That(CooldownSweep.Fill(1.3f, p), Is.EqualTo(CooldownSweep.MaxPoints));
        Assert.That(p[1], Is.EqualTo(new Vec2(0.5f, 0f)));
        Assert.Throws<ArgumentException>(() => CooldownSweep.Fill(1f, new Vec2[6]));
    }
}
