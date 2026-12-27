using System;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>When a bot plants its ballista, what it shoots at from there, and when it packs up (docs/BLUEPRINT.md §6.1).</summary>
public class BotStanceTests
{
    private sealed class Holder : IBot
    {
        public Holder(UnitId unit) { Unit = unit; }
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public bool Saw;
        public void Think(BotContext context) => Saw |= BotStance.Hold(context, true, -1, out _);
    }

    private MatchSession _session = null!;
    private Unit _me = null!, _foe = null!;
    private Holder _bot = null!;
    private BotDriver _driver = null!;

    /// <summary>Rook, or another, in the middle of the map, her ballista of the last rank, with one enemy Claimant so far to the east who does nothing.</summary>
    private void Stand(float away, string who = "claimant.rook", int rank = 3)
    {
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { who };
        _session = MatchFactory.Create(MatchFactoryTests.Content(), config);
        (_me, _foe) = (_session.Team1[0], _session.Team2[0]);
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < AbilitySlots.Ultimate; slot++) _me.Abilities.Learn(slot);
        for (int i = 0; i < rank; i++) _me.Abilities.Learn(AbilitySlots.Ultimate);
        _foe.Stats.SetBase(StatId.MaxHealth, 5000f);
        _foe.RestoreFullHealth();
        _me.Position = new Vec2(103f, 64f);
        Put(away);
        _bot = new Holder(_me.Id);
        _driver = new BotDriver(_session.World, new IBot[] { _bot });
    }

    private void Put(float away) => _foe.Position = new Vec2(103f + away, 64f);

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            _driver.Think();
            _session.Match.Step();
        }
    }

    [TestCase(9f, 1f, true)]
    [TestCase(6.5f, 1f, true)]
    [TestCase(5.5f, 1f, false, Description = "too near to stand still for")]
    [TestCase(12f, 1f, false, Description = "out of reach")]
    [TestCase(9f, 0.45f, false, Description = "too hurt")]
    public void It_plants_for_somebody_in_its_long_reach_and_nobody_near(float away, float health, bool plants)
    {
        Stand(away);
        if (health < 1f) _session.World.Combat.Deal(null, _me, DamageType.True, _me.Health * (1f - health));
        Run(12);
        Assert.That((_me.BallistaDeployed, _bot.Saw), Is.EqualTo((plants, plants)));
    }

    /// <summary>Of the first rank it reaches 8 m, no farther than a Bulwark.</summary>
    [TestCase(9f, false)]
    [TestCase(7.2f, true)]
    public void At_first_its_reach_is_shorter_and_it_knows(float away, bool plants)
    {
        Stand(away, rank: 1);
        Run(12);
        Assert.That(_me.BallistaDeployed, Is.EqualTo(plants));
    }

    [Test]
    public void Planted_it_shoots_from_where_it_stands_and_stays()
    {
        Stand(9f);
        Run(120);
        Assert.That((_me.BallistaDeployed, _me.Position, _foe.Health < 4900f), Is.EqualTo((true, new Vec2(103f, 64f), true)));
        Put(5f);
        Run(12);
        Assert.That(_me.BallistaDeployed, Is.True, "near, but not so near that packing would pay");
    }

    [TestCase("gone")]
    [TestCase("near")]
    [TestCase("hurt")]
    public void It_packs_up_when_nobody_is_left_when_somebody_is_upon_it_and_when_it_is_hurt(string why)
    {
        Stand(9f);
        Run(40);
        Assume.That(_me.BallistaDeployed, Is.True);
        if (why == "hurt") _session.World.Combat.Deal(null, _me, DamageType.True, _me.Health - 0.3f * _me.Stats.Get(StatId.MaxHealth));
        else Put(why == "gone" ? 14f : 3f);
        Run(12);
        Assert.That(_me.BallistaDeployed, Is.False);
        Run(3);
        Assert.That(_me.BallistaDeployed, Is.False, "and does not plant again at once");
    }

    /// <summary>Her bolt throws whom it hits a step and a half back: at the end of her reach that is out of it.</summary>
    [TestCase(9f, false)]
    [TestCase(7f, true)]
    public void It_throws_nobody_out_of_its_own_reach(float away, bool casts)
    {
        Stand(away);
        Run(30);
        Assert.That((_me.BallistaDeployed, _me.Abilities[0].IsReady(_session.World.Tick)), Is.EqualTo((true, !casts)));
    }

    [Test]
    public void Whoever_has_no_ballista_is_left_alone()
    {
        Stand(9f, "claimant.ilse");
        Run(12);
        Assert.That(_bot.Saw, Is.False);
    }
}
