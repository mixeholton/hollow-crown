using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Setup;

public class LineupTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();

    private static ClaimantRole Role(string id) => Content.Claimants.Get(id).Role;
    private static string?[] Nobody(int size) => new string?[size];

    [TestCase(1)]
    [TestCase(3)]
    [TestCase(5)]
    public void With_nothing_chosen_every_seat_gets_somebody_of_its_role_and_nobody_is_there_twice(int size)
    {
        ClaimantRole[] roles = MatchConfig.Standard(size).Team1.Select(Role).ToArray();
        for (ulong seed = 0; seed < 50; seed++)
        {
            MatchConfig c = Lineup.Fill(Content, seed, Nobody(size), Nobody(size));
            Assert.That((c.Team1.Select(Role), c.Team2.Select(Role), c.Seed), Is.EqualTo((roles, roles, seed)));
            Assert.That(c.Team1.Concat(c.Team2), Is.Unique);
        }
    }

    [Test]
    public void The_whole_roster_is_drawn_from_and_the_seed_alone_decides()
    {
        var seen = new HashSet<string>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            MatchConfig c = Lineup.Fill(Content, seed, Nobody(5), Nobody(5)), again = Lineup.Fill(Content, seed, Nobody(5), Nobody(5));
            Assert.That((again.Team1, again.Team2), Is.EqualTo((c.Team1, c.Team2)));
            seen.UnionWith(c.Team1.Concat(c.Team2));
        }
        Assert.That(seen, Has.Count.EqualTo(Content.Claimants.Count));
    }

    [Test]
    public void The_chosen_keep_their_seat_whatever_their_role_and_the_others_fill_what_is_missing()
    {
        // A support where the solo stands, and a hunter where the support does: solo and carry go where there is room.
        var one = new string?[] { "claimant.mabel", null, null, null, "claimant.nell" };
        MatchConfig c = Lineup.Fill(Content, 7, one, Nobody(5));
        Assert.That((c.Team1[0], c.Team1[4]), Is.EqualTo(("claimant.mabel", "claimant.nell")));
        Assert.That((Role(c.Team1[1]), Role(c.Team1[2]), Role(c.Team1[3])), Is.EqualTo((ClaimantRole.Solo, ClaimantRole.Mid, ClaimantRole.Carry)));
    }

    [Test]
    public void Two_of_a_role_cost_the_team_its_hunter_first()
    {
        var one = new string?[] { "claimant.vesper", null, "claimant.quill", null, null };
        MatchConfig c = Lineup.Fill(Content, 7, one, Nobody(5));
        Assert.That(c.Team1.Select(Role), Is.EqualTo(new[] { ClaimantRole.Mid, ClaimantRole.Jungle, ClaimantRole.Mid, ClaimantRole.Carry, ClaimantRole.Support }), "seats of a role still missing come first");
        one = new string?[] { null, "claimant.vesper", "claimant.quill", null, null };
        Assert.That(Lineup.Fill(Content, 7, one, Nobody(5)).Team1.Select(Role), Has.None.EqualTo(ClaimantRole.Jungle));
    }

    [Test]
    public void Nobody_drawn_is_one_the_other_side_has_chosen()
    {
        for (ulong seed = 0; seed < 60; seed++)
        {
            MatchConfig c = Lineup.Fill(Content, seed, Nobody(1), new string?[] { "claimant.vesper" });
            Assert.That(c.Team1[0], Is.Not.EqualTo("claimant.vesper"));
        }
    }

    [Test]
    public void What_cannot_be_is_refused()
    {
        var vesper = new string?[] { "claimant.vesper" };
        Assert.Throws<ArgumentException>(() => Lineup.Fill(Content, 1, vesper, vesper));
        Assert.Throws<KeyNotFoundException>(() => Lineup.Fill(Content, 1, new string?[] { "claimant.nobody" }, Nobody(1)));
        Assert.Throws<ArgumentException>(() => Lineup.Fill(Content, 1, Nobody(1), Nobody(3)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lineup.Fill(Content, 1, Nobody(2), Nobody(2)));
    }
}
