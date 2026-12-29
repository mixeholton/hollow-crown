using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>The fifth five where their own tests did not look: stone, monsters, plates of clay, the dead, the hidden, and who has helped.</summary>
public class FifthFiveGapsTests
{
    private ClaimantRig _rig = null!;

    private void Kill(Unit unit) => _rig.World.Combat.Deal(null, unit, DamageType.True, 1e6f);

    private List<Unit> Of(SummonKind kind)
    {
        var found = new List<Unit>();
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == kind && !u.IsDead) found.Add(u);
        return found;
    }

    /// <summary>A slot that was a Smith's, a Gravedigger's or a Falconer's is nobody's when it is given out again.</summary>
    [Test]
    public void Nothing_of_them_is_left_in_a_unit_that_comes_after()
    {
        foreach (string who in new[] { "claimant.osric", "claimant.wilmot", "claimant.fulk" })
        {
            var world = new World(1, seed: 7);
            Unit unit = global::HollowCrown.Sim.Claimants.ClaimantSetup.Spawn(world, ClaimantCatalogueTests.Roster().Get(who), TeamId.Team1, new Vec2(20f, 20f));
            Assume.That((unit.Heat.Rule.Most > 0, unit.Burial.Rule != null, unit.Talons != null), Is.EqualTo((who == "claimant.osric", who == "claimant.wilmot", who == "claimant.fulk")));
            world.Units.Despawn(unit.Id);
            Unit next = world.Units.Spawn(TeamId.Team2, new Vec2(20f, 20f), 0.5f);
            Assert.That((next.Id.Index, next.Heat.Rule.Most, next.Burial.Rule == null, next.Talons == null), Is.EqualTo((unit.Id.Index, 0, true, true)), who);
        }
    }

    [Test]
    public void The_loom_ties_no_stone_and_no_thread_leads_to_a_monster_or_through_a_plate()
    {
        _rig = new ClaimantRig("claimant.isolde");
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 1.5f), stone = _rig.Foe(4), monster = _rig.World.Units.Spawn(TeamId.Neutral, V(5.5f), 0.5f);
        stone.Role = UnitRole.Structure;
        var tie = (TieEffect)((SpawnAreaEffect)ClaimantCatalogueTests.Abilities().Get("isolde.the_loom").Effects[0]).OnPulse[1];
        tie.Apply(new EffectContext(_rig.World, _rig.Me, 1, V(5), null));
        Assert.That((one.Thread.Other, two.Thread.Other, stone.Thread.IsTied), Is.EqualTo((two.Id, one.Id, false)));

        _rig = new ClaimantRig("claimant.isolde");
        one = _rig.Foe(5);
        monster = _rig.World.Units.Spawn(TeamId.Neutral, V(5.5f), 0.5f);
        monster.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 5000);
        monster.RestoreFullHealth();
        _rig.Run(3);
        _rig.Land("isolde.thread", _rig.Me, one);
        Assert.That((one.Thread.IsTied, monster.Thread.IsTied), Is.EqualTo((false, false)), "not of its side");

        two = _rig.Foe(5, 2);
        foreach (string property in new[] { "Most", "Count" }) typeof(PlateState).GetProperty(property, Any)!.SetValue(two.Plates, 1);
        typeof(PlateState).GetProperty("Every", Any)!.SetValue(two.Plates, 100_000L);
        typeof(PlateState).GetProperty("NextAt", Any)!.SetValue(two.Plates, 100_000L);
        _rig.Run(3);
        _rig.Land("isolde.thread", _rig.Me, one);
        Assert.That((one.Thread.IsTied, two.Plates.Count), Is.EqualTo((false, 0)), "a plate went for it");
        _rig.Run(20);
        _rig.Land("isolde.thread", _rig.Me, one);
        Assert.That(one.Thread.IsTied, Is.True);
        typeof(PlateState).GetProperty("Count", Any)!.SetValue(two.Plates, 1);
        _rig.Land("isolde.draw_tight", _rig.Me, one);
        Assert.That((_rig.Has(one, StatusKind.Stun), _rig.Has(two, StatusKind.Stun)), Is.EqualTo((true, false)));
    }

    [Test]
    public void Whom_she_has_tied_or_whose_friend_had_the_bees_counts_as_help()
    {
        var content = Setup.MatchFactoryTests.Content();
        var session = global::HollowCrown.Sim.Setup.MatchFactory.Create(content, new global::HollowCrown.Sim.Setup.MatchConfig
            { Team1 = new[] { "claimant.isolde", "claimant.quill", "claimant.agnes" }, Team2 = new[] { "claimant.brakka", "claimant.rook", "claimant.wren" } });
        for (int i = 0; i < 3; i++) session.Match.Step();
        Unit isolde = session.Team1[0], quill = session.Team1[1], agnes = session.Team1[2], foe = session.Team2[0];
        (session.Team2[1].Position, session.Team2[2].Position) = (foe.Position + new Vec2(1.5f, 0f), foe.Position + new Vec2(0f, 1.5f));
        var tie = (TieEffect)((SpawnAreaEffect)content.Abilities.Get("isolde.the_loom").Effects[0]).OnPulse[1];
        tie.Apply(new EffectContext(session.World, isolde, 1, foe.Position, null));
        Assume.That(foe.Thread.IsTied, Is.True);
        content.Abilities.Get("agnes.guards").Effects.OfType<SwarmEffect>().Single().Apply(new EffectContext(session.World, agnes, 1, quill.Position, quill));
        session.World.Combat.Deal(quill, foe, DamageType.True, foe.Health + 1f); // and no more: the others are tied to it
        for (int i = 0; i < 2; i++) session.Match.Step();
        Assert.That((session.World.Score.Kills(quill.Seat), session.World.Score.Assists(isolde.Seat), session.World.Score.Assists(agnes.Seat)), Is.EqualTo((1, 1, 1)));
    }

    [Test]
    public void Bees_leave_stone_alone_and_the_dead_and_fly_no_further_than_they_say()
    {
        _rig = new ClaimantRig("claimant.agnes");
        Unit friend = _rig.Friend(1), stone = _rig.Friend(2), foe = _rig.Foe(9.5f), beekeeper = _rig.Me;
        stone.Role = UnitRole.Structure;
        _rig.Land("agnes.guards", beekeeper, stone);
        _rig.Land("agnes.guards", beekeeper, friend);
        Assert.That((stone.Swarm.IsActive, friend.Swarm.IsActive), Is.EqualTo((false, true)));
        _rig.World.Combat.Deal(foe, friend, DamageType.True, 10f); // 8 m and the two bodies are 9
        _rig.Run(2);
        bool stung = foe.Health < 5000f;
        float reach = ClaimantCatalogueTests.Abilities().Get("agnes.guards").Effects.OfType<SwarmEffect>().Single().Reach;
        Assert.That(stung, Is.EqualTo(friend.EdgeDistanceTo(foe) + foe.Radius <= reach && Vec2.Distance(friend.Position, foe.Position) <= reach));
        foe.Position = V(1f + reach + 0.5f);
        _rig.World.Combat.Deal(foe, friend, DamageType.True, 10f);
        _rig.Run(30);
        Assert.That(foe.Health, Is.EqualTo(5000f), "half a metre too far");
        foe.Position = V(6);
        _rig.World.Combat.Deal(foe, friend, DamageType.True, 10f);
        _rig.Run(30);
        Assert.That((foe.Health < 5000f, foe.LastAttacker), Is.EqualTo((true, beekeeper.Id)), "it is her doing");
    }

    /// <summary>One who has crept into a Levy meanwhile is not dragged out of it; the other goes.</summary>
    [Test]
    public void Who_is_hidden_is_not_drawn_in()
    {
        _rig = new ClaimantRig("claimant.isolde");
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 4);
        _rig.Run(3);
        _rig.Land("isolde.thread", _rig.Me, one);
        Assume.That(two.Thread.IsTied, Is.True);
        typeof(HiddenState).GetProperty("IsActive", Any)!.SetValue(one.Hidden, true);
        foreach (IEffect e in ClaimantCatalogueTests.Abilities().Get("isolde.draw_tight").Effects) e.Apply(new EffectContext(_rig.World, _rig.Me, 1, V(5), null));
        Assert.That((one.Displacement.IsActive, two.Displacement.IsActive), Is.EqualTo((false, true)));
    }

    /// <summary>Bees sent again before the old ones have left still owe an answer, and are no quicker to give it.</summary>
    [Test]
    public void Bees_sent_again_go_on_where_they_were()
    {
        _rig = new ClaimantRig("claimant.agnes");
        Unit friend = _rig.Friend(1), foe = _rig.Foe(4);
        _rig.Land("agnes.guards", _rig.Me, friend);
        _rig.Run(2);
        _rig.World.Combat.Deal(foe, friend, DamageType.True, 10f);
        _rig.Run(2);
        float once = 5000f - foe.Health;
        Assume.That(once, Is.GreaterThan(0f));
        _rig.World.Combat.Deal(foe, friend, DamageType.True, 10f);
        _rig.Land("agnes.guards", _rig.Me, friend);
        _rig.Run(2);
        Assert.That(5000f - foe.Health, Is.EqualTo(once), "no quicker");
        _rig.Run(25);
        Assert.That(5000f - foe.Health, Is.EqualTo(2f * once).Within(0.01f), "but they owe it");
    }

    [Test]
    public void A_grave_opens_only_after_a_moment_under_somebody_s_feet()
    {
        _rig = new ClaimantRig("claimant.wilmot");
        Unit foe = _rig.Foe(5);
        foe.Role = UnitRole.Claimant;
        _rig.Run(40);
        _rig.Land("wilmot.dig", _rig.Me, foe);
        _rig.Run((int)GraveSystem.OpenTicks - 2);
        Assert.That((foe.Health, Of(SummonKind.Grave).Count), Is.EqualTo((5000f, 1)));
        _rig.Run(4);
        Assert.That((foe.Health < 5000f, Of(SummonKind.Grave).Count), Is.EqualTo((true, 0)));
    }

    [Test]
    public void One_death_is_one_grave_and_a_dead_hawk_or_grave_none()
    {
        _rig = new ClaimantRig("claimant.wilmot");
        Unit gone = _rig.Foe(5);
        gone.Role = UnitRole.Claimant; // a Claimant lies there until it is back
        Kill(gone);
        _rig.Run(2);
        typeof(BurialState).GetProperty("NextAt", Any)!.SetValue(_rig.Me.Burial, 0L);
        _rig.Run(2);
        Assert.That(Of(SummonKind.Grave), Has.Count.EqualTo(1), "it is the same death still");
        SetUpHawk(out Unit hawk);
        _rig.World.Combat.Deal(null, hawk, DamageType.True, 9f);
        _rig.Run(2);
        Assert.That(Of(SummonKind.Grave), Has.Count.EqualTo(1));
    }

    private void SetUpHawk(out Unit hawk)
    {
        Unit falconer = _rig.Foe(-3), prey = _rig.Friend(-2);
        _rig.Land("fulk.loose", falconer, prey);
        hawk = Of(SummonKind.Hawk).Single();
    }

    [Test]
    public void Each_falconer_has_a_hawk_of_his_own_and_it_leaves_the_dead_and_the_hidden()
    {
        _rig = new ClaimantRig("claimant.fulk");
        Unit other = _rig.Friend(1), prey = _rig.Foe(4), second = _rig.Foe(6);
        _rig.Land("fulk.loose", other, second);
        _rig.Land("fulk.loose", _rig.Me, prey);
        Assert.That(Of(SummonKind.Hawk).Select(h => (h.Summon.Owner, h.Summon.Quarry)), Is.EquivalentTo(new[] { (other.Id, second.Id), (_rig.Me.Id, prey.Id) }));
        _rig.Strike(prey);
        for (int i = 0; i < 60 && prey.Health > 4900f; i++) _rig.Run(1);
        float talons = second.Health;
        _rig.Run(60);
        Assert.That(second.Health, Is.EqualTo(talons), "his strikes with him, not the other's");
        float Struck(Unit by, Unit on)
        {
            float before = on.Health;
            typeof(AttackSystem).GetMethod("Hit", Any | System.Reflection.BindingFlags.Static)!.Invoke(null, new object[] { _rig.World, by, on, 50f, false });
            return before - on.Health;
        }
        Assert.That(Struck(_rig.Me, prey), Is.GreaterThan(Struck(_rig.Me, second) + 5f), "talons too, though the other's hawk was there first");
        prey.Role = UnitRole.Claimant;
        Kill(prey);
        _rig.Run(2);
        Assert.That(Of(SummonKind.Hawk).Select(h => h.Summon.Owner), Is.EqualTo(new[] { other.Id }));
    }

    /// <summary>He goes down neither for a grave out of his reach nor for the enemy's.</summary>
    [TestCase(true, 8f, true)]
    [TestCase(false, 8f, false)]
    [TestCase(true, 14.5f, false)]
    public void A_bot_reckons_with_whose_grave_it_is_and_how_far(bool own, float away, bool goes)
    {
        var content = Setup.MatchFactoryTests.Content();
        AbilityDefinition up = content.Abilities.Get("wilmot.up_again");
        var config = global::HollowCrown.Sim.Setup.MatchConfig.Standard(3, 3);
        config.Team1 = new[] { "claimant.wilmot", config.Team1[1], config.Team1[2] };
        var session = global::HollowCrown.Sim.Setup.MatchFactory.Create(content, config);
        Unit me = session.Team1[0], foe = session.Team2[0];
        (me.Position, foe.Position) = (new Vec2(103f, 64f), new Vec2(103f + away, 64f));
        session.Team1[1].Position = foe.Position + new Vec2(0f, 4f); // who sees it
        foreach (IEffect e in content.Abilities.Get("wilmot.dig").Effects) e.Apply(new EffectContext(session.World, own ? me : foe, 1, foe.Position + new Vec2(1f, 0f), null));
        for (int i = 0; i < 4; i++) session.Match.Step();
        Assert.That(typeof(BotSkills).GetMethod("ComesUp", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic), Is.Not.Null);
        Assert.That(ComesUp(session, me, foe, up), Is.EqualTo(goes));
    }

    private sealed class Asks : IBot
    {
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public Action<BotContext>? Run;
        public Asks(UnitId unit) => Unit = unit;
        public void Think(BotContext context) => Run!(context);
    }

    private static bool ComesUp(global::HollowCrown.Sim.Setup.MatchSession session, Unit me, Unit foe, AbilityDefinition up)
    {
        bool? said = null;
        var bot = new Asks(me.Id);
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count; i++)
                if (c.Perception[i].Id == foe.Id)
                    said ??= (bool)typeof(BotSkills).GetMethod("ComesUp", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, new object[] { c, c.Me, up, 1, c.Perception[i] })!;
        };
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int t = 0; t < 30 && said == null; t++)
        {
            driver.Think();
            session.Match.Step();
        }
        return said ?? throw new InvalidOperationException("never saw it");
    }
}
