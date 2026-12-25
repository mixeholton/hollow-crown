using HollowCrown.Client;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M8: performance tests fail when a budget is broken (docs/BLUEPRINT.md §4 and §11.1 9).</summary>
public class BudgetsTests
{
    [Test]
    public void All_within_pass_up_to_the_very_limit()
    {
        var b = new Budgets();
        b.Add("draw calls", 1500, 1500, "a frame");
        b.Add("main thread", 2.456, 6.94, "ms");
        Assert.That((b.Held, b.Count, b.Over), Is.EqualTo((true, 2, 0)));
        Assert.That(b.Report(), Is.EqualTo("  held  draw calls: 1500 of 1500 a frame\n  held  main thread: 2.46 of 6.94 ms\nBUDGETS: PASS\n"));
    }

    [Test]
    public void One_over_fails_them_all_whatever_comes_after()
    {
        var b = new Budgets();
        b.Add("main thread", 6.95, 6.94, "ms");
        b.Add("draw calls", 1, 1500, "a frame");
        Assert.That((b.Held, b.Over), Is.EqualTo((false, 1)));
        Assert.That(b.Report(), Is.EqualTo("  OVER  main thread: 6.95 of 6.94 ms\n  held  draw calls: 1 of 1500 a frame\nBUDGETS: FAIL\n"));
    }

    [Test]
    public void Nothing_measured_is_no_pass()
    {
        var b = new Budgets();
        Assert.That(b.Held, Is.False);
        Assert.That(b.Report(), Is.EqualTo("BUDGETS: FAIL\n"));
        b.Add("main thread", double.NaN, 6.94, "ms");
        Assert.That(b.Held, Is.False);
    }
}
