using System;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>The last fifteen where their own tests did not look: clocks begun anew, the rank a passive has, the dead, and who has helped.</summary>
public class LastFifteenGapsTests
{
    private ClaimantRig _rig = null!;

    private void Kill(Unit unit) => _rig.World.Combat.Deal(null, unit, DamageType.True, 1e6f);
    private long Tick => _rig.World.Tick;

    private int Count(SummonKind kind)
    {
        int n = 0;
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == kind && !u.IsDead) n++;
        return n;
    }

    private Unit Claimant(Unit unit)
    {
        unit.Role = UnitRole.Claimant;
        return unit;
    }

    private Unit Summoned(string ability, float east)
    {
        IEffect summon = ClaimantCatalogueTests.Abilities().Get(ability).Effects.OfType<SummonEffect>().Single();
        summon.Apply(new EffectContext(_rig.World, _rig.Me, 1, V(east), null));
        foreach (Unit u in _rig.World.Units) if (u.Summon.Owner == _rig.Me.Id && u.Position == V(east)) return u;
        throw new InvalidOperationException("nothing was set down");
    }

    /// <summary>Were it otherwise, whoever is struck twice in a second would never pay for what ran into the cask.</summary>
    [Test]
    public void Blow_upon_blow_puts_off_no_drip()
    {
        _rig = new ClaimantRig("claimant.cuthbert");
        Unit foe = _rig.Foe(3f);
        _rig.World.Combat.Deal(foe, _rig.Me, DamageType.True, 100f);
        long first = _rig.Me.Cask.NextAt;
        _rig.Run(10);
        _rig.World.Combat.Deal(foe, _rig.Me, DamageType.True, 100f);
        Assert.That((_rig.Me.Cask.NextAt, first), Is.EqualTo((first, Tick - 10 + CaskState.DripTicks)));
        _rig.Run((int)(first - Tick) + 1);
        Assert.That(_rig.Me.Cask.Pool, Is.InRange(50f, 59f), "it has dripped");
    }

    [Test]
    public void The_wide_cask_is_shut_by_death()
    {
        _rig = new ClaimantRig("claimant.cuthbert");
        typeof(CaskState).GetMethod("OpenWide", Any)!.Invoke(_rig.Me.Cask, new object[] { 0.8f, Tick + 1000 });
        Assume.That(_rig.Me.Cask.WideUntil, Is.GreaterThan(Tick));
        Kill(_rig.Me);
        _rig.Run(2);
        Assert.That(_rig.Me.Cask.WideUntil, Is.Zero);
    }

    /// <summary>Were it otherwise, the faster he strikes the less his debts would grow.</summary>
    [Test]
    public void Loan_upon_loan_puts_off_no_interest()
    {
        _rig = new ClaimantRig("claimant.ambrose");
        Unit foe = _rig.Foe(4f);
        void Lend() => typeof(DebtState).GetMethod("Lend", Any)!.Invoke(foe.Debt, new object[] { _rig.Me, 20f, Tick });
        Lend();
        long due = foe.Debt.InterestAt;
        _rig.Run(10);
        Lend();
        Assert.That((foe.Debt.InterestAt, foe.Debt.Owed), Is.EqualTo((due, 40f)));
    }

    [Test]
    public void Calling_in_is_worth_what_the_deepest_in_debt_owes()
    {
        _rig = new ClaimantRig("claimant.ambrose");
        Unit much = Claimant(_rig.Foe(4f)), little = Claimant(_rig.Foe(5f));
        void Lend(Unit foe, float amount) => typeof(DebtState).GetMethod("Lend", Any)!.Invoke(foe.Debt, new object[] { _rig.Me, amount, Tick });
        Lend(much, 60f);
        Lend(little, 20f);
        _rig.Run(1);
        Assert.That(_rig.Me.LentOut, Is.EqualTo(60f));
    }

    [Test]
    public void The_chain_jerks_as_hard_as_the_rank_it_was_put_on_with()
    {
        float Jerked(int rank)
        {
            _rig = new ClaimantRig("claimant.godwin");
            Unit foe = _rig.Foe(3f);
            _rig.Land("godwin.shackle", _rig.Me, foe, rank);
            float health = foe.Health;
            foe.Position = V(4.5f);
            _rig.Run(1);
            return health - foe.Health;
        }
        Assert.That(Jerked(5) - Jerked(1), Is.EqualTo(85f - 25f).Within(0.1f));
    }

    [Test]
    public void The_likeness_is_not_broken_by_one_who_hides_in_a_Levy()
    {
        _rig = new ClaimantRig("claimant.griselda");
        Unit foe = Claimant(_rig.Foe(6f));
        _rig.Land("griselda.likeness", _rig.Me, foe);
        Assume.That(Count(SummonKind.Doll), Is.EqualTo(1));
        Vec2 at = default;
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Doll) at = u.Position;
        Unit friend = Claimant(_rig.World.Units.Spawn(TeamId.Team2, at, 0.5f)), levy = _rig.Foe(9f);
        friend.Stats.SetBase(StatId.MaxHealth, 5000);
        friend.RestoreFullHealth();
        var hide = ClaimantCatalogueTests.Abilities().Get("kesh.turncloak").Effects.OfType<HideInLevyEffect>().Single();
        typeof(HiddenState).GetMethod("Enter", Any)!.Invoke(friend.Hidden, new object[] { levy.Id, hide, 1, Tick + 1000 });
        Assume.That(friend.Hidden.IsActive, Is.True);
        _rig.Run((int)DollSystem.StandsTicks + 4);
        Assert.That(Count(SummonKind.Doll), Is.EqualTo(1));
    }

    [Test]
    public void An_enemy_treads_her_loaf_into_the_ground_hale_or_hurt_and_is_mended_by_none()
    {
        foreach (float hurt in new[] { 0f, 500f })
        {
            _rig = new ClaimantRig("claimant.beatrice");
            Summoned("beatrice.loaf", 4f);
            _rig.Run((int)LoafSystem.CoolTicks + 1);
            Unit foe = Claimant(_rig.Foe(4f));
            if (hurt > 0f) _rig.World.Combat.Deal(null, foe, DamageType.True, hurt);
            _rig.Run(2);
            Assert.That((Count(SummonKind.Loaf), foe.Health, foe.Stats.Get(StatId.MoveSpeed)), Is.EqualTo((0, 5000f - hurt, 3f)), $"hurt by {hurt}");
        }
    }

    [Test]
    public void Another_ploughman_s_furrow_is_another_furrow()
    {
        _rig = new ClaimantRig("claimant.dunstan");
        Unit foe = _rig.Foe(2f), other = _rig.Friend(0f, 0.2f);
        _rig.Land("dunstan.furrow", _rig.Me, foe);
        _rig.Run(4);
        Assume.That(foe.Furrow.IsIn(_rig.Me.Id, Tick), Is.True);
        Assert.That(foe.Furrow.IsIn(other.Id, Tick), Is.False);
        foe.Position = V(2f, 8f);
        _rig.Run((int)PloughEffect.PulseTicks + 2);
        Assert.That(foe.Furrow.IsIn(_rig.Me.Id, Tick), Is.False, "and whoever has stepped out is out");
    }

    [Test]
    public void Aimed_at_his_own_feet_he_ploughs_the_way_he_looks()
    {
        _rig = new ClaimantRig("claimant.dunstan");
        _rig.Me.Facing = new Vec2(1f, 0f);
        Unit foe = _rig.Foe(5f);
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("dunstan.furrow").Effects) effect.Apply(new EffectContext(_rig.World, _rig.Me, 1, _rig.Me.Position, null));
        _rig.Run(6);
        Assert.That(foe.Furrow.IsIn(_rig.Me.Id, Tick), Is.True);
    }

    [Test]
    public void Tapers_mend_by_ability_power_too()
    {
        _rig = new ClaimantRig("claimant.mabel");
        _rig.Me.Stats.SetBase(StatId.AbilityPower, 100f);
        Unit friend = Claimant(_rig.Friend(3f));
        _rig.Land("mabel.taper", _rig.Me, friend);
        Assert.That(friend.Taper.Amount, Is.EqualTo(17f).Within(1e-3f));
    }

    [Test]
    public void Death_puts_out_the_taper_and_stops_the_wheel()
    {
        _rig = new ClaimantRig("claimant.hugh");
        _rig.Land("mabel.every_candle", _rig.Friend(1f), _rig.Me);
        typeof(RollState).GetMethod("Grease", Any)!.Invoke(_rig.Me.Roll, new object[] { Tick + 1000, true });
        Assume.That((_rig.Me.Taper.IsLit, _rig.Me.Roll.IsFull), Is.EqualTo((true, true)));
        Kill(_rig.Me);
        _rig.Run(3);
        Assume.That(_rig.Me.IsDead, Is.True);
        Assert.That((_rig.Me.Taper.IsLit, _rig.Me.Roll.Metres), Is.EqualTo((false, 0f)));
    }

    [Test]
    public void Her_wire_grows_with_her_level()
    {
        float Hurt(int level)
        {
            _rig = new ClaimantRig("claimant.nell");
            global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(_rig.Me, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(level) - global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(6));
            Assume.That(_rig.Me.Stats.Level, Is.EqualTo(level));
            _rig.Me.Stats.SetBase(StatId.AttackDamage, 0f, 0f);
            Summoned("nell.snare", 4f);
            _rig.Run((int)SnareSystem.SetTicks + 1);
            Unit foe = Claimant(_rig.Foe(4f));
            _rig.Run(2);
            return 5000f - foe.Health;
        }
        Assert.That((Hurt(6), Hurt(11), Hurt(16)), Is.EqualTo((65f, 90f, 115f)).Within(0.1f));
    }

    /// <summary>A wire whose poacher has left the match snaps for nothing, and holds up no other wire.</summary>
    [Test]
    public void The_wire_of_one_who_is_gone_holds_nobody_and_keeps_no_other_from_it()
    {
        _rig = new ClaimantRig("claimant.nell");
        Unit gone = _rig.Friend(1f);
        IEffect summon = ClaimantCatalogueTests.Abilities().Get("nell.snare").Effects.OfType<SummonEffect>().Single();
        summon.Apply(new EffectContext(_rig.World, gone, 1, V(4f), null));
        Summoned("nell.snare", 8f);
        _rig.Run((int)SnareSystem.SetTicks + 1);
        Unit free = Claimant(_rig.Foe(4f)), held = Claimant(_rig.Foe(8f));
        _rig.Run(1);
        Assert.That((Count(SummonKind.Snare), _rig.Has(free, StatusKind.Root), _rig.Has(held, StatusKind.Root)), Is.EqualTo((0, false, true)));
    }

    [Test]
    public void A_unit_that_comes_after_a_baker_bakes_nothing()
    {
        var world = new World(1, seed: 7);
        Unit unit = global::HollowCrown.Sim.Claimants.ClaimantSetup.Spawn(world, ClaimantCatalogueTests.Roster().Get("claimant.beatrice"), TeamId.Team1, new Vec2(20f, 20f));
        Assume.That(unit.Bread, Is.Not.Null);
        world.Units.Despawn(unit.Id);
        Assert.That(world.Units.Spawn(TeamId.Team2, new Vec2(20f, 20f), 0.5f).Bread, Is.Null);
    }

    [Test]
    public void Whom_he_has_chained_and_another_kills_he_has_helped_to_kill()
    {
        var content = Setup.MatchFactoryTests.Content();
        var session = global::HollowCrown.Sim.Setup.MatchFactory.Create(content, new global::HollowCrown.Sim.Setup.MatchConfig
            { Team1 = new[] { "claimant.godwin", "claimant.quill", "claimant.agnes" }, Team2 = new[] { "claimant.brakka", "claimant.rook", "claimant.wren" } });
        for (int i = 0; i < 3; i++) session.Match.Step();
        World world = session.World;
        Unit godwin = session.Team1[0], quill = session.Team1[1], foe = session.Team2[0];
        content.Abilities.Get("godwin.shackle").Effects.OfType<ChainEffect>().Single().Apply(new EffectContext(world, godwin, 1, foe.Position, foe));
        world.Combat.Deal(quill, foe, DamageType.True, foe.Health + 1f);
        session.Match.Step();
        Assert.That((world.Score.Kills(quill.Seat), world.Score.Assists(godwin.Seat)), Is.EqualTo((1, 1)));
    }
}
