using System.Linq;
using System.Reflection;

namespace HollowCrown.Sim.Tests.Architecture;

/// <summary>Guards the rules in docs/BLUEPRINT.md §2 that keep the sim engine-independent.</summary>
public class SimAssemblyTests
{
    private static readonly Assembly Sim = typeof(SimInfo).Assembly;

    [Test]
    public void Sim_does_not_reference_Unity()
    {
        var unityRefs = Sim.GetReferencedAssemblies()
            .Where(a => a.Name != null && a.Name.StartsWith("Unity"))
            .Select(a => a.Name)
            .ToArray();

        Assert.That(unityRefs, Is.Empty);
    }

    [Test]
    public void Sim_tick_rate_is_30_hz()
    {
        Assert.That(SimInfo.TicksPerSecond, Is.EqualTo(30));
        Assert.That(SimInfo.SecondsPerTick, Is.EqualTo(1.0 / 30.0).Within(1e-9));
    }
}
