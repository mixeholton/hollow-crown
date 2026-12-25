using System;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Tests.Core;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Scoring;

/// <summary>Kills, deaths and assists (docs/BLUEPRINT.md §2.2, Score).</summary>
public class MatchScoreTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit[] _ours = null!, _theirs = null!;
    private MatchScore Score => _world.Score;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 32, seed: 1);
        _match = new Match(_world, new ISimSystem[] { new StatusSystem(), new DeathSystem() });
        string[] picks = { "claimant.vesper", "claimant.wren", "claimant.brakka" };
        _ours = picks.Select((p, i) => Claimant(p, TeamId.Team1, new Vec2(10, 10 + 2 * i))).ToArray();
        _theirs = picks.Select((p, i) => Claimant(p, TeamId.Team2, new Vec2(14, 10 + 2 * i))).ToArray();
        Step(1);
    }

    private Unit Claimant(string id, TeamId team, Vec2 at) =>
        ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get(id), team, at);

    private Unit Levy(TeamId team)
    {
        Unit u = _world.Units.Spawn(team, new Vec2(12, 12), 0.4f);
        u.Stats.SetBase(Sim.Stats.StatId.MaxHealth, 300);
        u.RestoreFullHealth();
        return u;
    }

    private void Step(long ticks)
    {
        for (long i = 0; i < ticks; i++) _match.Step();
    }

    private void Hit(Unit by, Unit on) => _world.Combat.Deal(by, on, DamageType.True, 1f);

    private void Kill(Unit? by, Unit on)
    {
        Assert.That(_world.Combat.Deal(by, on, DamageType.True, 1e6f).Killed, Is.True);
        Step(1);
    }

    private (int Kills, int Deaths, int Assists) Line(Unit u) => (Score.Kills(u.Seat), Score.Deaths(u.Seat), Score.Assists(u.Seat));

    private static IEffect Effect(string effectJson)
    {
        string json = "{ \"schema\": 1, \"abilities\": [ { \"id\": \"test.ability\", \"maxRank\": 5, \"targeting\": " +
                      "{ \"type\": \"Unit\", \"range\": 10 }, \"cooldown\": 1, \"effects\": [ " + effectJson + " ] } ] }";
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return AbilityLibrary.Load(json, registry).Get("test.ability").Effects[0];
    }

    private void Cast(string effectJson, Unit by, Unit on) => Effect(effectJson).Apply(new EffectContext(_world, by, 1, on.Position, on));

    // ---------------- Seats ----------------

    [Test]
    public void Claimants_take_seats_in_the_order_they_join_and_no_one_else_does()
    {
        Assert.That(Score.SeatCount, Is.EqualTo(6));
        for (int i = 0; i < 3; i++)
        {
            Assert.That((_ours[i].Seat, Score.UnitAt(i), Score.TeamAt(i)), Is.EqualTo((i, _ours[i].Id, TeamId.Team1)));
            Assert.That((_theirs[i].Seat, Score.UnitAt(3 + i), Score.TeamAt(3 + i)), Is.EqualTo((3 + i, _theirs[i].Id, TeamId.Team2)));
        }
        Assert.That(Levy(TeamId.Team1).Seat, Is.EqualTo(MatchScore.NoSeat));
        Assert.Throws<ArgumentOutOfRangeException>(() => Score.Kills(6));
        Assert.Throws<ArgumentOutOfRangeException>(() => Score.Recent(0));
    }

    [Test]
    public void An_eleventh_Claimant_goes_uncounted()
    {
        for (int i = 0; i < 5; i++) Claimant("claimant.vesper", TeamId.Team1, new Vec2(30, 10 + 2 * i));
        Assert.That(Score.SeatCount, Is.EqualTo(MatchScore.MaxSeats));
        Unit last = Claimant("claimant.vesper", TeamId.Team2, new Vec2(30, 30));
        Assert.That(last.Seat, Is.EqualTo(MatchScore.NoSeat));
        Kill(_ours[0], last);
        Assert.That((Line(_ours[0]), Score.FallCount), Is.EqualTo(((0, 0, 0), 0)));
    }

    [Test]
    public void A_pool_slot_taken_again_does_not_inherit_the_seat()
    {
        UnitId gone = _ours[2].Id;
        _world.Units.Despawn(gone);
        Unit next = Levy(TeamId.Team1);
        Assert.That((next.Id.Index, next.Seat), Is.EqualTo((gone.Index, MatchScore.NoSeat)));
    }

    // ---------------- Who gets the kill ----------------

    [Test]
    public void The_killing_blow_gets_the_kill_even_over_a_later_hand()
    {
        Hit(_ours[2], _theirs[0]);
        Hit(_ours[1], _theirs[0]);
        Kill(_ours[1], _theirs[0]);
        Assert.That((Line(_ours[0]), Line(_ours[1]), Line(_ours[2])), Is.EqualTo(((0, 0, 0), (1, 0, 0), (0, 0, 1))));
        Assert.That((Line(_theirs[0]), Line(_theirs[1])), Is.EqualTo(((0, 1, 0), (0, 0, 0))));
        Fall f = Score.Recent(0);
        Assert.That((Score.FallCount, f.Tick, f.Victim, f.Killer, f.Assists), Is.EqualTo((1, _world.Tick, 3, 1, 1 << 2)));
        Step(5); // a body still lying there is not counted again
        Assert.That((Score.FallCount, Line(_theirs[0]).Deaths), Is.EqualTo((1, 1)));
    }

    [Test]
    public void A_Levys_killing_blow_gives_the_kill_to_the_last_enemy_Claimant_who_acted_on_the_victim()
    {
        Hit(_ours[2], _theirs[0]);
        Step(1);
        Hit(_ours[0], _theirs[0]);
        Step(1);
        Hit(_ours[1], _theirs[0]);
        Step(1);
        Hit(_ours[2], _theirs[1]); // someone else's fight
        Kill(Levy(TeamId.Team1), _theirs[0]);
        Assert.That((Line(_ours[0]), Line(_ours[1]), Line(_ours[2])), Is.EqualTo(((0, 0, 1), (1, 0, 0), (0, 0, 1))));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void With_no_Claimants_hand_in_it_a_death_is_no_ones_kill(bool levy)
    {
        _world.Combat.Heal(_theirs[1], _theirs[0], 1f); // no harm done: full health
        Cast("{ \"type\": \"Shield\", \"amount\": 1, \"duration\": 1 }", _theirs[1], _theirs[0]); // an ally's hand is no kill
        Kill(levy ? Levy(TeamId.Team1) : null, _theirs[0]);
        Assert.That(_ours.Concat(_theirs).Sum(u => Score.Kills(u.Seat) + Score.Assists(u.Seat)), Is.Zero);
        Assert.That((Line(_theirs[0]).Deaths, Score.Recent(0).Killer, Score.Recent(0).Assists), Is.EqualTo((1, MatchScore.NoSeat, 0)));
    }

    [Test]
    public void A_hand_in_it_counts_for_ten_seconds_and_not_a_tick_more()
    {
        Assert.That(MatchScore.CreditTicks, Is.EqualTo(300));
        Hit(_ours[0], _theirs[0]);
        Step(1);
        Hit(_ours[1], _theirs[1]);
        Step(MatchScore.CreditTicks - 2);
        // Deal now lands on the tick after: the blow and the death are counted at the end of the next step.
        long hitTick = _world.Tick - (MatchScore.CreditTicks - 1);
        Assert.That(hitTick, Is.EqualTo(1));
        Kill(null, _theirs[0]);
        Assert.That(Score.Recent(0).Killer, Is.EqualTo(0), "exactly ten seconds");
        Step(1);
        Kill(null, _theirs[1]);
        Assert.That(_world.Tick - 2, Is.EqualTo(MatchScore.CreditTicks + 1));
        Assert.That(Score.Recent(1).Killer, Is.EqualTo(MatchScore.NoSeat), "one tick more");
    }

    [Test]
    public void The_dead_get_their_kills_too_and_two_may_kill_each_other()
    {
        _world.Combat.Deal(_ours[0], _theirs[0], DamageType.True, 1e6f);
        _world.Combat.Deal(_theirs[0], _ours[0], DamageType.True, 1e6f); // a shot already in flight
        Step(1);
        Assert.That((Line(_ours[0]), Line(_theirs[0]), Score.FallCount), Is.EqualTo(((1, 1, 0), (1, 1, 0), 2)));
        Assert.That((Score.Recent(0).Victim, Score.Recent(1).Victim), Is.EqualTo((0, 3)), "in slot order");
    }

    [Test]
    public void A_new_life_owes_nothing_to_the_last()
    {
        Hit(_ours[1], _theirs[0]);
        Kill(_ours[0], _theirs[0]);
        Unit victim = _theirs[0];
        while (victim.IsDead) Step(1);
        Assert.That(_world.Tick, Is.LessThan(MatchScore.CreditTicks), "back inside the ten seconds");
        Kill(null, victim);
        Assert.That((Line(victim).Deaths, Score.Recent(1).Killer), Is.EqualTo((2, MatchScore.NoSeat)));
        Assert.That((Line(_ours[0]), Line(_ours[1])), Is.EqualTo(((1, 0, 0), (0, 0, 1))));
    }

    // ---------------- Who gets an assist ----------------

    private const string Area = "\"area\": { \"shape\": \"Circle\", \"radius\": 0.6 }"; // the aimed unit alone: they stand 2 m apart

    [TestCase("{ \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": 1 }")]
    [TestCase("{ \"type\": \"ApplyStatus\", \"status\": \"Slow\", \"magnitude\": 0.3, \"duration\": 1 }")]
    [TestCase("{ \"type\": \"ModifyStat\", \"stat\": \"armor\", \"kind\": \"Flat\", \"value\": -5, \"duration\": 1, \"affects\": \"Enemies\" }")]
    [TestCase("{ \"type\": \"Knockback\", \"distance\": 1, \"speed\": 10, " + Area + " }")]
    [TestCase("{ \"type\": \"MarkHour\", \"seconds\": 2, \"most\": 5, \"speed\": 30, \"onStrike\": [ { \"type\": \"Damage\", \"damageType\": \"Magic\", \"amount\": 1 } ] }")]
    public void Whatever_a_Claimant_does_to_the_victim_earns_an_assist(string effect)
    {
        Cast(effect, _ours[1], _theirs[0]);
        Kill(_ours[0], _theirs[0]);
        Assert.That((Line(_ours[1]), Line(_ours[2]), Score.Recent(0).Assists), Is.EqualTo(((0, 0, 1), (0, 0, 0), 1 << 1)));
    }

    [TestCase("{ \"type\": \"Heal\", \"amount\": 50 }")]
    [TestCase("{ \"type\": \"Shield\", \"amount\": 50, \"duration\": 1 }")]
    [TestCase("{ \"type\": \"ModifyStat\", \"stat\": \"attackDamage\", \"kind\": \"Flat\", \"value\": 5, \"duration\": 1, \"affects\": \"Allies\" }")]
    [TestCase("{ \"type\": \"Vow\", \"bindRange\": 6, \"range\": 9, \"duration\": 4, \"share\": 0.5, \"onKept\": [ { \"type\": \"Heal\", \"amount\": 1 } ] }")]
    public void Helping_the_killer_earns_an_assist_and_helping_another_does_not(string effect)
    {
        foreach (Unit u in _ours) _world.Combat.Deal(null, u, DamageType.True, 100f); // room to heal
        if (effect.Contains("Vow")) _ours[2].Position = new Vec2(60, 60); // so the vow binds the healer herself, and no one else is helped
        Cast(effect, _ours[1], _ours[0]);
        Kill(_ours[2], _theirs[1]);
        Assert.That(Line(_ours[1]), Is.EqualTo((0, 0, 0)), "she helped someone else");
        Kill(_ours[0], _theirs[0]);
        Assert.That((Line(_ours[1]), Line(_ours[2]), Line(_ours[0])), Is.EqualTo(((0, 0, 1), (1, 0, 0), (1, 0, 0))));
    }

    [Test]
    public void The_vow_helps_the_partner_too()
    {
        Cast("{ \"type\": \"Vow\", \"bindRange\": 6, \"range\": 9, \"duration\": 4, \"share\": 0.5, \"onKept\": [ { \"type\": \"Heal\", \"amount\": 1 } ] }", _ours[1], _ours[1]);
        Unit partner = _ours.Single(u => u.Id == _ours[1].Vow.Partner);
        Kill(partner, _theirs[0]);
        Assert.That((Line(partner), Line(_ours[1])), Is.EqualTo(((1, 0, 0), (0, 0, 1))));
    }

    [Test]
    public void A_heal_that_heals_nothing_earns_nothing_and_a_blow_a_shield_takes_whole_does()
    {
        _world.Combat.Heal(_ours[1], _ours[0], 50f); // at full health
        Cast("{ \"type\": \"Shield\", \"amount\": 500, \"duration\": 5 }", _theirs[1], _theirs[0]);
        Hit(_ours[2], _theirs[0]);
        Assert.That(_theirs[0].Shields.Total, Is.EqualTo(499f));
        Kill(_ours[0], _theirs[0]);
        Assert.That((Line(_ours[1]), Line(_ours[2])), Is.EqualTo(((0, 0, 0), (0, 0, 1))));
        Assert.That(Line(_theirs[1]), Is.EqualTo((0, 0, 0)), "helping the victim is no assist");
    }

    [Test]
    public void Assists_run_out_after_ten_seconds_too()
    {
        Hit(_ours[1], _theirs[0]);
        Cast("{ \"type\": \"Shield\", \"amount\": 50, \"duration\": 1 }", _ours[2], _ours[0]);
        Step(MatchScore.CreditTicks);
        Kill(_ours[0], _theirs[0]);
        Assert.That((Line(_ours[0]), Line(_ours[1]), Line(_ours[2])), Is.EqualTo(((1, 0, 0), (0, 0, 0), (0, 0, 0))));
    }

    // ---------------- The last deaths, the hash, a whole match ----------------

    [Test]
    public void The_last_eight_deaths_are_kept_oldest_first()
    {
        for (int n = 0; n < 11; n++)
        {
            Unit victim = _theirs[n % 3];
            while (victim.IsDead) Step(1);
            Kill(_ours[n % 2], victim);
            Assert.That((Score.FallCount, Score.RecentFalls), Is.EqualTo((n + 1, Math.Min(n + 1, MatchScore.MaxFalls))));
        }
        for (int i = 0; i < MatchScore.MaxFalls; i++)
        {
            int n = 3 + i;
            Assert.That((Score.Recent(i).Victim, Score.Recent(i).Killer), Is.EqualTo((3 + n % 3, n % 2)), $"death {n}");
            if (i > 0) Assert.That(Score.Recent(i).Tick, Is.GreaterThan(Score.Recent(i - 1).Tick));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => Score.Recent(MatchScore.MaxFalls));
    }

    [Test]
    public void Who_acted_on_whom_is_in_the_state_hash()
    {
        ulong Hash() => new StateHasher().Hash(_world);
        ulong before = Hash();
        _world.Combat.Heal(_ours[1], _ours[0], 50f); // nothing healed, nothing noted
        Assert.That(Hash(), Is.EqualTo(before));
        Effect("{ \"type\": \"Knockback\", \"distance\": 1, \"speed\": 10, " + Area + " }")
            .Apply(new EffectContext(_world, _ours[1], 1, _theirs[0].Position, null));
        _theirs[0].Displacement.Clear(); // the push undone: only the note remains
        Assert.That(Hash(), Is.Not.EqualTo(before));
    }

    [Test]
    public void Counting_allocates_nothing()
    {
        Assert.That(Allocations.Fewest(() =>
        {
            Hit(_ours[1], _theirs[0]);
            _world.Combat.Deal(_ours[0], _theirs[0], DamageType.True, 1e6f);
            Step(600);
        }), Is.Zero);
        Assert.That(Score.FallCount, Is.EqualTo(3));
    }

    [Test]
    public void Over_a_bot_match_the_books_balance()
    {
        var match = new LiveMatch(seed: 6);
        match.Step(12 * 60 * 30);
        MatchScore score = match.World.Score;
        Assert.That(score.SeatCount, Is.EqualTo(10));
        int kills = 0, deaths = 0, assists = 0;
        for (int i = 0; i < 10; i++)
        {
            kills += score.Kills(i);
            deaths += score.Deaths(i);
            assists += score.Assists(i);
        }
        TestContext.Out.WriteLine($"{match.World.Tick} ticks: {kills} kills, {deaths} deaths, {assists} assists");
        Assert.That(deaths, Is.EqualTo(score.FallCount));
        Assert.That(kills, Is.InRange(1, deaths));
        Assert.That(assists, Is.InRange(1, 4 * kills));
    }
}
