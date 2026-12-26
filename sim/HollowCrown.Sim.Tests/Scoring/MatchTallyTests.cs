using System.Linq;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Scoring;

/// <summary>What each Claimant did in a match, for the page at its end (M10).</summary>
public class MatchTallyTests
{
    private MatchSession _session = null!;
    private Unit _me = null!, _friend = null!, _foe = null!;

    private World World => _session.World;
    private SeatTally Of(Unit u) => World.Tally[u.Seat];

    [SetUp]
    public void SetUp()
    {
        _session = MatchFactory.Create(MatchFactoryTests.Content(), MatchConfig.Standard(3, 3));
        (_me, _friend, _foe) = (_session.Team1[0], _session.Team1[1], _session.Team2[0]);
        _session.Match.Step();
    }

    private Unit Structure(TeamId team)
    {
        foreach (Unit u in World.Units) if (u.Team == team && u.Role == UnitRole.Structure && !u.IsInvulnerable) return u;
        throw new AssertionException("none");
    }

    private Unit Levy(TeamId team, UnitRole role = UnitRole.Expendable)
    {
        Unit levy = World.Units.Spawn(team, _me.Position, 0.5f);
        levy.Role = role;
        levy.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 100);
        levy.RestoreFullHealth();
        levy.GoldBounty = 21;
        return levy;
    }

    [Test]
    public void Harm_is_counted_for_who_did_it_and_who_took_it()
    {
        _foe.Shields.Add(new global::HollowCrown.Sim.Stats.ModifierSource(9), 15f, 1000);
        DamageResult done = World.Combat.Deal(_me, _foe, DamageType.True, 40f);
        Assert.That((Of(_me).ToClaimants, Of(_foe).Taken, done.Absorbed), Is.EqualTo((40f, 40f, 15f)), "what the shield took too");
        Assert.That((Of(_me).ToBuildings, Of(_me).Taken, Of(_foe).ToClaimants), Is.EqualTo((0f, 0f, 0f)));

        World.Combat.Deal(null, _foe, DamageType.True, 5f);
        World.Combat.Deal(Structure(TeamId.Team1), _foe, DamageType.True, 6f);
        Assert.That((Of(_me).ToClaimants, Of(_foe).Taken), Is.EqualTo((40f, 51f)));

        World.Combat.Deal(_me, _friend, DamageType.True, 10f);
        World.Combat.Deal(_me, _me, DamageType.True, 10f);
        Assert.That((Of(_me).ToClaimants, Of(_me).Taken, Of(_friend).Taken), Is.EqualTo((40f, 0f, 0f)), "not among one's own");

        DamageResult stone = World.Combat.Deal(_me, Structure(TeamId.Team2), DamageType.True, 30f);
        World.Combat.Deal(_me, Levy(TeamId.Team2), DamageType.True, 30f);
        Assert.That((Of(_me).ToClaimants, Of(_me).ToBuildings, stone.HealthLost > 0f), Is.EqualTo((40f, stone.HealthLost + stone.Absorbed, true)), "a Levy is neither");
    }

    [Test]
    public void Health_given_back_is_counted_for_who_gave_it()
    {
        World.Combat.Deal(null, _friend, DamageType.True, 30f);
        World.Combat.Heal(_me, _friend, 20f);
        World.Combat.Heal(null, _friend, 4f);
        World.Combat.Heal(_me, _friend, 100f);
        Assert.That((Of(_me).Healed, Of(_friend).Healed), Is.EqualTo((26f, 0f)), "no more than was missing");
        World.Combat.Heal(Levy(TeamId.Team1), _friend, 100f);
        Assert.That(Enumerable.Range(0, 6).Sum(i => World.Tally[i].Healed), Is.EqualTo(26f));
    }

    [Test]
    public void Gold_is_all_that_was_paid_and_last_hits_are_what_had_a_bounty()
    {
        int start = Of(_me).Gold;
        Assert.That((start > 0, start), Is.EqualTo((true, _me.Gold)), "what one starts with");
        World.Combat.Deal(_me, Levy(TeamId.Team2), DamageType.True, 1000f);
        World.Combat.Deal(_me, Levy(TeamId.Team1), DamageType.True, 1000f); // a denial pays nothing
        _session.Match.Step();
        Assert.That((Of(_me).Gold - start, Of(_me).LastHits), Is.EqualTo((21, 1)));

        World.Combat.Deal(_friend, _foe, DamageType.True, 10f);
        World.Combat.Deal(_me, _foe, DamageType.True, 1e6f);
        _session.Match.Step();
        EconomyRulesPaid(start + 21);
        Assert.That(Of(_me).LastHits, Is.EqualTo(1), "a Claimant is a kill, no last hit");
        int earned = Of(_me).Gold;
        _me.GetType().GetProperty("Gold")!.SetValue(_me, 0); // spent
        _session.Match.Step();
        Assert.That(Of(_me).Gold, Is.EqualTo(earned));
    }

    private void EconomyRulesPaid(int before)
    {
        global::HollowCrown.Sim.Economy.EconomyRules rules = MatchFactoryTests.Content().Economy!;
        Assert.That(Of(_me).Gold - before, Is.EqualTo(rules.KillGold));
        Assert.That(Of(_friend).Gold - rules.StartingGold, Is.EqualTo(rules.AssistGold));
        Assert.That((_me.Gold, _friend.Gold), Is.EqualTo((Of(_me).Gold, Of(_friend).Gold)));
    }

    [Test]
    public void Nothing_in_the_match_hangs_on_it()
    {
        ulong before = new StateHasher().Hash(World);
        World.Combat.Heal(_me, _friend, 1f); // nobody is hurt
        typeof(MatchTally).GetMethod("Healed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(World.Tally, new object[] { _me, 50f });
        Assert.That((Of(_me).Healed, new StateHasher().Hash(World)), Is.EqualTo((50f, before)));
    }
}
