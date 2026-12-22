using System.Linq;
using HollowCrown.Harness;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// Who plays in a test's bot match. The sim draws no random numbers, so a seed by itself changes nothing: the same
/// line-up always plays the same match. A five-a-side seed therefore draws one of the soak's 32 line-ups (every
/// Claimant once, two of a role on opposite sides); one and three a side have one line-up only, and one match.
/// </summary>
internal static class Lineups
{
    public static MatchConfig Draw(int size, ulong seed)
    {
        // Neighbouring indexes are one split and its swap; three apart, neighbouring seeds get splits of their own.
        MatchConfig config = Soak.Lineup(MatchFactoryTests.Content(), new SoakOptions { TeamSize = size }, (int)(seed * 3 % 32));
        config.Seed = seed;
        return config;
    }
}

/// <summary>That a second seed is a second match.</summary>
public class LineupsTests
{
    [Test]
    public void Thirty_two_seeds_are_thirty_two_line_ups_of_all_ten()
    {
        MatchConfig[] all = Enumerable.Range(0, 32).Select(i => Lineups.Draw(5, (ulong)i)).ToArray();
        Assert.That(all.Select(c => string.Join(",", c.Team1)).Distinct().Count(), Is.EqualTo(32));
        foreach (MatchConfig c in all) Assert.That(c.Team1.Concat(c.Team2).Distinct().Count(), Is.EqualTo(10));
        Assert.That(all.Select(c => c.Seed), Is.EqualTo(Enumerable.Range(0, 32).Select(i => (ulong)i)));
        Assert.That(Lineups.Draw(5, 7).Team1, Is.EqualTo(all[7].Team1), "the same seed, the same line-up");
    }

    [Test]
    public void Another_seed_plays_another_match_and_the_same_seed_the_same()
    {
        string first = Places(4), again = Places(4);
        Assert.That(again, Is.EqualTo(first));
        Assert.That(Places(5), Is.Not.EqualTo(first));
        Assert.That(Places(6), Is.Not.EqualTo(first));
    }

    /// <summary>Where the ten stand after a minute and a half: what a state hash would say too, but that has the seed in it.</summary>
    private static string Places(ulong seed)
    {
        var (s, bots) = BotMatchTests.Seat(5, seed, BotMatchTests.Utility);
        BotMatch.Run(s, bots, 90 * 30);
        return string.Join(" ", s.Team1.Concat(s.Team2).Select(u => u.Position));
    }
}
