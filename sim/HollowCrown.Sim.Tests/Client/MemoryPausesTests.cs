using HollowCrown.Client;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>That a slow collection of memory is told apart: the game's own doing, or the computer's.</summary>
public class MemoryPausesTests
{
    private static MemoryPauses Of(params (double Collect, double Read)[] tries)
    {
        var p = new MemoryPauses();
        foreach ((double collect, double read) in tries) p.Add(collect, read, 32);
        return p;
    }

    [Test]
    public void The_middle_one_counts_whatever_the_order_and_all_are_told()
    {
        MemoryPauses p = Of((2.6, 1.25), (45.7, 31.25), (1.8, 1.25), (2.1, 1.5), (1.9, 1.25));
        Assert.That((p.Middle, p.Speed, p.Busy), Is.EqualTo((2.1, 25.0, false)), "one that something came between does not decide");
        Assert.That(p.ToString(), Is.EqualTo("collected 5 times: 1.8 to 45.7 ms; memory read at 25.0 GB a second"));
    }

    [Test]
    public void The_game_growing_slow_is_the_games_doing()
    {
        MemoryPauses p = Of((8.4, 1.25), (9.3, 1.25), (8.6, 1.25));
        Assert.That((p.Middle, p.Busy), Is.EqualTo((8.6, false)));
    }

    [Test]
    public void Slow_while_plain_reading_is_slow_too_is_the_computers()
    {
        MemoryPauses p = Of((6.8, 31.25), (6.6, 25), (12.2, 40));
        Assert.That((p.Middle, p.Speed, p.Busy), Is.EqualTo((6.8, 1.0, true)), "it still counts: nobody is told that a budget held which did not");
        Assert.That(p.ToString(), Is.EqualTo("collected 3 times: 6.6 to 12.2 ms; memory read at 1.0 GB a second: THE COMPUTER WAS BUSY with other programs, measure again"));
        Assert.That((Of((2, 3.90625)).Busy, Of((2, 3.91)).Busy), Is.EqualTo((false, true)), "8 GB a second is the line");
    }

    [Test]
    public void Nothing_tried_holds_no_budget()
    {
        var p = new MemoryPauses();
        var budgets = new Budgets();
        budgets.Add("collecting", p.Middle, 6.94, "ms");
        Assert.That((budgets.Held, p.Busy, p.ToString()), Is.EqualTo((false, false, "no collection was tried")));
    }
}
