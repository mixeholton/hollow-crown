using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// Difficulty tiers (docs/BLUEPRINT.md §6.2). Reaction is a delay on perception: Easy 1200 ms, Medium 500, Hard 150
/// (rounded up to whole ticks). Easy also does not last-hit (no preference for wounded targets) and leaves six
/// seconds between casts; Medium 2.5 s; Hard chains casts and focuses the most wounded. How strong each tier is
/// comes from the ladder in <see cref="BotMatchTests"/>, not from here.
/// </summary>
public class TierTests
{
    [Test]
    public void The_tiers_react_in_thirty_six_fifteen_and_five_ticks()
    {
        Assert.That(BotProfile.Easy.ReactionTicks, Is.EqualTo(36), "1200 ms");
        Assert.That(BotProfile.Medium.ReactionTicks, Is.EqualTo(15), "500 ms");
        Assert.That(BotProfile.Hard.ReactionTicks, Is.EqualTo(5), "150 ms, rounded up");
        Assert.That(BotProfile.For(BotTier.Hard), Is.SameAs(BotProfile.Hard));
        Assert.That(new DummyBot(new UnitPool(4).Spawn(TeamId.Team1, default, 0.5f), null!, 0).ReactionTicks, Is.EqualTo(0));
    }

    [Test]
    public void Every_tier_gives_up_a_fight_at_thirty_percent()
    {
        // Measured: Hard beat Medium 23 of 32 at 30%, 15 at 40% and 13 at 20%.
        Assert.That(BotProfile.Hard.RetreatAt, Is.EqualTo(0.3f));
        Assert.That(BotProfile.Medium.RetreatAt, Is.EqualTo(0.3f));
        Assert.That(BotProfile.Easy.RetreatAt, Is.EqualTo(0.3f));
    }

    [Test]
    public void The_copy_helpers_keep_every_flag_they_do_not_set()
    {
        BotProfile all = BotProfile.Hard.Grouping();
        Assert.That(all.TakesObjectives && all.Jungles && all.Groups && all.Leads && all.LeavingObjectives().Leads, Is.True);
        Assert.That(all.Denies && all.LeavingObjectives().Denies, Is.True);
        Assert.That((BotProfile.Easy.Leads, BotProfile.Medium.Leads), Is.EqualTo((false, false)));
        Assert.That((BotProfile.Easy.Denies, BotProfile.Medium.Denies), Is.EqualTo((false, false)));
        BotProfile lanes = all.LeavingObjectives();
        Assert.That((lanes.TakesObjectives, lanes.Jungles, lanes.Groups), Is.EqualTo((false, true, true)));
        BotProfile laning = all.LeavingCamps();
        Assert.That((laning.TakesObjectives, laning.Jungles, laning.Groups, laning.Leads, laning.Denies), Is.EqualTo((true, false, true, true, true)));
        Assert.That((lanes.LeavingCamps().TakesObjectives, lanes.Grouping().TakesObjectives), Is.EqualTo((false, false)));
        Assert.That(all.RetreatAt, Is.EqualTo(BotProfile.Hard.RetreatAt));
        Assert.That(laning.Grouping().Jungles, Is.False);
        Assert.That(new[] { BotProfile.Easy, BotProfile.Medium, BotProfile.Hard }.All(p => p.Jungles && p.Helps), Is.True, "every tier's hunter hunts, and comes to help");
        BotProfile apart = all.KeepingToCamps();
        Assert.That((apart.Helps, apart.TakesObjectives, apart.Jungles, apart.Groups, apart.Leads, apart.Denies), Is.EqualTo((false, true, true, true, true, true)));
        Assert.That((apart.LeavingCamps().Helps, apart.LeavingObjectives().Helps, apart.Grouping().Helps, laning.Helps), Is.EqualTo((false, false, false, true)));
    }

    [Test]
    public void A_bot_that_aims_ahead_fights_another_match_than_the_same_one_that_does_not()
    {
        ulong Hash(bool leads)
        {
            var profile = new BotProfile(BotTier.Hard, BotProfile.Hard.ReactionTicks, BotProfile.Hard.ComboGapSeconds, BotProfile.Hard.RetreatAt, BotProfile.Hard.Focus, leads: leads);
            GameContent content = MatchFactoryTests.Content();
            MatchConfig config = MatchConfig.Standard(1, 3);
            config.Team1 = new[] { "claimant.gawen" };
            config.Team2 = new[] { "claimant.mordaunt" };
            MatchSession session = MatchFactory.Create(content, config);
            var driver = new BotDriver(session.World, BotMatch.Seat(session, content, config, (u, seat, phase) => new UtilityBot(u, seat, phase, profile)));
            for (int t = 0; t < 4 * 1800; t++)
            {
                driver.Think();
                session.Match.Step();
            }
            return new StateHasher().Hash(session.World);
        }
        Assert.That(Hash(true), Is.Not.EqualTo(Hash(false)));
        Assert.That(BotProfile.Hard.Leads, Is.True);
    }

    /// <summary>An own Levy with so little health left beside the bot, an enemy Claimant so far off: is it ordered to strike it?</summary>
    [TestCase(true, 0.1f, 10f, ExpectedResult = true)]
    [TestCase(false, 0.1f, 10f, ExpectedResult = false, TestName = "Not one that does not deny")]
    [TestCase(true, 0.2f, 10f, ExpectedResult = false, TestName = "Not one that takes more than a blow")]
    [TestCase(true, 0.1f, 40f, ExpectedResult = false, TestName = "Not one from which nobody learns")]
    [TestCase(true, 0.1f, 10f, 9f, ExpectedResult = false, TestName = "Not one it has to walk to")]
    [TestCase(true, 0.001f, 10f, 1f, true, ExpectedResult = false, TestName = "Not one under an enemy Bulwark")]
    public bool A_bot_denies_a_Levy_the_enemy_would_learn_from(bool denies, float left, float away, float aside = 1f, bool covered = false)
    {
        var rig = new Rig(denies ? BotProfile.Hard : new BotProfile(BotTier.Hard, 5, 0f, 0.3f, 0.35f, leads: true));
        Unit foe = rig.Session.Team2[0];
        foe.Position = rig.Me.Position + new Vec2(away, 0f);
        foe.Stats.SetBase(StatId.MoveSpeed, 0f);
        Unit? levy = null;
        while (levy == null)
        {
            rig.Session.Match.Step();
            foreach (Unit u in rig.World.Units) if (u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team1) levy ??= u;
        }
        foreach (Unit u in rig.World.Units)
            if (covered && u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2 && u.Brain.Tier == 1 && u.Brain.Lane!.Id == "kings_road") rig.Me.Position = u.Position + new Vec2(-7.5f, 0f);
        foe.Position = rig.Me.Position + new Vec2(away, 0f);
        levy.Position = rig.Me.Position + new Vec2(covered ? 1.5f : aside > 5f ? 0f : -1.5f, aside);
        levy.Stats.SetBase(StatId.MoveSpeed, 0f);
        levy.Stats.SetBase(StatId.MaxHealth, 1e6f);
        levy.RestoreFullHealth();
        rig.World.Combat.Deal(null, levy, DamageType.True, 1e6f * (1f - left));
        for (int t = 0; t < 30; t++)
        {
            rig.Step();
            if (rig.Me.Order.Type == OrderType.Attack && rig.Me.Order.Target == levy.Id) return true;
        }
        return false;
    }

    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly World World;
        public readonly Unit Me;
        public readonly UtilityBot Bot;
        public readonly BotDriver Driver;

        public Rig(BotProfile profile)
        {
            var (s, bots) = BotMatchTests.Seat(1, seed: 4, (u, seat, phase) => new UtilityBot(u, seat, phase, profile));
            Session = s;
            World = s.World;
            Me = s.Team1[0];
            Bot = (UtilityBot)bots.First(b => b.Unit == Me.Id);
            Driver = new BotDriver(World, new IBot[] { Bot });
            Me.SkillPoints = 0;
            Me.Position = MatchFactoryTests.Content().Map.Centre;
        }

        public Unit Enemy(Vec2 offset, UnitRole role, float health, float max = 1000f)
        {
            Unit u = World.Units.Spawn(TeamId.Team2, Me.Position + offset, 0.5f);
            u.Role = role;
            u.Stats.SetBase(StatId.MaxHealth, max);
            u.RestoreFullHealth();
            if (health < max) World.Combat.Deal(null, u, DamageType.True, max - health);
            return u;
        }

        public void Step()
        {
            Driver.Think();
            Session.Match.Step();
        }

        public void Play(float seconds)
        {
            for (int i = 0; i < seconds * 30; i++) Step();
        }
    }

    /// <summary>Ticks from an enemy Claimant stepping out of the fog beside the bot to the bot attacking it.</summary>
    private static long Reaction(BotProfile profile, int offset)
    {
        var rig = new Rig(profile);
        Unit foe = rig.Session.Team2[0];
        foe.Position = foe.RespawnPoint;
        rig.Play(1f);
        for (int i = 0; i < offset; i++) rig.Step();
        long appeared = rig.World.Tick;
        foe.Position = rig.Me.Position + new Vec2(4f, 0f);
        for (int i = 0; i < 60; i++)
        {
            rig.Step();
            if (rig.Me.Order.Target == foe.Id) return rig.World.Tick - appeared;
        }
        return long.MaxValue;
    }

    [Test]
    public void A_slower_tier_reacts_later_to_an_enemy_stepping_out_of_the_fog()
    {
        var easy = new List<long>();
        var hard = new List<long>();
        var medium = new List<long>();
        for (int offset = 0; offset < 6; offset++) // every phase of the five-a-second think
        {
            easy.Add(Reaction(BotProfile.Easy, offset));
            medium.Add(Reaction(BotProfile.Medium, offset));
            hard.Add(Reaction(BotProfile.Hard, offset));
        }
        for (int i = 0; i < 6; i++)
        {
            Assert.That(hard[i], Is.GreaterThanOrEqualTo(BotProfile.Hard.ReactionTicks), "never faster than its reaction");
            Assert.That(medium[i], Is.GreaterThanOrEqualTo(hard[i]));
            Assert.That(easy[i], Is.GreaterThanOrEqualTo(medium[i]));
            Assert.That(easy[i], Is.GreaterThanOrEqualTo(BotProfile.Easy.ReactionTicks));
        }
        double gap = easy.Average() - hard.Average();
        TestContext.Progress.WriteLine($"mean reaction ticks: easy {easy.Average():F1}, medium {medium.Average():F1}, hard {hard.Average():F1}");
        Assert.That(gap, Is.InRange(27.0, 35.0), "about the thirty-one ticks between 1200 and 150 ms");
    }

    [Test]
    public void Easy_does_not_last_hit_it_hits_whatever_is_nearest_while_Hard_finishes_the_wounded()
    {
        foreach (BotProfile profile in new[] { BotProfile.Easy, BotProfile.Hard })
        {
            var rig = new Rig(profile);
            Unit fresh = rig.Enemy(new Vec2(2.5f, 0), UnitRole.Expendable, 1000f);
            Unit wounded = rig.Enemy(new Vec2(0, 4f), UnitRole.Expendable, 150f);
            rig.Play(1.5f); // Easy reacts in 1.2 s
            Assert.That(rig.Me.Order.Target, Is.EqualTo(profile == BotProfile.Easy ? fresh.Id : wounded.Id), profile.Tier.ToString());
        }
    }

    /// <summary>The ticks on which the bot started a cast, over <paramref name="seconds"/>, against a sturdy Levy in reach.</summary>
    private static List<long> Casts(BotProfile profile, float seconds)
    {
        var rig = new Rig(profile);
        rig.Me.SkillPoints = 3; // it learns its three basic abilities over its first three thinks
        rig.Me.Stats.SetBase(StatId.MaxResource, 1e5f);
        rig.Me.RestoreFullResource();
        rig.Enemy(new Vec2(4f, 0), UnitRole.Expendable, 1e6f, 1e6f);
        var casts = new List<long>();
        var wasReady = new bool[AbilitySlots.Ultimate + 1];
        for (int i = 0; i < seconds * 30; i++)
        {
            rig.Step();
            for (int slot = 0; slot <= AbilitySlots.Ultimate; slot++)
            {
                AbilitySlot a = rig.Me.Abilities[slot];
                bool ready = a.Definition != null && a.IsLearned && a.IsReady(rig.World.Tick);
                if (wasReady[slot] && !ready && a.IsLearned) casts.Add(rig.World.Tick);
                wasReady[slot] = ready;
            }
        }
        return casts;
    }

    [Test]
    public void Easy_leaves_six_seconds_between_casts_Medium_two_and_a_half_and_Hard_chains_them()
    {
        List<long> easy = Casts(BotProfile.Easy, 14f), medium = Casts(BotProfile.Medium, 14f), hard = Casts(BotProfile.Hard, 14f);
        TestContext.Progress.WriteLine($"casts: easy {string.Join(",", easy)}; medium {string.Join(",", medium)}; hard {string.Join(",", hard)}");
        Assert.That(hard.Count, Is.GreaterThanOrEqualTo(3), "Hard casts all three (and the first again off cooldown)");
        Assert.That(hard[2] - hard[0], Is.LessThan(30), "the three within a second");
        Assert.That(easy.Count, Is.EqualTo(3), "fourteen seconds is time for three casts six seconds apart");
        for (int i = 1; i < easy.Count; i++) Assert.That(easy[i] - easy[i - 1], Is.GreaterThanOrEqualTo(180));
        for (int i = 1; i < medium.Count; i++) Assert.That(medium[i] - medium[i - 1], Is.GreaterThanOrEqualTo(75));
        Assert.That(medium[2] - medium[0], Is.LessThan(easy[2] - easy[0]));
    }

    [Test]
    public void Each_tier_judges_its_health_against_where_it_retreats()
    {
        var easy = new BotProfile(BotTier.Easy, 0, 0f, 0.2f, 0f); // a braver variant: it should still fight at 21%
        foreach (BotProfile profile in new[] { easy, BotProfile.Medium })
        {
            var rig = new Rig(profile);
            rig.Enemy(new Vec2(3f, 0), UnitRole.Expendable, 1e6f, 1e6f);
            rig.Play(1f);
            Assert.That(rig.Bot.Reasoner.Current?.Name, Is.EqualTo("fight"));
            rig.World.Combat.Deal(null, rig.Me, DamageType.True, rig.Me.Health - rig.Me.Stats.Get(StatId.MaxHealth) * 0.21f); // 21% left, mid-fight
            rig.Play(1f);
            Assert.That(rig.Bot.Reasoner.Current?.Name, Is.EqualTo(profile == easy ? "fight" : "retreat"), profile.Tier.ToString());
        }
    }

    [Test]
    public void The_driver_feeds_each_bot_the_perception_its_reaction_allows()
    {
        var (s, _) = BotMatchTests.Seat(1, seed: 4);
        var seen = new Dictionary<int, long>();
        var bots = new IBot[]
        {
            new Spy(s.Team1[0].Id, 0, seen), new Spy(s.Team2[0].Id, 12, seen),
        };
        var driver = new BotDriver(s.World, bots);
        for (int i = 0; i < 40; i++)
        {
            driver.Think();
            s.Match.Step();
        }
        Assert.That(seen[0], Is.EqualTo(s.World.Tick - 1), "no reaction: this tick's perception");
        Assert.That(seen[12], Is.EqualTo(s.World.Tick - 1 - 12));
    }

    private sealed class Spy : IBot
    {
        private readonly Dictionary<int, long> _seen;
        public UnitId Unit { get; }
        public int ReactionTicks { get; }
        public Spy(UnitId unit, int reaction, Dictionary<int, long> seen) { Unit = unit; ReactionTicks = reaction; _seen = seen; }
        public void Think(BotContext context) => _seen[ReactionTicks] = context.Perception.Tick;
    }

    [Test]
    public void A_profile_must_make_sense()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new BotProfile(BotTier.Easy, -1, 0f, 0.3f, 0.5f));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new BotProfile(BotTier.Easy, 5, -1f, 0.3f, 0.5f));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new BotProfile(BotTier.Easy, 5, 0f, 1.3f, 0.5f));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new BotProfile(BotTier.Easy, 5, 0f, 0.3f, 2f));
    }
}
