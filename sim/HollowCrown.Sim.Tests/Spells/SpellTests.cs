using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Spells;

/// <summary>The two spells a Claimant chooses in the shop: choosing, cooldowns that no choice wins back, and what each does.</summary>
public class SpellTests
{
    private const int First = SpellCatalogue.FirstSlot, Second = First + 1;

    private static readonly GameContent Content = MatchFactoryTests.Content();

    private MatchSession _s = null!;
    private Unit _me = null!, _foe = null!;

    private World World => _s.World;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    private static AbilityDefinition Spell(string id) => Content.Abilities.Get("spell." + id);

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { "claimant.vesper" }, Team2 = new[] { "claimant.brakka" }, Seed = 7 });
        (_me, _foe) = (_s.Team1[0], _s.Team2[0]);
        Run(1); // the purse is filled on the first
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _s.Match.Step();
    }

    /// <summary>Asks for a spell in a place (0 or 1); true if the shop did it.</summary>
    private bool Choose(string id, int place, Unit? who = null)
    {
        long rejected = World.Commands.Rejected;
        World.Commands.Enqueue(Command.Choose((who ?? _me).Id, Content.Spells.IndexOf(Spell(id)), place));
        Run(1);
        return World.Commands.Rejected == rejected;
    }

    private void Cast(int slot, Vec2 at, Unit? on = null)
    {
        World.Commands.Enqueue(Command.Cast(_me.Id, slot, at, on?.Id ?? UnitId.None));
        Run(1);
    }

    private (string?, string?) Held() => (_me.Abilities[First].Definition?.Id, _me.Abilities[Second].Definition?.Id);

    private long Left(int slot) => _me.Abilities[slot].ReadyAtTick - World.Tick;

    /// <summary>Has the spell in the first place, stands on the open road, the foe beside.</summary>
    private void Ready(string id, float apart = 3f)
    {
        Assert.That(Choose(id, 0), Is.True);
        _me.Position = V(104, 64); // out of every Bulwark's reach
        _foe.Position = V(104 + apart, 64);
        Run(World.Vision == null ? 1 : 8);
    }

    // ---------------- Choosing ----------------

    [Test]
    public void Both_places_are_empty_until_something_is_chosen()
    {
        Assert.That(Held(), Is.EqualTo(((string?)null, (string?)null)));
        World.Commands.Enqueue(Command.Cast(_me.Id, First, _me.Position));
        Run(1);
        Assert.That(World.Commands.Rejected, Is.EqualTo(1));
    }

    [Test]
    public void A_spell_is_chosen_at_the_shop_for_nothing_and_ready_at_once()
    {
        int gold = _me.Gold, points = _me.SkillPoints;
        Assert.That(Choose("candle_step", 1), Is.True);
        Assert.That(Held(), Is.EqualTo(((string?)null, "spell.candle_step")));
        Assert.That((_me.Gold, _me.SkillPoints), Is.EqualTo((gold, points)));
        Assert.That((_me.Abilities[Second].Rank, _me.Abilities[Second].IsReady(World.Tick)), Is.EqualTo((1, true)));
        Assert.That(Choose("candle_step", 1), Is.False, "it is there already");
    }

    [Test]
    public void Only_at_the_shop_or_fallen()
    {
        _me.Position = V(60, 64);
        Assert.That(Choose("candle_step", 0), Is.False);
        World.Combat.Deal(null, _me, DamageType.True, 1e6f);
        Run(1);
        Assert.That(_me.IsDead, Is.True);
        Assert.That(Choose("candle_step", 0), Is.True);
    }

    [TestCase(-1)]
    [TestCase(20)]
    [TestCase(int.MaxValue)]
    public void A_choice_of_nothing_is_refused(int code)
    {
        World.Commands.Enqueue(Command.FromParts(CommandType.Choose, _me.Id, Vec2.Zero, UnitId.None, code));
        Run(1);
        Assert.That(World.Commands.Rejected, Is.EqualTo(1));
        Assert.That(Held(), Is.EqualTo(((string?)null, (string?)null)));
    }

    // ---------------- Cooldowns no choice wins back (the owner, 2026-12-24) ----------------

    [Test]
    public void Another_spell_in_the_same_place_waits_out_the_cooldown_of_the_one_before()
    {
        Choose("riders_haste", 0);
        Cast(First, _me.Position);
        long left = Left(First);
        Assert.That(left, Is.EqualTo(SimInfo.SecondsToTicks(180)));
        Assert.That(Choose("second_skin", 0), Is.True);
        Assert.That(Left(First), Is.EqualTo(left - 1));
        Assert.That(Choose("riders_haste", 0), Is.True, "and back again");
        Assert.That(Left(First), Is.EqualTo(left - 2));
    }

    [Test]
    public void A_spell_that_changes_places_takes_its_cooldown_along()
    {
        Choose("riders_haste", 0);
        Choose("candle_step", 1);
        Cast(First, _me.Position);
        long left = Left(First);
        Assert.That(Choose("riders_haste", 1), Is.True);
        Assert.That(Held(), Is.EqualTo(("spell.candle_step", "spell.riders_haste")));
        Assert.That(Left(Second), Is.EqualTo(left - 1));
        Assert.That(_me.Abilities[First].IsReady(World.Tick), Is.True, "the other one had none");
    }

    [Test]
    public void A_spell_moved_to_an_empty_place_leaves_its_own_empty()
    {
        Choose("riders_haste", 0);
        Cast(First, _me.Position);
        long left = Left(First);
        Choose("riders_haste", 1);
        Assert.That(Held(), Is.EqualTo(((string?)null, "spell.riders_haste")));
        Assert.That(Left(Second), Is.EqualTo(left - 1));
        Choose("second_skin", 0);
        Assert.That(_me.Abilities[First].IsReady(World.Tick), Is.True, "nothing was cast from here");
    }

    [Test]
    public void However_one_chooses_the_time_to_wait_never_shrinks()
    {
        var random = new Pcg32(3, 1);
        Choose("riders_haste", 0);
        Choose("second_skin", 1);
        Cast(First, _me.Position);
        Cast(Second, _me.Position);
        for (int i = 0; i < 300; i++)
        {
            long before = Left(First) + Left(Second);
            World.Commands.Enqueue(Command.FromParts(CommandType.Choose, _me.Id, Vec2.Zero, UnitId.None, (int)(random.NextUInt() % (uint)(Content.Spells.Count * 2))));
            Run(1);
            Assert.That(Left(First) + Left(Second), Is.EqualTo(before - 2), $"choice {i}");
            Assert.That(_me.Abilities[First].Definition, Is.Not.EqualTo(_me.Abilities[Second].Definition), "never the same twice");
        }
    }

    [Test]
    public void Haste_does_not_shorten_it()
    {
        Choose("riders_haste", 0);
        _me.Stats.AddModifier(new StatModifier(StatId.AbilityHaste, ModifierKind.Flat, 100f, World.NewModifierSource()));
        Cast(First, _me.Position);
        Assert.That(Left(First), Is.EqualTo(SimInfo.SecondsToTicks(180)));
    }

    [Test]
    public void It_cannot_become_another_while_it_is_cast()
    {
        Choose("servants_door", 0);
        Cast(First, V(110, 64));
        Assert.That(_me.Casting.IsActive, Is.True);
        Assert.That(Choose("candle_step", 0), Is.False);
        Assert.That(Held().Item1, Is.EqualTo("spell.servants_door"));
    }

    /// <summary>What was asked of the old spell is not asked of the new one: neither at once nor on the way into its reach.</summary>
    [Test]
    public void A_cast_asked_for_goes_with_the_spell_it_was_asked_of()
    {
        Choose("funeral_bells", 0);
        World.Commands.Enqueue(Command.Cast(_me.Id, First, _me.Position + V(1, 0), UnitId.None));
        Assert.That(Choose("second_skin", 0), Is.True);
        Run(30);
        Assert.That(_me.Abilities[First].IsReady(World.Tick), Is.True, "at once");
        Choose("funeral_bells", 0);
        Cast(First, V(60, 64));
        Run(3);
        Assert.That((_me.Order.Type, _me.Order.Slot), Is.EqualTo((OrderType.Cast, First)));
        Assert.That(Choose("second_skin", 0), Is.True);
        Assert.That((_me.Order.Type, _me.Abilities[First].IsReady(World.Tick)), Is.EqualTo((OrderType.None, true)), "on the way");
    }

    // ---------------- Growing ----------------

    [TestCase(1, 1)]
    [TestCase(5, 1)]
    [TestCase(6, 2)]
    [TestCase(10, 2)]
    [TestCase(11, 3)]
    [TestCase(16, 4)]
    [TestCase(18, 4)]
    public void It_grows_with_its_Claimant_and_takes_no_points(int level, int rank)
    {
        Choose("second_skin", 0);
        Choose("riders_haste", 1); // the same at every level
        Unit teacher = World.Units.Spawn(TeamId.Team2, _me.Position + V(1, 0), 0.3f);
        teacher.Stats.SetBase(StatId.MaxHealth, 1);
        teacher.RestoreFullHealth();
        teacher.ExperienceBounty = Progression.TotalExperienceFor(level);
        World.Combat.Deal(_me, teacher, DamageType.True, 10f);
        Run(1);
        Assert.That(_me.Stats.Level, Is.EqualTo(level));
        Assert.That((_me.Abilities[First].Rank, _me.Abilities[Second].Rank), Is.EqualTo((rank, 1)));
        Assert.That(_me.SkillPoints, Is.EqualTo(level));
        long rejected = World.Commands.Rejected;
        World.Commands.Enqueue(Command.LevelUp(_me.Id, First));
        Run(1);
        Assert.That(World.Commands.Rejected, Is.EqualTo(rejected + 1), "no point goes there");
        Assert.That(Choose("mending_prayer", 1), Is.True);
        Assert.That(_me.Abilities[Second].Rank, Is.EqualTo(rank), "one chosen late is as far");
        Choose("riders_haste", 1);
        Choose("riders_haste", 0);
        Assert.That((_me.Abilities[First].Rank, _me.Abilities[Second].Rank), Is.EqualTo((1, rank)), "each with its own");
    }

    // ---------------- What each does ----------------

    [Test]
    public void The_door_leads_to_the_own_Bulwark_nearest_to_the_spot()
    {
        Assert.That(Choose("servants_door", 0), Is.True);
        Unit gate = Bulwarks(TeamId.Team1).OrderBy(b => Vec2.Distance(b.Position, V(110, 64))).First();
        Cast(First, V(110, 64));
        Run((int)SimInfo.SecondsToTicks(3) - 1);
        Assert.That(Vec2.Distance(_me.Position, _me.RespawnPoint), Is.LessThan(3f), "not before its time");
        Run(1);
        Assert.That(Vec2.Distance(_me.Position, gate.Position), Is.LessThan(gate.Radius + _me.Radius + 2.5f));
        Assert.That(_me.Position.X, Is.LessThan(gate.Position.X), "behind it, not before it");
        Assert.That(World.Navigation!.IsOpen(_me.Position), Is.True);
    }

    [Test]
    public void The_door_leads_past_a_fallen_Bulwark_and_home_when_none_stands()
    {
        Choose("servants_door", 0);
        for (int tier = 0; tier < 6; tier++) // the outer ones first, or the inner cannot be hurt
        {
            foreach (Unit b in Bulwarks(TeamId.Team1)) World.Combat.Deal(null, b, DamageType.True, 1e7f);
            Run(2);
        }
        Assert.That(Bulwarks(TeamId.Team1), Is.Empty);
        _me.Position = V(60, 64);
        Cast(First, V(110, 64));
        Run((int)SimInfo.SecondsToTicks(3));
        Assert.That(Vec2.Distance(_me.Position, _me.RespawnPoint), Is.LessThan(1.5f));
    }

    [Test]
    public void A_stun_shuts_the_door_and_costs_no_cooldown()
    {
        Choose("servants_door", 0);
        Cast(First, V(110, 64));
        Run(20);
        _me.Statuses.Add(StatusKind.Stun, default, _foe.Id, World.Tick, 5, 0f);
        Run(100);
        Assert.That(Vec2.Distance(_me.Position, _me.RespawnPoint), Is.LessThan(3f));
        Assert.That(_me.Abilities[First].IsReady(World.Tick), Is.True);
    }

    [Test]
    public void A_step_goes_no_further_than_it_may_and_through_a_wall()
    {
        Ready("candle_step");
        Vec2 from = _me.Position;
        Cast(First, V(118, 64));
        Assert.That(_me.Position.X, Is.EqualTo(from.X + 4.5f).Within(0.05f));
        Assert.That(_me.Position.Y, Is.EqualTo(from.Y).Within(0.05f));

        (Vec2 near, Vec2 far) = AcrossAWall(4f);
        _me.Position = near;
        _me.Abilities[First].GetType().GetProperty("ReadyAtTick")!.SetValue(_me.Abilities[First], 0L);
        Cast(First, far);
        Assert.That(Vec2.Distance(_me.Position, far), Is.LessThan(0.1f), "on the other side");
    }

    [Test]
    public void On_its_way_somewhere_it_goes_on_from_where_the_step_ends()
    {
        Ready("candle_step");
        (Vec2 near, Vec2 far) = AcrossAWall(4f);
        Vec2 goal = far + V(0, 3);
        Assert.That(World.Navigation!.HasLineOfSight(far, goal), Is.True);
        _me.Position = near;
        World.Commands.Enqueue(Command.Move(_me.Id, goal));
        Run(3);
        Assert.That(_me.Path.Count, Is.GreaterThan(1), "round the wall");
        Cast(First, far);
        float left = Vec2.Distance(_me.Position, goal);
        Run(10);
        Assert.That(Vec2.Distance(_me.Position, goal), Is.LessThan(left - 0.8f), "straight on, and not back to the corner");
    }

    [Test]
    public void A_step_is_open_to_the_rooted_but_not_to_the_stunned()
    {
        Ready("candle_step");
        Vec2 from = _me.Position;
        _me.Statuses.Add(StatusKind.Stun, default, _foe.Id, World.Tick, 60, 0f);
        Cast(First, from + V(3, 0));
        Assert.That(_me.Position, Is.EqualTo(from));
        Run(90);
        _me.Statuses.Add(StatusKind.Root, default, _foe.Id, World.Tick, 60, 0f);
        Cast(First, from + V(3, 0));
        Assert.That(Vec2.Distance(_me.Position, from), Is.EqualTo(3f).Within(0.05f));
    }

    [Test]
    public void The_brand_burns_for_its_time_whatever_the_armor()
    {
        Ready("kings_brand");
        _foe.Stats.AddModifier(new StatModifier(StatId.HealthRegen, ModifierKind.Flat, -_foe.Stats.Get(StatId.HealthRegen), World.NewModifierSource()));
        float before = _foe.Health;
        Cast(First, _foe.Position, _foe);
        _me.Position = V(30, 64); // no blows of hers
        Run(200);
        Assert.That(before - _foe.Health, Is.EqualTo(80f).Within(0.5f));
    }

    [Test]
    public void The_prayer_heals_her_and_who_is_near()
    {
        Ready("mending_prayer");
        World.Combat.Deal(null, _me, DamageType.True, 300f);
        float before = _me.Health;
        Cast(First, _me.Position);
        Assert.That(_me.Health - before, Is.EqualTo(90f).Within(1f));
    }

    [Test]
    public void The_bells_slow_who_stands_there()
    {
        Ready("funeral_bells");
        Cast(First, _foe.Position);
        Assert.That(_foe.Statuses.Strongest(StatusKind.Slow, World.Tick), Is.EqualTo(0.4f).Within(1e-4f));
        Assert.That(_me.Statuses.Strongest(StatusKind.Slow, World.Tick), Is.Zero);
    }

    [Test]
    public void The_grip_stuns()
    {
        Ready("gaolers_grip");
        Cast(First, _foe.Position, _foe);
        Run((int)SimInfo.SecondsToTicks(0.2f));
        Assert.That(_foe.CanMove(World.Tick), Is.False);
        Run((int)SimInfo.SecondsToTicks(0.8f) + 1);
        Assert.That(_foe.CanMove(World.Tick), Is.True);
    }

    [Test]
    public void The_stones_bar_the_way_for_three_seconds()
    {
        Ready("fallen_stones", 8f);
        Vec2 at = _me.Position + V(3, 0);
        Cast(First, at);
        Assert.That(World.Navigation!.IsOpen(at), Is.False);
        Run((int)SimInfo.SecondsToTicks(3) + 1);
        Assert.That(World.Navigation!.IsOpen(at), Is.True);
    }

    [Test]
    public void The_haste_quickens_and_the_skin_shields_her_alone()
    {
        Ready("riders_haste");
        float speed = _me.Stats.Get(StatId.MoveSpeed);
        Cast(First, _me.Position);
        Assert.That(_me.Stats.Get(StatId.MoveSpeed), Is.EqualTo(speed * 1.3f).Within(0.01f));
        Assert.That(_me.Shields.Total, Is.Zero);

        Unit fresh = _s.Team2[0];
        Assert.That(fresh.Shields.Total, Is.Zero);
        _me.Position = _me.RespawnPoint;
        Choose("second_skin", 1);
        Cast(Second, _me.Position);
        Assert.That(_me.Shields.Total, Is.EqualTo(110f).Within(0.01f));
    }

    [Test]
    public void The_headsmans_due_is_for_monsters_and_Levies_alone()
    {
        Ready("headsmans_due");
        float before = _foe.Health;
        Cast(First, _foe.Position, _foe);
        Assert.That(_foe.Health, Is.GreaterThanOrEqualTo(before), "no Claimant pays it");
        Assert.That(_me.Abilities[First].IsReady(World.Tick), Is.True);

        Unit golem = World.Units.Spawn(TeamId.Neutral, _me.Position + V(0, 2), 0.6f);
        golem.Stats.SetBase(StatId.MaxHealth, 2000);
        golem.Stats.SetBase(StatId.Armor, 200);
        golem.RestoreFullHealth();
        Run(8); // seen
        Cast(First, golem.Position, golem);
        Assert.That(golem.Health, Is.EqualTo(1650f).Within(1f));
        Assert.That(Left(First), Is.EqualTo(SimInfo.SecondsToTicks(75)));
    }

    // ---------------- Content ----------------

    [Test]
    public void Every_role_is_advised_two_different_spells_and_the_jungler_the_one_for_monsters()
    {
        foreach (ClaimantRole role in System.Enum.GetValues<ClaimantRole>())
            Assert.That(Content.Spells.Advised(role, 0), Is.Not.EqualTo(Content.Spells.Advised(role, 1)), role.ToString());
        Assert.That(Content.Spells[Content.Spells.Advised(ClaimantRole.Jungle, 0)].Id, Is.EqualTo("spell.headsmans_due"));
        for (int i = 0; i < Content.Spells.Count; i++)
        {
            AbilityDefinition spell = Content.Spells[i];
            Assert.That(spell.Cooldown.Min, Is.GreaterThanOrEqualTo(75f), spell.Id + ": long, says the owner");
            Assert.That((spell.IsSpell, Content.Abilities.Get(spell.Id)), Is.EqualTo((true, spell)));
        }
    }

    [Test]
    public void Bad_content_reports_every_error()
    {
        const string json = """
        { "schema": 2, "glow": 1,
          "advice": { "Solo": ["spell.a", "spell.a"], "Jungle": ["spell.a"], "Mid": ["spell.a", "spell.x"], "Carry": ["spell.a", "spell.b"], "Support": ["spell.a", "spell.b"], "King": [] },
          "spells": [
            { "id": "spell.a", "targeting": { "type": "Self" }, "cooldown": [3, 2], "effects": [] },
            { "id": "spell.a", "targeting": { "type": "Self" }, "cooldown": 3, "cost": 5, "effects": [] },
            { "id": "other.b", "targeting": { "type": "Self" }, "cooldown": 3, "effects": [ { "type": "Step", "distance": 0 } ] } ] }
        """;
        var effects = new EffectRegistry();
        StandardEffects.Register(effects);
        string all = string.Join("\n", Assert.Throws<ContentException>(() => SpellCatalogue.Load(json, effects))!.Errors);
        foreach (string part in new[] { "schema must be 1", "glow", "Solo names the same spell twice", "Jungle must name 2", "'spell.x', which is no spell", "King",
            "duplicate spell id 'spell.a'", "a spell costs nothing", "must begin with \"spell.\"", "one value or 4", "distance must be positive" })
            Assert.That(all, Does.Contain(part));
    }

    // ---------------- Helpers ----------------

    private List<Unit> Bulwarks(TeamId team)
    {
        var all = new List<Unit>();
        foreach (Unit u in World.Units) if (u.Brain.Kind == BrainKind.Bulwark && u.Team == team && !u.IsDead) all.Add(u);
        return all;
    }

    /// <summary>Two open places this far apart with a wall between them.</summary>
    private (Vec2, Vec2) AcrossAWall(float apart)
    {
        for (float x = 30; x < 100; x += 0.5f)
            for (float y = 40; y < 110; y += 0.5f)
            {
                Vec2 a = World.Navigation!.CellCentre((int)(x * 2), (int)(y * 2)), b = a + V(0, apart);
                if (World.Navigation.IsOpen(a) && World.Navigation.IsOpen(b) && !World.Navigation.HasLineOfSight(a, b)) return (a, b);
            }
        throw new AssertionException("no wall thin enough");
    }
}
