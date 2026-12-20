using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>
/// A Medium 5v5 of utility bots that can be stepped a little at a time. One <see cref="BotDriver"/> for the whole
/// match: <see cref="BotMatch.Run"/> makes a new one per call, and a new driver forgets what the bots had seen.
/// </summary>
internal sealed class LiveMatch
{
    private readonly BotDriver _driver;

    public LiveMatch(ulong seed = 4)
    {
        var (session, bots) = BotMatchTests.Seat(5, seed, BotMatchTests.Utility);
        Session = session;
        _driver = new BotDriver(session.World, bots);
    }

    public MatchSession Session { get; }
    public World World => Session.World;

    /// <summary>Steps until <paramref name="tick"/> or the end of the match.</summary>
    public void To(long tick)
    {
        while (!World.IsOver && World.Tick < tick)
        {
            _driver.Think();
            Session.Match.Step();
        }
    }

    public void Step(int ticks = 1) => To(World.Tick + ticks);
}
