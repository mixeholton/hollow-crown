using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// Whole matches played by bots, Dummy and utility (docs/BLUEPRINT.md §6). The full matches are slow in Debug, so they carry the
/// FullMatch category: the default test run skips them and tools/verify.sh runs them in Release.
/// </summary>
public class BotMatchTests
{
    public const string FullMatch = "FullMatch";
    private const long Minute = 1800;

    /// <summary>A standard match of <paramref name="size"/> a side with a bot in every seat (Dummies unless told).</summary>
    internal static (MatchSession Session, IBot[] Bots) Seat(int size, ulong seed, BotMatch.Factory? factory = null) =>
        Seat(Lineups.Draw(size, seed), factory);

    internal static (MatchSession Session, IBot[] Bots) Seat(MatchConfig config, BotMatch.Factory? factory = null)
    {
        GameContent content = MatchFactoryTests.Content();
        MatchSession s = MatchFactory.Create(content, config);
        return (s, BotMatch.Seat(s, content, config, factory ?? ((u, seat, phase) => new DummyBot(u, seat, phase))));
    }

    internal static readonly BotMatch.Factory Utility = (u, seat, phase) => new UtilityBot(u, seat, phase);

    private static readonly object[] Kinds = { new object[] { "dummy" }, new object[] { "utility" } };

    private static BotMatch.Factory? Kind(string kind) => kind == "utility" ? Utility : null;

    [TestCaseSource(nameof(Kinds))]
    public void In_the_first_ninety_seconds_every_bot_shops_learns_and_walks_out(string kind)
    {
        var (s, bots) = Seat(5, seed: 4, Kind(kind));
        BotMatch.Run(s, bots, 90 * 30);
        foreach (Unit u in s.Team1.Concat(s.Team2))
        {
            Assert.That(Enumerable.Range(0, HollowCrown.Sim.Items.Inventory.Slots).Any(i => u.Regalia[i] != null), Is.True, $"{u} bought something");
            Assert.That(u.SkillPoints, Is.EqualTo(0), $"{u} spent its points");
            Assert.That(Vec2.Distance(u.Position, u.RespawnPoint), Is.GreaterThan(20f), $"{u} left the fountain");
        }
    }

    [TestCaseSource(nameof(Kinds))]
    public void A_bot_will_not_fight_under_an_enemy_Bulwark_without_a_Levy_to_tank(string kind) => UnderTheTower(kind, withLevy: false);

    [TestCaseSource(nameof(Kinds))]
    public void With_an_allied_Levy_taking_the_shots_it_will(string kind) => UnderTheTower(kind, withLevy: true);

    private static void UnderTheTower(string kind, bool withLevy)
    {
        var (s, bots) = Seat(1, seed: 4, Kind(kind));
        World world = s.World;
        Unit me = s.Team1[0];
        Unit tower = All(world).Where(u => u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2)
            .OrderBy(u => Vec2.Distance(u.Position, All(world).First(t => t.Brain.Kind == BrainKind.Throne && t.Team == TeamId.Team1).Position))
            .First(); // Team 2's Bulwark nearest Team 1: an outer one
        float reach = tower.Stats.Get(StatId.AttackRange) + tower.Radius;
        Vec2 away = (me.RespawnPoint - tower.Position).Normalized;
        Unit bait = world.Units.Spawn(TeamId.Team2, tower.Position + away * (reach - 1f), 0.5f); // a weak enemy under the tower
        bait.Stats.SetBase(StatId.MaxHealth, 5000);
        bait.RestoreFullHealth();
        bait.Role = UnitRole.Expendable; // sturdy so the allied Levy cannot kill it first; not a Claimant, so the odds do not decide
        me.Position = tower.Position + away * (reach + 3f); // the bait is in its aggro range, the tower is not
        if (withLevy)
        {
            Unit levy = world.Units.Spawn(TeamId.Team1, tower.Position + away * (reach - 2f), 0.5f);
            levy.Stats.SetBase(StatId.MaxHealth, 1e6f);
            levy.RestoreFullHealth();
            levy.Brain.AssignLevy(All(world).First(u => u.Brain.Kind == BrainKind.Bulwark && u.Brain.Lane != null).Brain.Lane!, TeamId.Team1);
        }

        var mine = new BotDriver(world, new[] { bots.First(b => b.Unit == me.Id) });
        bool wentForIt = false;
        for (int i = 0; i < 5 * 30; i++)
        {
            mine.Think();
            s.Match.Step();
            if (me.Order.Target == bait.Id || me.Order.Target == tower.Id) wentForIt = true;
        }
        if (withLevy) Assert.That(wentForIt, Is.True, "a Levy under the tower makes the bait and the tower fair game");
        else
        {
            Assert.That(wentForIt, Is.False, "never goes for what the tower covers");
            Assert.That(bait.Health, Is.EqualTo(5000f), "the bait is left alone");
        }
    }

    /// <summary>
    /// The simple bots keep to their own lanes all match long and come to the Throne alone, where the knight is back every five
    /// minutes: some 2 in 40 of their matches last longer than 45 minutes. Those who go together end theirs before.
    /// </summary>
    [Category(FullMatch)]
    [TestCase(1, "dummy", 75)]
    [TestCase(3, "dummy", 75)]
    [TestCase(5, "dummy", 75)]
    [TestCase(5, "utility", 45)]
    public void Bots_play_a_whole_match_to_a_winner(int size, string kind, int minutes)
    {
        var (s, bots) = Seat(size, seed: 3, Kind(kind));
        World world = s.World;
        long allocated = 0;
        var driver = new BotDriver(world, bots);
        while (!world.IsOver && world.Tick < minutes * Minute)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            driver.Think();
            s.Match.Step();
            if (world.Tick > 2 * Minute) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            if (world.Tick % 300 == 0) CheckInvariants(world);
        }

        int levels = s.Team1.Concat(s.Team2).Sum(u => u.Stats.Level);
        TestContext.Progress.WriteLine($"{kind} {size}v{size}: {world.Result} at {world.EndTick / 1800.0:F1} min, average level {levels / (2.0 * size):F1}");
        Assert.That(world.Result, Is.EqualTo(MatchResult.Team1Won).Or.EqualTo(MatchResult.Team2Won), $"a Throne fell inside {minutes} minutes");
        Assert.That(world.EndTick, Is.GreaterThan(10 * Minute), "not a walkover");
        Assert.That(allocated, Is.EqualTo(0), "bots and sim allocate nothing once the match is running");
    }

    /// <summary>
    /// Three ways to split the ten Claimants into two line-ups of one per role (Solo, Jungle, Mid, Carry, Support).
    /// </summary>
    private static readonly string[][][] Splits =
    {
        new[] { new[] { "brakka", "mordaunt", "vesper", "ilse", "sorrel" }, new[] { "grael", "kesh", "quill", "rook", "wren" } },
        new[] { new[] { "brakka", "kesh", "vesper", "rook", "wren" }, new[] { "grael", "mordaunt", "quill", "ilse", "sorrel" } },
        new[] { new[] { "grael", "mordaunt", "vesper", "ilse", "wren" }, new[] { "brakka", "kesh", "quill", "rook", "sorrel" } },
    };

    /// <summary>
    /// All sixteen ways to split the ten Claimants into two line-ups of one per role: 64 matches a pairing. At twelve
    /// matches a ladder cannot tell 7 from 9 (one standard deviation is about 1.7 wins); at 64 it is about 4 in 64.
    /// </summary>
    private static readonly string[][][] AllSplits = AllWaysToSplit();

    private static string[][][] AllWaysToSplit()
    {
        string[][] roles = { new[] { "brakka", "grael" }, new[] { "mordaunt", "kesh" }, new[] { "vesper", "quill" },
                             new[] { "ilse", "rook" }, new[] { "sorrel", "wren" } };
        var splits = new string[16][][];
        for (int mask = 0; mask < 16; mask++) // the first role's pair is fixed: the other half is the swap
        {
            var one = new string[5];
            var two = new string[5];
            for (int r = 0; r < 5; r++)
            {
                int pick = r == 0 ? 0 : (mask >> (r - 1)) & 1;
                one[r] = roles[r][pick];
                two[r] = roles[r][1 - pick];
            }
            splits[mask] = new[] { one, two };
        }
        return splits;
    }

    /// <summary>
    /// A bot maker by name: "dummy", or a utility tier ("easy", "medium", "hard"), optionally with "+group" for a
    /// behaviour no tier has yet, "+lanes" or "+nocamps" for one that leaves the objectives or the camps alone,
    /// or "+nohelp" for one whose hunter never comes to a road.
    /// </summary>
    internal static BotMatch.Factory Brain(string name)
    {
        if (name == "dummy") return (u, seat, phase) => new DummyBot(u, seat, phase);
        string[] parts = name.Split('+');
        BotProfile profile = BotProfile.For((BotTier)Enum.Parse(typeof(BotTier), parts[0], ignoreCase: true));
        foreach (string extra in parts.Skip(1))
            profile = extra == "nocamps" ? profile.LeavingCamps() : extra == "lanes" ? profile.LeavingObjectives() : extra == "group" ? profile.Grouping()
                : extra == "nohelp" ? profile.KeepingToCamps() : extra.Contains('=') ? Knob(profile, extra)
                : throw new ArgumentException($"unknown extra '{extra}'", nameof(name));
        return (u, seat, phase) => new UtilityBot(u, seat, phase, profile);
    }

    /// <summary>
    /// One of the profile's numbers changed, to tell which of a tier's differences wins it games: "react=15" (ticks),
    /// "gap=2.5" (seconds), "focus=0.35" or "retreat=0.3".
    /// </summary>
    private static BotProfile Knob(BotProfile p, string knob)
    {
        string[] kv = knob.Split('=');
        float v = kv.Length == 2 ? float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture) : 0f;
        int react = kv[0] == "react" ? (int)v : p.ReactionTicks;
        float gap = kv[0] == "gap" ? v : p.ComboGapSeconds;
        float focus = kv[0] == "focus" ? v : p.Focus;
        float retreat = kv[0] == "retreat" ? v : p.RetreatAt;
        if (kv.Length == 2 && kv[0] != "react" && kv[0] != "gap" && kv[0] != "focus" && kv[0] != "retreat")
            throw new ArgumentException($"unknown knob '{knob}'", nameof(knob));
        return new BotProfile(p.Tier, react, gap, retreat, focus, p.TakesObjectives, p.Jungles, p.Groups, p.Leads, p.Denies, p.Helps);
    }

    /// <summary>
    /// <paramref name="first"/> against <paramref name="second"/>, 5v5, over every split, line-up and side: the
    /// number of matches <paramref name="first"/> wins. Neither a line-up's strength nor the map's side decides the
    /// count. (Seeds would not vary a match: nothing in combat is random.)
    /// </summary>
    internal static (int Wins, int Games) Ladder(string first, string second, string[][][] splits)
    {
        BotMatch.Factory a = Brain(first), b = Brain(second);
        int wins = 0, games = 0;
        var byClaimant = new SortedDictionary<string, (int Won, int Played)>(); // per Claimant, on either side
        foreach (string[][] split in splits)
        foreach (bool swapped in new[] { false, true })
        foreach (TeamId firstSide in new[] { TeamId.Team1, TeamId.Team2 })
        {
            string[] one = split[swapped ? 1 : 0], two = split[swapped ? 0 : 1];
            var config = new MatchConfig
            {
                Seed = 3,
                Team1 = one.Select(n => "claimant." + n).ToArray(),
                Team2 = two.Select(n => "claimant." + n).ToArray(),
            };
            var (s, bots) = Seat(config, (u, seat, phase) => u.Team == firstSide ? a(u, seat, phase) : b(u, seat, phase));
            MatchResult r = BotMatch.Run(s, bots, 45 * Minute);
            bool won = r == (firstSide == TeamId.Team1 ? MatchResult.Team1Won : MatchResult.Team2Won);
            string mine = string.Join(",", firstSide == TeamId.Team1 ? one : two);
            TestContext.Progress.WriteLine($"{first} as {firstSide} with {mine}: {(won ? "won" : r == MatchResult.Ongoing ? "unfinished" : "lost")} at {s.World.EndTick / 1800.0:F1} min");
            games++;
            if (won) wins++;
            TeamId winner = r == MatchResult.Team1Won ? TeamId.Team1 : r == MatchResult.Team2Won ? TeamId.Team2 : TeamId.Neutral;
            foreach ((string[] names, TeamId side) in new[] { (one, TeamId.Team1), (two, TeamId.Team2) })
            foreach (string n in names)
            {
                byClaimant.TryGetValue(n, out var tally);
                byClaimant[n] = (tally.Won + (winner == side ? 1 : 0), tally.Played + 1);
            }
        }
        TestContext.Progress.WriteLine($"{first} beat {second} {wins} of {games}");
        TestContext.Progress.WriteLine("Claimants, won of played: " + string.Join(", ", byClaimant.Select(kv => $"{kv.Key} {kv.Value.Won}/{kv.Value.Played}")));
        return (wins, games);
    }

    public const string BotLadder = "BotLadder";

    /// <summary>
    /// Twelve full 5v5 matches per pairing (about 90 s in Release; run by name, not by verify.sh): the yardstick
    /// for tuning bots. Each asserts only that the first is no worse than the second. On 2026-12-20: Medium beat
    /// the Dummy 8 of 12, Hard beat Easy 9, Medium beat Easy 10, Hard beat Medium 6 (not yet apart); after two sim
    /// fixes Hard beat Easy 5 and Medium beat Easy 6, inside the noise of twelve. Use the wide ladder for close calls.
    /// </summary>
    [Category(BotLadder)]
    [Explicit("twelve full matches; run by name when tuning bots")]
    [TestCase("medium", "dummy")]
    [TestCase("hard", "easy")]
    [TestCase("hard", "medium")]
    [TestCase("medium", "easy")]
    public void Ladder_over_twelve_matches(string first, string second)
    {
        var (wins, games) = Ladder(first, second, Splits);
        Assert.That(wins * 2, Is.GreaterThanOrEqualTo(games), $"{first} is no worse than {second}");
    }

    /// <summary>The same over every split: 64 matches a pairing (about 8 minutes in Release). For close calls.</summary>
    [Category(BotLadder)]
    [Explicit("64 full matches; run by name when a twelve-match ladder is too close to call")]
    [TestCase("hard", "medium", TestName = "Wide_ladder_hard_v_medium")]
    [TestCase("medium", "medium", TestName = "Wide_ladder_medium_v_medium")]
    [TestCase("hard+lanes", "medium", TestName = "Wide_ladder_hard_leaving_the_objectives_v_medium")]
    [TestCase("hard", "easy", TestName = "Wide_ladder_hard_v_easy")]
    [TestCase("medium", "easy", TestName = "Wide_ladder_medium_v_easy")]
    [TestCase("hard", "hard+nocamps", TestName = "Wide_ladder_hard_v_hard_leaving_the_camps")]
    [TestCase("medium", "medium+nocamps", TestName = "Wide_ladder_medium_v_medium_leaving_the_camps")]
    [TestCase("hard", "hard+nohelp", TestName = "Wide_ladder_hard_v_hard_whose_hunter_keeps_to_the_camps")]
    [TestCase("medium", "medium+nohelp", TestName = "Wide_ladder_medium_v_medium_whose_hunter_keeps_to_the_camps")]
    [TestCase("hard+group", "medium", TestName = "Wide_ladder_hard_grouping_v_medium")]
    [TestCase("medium+group", "medium", TestName = "Wide_ladder_medium_grouping_v_medium")]
    [TestCase("hard+group+nocamps", "medium", TestName = "Wide_ladder_hard_grouping_leaving_the_camps_v_medium")]
    [TestCase("hard+react=15", "medium", TestName = "Wide_ladder_hard_slow_v_medium")]
    [TestCase("hard+gap=2.5", "medium", TestName = "Wide_ladder_hard_gapped_v_medium")]
    [TestCase("hard+focus=0.35", "medium", TestName = "Wide_ladder_hard_unfocused_v_medium")]
    [TestCase("medium+react=5", "medium", TestName = "Wide_ladder_medium_quick_v_medium")]
    [TestCase("medium+gap=0", "medium", TestName = "Wide_ladder_medium_chaining_v_medium")]
    [TestCase("medium+focus=0.7", "medium", TestName = "Wide_ladder_medium_focused_v_medium")]
    [TestCase("hard+retreat=0.4", "medium", TestName = "Wide_ladder_hard_cautious_v_medium")]
    public void Wide_ladder_over_every_split(string first, string second)
    {
        var (wins, games) = Ladder(first, second, AllSplits);
        Assert.That(wins * 2, Is.GreaterThanOrEqualTo(games), $"{first} is no worse than {second}");
    }

    [Category(FullMatch)]
    [TestCaseSource(nameof(Kinds))]
    public void A_bot_match_replays_exactly(string kind)
    {
        (MatchResult, long, ulong) Play()
        {
            var (s, bots) = Seat(1, seed: 9, Kind(kind));
            MatchResult r = BotMatch.Run(s, bots, 45 * Minute);
            return (r, s.World.EndTick, new StateHasher().Hash(s.World));
        }

        var first = Play();
        var second = Play();
        Assert.That(second, Is.EqualTo(first));
        Assert.That(first.Item1, Is.Not.EqualTo(MatchResult.Ongoing));
    }

    private static System.Collections.Generic.List<Unit> All(World world)
    {
        var all = new System.Collections.Generic.List<Unit>();
        foreach (Unit u in world.Units) all.Add(u);
        return all;
    }

    private static void CheckInvariants(World world)
    {
        foreach (Unit u in world.Units)
        {
            Assert.That(u.Position.IsFinite, Is.True, $"{u} position");
            Assert.That(u.Health, Is.InRange(0f, u.Stats.Get(StatId.MaxHealth) + 0.01f), $"{u} health");
            Assert.That(float.IsFinite(u.Resource), Is.True);
            if (u.Role == UnitRole.Claimant && !u.IsDead && !u.Displacement.IsActive)
                Assert.That(world.Navigation!.IsOpen(u.Position), Is.True, $"{u} stands in a wall at tick {world.Tick}");
        }
    }
}
