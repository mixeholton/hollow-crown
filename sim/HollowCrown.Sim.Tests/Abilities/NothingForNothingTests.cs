using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Abilities;

/// <summary>
/// No ability takes mana and its cooldown where it could only come to nothing (docs/BLUEPRINT.md §5): it cannot be aimed
/// there, or it is dropped before it costs anything. A miss is another matter.
/// </summary>
public class NothingForNothingTests
{
    private const int VowSlot = 1, RiseSlot = 2, TurncloakSlot = 2, GuardSlot = 2;

    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly Lane Road = new Lane("road", new[] { new Vec2(5, 64), new Vec2(215, 64) });

    private World _world = null!;
    private Match _match = null!;
    private Unit _me = null!;

    private void Seat(string who)
    {
        MatchConfig config = MatchConfig.Standard(1, 5);
        config.Team1 = new[] { who };
        MatchSession s = MatchFactory.Create(Content, config);
        (_world, _match, _me) = (s.World, s.Match, s.Team1[0]);
        _me.Position = new Vec2(100f, 64f); // the fountain would give the mana back
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) _me.Abilities.Learn(slot);
        _me.RestoreFullResource();
    }

    private Unit Put(TeamId team, float off, UnitRole role = UnitRole.Claimant)
    {
        Unit u = _world.Units.Spawn(team, _me.Position + new Vec2(0f, off), 0.5f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 1e4f);
        u.RestoreFullHealth();
        if (role == UnitRole.Expendable) u.Brain.AssignLevy(Road, team);
        return u;
    }

    private void Dig(Unit who, float off)
    {
        foreach (IEffect dig in Content.Abilities.Get("wilmot.dig").Effects) dig.Apply(new EffectContext(_world, who, 1, _me.Position + new Vec2(off, 0f), null));
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    /// <summary>Casts it, and whether that cost anything within a second.</summary>
    private bool Costs(int slot, Unit? at = null, Vec2? ground = null)
    {
        float mana = _me.Resource;
        _world.Commands.Enqueue(Command.Cast(_me.Id, slot, at?.Position ?? ground ?? _me.Position, at?.Id ?? UnitId.None));
        Run(20);
        bool ready = _me.Abilities[slot].IsReady(_world.Tick), paid = _me.Resource < mana;
        if (mana > 0f) Assert.That(paid, Is.EqualTo(!ready), "both or neither");
        return !ready;
    }

    private static IEnumerable<string> Aimed()
    {
        for (int i = 0; i < Content.Claimants.Count; i++)
            foreach (AbilityDefinition a in Content.Claimants[i].Abilities)
                if (a.Targeting.Type == TargetingType.Unit) yield return a.Id;
    }

    /// <summary>With everybody hurt, so that a healer has something to heal, and a friend beside.</summary>
    [TestCaseSource(nameof(Aimed))]
    public void On_whomever_it_can_be_aimed_at_it_does_something(string ability)
    {
        ClaimantDefinition who = Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i]).First(c => c.Abilities.Any(a => a.Id == ability));
        AbilityDefinition def = Content.Abilities.Get(ability);
        int fits = 0;
        for (int kind = 0; kind < 8; kind++)
        {
            Seat(who.Id);
            Unit friend = Put(TeamId.Team1, 1.5f), levy = Put(TeamId.Team1, -1.5f, UnitRole.Expendable), foe = Put(TeamId.Team2, 2.5f), theirs = Put(TeamId.Team2, -2.5f, UnitRole.Expendable);
            Unit own = Post(TeamId.Team1), post = Post(TeamId.Team2);
            _match.Step();
            foreach (Unit u in new[] { friend, levy, foe, theirs, _me, own, post }) _world.Combat.Deal(null, u, DamageType.True, 60f);
            Unit at = new[] { friend, levy, foe, theirs, _me, own, post, friend }[kind];
            if (at == own || at == post) _me.Position = at.Position + new Vec2(0f, at.Radius + 1f);
            Run(3); // seen
            if (!CastRules.TryResolveAim(_world, _me, def, at.Position, at.Id, out Vec2 point, out Unit? target)) continue;
            fits++;
            var ctx = new EffectContext(_world, _me, 1, point, target);
            if (def.Need != null && !def.Need.IsMet(ctx)) continue;
            ulong before = new StateHasher().Hash(_world);
            foreach (IEffect effect in def.Effects) effect.Apply(ctx);
            Assert.That(new StateHasher().Hash(_world), Is.Not.EqualTo(before), $"on number {kind}");
        }
        Assert.That(fits, Is.GreaterThan(0));

        Unit Post(TeamId team)
        {
            foreach (Unit u in _world.Units) if (u.Role == UnitRole.Structure && u.Team == team) return u;
            throw new System.InvalidOperationException("no Bulwark");
        }
    }

    [Test]
    public void These_need_something_there_and_no_others()
    {
        var found = Enumerable.Range(0, Content.Claimants.Count).SelectMany(i => Content.Claimants[i].Abilities).Where(a => a.Need != null).Select(a => a.Id);
        Assert.That(found, Is.EquivalentTo(new[] { "wren.vow", "wilmot.up_again", "sidony.the_other_one" }));
        for (int i = 0; i < Content.Spells.Count; i++) Assert.That(Content.Spells[i].Need, Is.Null);
    }

    [Test]
    public void Wilmot_goes_down_only_where_he_can_come_up()
    {
        Seat("claimant.wilmot");
        Unit foe = Put(TeamId.Team2, -9f);
        Assert.That(Costs(RiseSlot), Is.False, "no grave");
        Dig(foe, 3f);
        Dig(_me, 14.2f);
        Assert.That(Costs(RiseSlot), Is.False, "the enemy's, and one too far");
        Dig(_me, 13.8f);
        Vec2 from = _me.Position;
        Assert.That((Costs(RiseSlot), Vec2.Distance(from, _me.Position) > 13f), Is.EqualTo((true, true)));
    }

    [Test]
    public void A_grave_filled_in_while_he_winds_up_costs_him_nothing()
    {
        Seat("claimant.wilmot");
        Dig(_me, 5f);
        float mana = _me.Resource;
        _world.Commands.Enqueue(Command.Cast(_me.Id, RiseSlot, _me.Position));
        Run(3);
        Assert.That(_me.Casting.IsActive, Is.True);
        UnitId grave = UnitId.None;
        foreach (Unit u in _world.Units) if (u.Summon.Kind == SummonKind.Grave) grave = u.Id;
        _world.Units.Despawn(grave);
        Run(15);
        Assert.That((_me.Casting.IsActive, _me.Act.Kind == UnitActKind.Cast, _me.Abilities[RiseSlot].IsReady(_world.Tick), _me.Resource >= mana), Is.EqualTo((false, false, true, true)));
    }

    [Test]
    public void What_cannot_be_cast_does_not_stop_a_walk()
    {
        Seat("claimant.wilmot");
        _world.Commands.Enqueue(Command.Move(_me.Id, _me.Position + new Vec2(30f, 0f)));
        Run(5);
        float x = _me.Position.X;
        _world.Commands.Enqueue(Command.Cast(_me.Id, RiseSlot, _me.Position));
        for (int i = 0; i < 9; i++)
        {
            _match.Step();
            Assert.That(_me.Casting.IsActive, Is.False, "not even begun");
        }
        Assert.That(_me.Position.X - x, Is.GreaterThan(0.8f), "he walked on");
        Assert.That(Costs(RiseSlot), Is.False);
        Assert.That(_me.Order.Type, Is.EqualTo(OrderType.Move));
    }

    [Test]
    public void Wren_vows_with_whoever_is_near_and_not_with_herself()
    {
        Seat("claimant.wren");
        Unit friend = Put(TeamId.Team1, 9f), foe = Put(TeamId.Team2, 1f);
        Assert.That(Costs(VowSlot, _me), Is.False, "nobody within 6 m");
        friend.Position = _me.Position + new Vec2(0f, 7.3f);
        Assert.That((Costs(VowSlot, friend), _me.Vow.IsActive, friend.Vow.IsActive), Is.EqualTo((true, true, true)), "over 6 m from anybody, and she reaches it");

        Seat("claimant.wren");
        friend = Put(TeamId.Team1, 5f);
        Assert.That((Costs(VowSlot, _me), _me.Vow.IsActive, friend.Vow.IsActive), Is.EqualTo((true, true, true)));

        Seat("claimant.wren");
        friend = Put(TeamId.Team1, 6f);
        Unit third = Put(TeamId.Team1, 9f);
        Assert.That((Costs(VowSlot, friend), _me.Vow.IsActive, third.Vow.IsActive), Is.EqualTo((true, false, true)), "the nearest to him, while there is one");
    }

    [Test]
    public void Turncloak_is_for_a_Levy_of_ones_own_and_the_guard_for_another()
    {
        Seat("claimant.kesh");
        Unit friend = Put(TeamId.Team1, 2f), theirs = Put(TeamId.Team2, -2f, UnitRole.Expendable);
        foreach (Unit at in new[] { friend, theirs, _me }) Assert.That(Costs(TurncloakSlot, at), Is.False);
        Unit rat = Put(TeamId.Team1, 1f);
        rat.Role = UnitRole.Expendable; // on nobody's road: no Levy
        Assert.That(Costs(TurncloakSlot, rat), Is.False);
        Assert.That(Costs(TurncloakSlot, Put(TeamId.Team1, 1f, UnitRole.Expendable)), Is.True);

        Seat("claimant.grael");
        friend = Put(TeamId.Team1, 2f);
        Assert.That(Costs(GuardSlot, _me), Is.False);
        Assert.That(Costs(GuardSlot, friend), Is.True);
    }
}
