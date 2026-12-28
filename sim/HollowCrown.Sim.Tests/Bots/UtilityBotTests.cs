using System.Linq;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// The utility bot on the real map (docs/BLUEPRINT.md §6.1): what it weighs that the Dummy's fixed rules do not.
/// Tier differences (reaction, combos, last-hitting) are in <see cref="TierTests"/>.
/// Each test puts Team 1's Claimant mid-map, away from every Bulwark, with enemies placed by hand.
/// </summary>
public class UtilityBotTests
{
    /// <summary>Medium's judgement with no reaction delay and no pause between casts: these tests are about what it decides, not how fast.</summary>
    internal static readonly BotProfile Instant = new BotProfile(BotTier.Medium, 0, 0f, BotProfile.Medium.RetreatAt, BotProfile.Medium.Focus);

    private MatchSession _s = null!;
    private World _world = null!;
    private Unit _me = null!;
    private UtilityBot _bot = null!;
    private BotDriver _driver = null!;
    private Vec2 _centre;

    [SetUp]
    public void SetUp()
    {
        var (s, bots) = BotMatchTests.Seat(1, seed: 4, (u, seat, phase) => new UtilityBot(u, seat, phase, Instant));
        _s = s;
        _world = s.World;
        _me = s.Team1[0];
        _bot = (UtilityBot)bots.First(b => b.Unit == _me.Id);
        _driver = new BotDriver(_world, new IBot[] { _bot });
        _s.Team2[0].Position = s.Team2[0].RespawnPoint; // the enemy Claimant stays home unless a test moves it
        BotSkillsAside();
        _centre = MatchFactoryTests.Content().Map.Objectives.Single(o => o.Kind == ObjectiveKind.Crown).Position;
        _me.Position = _centre;
        Assert.That(_world.Navigation!.IsOpen(_me.Position), Is.True, "the test spot is open ground");
    }

    /// <summary>Skill points and shopping happen on every think; spend them first so tests see only decisions.</summary>
    private void BotSkillsAside() => _me.SkillPoints = 0;

    private Unit Enemy(Vec2 offset, UnitRole role, float health, float max = 1000f)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, _me.Position + offset, 0.5f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, max);
        u.RestoreFullHealth();
        if (health < max) _world.Combat.Deal(null, u, DamageType.True, max - health);
        return u;
    }

    private void Hurt(Unit u, float share) =>
        _world.Combat.Deal(null, u, DamageType.True, u.Stats.Get(StatId.MaxHealth) * share);

    /// <summary>Plays <paramref name="seconds"/> with only the bot thinking.</summary>
    private void Play(float seconds)
    {
        for (int i = 0; i < seconds * 30; i++)
        {
            _driver.Think();
            _s.Match.Step();
        }
    }

    [Test]
    public void It_finishes_a_wounded_Levy_before_a_fresh_one_that_stands_nearer()
    {
        Unit fresh = Enemy(new Vec2(2.5f, 0), UnitRole.Expendable, 1000f);
        Unit wounded = Enemy(new Vec2(0, 4f), UnitRole.Expendable, 150f);
        Play(0.5f);
        Assert.That(_me.Order.Target, Is.EqualTo(wounded.Id), "the Dummy would hit the nearest");
        Assert.That(fresh.Health, Is.EqualTo(1000f));
    }

    [Test]
    public void It_trades_with_a_Claimant_rather_than_farm_a_wounded_Levy_beside_it()
    {
        Unit foe = Enemy(new Vec2(4f, 0), UnitRole.Claimant, _me.Health, _me.Stats.Get(StatId.MaxHealth));
        Enemy(new Vec2(0, 4f), UnitRole.Expendable, 100f);
        Play(0.5f);
        Assert.That(_bot.Reasoner.CurrentTarget, Is.EqualTo(foe.Id));
    }

    [Test]
    public void It_takes_an_even_fight_with_a_Claimant()
    {
        Unit foe = Enemy(new Vec2(4f, 0), UnitRole.Claimant, _me.Health, _me.Stats.Get(StatId.MaxHealth));
        Play(0.5f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("fight"));
        Assert.That(_bot.Reasoner.CurrentTarget, Is.EqualTo(foe.Id));
    }

    /// <summary>Odo and Fen weigh as the mean of their two healths: whichever falls, both do.</summary>
    [Test]
    public void Two_bodies_of_one_are_one_to_fight()
    {
        Unit odo = global::HollowCrown.Sim.Claimants.ClaimantSetup.Spawn(_world, MatchFactoryTests.Content().Claimants.Get("claimant.odo"), TeamId.Team2, _me.Position + new Vec2(4f, 0f));
        float max = _me.Stats.Get(StatId.MaxHealth);
        odo.Stats.SetBase(StatId.MaxHealth, max);
        odo.RestoreFullHealth();
        Enemy(new Vec2(4.5f, -1.5f), UnitRole.Claimant, max, max);
        var odds = typeof(UtilityBot).GetMethod("Odds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        float share = 0f;
        var ask = new Asks(_me.Id, c =>
        {
            for (int i = 0; i < c.Perception.Count; i++)
                if (c.Perception[i].Id == odo.Id) share = (float)odds.Invoke(null, new object[] { c, i })!;
        });
        var driver = new BotDriver(_world, new IBot[] { ask });
        for (int i = 0; i < 12; i++)
        {
            driver.Think();
            _s.Match.Step();
        }
        Assert.That(share, Is.EqualTo(1f / (2f + (odo.HealthShare + odo.BodyAt(1)!.HealthShare) / 2f)).Within(0.02f));
    }

    private sealed class Asks : IBot
    {
        private readonly System.Action<BotContext> _what;
        public Asks(UnitId unit, System.Action<BotContext> what) => (Unit, _what) = (unit, what);
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public void Think(BotContext context) => _what(context);
    }

    [Test]
    public void It_will_not_take_one_against_three()
    {
        float max = _me.Stats.Get(StatId.MaxHealth);
        Unit a = Enemy(new Vec2(4f, 0), UnitRole.Claimant, max, max);
        Unit b = Enemy(new Vec2(4.5f, 1f), UnitRole.Claimant, max, max);
        Unit c = Enemy(new Vec2(4.5f, -1f), UnitRole.Claimant, max, max);
        Unit levy = Enemy(new Vec2(2.5f, 0f), UnitRole.Expendable, 100f);
        Play(0.5f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.Not.EqualTo("fight"), "the Dummy would charge in");
        Assert.That(new[] { a.Id, b.Id, c.Id, levy.Id }, Has.No.Member(_me.Order.Target),
            "not even the easy Levy: the three would kill it while it farms");
    }

    [Test]
    public void With_friends_beside_it_one_against_three_becomes_three_against_three()
    {
        float max = _me.Stats.Get(StatId.MaxHealth);
        Unit a = Enemy(new Vec2(4f, 0), UnitRole.Claimant, max, max);
        Enemy(new Vec2(4.5f, 1f), UnitRole.Claimant, max, max);
        Enemy(new Vec2(4.5f, -1f), UnitRole.Claimant, max, max);
        foreach (float y in new[] { 1f, -1f })
        {
            Unit friend = _world.Units.Spawn(TeamId.Team1, _me.Position + new Vec2(0, y), 0.5f);
            friend.Role = UnitRole.Claimant;
            friend.Stats.SetBase(StatId.MaxHealth, max);
            friend.RestoreFullHealth();
        }
        Play(0.5f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("fight"));
        Assert.That(_bot.Reasoner.CurrentTarget, Is.EqualTo(a.Id), "the nearest of an even three");
    }

    [TestCase(0, "fight")]
    [TestCase(8, "hold the lane")]
    public void An_even_fight_in_the_middle_of_the_enemys_Levies_is_not_even(int levies, string expected)
    {
        float max = _me.Stats.Get(StatId.MaxHealth);
        Enemy(new Vec2(4f, 0), UnitRole.Claimant, max, max);
        for (int i = 0; i < levies; i++) Levy(TeamId.Team2, new Vec2(5f, i - levies / 2f + 1.5f)); // none in the bush south of the road
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo(expected));
    }

    [Test]
    public void Levies_of_its_own_make_a_fight_among_the_enemys_even_again()
    {
        float max = _me.Stats.Get(StatId.MaxHealth);
        Unit foe = Enemy(new Vec2(4f, 0), UnitRole.Claimant, max, max);
        for (int i = 0; i < 8; i++)
        {
            Levy(TeamId.Team2, new Vec2(5f, i - 4f));
            Levy(TeamId.Team1, new Vec2(1f, i - 4f));
        }
        Play(0.3f);
        Assert.That(_bot.Reasoner.CurrentTarget, Is.EqualTo(foe.Id));
    }

    [Test]
    public void A_whole_wave_with_no_Claimant_in_it_is_still_there_to_farm()
    {
        for (int i = 0; i < 6; i++) Levy(TeamId.Team2, new Vec2(4f, i - 3f));
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("fight"));
    }

    [Test]
    public void Claimants_count_further_from_the_fight_than_Levies_do()
    {
        float max = _me.Stats.Get(StatId.MaxHealth);
        Enemy(new Vec2(1.5f, 0), UnitRole.Claimant, max, max);
        Unit more = _me;
        for (int i = 0; i < 3; i++) more = Enemy(new Vec2(1.5f - LevySystem.AcquireRange - 1.5f, i - 1f), UnitRole.Claimant, max, max);
        Play(0.3f);
        Assert.That(_world.CanSee(TeamId.Team1, more), Is.True);
        Assert.That(_bot.Reasoner.Current?.Name, Is.Not.EqualTo("fight"), "three more are a few steps away");
    }

    [Test]
    public void Levies_too_far_from_the_fight_to_join_it_do_not_count()
    {
        float max = _me.Stats.Get(StatId.MaxHealth);
        Unit foe = Enemy(new Vec2(1.5f, 0), UnitRole.Claimant, max, max);
        Unit levy = _me;
        for (int i = 0; i < 16; i++) levy = Levy(TeamId.Team2, new Vec2(1.5f - LevySystem.AcquireRange - 1.5f, (i - 8f) * 0.25f));
        Play(0.3f);
        Assert.That(_world.CanSee(TeamId.Team1, levy), Is.True);
        Assert.That(_bot.Reasoner.CurrentTarget, Is.EqualTo(foe.Id));
    }

    [TestCase(UnitRole.Claimant, false)]
    [TestCase(UnitRole.Expendable, true)]
    public void Under_an_enemy_Bulwark_with_Levies_to_take_the_shots_it_fights_Levies_but_no_Claimant(UnitRole role, bool fights)
    {
        // Hurting a Claimant there turns the Bulwark on whoever did it, Levies or not (Ai/BulwarkSystem).
        Unit? tower = null;
        foreach (Unit u in _world.Units)
            if (tower == null && u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2 && !u.IsInvulnerable) tower = u;
        Vec2 lane = (_centre - tower!.Position).Normalized;
        _me.Position = tower.Position + lane * 9f;
        float max = _me.Stats.Get(StatId.MaxHealth);
        Unit foe = Enemy(lane * -3f, role, max * 0.5f, max);
        for (int i = 0; i < 3; i++) Levy(TeamId.Team1, lane * -2f + new Vec2(0, i));
        TeamPerception seen = _driver.Perception(TeamId.Team1);
        Play(0.3f);
        Assert.That(BotSkills.Covered(seen, TeamId.Team1, foe.Position), Is.False, "the Levies tank it");
        Assert.That(BotSkills.Covered(seen, TeamId.Team1, foe.Position, drawsFire: true), Is.True);
        Play(0.3f);
        Assert.That(_bot.Reasoner.CurrentTarget == foe.Id, Is.EqualTo(fights));
    }

    private Unit Levy(TeamId team, Vec2 offset)
    {
        Unit u = _world.Units.Spawn(team, _me.Position + offset, 0.4f);
        u.Role = UnitRole.Expendable;
        u.Brain.AssignLevy(MatchFactoryTests.Content().Map.Lanes[0], team);
        u.Stats.SetBase(StatId.MaxHealth, 450f);
        u.RestoreFullHealth();
        return u;
    }

    [Test]
    public void It_goes_for_a_Claimant_it_can_finish_even_when_outnumbered()
    {
        float max = _me.Stats.Get(StatId.MaxHealth);
        Unit dying = Enemy(new Vec2(3f, 0), UnitRole.Claimant, max * 0.05f, max);
        Enemy(new Vec2(6f, 1f), UnitRole.Claimant, max * 0.5f, max);
        Play(0.5f);
        Assert.That(_bot.Reasoner.CurrentTarget, Is.EqualTo(dying.Id), "the odds count health, and the kill is worth it");
    }

    [Test]
    public void Low_and_alone_it_recalls_and_with_a_Claimant_near_it_walks_home()
    {
        Hurt(_me, 0.85f);
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("retreat"));
        Assert.That(_me.Order.Type, Is.EqualTo(OrderType.Recall));

        Enemy(new Vec2(5f, 0), UnitRole.Claimant, 100f); // walks up mid-channel
        Play(0.3f);
        Assert.That(_me.Order.Type, Is.EqualTo(OrderType.Move), "it gives up a recall the first hit would break anyway");
        Assert.That(Vec2.Distance(_me.Order.Point, _me.RespawnPoint), Is.LessThan(5f), "and walks home");
    }

    [Test]
    public void Low_and_hit_by_a_monster_it_walks_home_rather_than_start_a_recall_the_next_hit_breaks()
    {
        Play(0.1f); // past tick 0, which reads as "never hit"
        Hurt(_me, 0.85f);
        Unit wolf = _world.Units.Spawn(TeamId.Neutral, _me.Position + new Vec2(1f, 0), 0.5f);
        _world.Combat.Deal(wolf, _me, DamageType.Physical, 1f); // a hit just now
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("retreat"));
        Assert.That(_me.Order.Type, Is.EqualTo(OrderType.Move));
        for (int i = 0; i < 3 * 30; i++)
        {
            _driver.Think();
            _s.Match.Step();
        }
        Assert.That(_me.Order.Type, Is.EqualTo(OrderType.Recall), "two seconds after the last hit it recalls");
    }

    [Test]
    public void It_heals_in_the_fountain_until_nearly_whole_then_heads_out()
    {
        _me.Position = _me.RespawnPoint;
        Hurt(_me, 0.6f);
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("heal"));
        float max = _me.Stats.Get(StatId.MaxHealth);
        for (int i = 0; i < 30 * 30 && _bot.Reasoner.Current?.Name == "heal"; i++)
        {
            _driver.Think();
            _s.Match.Step();
        }
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("hold the lane"));
        Assert.That(_me.Health / max, Is.GreaterThan(0.97f), "it waited to be nearly whole");
    }

    [Test]
    public void A_retreat_that_reaches_the_fountain_turns_into_healing_not_a_recall()
    {
        Hurt(_me, 0.8f);
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("retreat"), "committed: the bonus is on retreating");
        _me.Position = _me.RespawnPoint; // as if it had walked in
        _world.Commands.Enqueue(HollowCrown.Sim.Commands.Command.Stop(_me.Id));
        _s.Match.Step();
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("heal"));
        Assert.That(_me.Order.Type, Is.Not.EqualTo(OrderType.Recall));
    }

    [Test]
    public void At_full_health_with_nothing_to_fight_it_holds_the_lane()
    {
        _me.Position = _centre + new Vec2(6f, 0f); // off the point it is to hold
        Unit far = Enemy(new Vec2(-9.5f, 2.5f), UnitRole.Expendable, 100f); // in sight, out of reach, toward home
        Assert.That(BotSkills.Covered(_driver.Perception(TeamId.Team1), TeamId.Team1, far.Position), Is.False, "no tower decides this");
        Play(0.3f);
        Assert.That(Enumerable.Range(0, _driver.Perception(TeamId.Team1).Count)
            .Any(i => _driver.Perception(TeamId.Team1)[i].Id == far.Id && _driver.Perception(TeamId.Team1)[i].Visible), Is.True, "it can see it");
        Assert.That(_me.Order.Target, Is.Not.EqualTo(far.Id));
        Assert.That(_bot.Reasoner.Current?.Name, Is.EqualTo("hold the lane"));
        Assert.That(_me.Order.Type, Is.EqualTo(OrderType.Move));
    }

    [Test]
    public void Dead_it_forgets_what_it_was_doing()
    {
        Enemy(new Vec2(3f, 0), UnitRole.Expendable, 500f);
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current, Is.Not.Null);
        _world.Combat.Deal(null, _me, DamageType.True, 1e6f);
        Play(0.3f);
        Assert.That(_bot.Reasoner.Current, Is.Null);
    }
}
