using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Tests.Core;

public class Vec2Tests
{
    [Test]
    public void Arithmetic_and_length()
    {
        var v = new Vec2(3, 4);
        Assert.That(v.Length, Is.EqualTo(5f));
        Assert.That(v.LengthSquared, Is.EqualTo(25f));
        Assert.That(v + new Vec2(1, 1), Is.EqualTo(new Vec2(4, 5)));
        Assert.That(v - new Vec2(1, 1), Is.EqualTo(new Vec2(2, 3)));
        Assert.That(v * 2f, Is.EqualTo(new Vec2(6, 8)));
    }

    [Test]
    public void Normalized_has_unit_length_and_zero_stays_zero()
    {
        Assert.That(new Vec2(3, 4).Normalized.Length, Is.EqualTo(1f).Within(1e-6f));
        Assert.That(Vec2.Zero.Normalized, Is.EqualTo(Vec2.Zero));
    }

    [Test]
    public void Distance_between_points()
    {
        Assert.That(Vec2.Distance(new Vec2(1, 1), new Vec2(4, 5)), Is.EqualTo(5f));
    }
}
