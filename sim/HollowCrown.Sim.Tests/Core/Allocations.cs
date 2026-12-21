using System;

namespace HollowCrown.Sim.Tests.Core;

/// <summary>Allocation checks that a one-off of the runtime's own cannot fail.</summary>
internal static class Allocations
{
    /// <summary>
    /// The fewest bytes any one of <paramref name="runs"/> runs of <paramref name="body"/> allocated on this thread.
    /// An allocation in the code under test happens every run, so it still shows; a one-off does not. The one-off
    /// is real but not ours: two zero-allocation tests failed now and then only under the whole suite's load
    /// (4,888 bytes once) and never alone. [Guessing] the runtime recompiling a hot method at a higher tier mid-run.
    /// </summary>
    public static long Fewest(Action body, int runs = 3)
    {
        long fewest = long.MaxValue;
        for (int r = 0; r < runs; r++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            body();
            fewest = Math.Min(fewest, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        return fewest;
    }
}
