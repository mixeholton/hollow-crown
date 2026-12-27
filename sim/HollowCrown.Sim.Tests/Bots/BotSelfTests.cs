using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Bots;

public class BotSelfTests
{
    /// <summary>The first field in which <paramref name="self"/> differs from <paramref name="unit"/> at <paramref name="tick"/>; null if none.</summary>
    private static string? Differs(BotSelf self, Unit unit, long tick)
    {
        if (self.Id != unit.Id) return "Id";
        if (self.Team != unit.Team) return "Team";
        if (self.Role != unit.Role) return "Role";
        if (self.Position != unit.Position) return "Position";
        if (self.Health != unit.Health) return "Health";
        if (self.MaxHealth != unit.Stats.Get(StatId.MaxHealth)) return "MaxHealth";
        if (self.Resource != unit.Resource) return "Resource";
        if (self.IsDead != unit.IsDead) return "IsDead";
        if (self.Level != unit.Stats.Level) return "Level";
        if (self.SkillPoints != unit.SkillPoints) return "SkillPoints";
        if (self.Gold != unit.Gold) return "Gold";
        if (self.DraughtTicks != unit.Regalia.DraughtTicks(tick)) return "DraughtTicks";
        if (self.LastAttackedAtTick != unit.LastAttackedAtTick) return "LastAttackedAtTick";
        if (self.Order.Type != unit.Order.Type || self.Order.Target != unit.Order.Target || self.Order.Point != unit.Order.Point) return "Order";
        if (self.Casting != unit.Casting.IsActive) return "Casting";
        if (self.CanCast != unit.CanCast(tick)) return "CanCast";
        if (self.CanMove != unit.CanMove(tick)) return "CanMove";
        for (int slot = 0; slot < AbilitySlots.Count; slot++)
        {
            BotAbility a = self.Abilities[slot];
            AbilitySlot b = unit.Abilities[slot];
            if (a.Definition != b.Definition || a.Rank != b.Rank || a.ReadyAtTick != b.ReadyAtTick) return $"Abilities[{slot}]";
            if (a.IsLearned != b.IsLearned || a.IsReady(tick) != b.IsReady(tick)) return $"Abilities[{slot}] flags";
        }
        for (int s = 0; s < Inventory.Slots; s++) if (self.Regalia[s] != unit.Regalia[s]) return $"Regalia[{s}]";
        return null;
    }

    [Test]
    public void A_copy_matches_its_Claimant_on_every_tick_of_a_bot_match()
    {
        var (session, bots) = BotMatchTests.Seat(3, seed: 11, (u, seat, phase) => new UtilityBot(u, seat, phase));
        var driver = new BotDriver(session.World, bots);
        Unit[] claimants = session.Team1.Concat(session.Team2).ToArray();
        // From level 6, so the ultimates (the only abilities with a wind-up) are cast too.
        foreach (Unit u in claimants) EconomySystem.GrantExperience(u, Progression.TotalExperienceFor(6));
        var self = new BotSelf();
        int casting = 0, cannotCast = 0, dead = 0, cooling = 0, regalia = 0, hit = 0, spare = 0;
        var orders = new HashSet<OrderType>();
        for (int i = 0; i < 9000 || (dead == 0 && i < 36000); i++) // 5 minutes, or until someone has died
        {
            driver.Think();
            session.Match.Step();
            long tick = session.World.Tick;
            foreach (Unit u in claimants)
            {
                self.CopyFrom(u, tick);
                string? field = Differs(self, u, tick);
                if (field != null) Assert.Fail($"{field} differs for {u.Id} at tick {tick}");
                if (self.Casting) casting++;
                if (!self.CanCast) cannotCast++;
                if (self.IsDead) dead++;
                if (self.Abilities.Any(a => a.IsLearned && !a.IsReady(tick))) cooling++;
                if (self.Regalia.Any(r => r != null)) regalia++;
                if (self.LastAttackedAtTick > 0) hit++;
                if (self.SkillPoints > 0) spare++;
                orders.Add(self.Order.Type);
            }
        }
        TestContext.Progress.WriteLine($"casting {casting}, cannot cast {cannotCast}, dead {dead}, cooling {cooling}, regalia {regalia}, hit {hit}, spare points {spare}, orders {string.Join(",", orders)}");
        Assert.That(new[] { casting, cannotCast, dead, cooling, regalia, hit, spare }, Has.All.GreaterThan(0), "the match met every state it copies");
        Assert.That(orders, Is.SupersetOf(new[] { OrderType.Move, OrderType.Attack, OrderType.Cast }));
    }

    [Test]
    public void A_copy_keeps_nothing_of_the_Claimant_it_was_before()
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        Unit a = session.Team1[0], b = session.Team2[0];
        var self = new BotSelf();
        self.CopyFrom(a, 0);
        for (int i = 0; i < Inventory.Slots; i++) self.Regalia[i] = session.World.Shop!.Catalogue[0];
        self.Abilities[0] = new BotAbility { Definition = a.Abilities[0].Definition, Rank = 9, ReadyAtTick = 99 };
        self.CopyFrom(b, 0);
        Assert.That(Differs(self, b, 0), Is.Null);
    }

    [Test]
    public void Copying_allocates_nothing()
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        Unit u = session.Team1[0];
        var self = new BotSelf();
        self.CopyFrom(u, 1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) self.CopyFrom(u, i);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
    }

    [Test]
    public void An_ability_is_learned_only_with_a_definition_and_a_rank()
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        var definition = session.Team1[0].Abilities[0].Definition;
        Assert.That(new BotAbility { Rank = 1 }.IsLearned, Is.False, "a rank in an empty slot");
        Assert.That(new BotAbility { Definition = definition }.IsLearned, Is.False, "not yet ranked");
        Assert.That(new BotAbility { Definition = definition, Rank = 1 }.IsLearned, Is.True);
    }

    /// <summary>A bot that records what it is told of itself, beside the live unit, on each think.</summary>
    private sealed class Probe : IBot
    {
        private readonly Unit _unit;
        public readonly List<(long Tick, bool Told, bool Live)> CanCast = new List<(long, bool, bool)>();
        public Action<BotContext>? Run;
        public Probe(Unit unit) { _unit = unit; }
        public UnitId Unit => _unit.Id;
        public int ReactionTicks => 0;
        public void Think(BotContext context)
        {
            CanCast.Add((context.Tick, context.Me.CanCast, _unit.CanCast(context.Tick)));
            Run?.Invoke(context);
        }
    }

    [Test]
    public void A_bot_is_told_of_itself_as_it_is_on_the_tick_it_thinks()
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        Unit me = session.Team1[0];
        var probe = new Probe(me);
        var driver = new BotDriver(session.World, new IBot[] { probe });
        me.ApplyStatus(StatusKind.Stun, session.World.NewModifierSource(), session.Team2[0].Id, session.World.Tick, 5);
        for (int i = 0; i < 10; i++)
        {
            driver.Think();
            session.Match.Step();
        }
        Assert.That(probe.CanCast.Select(c => c.Told), Is.EqualTo(probe.CanCast.Select(c => c.Live)));
        Assert.That(probe.CanCast.Select(c => c.Told), Has.Some.True.And.Some.False, "the stun began and ended");
    }

    [Test]
    public void Mid_cast_it_starts_no_other_cast()
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        Unit me = session.Team1[0], foe = session.Team2[0];
        foe.Position = me.Position + new Vec2(2f, 0f);
        var probe = new Probe(me);
        var driver = new BotDriver(session.World, new IBot[] { probe });
        for (int i = 0; i < 3; i++) session.Match.Step(); // vision catches up
        var cast = new List<bool>();
        probe.Run = c =>
        {
            int target = -1;
            for (int i = 0; i < c.Perception.Count; i++) if (c.Perception[i].Id == foe.Id) target = i;
            Assert.That(target, Is.GreaterThanOrEqualTo(0), "the foe is in sight");
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
                c.Me.Abilities[slot] = new BotAbility { Definition = me.Abilities[slot].Definition, Rank = 1, ReadyAtTick = 0 };
            c.Me.Resource = 1e6f;
            foreach (bool casting in new[] { true, false })
            {
                c.Me.Casting = casting;
                cast.Add(BotSkills.TryCast(c, c.Me, c.Perception[target]));
            }
        };
        driver.Think();
        Assert.That(cast, Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void A_null_unit_is_refused() =>
        Assert.That(() => new BotSelf().CopyFrom(null!, 0), Throws.ArgumentNullException);
}
