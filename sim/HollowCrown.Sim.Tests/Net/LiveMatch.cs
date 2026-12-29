using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>
/// A Medium 5v5 of utility bots that can be stepped a little at a time. One <see cref="BotDriver"/> for the whole
/// match: <see cref="BotMatch.Run"/> makes a new one per call, and a new driver forgets what the bots had seen.
/// </summary>
internal sealed class LiveMatch
{
    private readonly BotDriver _driver;

    /// <param name="carry">Who is the carry of both sides; as drawn without one.</param>
    public LiveMatch(ulong seed = 4, string? carry = null)
    {
        MatchConfig config = Lineups.Draw(5, seed);
        for (int i = 0; carry != null && i < 5; i++)
        {
            if (MatchFactoryTests.Content().Claimants.Get(config.Team1[i]).Role == ClaimantRole.Carry) config.Team1 = config.Team1.Select((id, k) => k == i ? carry : id).ToArray();
            if (MatchFactoryTests.Content().Claimants.Get(config.Team2[i]).Role == ClaimantRole.Carry) config.Team2 = config.Team2.Select((id, k) => k == i ? carry : id).ToArray();
        }
        var (session, bots) = BotMatchTests.Seat(config, BotMatchTests.Utility);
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
