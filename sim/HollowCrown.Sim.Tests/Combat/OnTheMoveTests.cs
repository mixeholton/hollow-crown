using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;
using StatId = HollowCrown.Sim.Stats.StatId;

namespace HollowCrown.Sim.Tests.Combat;

/// <summary>
/// Striking and casting on the way (the owner's note of 2026-12-29: "the player stops and that is pretty annoying when you want to
/// kill but cannot reach"). Kesh fights hand to hand, Vesper from afar.
/// </summary>
[TestFixture]
public class OnTheMoveTests
{
    private const float Tick = 1f / 30f;

    private static float Reach(Unit u) => u.Stats.Get(StatId.AttackRange);
    private static float Lost(Unit u) => u.Stats.Get(StatId.MaxHealth) - u.Health;

    /// <summary>A foe who stands at the edge of reach, seen, and then runs straight away at <paramref name="speed"/> times the speed of whoever is after it.</summary>
    private static (ClaimantRig Rig, Unit Foe) Chase(string who, float speed)
    {
        var rig = new ClaimantRig(who);
        Unit foe = rig.Foe(rig.Me.Radius + 0.5f + Reach(rig.Me), sight: 12f);
        foe.Stats.SetBase(StatId.MoveSpeed, rig.Me.MoveSpeed(0) * speed);
        rig.Run(VisionSystem.UpdateTicks);
        foe.Order = UnitOrder.MoveTo(V(38f));
        rig.Order(Command.Attack(rig.Me.Id, foe.Id));
        return (rig, foe);
    }

    [TestCase("claimant.kesh")]
    [TestCase("claimant.vesper")]
    public void Whoever_only_runs_as_fast_is_struck(string who)
    {
        (ClaimantRig rig, Unit foe) = Chase(who, 1f);
        rig.Run(30);
        Assert.That(Lost(foe), Is.GreaterThan(20f));
    }

    [Test]
    public void A_faster_hand_strikes_again_and_again_a_slower_one_once()
    {
        int Blows(float speed)
        {
            (ClaimantRig rig, Unit foe) = Chase("claimant.kesh", speed);
            int blows = 0;
            float had = foe.Health;
            for (int i = 0; i < 150; i++, had = foe.Health)
            {
                rig.Run(1);
                if (foe.Health < had) blows++;
            }
            return blows;
        }
        Assert.That(Blows(0.85f), Is.GreaterThanOrEqualTo(3), "in five seconds");
        Assert.That(Blows(1f), Is.EqualTo(1), "who strikes falls behind a little each time");
    }

    [TestCase("claimant.kesh", AutoAttack.MeleePace)]
    [TestCase("claimant.vesper", AutoAttack.RangedPace)]
    public void It_goes_after_its_target_while_it_winds_up_slower_than_it_runs(string who, float pace)
    {
        (ClaimantRig rig, Unit foe) = Chase(who, 1f);
        while (!rig.Me.AutoAttack.IsWindingUp) rig.Run(1);
        float at = rig.Me.Position.X, had = foe.Health;
        rig.Run(3);
        Assert.That(rig.Me.AutoAttack.IsWindingUp, Is.True);
        Assert.That(rig.Me.Position.X - at, Is.EqualTo(3 * pace * rig.Me.MoveSpeed(rig.World.Tick) * Tick).Within(1e-3f));
        Assert.That(foe.Health, Is.EqualTo(had));
        while (rig.Me.AutoAttack.IsWindingUp) rig.Run(1);
        at = rig.Me.Position.X;
        rig.Run(2);
        Assert.That(rig.Me.Position.X - at, Is.EqualTo(2 * rig.Me.MoveSpeed(rig.World.Tick) * Tick).Within(1e-3f), "and then runs");
    }

    [Test]
    public void It_does_not_push_nearer_than_its_reach_to_one_who_stands()
    {
        var rig = new ClaimantRig("claimant.kesh");
        Unit foe = rig.Foe(5f, sight: 12f);
        rig.Strike(foe);
        rig.Run(120);
        Assert.That(Lost(foe), Is.GreaterThan(20f));
        Assert.That(foe.EdgeDistanceTo(rig.Me), Is.EqualTo(Reach(rig.Me)).Within(1e-2f));
    }

    [TestCase(0.95f, true)]
    [TestCase(1.05f, false)]
    public void A_blow_begun_lands_up_to_a_metre_past_its_reach(float past, bool lands)
    {
        var rig = new ClaimantRig("claimant.vesper");
        Unit foe = rig.Foe(rig.Me.Radius + 0.5f + Reach(rig.Me) - 0.5f, sight: 14f);
        rig.Strike(foe);
        while (!rig.Me.AutoAttack.IsWindingUp) rig.Run(1);
        rig.World.Statuses(rig, StatusKind.Root);
        foe.Position = V(rig.Me.Radius + 0.5f + Reach(rig.Me) + past);
        rig.Run(1);
        Assert.That(rig.Me.AutoAttack.IsWindingUp, Is.EqualTo(lands));
        rig.Run(40);
        Assert.That(Lost(foe) > 0f, Is.EqualTo(lands));
    }

    [TestCase(0.1f, true)]
    [TestCase(0.2f, false)]
    public void A_blow_begins_no_more_than_a_tick_s_running_past_its_reach(float past, bool begins)
    {
        var rig = new ClaimantRig("claimant.kesh");
        Unit foe = rig.Foe(rig.Me.Radius + 0.5f + Reach(rig.Me) + past, sight: 12f);
        rig.Run(VisionSystem.UpdateTicks);
        rig.World.Statuses(rig, StatusKind.Root);
        rig.Order(Command.Attack(rig.Me.Id, foe.Id));
        rig.Run(2);
        Assert.That(rig.Me.AutoAttack.IsWindingUp, Is.EqualTo(begins));
    }

    [Test]
    public void A_Levy_has_no_longer_arm_and_stands_to_strike()
    {
        var rig = new ClaimantRig("claimant.kesh");
        Unit levy = rig.Friend(0f, 5f, sight: 12f);
        levy.Stats.SetBase(StatId.AttackRange, 2f);
        levy.Stats.SetBase(StatId.AttackSpeed, 1f);
        levy.Stats.SetBase(StatId.AttackDamage, 10f);
        Unit foe = rig.Foe(3f, 5f);
        foe.Stats.SetBase(StatId.MoveSpeed, 3f);
        rig.Run(VisionSystem.UpdateTicks);
        levy.Order = UnitOrder.AttackUnit(foe.Id);
        rig.Run(2);
        Assert.That(levy.AutoAttack.IsWindingUp, Is.True);
        foe.Position = V(3.4f, 5f);
        rig.Run(1);
        Assert.That(levy.AutoAttack.IsWindingUp, Is.False);
        Assert.That(levy.AutoAttack.WindupFraction, Is.GreaterThan(AutoAttack.ClaimantWindupFraction));
        Assert.That(rig.Me.AutoAttack.WindupFraction, Is.EqualTo(AutoAttack.ClaimantWindupFraction));
    }

    [Test]
    public void A_walk_that_ends_during_a_wind_up_is_over()
    {
        (string who, int slot, _) = Wound(TargetingType.Direction);
        var rig = new ClaimantRig(who);
        rig.Order(Command.Move(rig.Me.Id, V(0f, 0.25f)));
        rig.Run(1);
        rig.Cast(slot, V(3f));
        rig.Run(4);
        Assert.That((rig.Me.Casting.IsActive, rig.Me.Position, rig.Me.AfterCast.Type), Is.EqualTo((true, V(0f, 0.25f), OrderType.None)));
    }

    [Test]
    public void Where_it_was_begun_is_part_of_the_state()
    {
        ulong Hash(Vec2 from)
        {
            var rig = new ClaimantRig("claimant.kesh");
            typeof(CastState).GetMethod("Start", Any)!.Invoke(rig.Me.Casting, new object[] { 0, from, V(3f), UnitId.None, 20L });
            return new StateHasher().Hash(rig.World);
        }
        ulong one = Hash(V(1f)), again = Hash(V(1f)), other = Hash(V(2f));
        Assert.That((one == again, one == other), Is.EqualTo((true, false)));
    }

    /// <summary>The first of a Claimant's basic abilities with a wind-up that is aimed so.</summary>
    private static (string Who, int Slot, AbilityDefinition Ability) Wound(TargetingType aim, bool great = false)
    {
        var roster = ClaimantCatalogueTests.Roster();
        for (int i = 0; i < roster.Count; i++)
            for (int s = great ? AbilitySlots.Ultimate : 0; s < (great ? AbilitySlots.Ultimate + 1 : AbilitySlots.Ultimate); s++)
                if (roster[i].Abilities[s] is { CastTime: >= 0.2f, NeedsFeet: false, Need: null, Body: 0 } a && a.Targeting.Type == aim && roster[i].Bodies == null) return (roster[i].Id, s, a);
        throw new InconclusiveException($"nobody has one aimed {aim}");
    }

    [TestCase(TargetingType.Direction)]
    [TestCase(TargetingType.Point)]
    [TestCase(TargetingType.Self)]
    public void A_walk_goes_on_slowly_through_a_wind_up_eyes_on_the_aim(TargetingType aim)
    {
        (string who, int slot, AbilityDefinition ability) = Wound(aim);
        var rig = new ClaimantRig(who);
        rig.Order(Command.Move(rig.Me.Id, V(0f, 10f)));
        rig.Run(5);
        rig.Cast(slot, rig.Me.Position + new Vec2(3f, 0f));
        rig.Run(1);
        Assert.That(rig.Me.Casting.IsActive, Is.True, ability.Id);
        Vec2 at = rig.Me.Position, facing = rig.Me.Facing;
        float step = rig.Me.MoveSpeed(rig.World.Tick) * Tick;
        rig.Run(3);
        Assert.That(rig.Me.Casting.IsActive, Is.True);
        Assert.That(rig.Me.Position.Y - at.Y, Is.EqualTo(3 * CastRules.WalkingPace * step).Within(1e-3f), ability.Id);
        Assert.That(rig.Me.Facing, Is.EqualTo(facing));
        if (aim != TargetingType.Self) Assert.That(facing.X, Is.GreaterThan(0.99f));
        while (rig.Me.Casting.IsActive) rig.Run(1);
        Assert.That(rig.Me.Order.Type, Is.EqualTo(OrderType.Move));
    }

    [Test]
    public void It_stands_for_a_great_ability_for_one_that_moves_it_and_when_it_was_going_nowhere()
    {
        (string who, int slot, _) = Wound(TargetingType.Point, great: true);
        var rig = new ClaimantRig(who);
        rig.Order(Command.Move(rig.Me.Id, V(0f, 10f)));
        rig.Run(5);
        rig.Cast(slot, rig.Me.Position + new Vec2(3f, 0f));
        rig.Run(1);
        Vec2 at = rig.Me.Position;
        rig.Run(3);
        Assert.That((rig.Me.Casting.IsActive, rig.Me.Position), Is.EqualTo((true, at)));

        (who, slot, _) = Wound(TargetingType.Direction);
        rig = new ClaimantRig(who);
        rig.Cast(slot, V(3f));
        rig.Run(4);
        Assert.That((rig.Me.Casting.IsActive, rig.Me.Position), Is.EqualTo((true, V(0f))));

        AbilityDefinition dash = ClaimantCatalogueTests.Abilities().Get("kesh.smoke_step");
        Assert.That((dash.NeedsFeet, CastRules.WalksOn(0, dash)), Is.EqualTo((true, false)));
    }

    [Test]
    public void A_click_during_a_wind_up_turns_the_walk_at_once()
    {
        (string who, int slot, _) = Wound(TargetingType.Direction);
        var rig = new ClaimantRig(who);
        rig.Cast(slot, V(3f));
        rig.Run(2);
        rig.Order(Command.Move(rig.Me.Id, V(-10f)));
        rig.Run(2);
        Assert.That(rig.Me.Casting.IsActive, Is.True);
        Assert.That(rig.Me.Position.X, Is.LessThan(20.45f));
        Assert.That(rig.Me.Facing.X, Is.GreaterThan(0.99f));
    }

    [Test]
    public void A_line_goes_out_from_where_its_caster_has_come_as_it_was_aimed()
    {
        (string who, int slot, _) = Wound(TargetingType.Direction);
        var rig = new ClaimantRig(who);
        rig.Order(Command.Move(rig.Me.Id, V(0f, 10f)));
        rig.Run(2);
        Vec2 from = rig.Me.Position;
        rig.Cast(slot, from + new Vec2(1f, 0f)); // so near that a step aside would turn it
        rig.Run(1);
        Assert.That(rig.Me.Casting.From, Is.EqualTo(from));
        while (rig.Me.Casting.IsActive) rig.Run(1);
        int shots = 0;
        foreach (Projectile p in rig.World.Projectiles)
        {
            shots++;
            Assert.That(p.Direction.Y, Is.Zero.Within(1e-3f));
            Assert.That(p.Position.Y, Is.GreaterThan(from.Y + 0.1f));
        }
        Assume.That(shots, Is.GreaterThan(0));
    }

    [Test]
    public void A_circle_round_its_caster_goes_with_it()
    {
        (string who, int slot, AbilityDefinition ability) = Wound(TargetingType.Self);
        var rig = new ClaimantRig(who);
        rig.Order(Command.Move(rig.Me.Id, V(0f, 10f)));
        rig.Run(2);
        rig.Cast(slot, V(0f));
        rig.Run(1);
        while (rig.Me.Casting.IsActive) rig.Run(1);
        LoggedCast cast = rig.World.Casts[rig.World.Casts.Count - 1];
        Assert.That((cast.WentOff, cast.Ability.Id), Is.EqualTo((true, ability.Id)));
        // It went off before this tick's step.
        Assert.That(Vec2.Distance(cast.At, rig.Me.Position), Is.LessThan(rig.Me.MoveSpeed(rig.World.Tick) * Tick + 1e-3f));
    }

    [Test]
    public void A_chase_goes_on_through_a_wind_up_too()
    {
        (string who, int slot, _) = Wound(TargetingType.Direction);
        var rig = new ClaimantRig(who);
        Unit foe = rig.Foe(9f, sight: 14f);
        rig.Strike(foe);
        rig.Run(3);
        rig.Cast(slot, foe.Position);
        rig.Run(1);
        Assume.That(rig.Me.Casting.IsActive, Is.True);
        float at = rig.Me.Position.X;
        rig.Run(2);
        Assert.That(rig.Me.Position.X, Is.GreaterThan(at + 0.05f));
        while (rig.Me.Casting.IsActive) rig.Run(1);
        Assert.That(rig.Me.Order.IsAttack, Is.True);
    }
}

file static class Held
{
    public static void Statuses(this World world, ClaimantRig rig, StatusKind kind) =>
        rig.Me.ApplyStatus(kind, world.NewModifierSource(), rig.Me.Id, world.Tick, 60, 1f);
}
