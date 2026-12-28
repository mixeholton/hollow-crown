using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Harness;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Harness;

/// <summary>The soak harness (docs/BLUEPRINT.md §6.3): its command line, its line-ups, its timings and its invariants.</summary>
public class SoakTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    // ---------------- Command line ----------------

    [Test]
    public void Soak_with_no_options_plays_twenty_five_a_side_matches_of_Medium_bots()
    {
        var (o, content) = Program.Parse(new[] { "soak" });
        Assert.That((o.Matches, o.TeamSize, o.Seed, o.Team1Bots, o.Team2Bots, o.MaxMinutes), Is.EqualTo((20, 5, 1UL, "medium", "medium", 60.0)));
        Assert.That(content, Is.Null);
    }

    [Test]
    public void Every_option_is_read()
    {
        var (o, content) = Program.Parse(new[]
        {
            "soak", "--matches", "3", "--size", "3", "--seed", "9", "--bots", "hard", "--vs", "easy",
            "--minutes", "12.5", "--parallel", "2", "--mirror", "--content", "/x",
        });
        Assert.That((o.Matches, o.TeamSize, o.Seed, o.Team1Bots, o.Team2Bots, o.MaxMinutes, o.Parallel), Is.EqualTo((3, 3, 9UL, "hard", "easy", 12.5, 2)));
        Assert.That(o.Mirror, Is.True);
        Assert.That(Program.Parse(new[] { "soak" }).Item1.Mirror, Is.False, "off unless asked for");
        Assert.That((Program.Parse(new[] { "balance", "--roster", "all" }).Item1.Roster, o.Roster), Is.EqualTo(("all", "first")));
        Assert.That(content, Is.EqualTo("/x"));
    }

    [TestCase("")]
    [TestCase("play")]
    [TestCase("soak --matches")]
    [TestCase("soak --matches 0")]
    [TestCase("soak --size 4")]
    [TestCase("soak --bots brilliant")]
    [TestCase("soak --minutes 0")]
    [TestCase("soak --fast 1")]
    [TestCase("soak --roster ten")]
    public void A_bad_command_line_is_refused(string line)
    {
        string[] args = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Throws<ArgumentException>(() => Program.Parse(args));
        Assert.That(Program.Main(args), Is.EqualTo(2));
    }

    // ---------------- Seeds ----------------

    [Test]
    public void A_seed_says_when_each_seats_bot_thinks()
    {
        int[] first = Soak.Phases(7, 5);
        Assert.That(first, Has.Length.EqualTo(5));
        Assert.That(Soak.Phases(7, 5), Is.EqualTo(first), "the same seed, the same match");
        int[][] many = Enumerable.Range(1, 200).Select(s => Soak.Phases((ulong)s, 5)).ToArray();
        Assert.That(many.SelectMany(p => p).Distinct(), Is.EquivalentTo(Enumerable.Range(0, UtilityBot.ThinkEveryTicks)), "every moment there is, and no other");
        Assert.That(many.Select(p => string.Join(",", p)).Distinct().Count(), Is.GreaterThan(190), "neighbouring seeds are not alike");
    }

    /// <summary>
    /// The rules roll no dice, so before the seed moved the bots' moments a second match of a line-up was the first
    /// one again: 96 matches were 32, three times each.
    /// </summary>
    [Test]
    [Category(BotMatchTests.FullMatch)] // whole matches: Release, with the other full matches
    public void Matches_of_one_line_up_differ_by_their_seeds()
    {
        SoakReport report = Soak.Run(Content, new SoakOptions { Matches = 4, TeamSize = 1, Team1Bots = "dummy", Team2Bots = "dummy" });
        Assert.That(report.Matches.Select(m => string.Join(",", m.Team1)).Distinct().Count(), Is.EqualTo(1), "one line-up");
        Assert.That(report.Matches.Select(m => m.Ticks).Distinct().Count(), Is.GreaterThan(1), "not one match four times over");
    }

    // ---------------- Line-ups ----------------

    [Test]
    public void Thirty_two_five_a_side_matches_play_every_role_split_both_ways_round()
    {
        var options = new SoakOptions();
        MatchConfig[] all = Enumerable.Range(0, 32).Select(i => Soak.Lineup(Content, options, i)).ToArray();
        Assert.That(all.Select(c => c.Seed), Is.EqualTo(Enumerable.Range(1, 32).Select(i => (ulong)i)));
        var lineups = all.Select(c => string.Join(",", c.Team1)).ToList();
        Assert.That(lineups.Distinct().Count(), Is.EqualTo(32), "every line-up once");
        for (int i = 0; i < 32; i += 2)
            Assert.That(all[i + 1].Team1, Is.EqualTo(all[i].Team2), "each split is also played swapped");
        string[] ten = all[0].Team1.Concat(all[0].Team2).ToArray();
        Assert.That(ten, Is.EquivalentTo(MatchConfig.Standard(5).Team1.Concat(MatchConfig.Standard(5).Team2)), "the first two of every role");
        foreach (string id in ten)
            Assert.That(all.Count(c => c.Team1.Contains(id)), Is.EqualTo(16), $"{id} plays on each side equally");
    }

    [Test]
    public void A_mirror_soak_fields_team_one_s_line_up_on_both_sides_and_still_changes_it_each_match()
    {
        var options = new SoakOptions { Mirror = true };
        MatchConfig[] all = Enumerable.Range(0, 4).Select(i => Soak.Lineup(Content, options, i)).ToArray();
        foreach (MatchConfig c in all) Assert.That(c.Team2, Is.EqualTo(c.Team1));
        Assert.That(all.Select(c => string.Join(",", c.Team1)).Distinct().Count(), Is.EqualTo(4));
        Assert.That(all[1].Team1, Is.EqualTo(Soak.Lineup(Content, new SoakOptions(), 1).Team1), "the same seats as an ordinary soak's Team 1");
    }

    [TestCase(2)]
    [TestCase(3)]
    [TestCase(10)]
    public void Every_pair_of_a_role_meets_once_before_any_meets_again(int count)
    {
        int pairs = count * (count - 1) / 2;
        for (int role = 0; role < 5; role++)
            for (int round = 0; round < 3; round++)
            {
                var met = Enumerable.Range(round * pairs, pairs).Select(k => Soak.Pairing(count, role, k)).ToArray();
                foreach (var (a, b) in met) Assert.That((a, b), Is.EqualTo((Math.Clamp(a, 0, count - 1), Math.Clamp(b, 0, count - 1))));
                Assert.That(met.Select(p => (Math.Min(p.One, p.Two), Math.Max(p.One, p.Two))).Where(p => p.Item1 != p.Item2).Distinct().Count(), Is.EqualTo(pairs));
            }
        string Round(int role, int round) => string.Join(" ", Enumerable.Range(round * pairs, pairs).Select(k => Soak.Pairing(count, role, k)).Select(p => $"{Math.Min(p.One, p.Two)}-{Math.Max(p.One, p.Two)}"));
        if (count == 10) Assert.That(new[] { Round(0, 0), Round(0, 1), Round(1, 0), Round(1, 1) }, Is.Unique, "a new order each round, and for each role");
        int first = Enumerable.Range(0, 400).Count(k => { var (a, b) = Soak.Pairing(count, 0, k); return a < b; });
        Assert.That(first, Is.InRange(150, 250), "either of the two is as often on the first team");
    }

    [Test]
    public void A_soak_of_everybody_gives_all_of_a_role_as_many_matches_in_ever_new_company()
    {
        var options = new SoakOptions { Roster = "all" };
        int Of(HollowCrown.Sim.Claimants.ClaimantRole role) => Enumerable.Range(0, Content.Claimants.Count).Count(i => Content.Claimants[i].Role == role);
        int[] pairs = Enum.GetValues<HollowCrown.Sim.Claimants.ClaimantRole>().Select(r => Of(r) * (Of(r) - 1) / 2).Distinct().ToArray();
        int splits = pairs[0];
        while (pairs.Any(p => splits % p != 0)) splits += pairs[0]; // whole rounds of every pair in every role
        int matches = 2 * splits; // both ways round
        MatchConfig[] all = Enumerable.Range(0, matches).Select(i => Soak.Lineup(Content, options, i)).ToArray();
        foreach (string id in Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i].Id))
        {
            int each = Of(Content.Claimants.Get(id).Role);
            Assert.That(all.Count(c => c.Team1.Contains(id)), Is.EqualTo(matches / each), id);
            Assert.That(all.Count(c => c.Team2.Contains(id)), Is.EqualTo(matches / each), id);
        }
        foreach (MatchConfig c in all)
        {
            Assert.That(c.Team1.Concat(c.Team2).Distinct().Count(), Is.EqualTo(10));
            Assert.That(c.Team1.Select(id => Content.Claimants.Get(id).Role), Is.EqualTo(Enum.GetValues<HollowCrown.Sim.Claimants.ClaimantRole>()));
        }
        Assert.That(all[1].Team1, Is.EqualTo(all[0].Team2), "swapped");
        Assert.That(all.Select(c => string.Join(",", c.Team1)).Distinct().Count(), Is.GreaterThan(matches * 3 / 4));
        Assert.That(all[2].Team1, Is.Not.EqualTo(all[4].Team1));
    }

    [Test]
    public void Other_sizes_use_the_standard_line_ups()
    {
        var options = new SoakOptions { TeamSize = 3, Seed = 4 };
        MatchConfig c = Soak.Lineup(Content, options, 2);
        Assert.That(c.Team1, Is.EqualTo(MatchConfig.Standard(3).Team1));
        Assert.That(c.Seed, Is.EqualTo(6UL));
    }

    // ---------------- Timings ----------------

    [Test]
    public void Percentiles_are_nearest_rank()
    {
        long f = System.Diagnostics.Stopwatch.Frequency / 1000; // one millisecond
        long[] sorted = Enumerable.Range(1, 100).Select(i => i * f).ToArray();
        Assert.That(Soak.Percentile(sorted, 0.50), Is.EqualTo(50).Within(1e-9));
        Assert.That(Soak.Percentile(sorted, 0.95), Is.EqualTo(95).Within(1e-9));
        Assert.That(Soak.Percentile(sorted, 0.99), Is.EqualTo(99).Within(1e-9));
        Assert.That(Soak.Percentile(new[] { 7 * f }, 0.99), Is.EqualTo(7).Within(1e-9));
        Assert.That(Soak.Percentile(Array.Empty<long>(), 0.5), Is.EqualTo(0));
    }

    // ---------------- Invariants ----------------

    private static (MatchSession Session, Unit Me) Lone()
    {
        MatchSession s = MatchFactory.Create(Content, MatchConfig.Standard(1, 2));
        return (s, s.Team1[0]);
    }

    private static List<string> Watch(MatchSession s, float seconds, Action? eachTick = null)
    {
        var watch = new Invariants();
        var failures = new List<string>();
        for (int i = 0; i < seconds * SimInfo.TicksPerSecond; i++)
        {
            eachTick?.Invoke();
            s.Match.Step();
            watch.Check(s.World, failures);
        }
        return failures;
    }

    [Test]
    public void A_Claimant_that_cannot_move_on_a_move_order_is_stuck_after_ten_seconds_not_before()
    {
        var (s, me) = Lone();
        me.Stats.SetBase(StatId.MoveSpeed, 0f);
        s.World.Commands.Enqueue(Command.Move(me.Id, me.Position + new Vec2(20f, 0f)));
        Assert.That(Watch(s, 9.5f), Is.Empty);
        var (s2, me2) = Lone();
        me2.Stats.SetBase(StatId.MoveSpeed, 0f);
        s2.World.Commands.Enqueue(Command.Move(me2.Id, me2.Position + new Vec2(20f, 0f)));
        List<string> failures = Watch(s2, 12f);
        Assert.That(failures, Has.Count.EqualTo(1));
        Assert.That(failures[0], Does.Contain("stuck"));
    }

    [Test]
    public void A_stunned_Claimant_holding_a_move_order_is_held_not_stuck()
    {
        var (s, me) = Lone();
        me.Stats.SetBase(StatId.MoveSpeed, 0f);
        s.World.Commands.Enqueue(Command.Move(me.Id, me.Position + new Vec2(20f, 0f)));
        s.Match.Step();
        Assert.That(me.Order.Type, Is.EqualTo(OrderType.Move));
        me.Statuses.Add(global::HollowCrown.Sim.Statuses.StatusKind.Stun, new ModifierSource(77), UnitId.None, s.World.Tick, 20 * SimInfo.TicksPerSecond);
        Assert.That(Watch(s, 12f), Is.Empty);
    }

    [Test]
    public void Walking_waiting_and_standing_still_are_not_stuck()
    {
        var (s, me) = Lone();
        Vec2 home = me.Position;
        int n = 0;
        // Back and forth along open ground in the fountain, then twelve seconds standing with no order.
        List<string> failures = Watch(s, 30f, () =>
        {
            if (n++ % 60 == 0) s.World.Commands.Enqueue(Command.Move(me.Id, home + new Vec2((n / 60) % 2 == 0 ? 3f : 0f, 0f)));
        });
        Assert.That(failures, Is.Empty);
        Assert.That(Watch(s, 12f), Is.Empty);
    }

    [Test]
    public void A_position_that_is_not_a_number_is_reported_once()
    {
        var (s, me) = Lone();
        var watch = new Invariants();
        var failures = new List<string>();
        me.Position = new Vec2(float.NaN, 3f);
        watch.Check(s.World, failures);
        watch.Check(s.World, failures);
        Assert.That(failures, Has.Count.EqualTo(1));
        Assert.That(failures[0], Does.Contain(me.Id.ToString()));
    }

    // ---------------- Whole soaks ----------------

    private static SoakOptions Quick(int parallel = 2) =>
        new SoakOptions { Matches = 2, TeamSize = 1, Team1Bots = "dummy", Team2Bots = "dummy", Parallel = parallel };

    [Test]
    [Category(BotMatchTests.FullMatch)] // whole matches: Release, with the other full matches
    public void A_soak_plays_every_match_to_a_winner_and_times_every_tick()
    {
        SoakReport r = Soak.Run(Content, Quick());
        Assert.That(r.Passed, Is.True, string.Join("; ", r.Matches.SelectMany(m => m.Failures)));
        Assert.That(r.Matches.Select(m => m.Index), Is.EqualTo(new[] { 0, 1 }));
        Assert.That(r.Matches.All(m => m.Result != MatchResult.Ongoing && m.Ticks > 0), Is.True);
        Assert.That(r.P50Ms, Is.GreaterThan(0));
        Assert.That(r.P50Ms, Is.LessThanOrEqualTo(r.P95Ms));
        Assert.That(r.P95Ms, Is.LessThanOrEqualTo(r.P99Ms));
        Assert.That(r.P99Ms, Is.LessThanOrEqualTo(r.MaxMs));
        Assert.That(Program.Summary(r, Quick()), Does.EndWith("SOAK: PASS"));
    }

    [Test]
    [Category(BotMatchTests.FullMatch)] // whole matches: Release, with the other full matches
    public void The_same_options_give_the_same_matches_however_many_run_at_once()
    {
        SoakReport one = Soak.Run(Content, Quick(parallel: 1));
        SoakReport two = Soak.Run(Content, Quick(parallel: 2));
        Assert.That(two.Matches.Select(m => (m.Result, m.Ticks, m.Hash)), Is.EqualTo(one.Matches.Select(m => (m.Result, m.Ticks, m.Hash))));
    }

    [Test]
    public void A_match_with_no_winner_in_time_fails_the_soak()
    {
        SoakOptions o = Quick();
        o.Matches = 1;
        o.MaxMinutes = 2;
        SoakReport r = Soak.Run(Content, o);
        Assert.That(r.Passed, Is.False);
        Assert.That(r.Matches[0].Failures.Single(), Does.StartWith("unfinished"));
        Assert.That(Program.Summary(r, o), Does.EndWith("SOAK: FAIL (1 broken invariants)"));
    }

    [Test]
    public void An_exception_in_a_match_is_a_failure_not_a_crash()
    {
        SoakOptions o = Quick();
        o.Team2Bots = "brilliant"; // the bot maker throws inside the match
        SoakReport r = Soak.Run(Content, o);
        Assert.That(r.Matches.All(m => m.Failures.Single().StartsWith("exception", StringComparison.Ordinal)), Is.True);
    }
}
