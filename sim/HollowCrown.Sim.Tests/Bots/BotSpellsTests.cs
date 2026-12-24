using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>What bots do with their two spells: take what suits their role, and keep each for when it is needed.</summary>
public class BotSpellsTests
{
    private const int First = SpellCatalogue.FirstSlot;
    private static readonly GameContent Content = MatchFactoryTests.Content();

    private World _world = null!;
    private MatchSession _s = null!;
    private Unit _me = null!, _foe = null!;
    private BotDriver _driver = null!;

    /// <summary>Mid lane on open ground between the outer Bulwarks, one enemy <paramref name="apart"/> metres off, each with this share of its health.</summary>
    private void Meet(string spell, float mine, float theirs, float apart = 4f)
    {
        var (s, bots) = BotMatchTests.Seat(1, seed: 4, (u, seat, phase) => new UtilityBot(u, seat, phase, UtilityBotTests.Instant));
        (_s, _world, _me, _foe) = (s, s.World, s.Team1[0], s.Team2[0]);
        _driver = new BotDriver(_world, new[] { bots.First(b => b.Unit == _me.Id) });
        _me.SkillPoints = 0;
        _s.Match.Step();
        Assert.That(_world.Shop!.TryChoose(_me, SpellCatalogue.Code(Index(spell), 0)), Is.True);
        _me.Position = new Vec2(106f, 64f);
        _foe.Position = new Vec2(106f + apart, 64f);
        for (int i = 0; i < 8; i++) _s.Match.Step(); // seen
        _world.Combat.Deal(null, _me, DamageType.True, _me.Health - mine * _me.Stats.Get(StatId.MaxHealth));
        _world.Combat.Deal(null, _foe, DamageType.True, _foe.Health - theirs * _foe.Stats.Get(StatId.MaxHealth));
    }

    private static int Index(string id) => Enumerable.Range(0, Content.Spells.Count).Single(i => Content.Spells[i].Id == id);

    private bool Cast(int slot = First, float seconds = 0.6f)
    {
        for (int i = 0; i < seconds * 30; i++)
        {
            _driver.Think();
            _s.Match.Step();
            if (!_me.Abilities[slot].IsReady(_world.Tick) || (_me.Casting.IsActive && _me.Casting.Slot == slot)) return true;
        }
        return false;
    }

    [Test]
    public void Every_bot_takes_what_suits_its_role_before_it_leaves_the_fountain()
    {
        var (s, bots) = BotMatchTests.Seat(5, seed: 9, (u, seat, phase) => new UtilityBot(u, seat, phase, UtilityBotTests.Instant));
        var driver = new BotDriver(s.World, bots);
        for (int i = 0; i < 30; i++)
        {
            driver.Think();
            s.Match.Step();
        }
        foreach (Unit u in s.Team1.Concat(s.Team2))
        {
            ClaimantRole role = Content.Claimants.Get(u.Archetype).Role;
            for (int p = 0; p < SpellCatalogue.Places; p++)
                Assert.That(u.Abilities[First + p].Definition, Is.SameAs(Content.Spells[Content.Spells.Advised(role, p)]), $"{u.Archetype}, {p}");
        }
    }

    // What for, its health and the enemy's: it is cast; and when it is not.
    [TestCase("spell.candle_step", 0.2f, 1f, true)]
    [TestCase("spell.candle_step", 0.8f, 0.1f, false)]
    [TestCase("spell.fallen_stones", 0.2f, 1f, true)]
    [TestCase("spell.fallen_stones", 0.8f, 1f, false)]
    [TestCase("spell.riders_haste", 0.2f, 1f, true)]
    [TestCase("spell.riders_haste", 0.8f, 1f, false)]
    [TestCase("spell.second_skin", 0.4f, 1f, true)]
    [TestCase("spell.second_skin", 0.8f, 1f, false)]
    [TestCase("spell.mending_prayer", 0.4f, 1f, true)]
    [TestCase("spell.mending_prayer", 0.8f, 1f, false)]
    [TestCase("spell.kings_brand", 0.9f, 0.3f, true)]
    [TestCase("spell.kings_brand", 0.9f, 0.9f, false)]
    [TestCase("spell.kings_brand", 0.2f, 0.9f, false)]
    [TestCase("spell.gaolers_grip", 0.9f, 0.3f, true)]
    [TestCase("spell.gaolers_grip", 0.2f, 0.9f, true)]
    [TestCase("spell.gaolers_grip", 0.9f, 0.9f, false)]
    [TestCase("spell.funeral_bells", 0.9f, 0.3f, true)]
    [TestCase("spell.funeral_bells", 0.9f, 0.9f, false)]
    [TestCase("spell.headsmans_due", 0.2f, 0.2f, false)]
    [TestCase("spell.servants_door", 0.2f, 0.2f, false)]
    public void It_keeps_a_spell_until_it_is_called_for(string spell, float mine, float theirs, bool cast)
    {
        Meet(spell, mine, theirs);
        Assert.That(Cast(), Is.EqualTo(cast));
    }

    [Test]
    public void Alone_it_saves_its_prayer_however_hurt()
    {
        Meet("spell.mending_prayer", 0.4f, 1f, apart: 8f);
        Assert.That(Cast(seconds: 0.3f), Is.False);
    }

    /// <summary>Near enough to be a danger, too far for the grip: it does not walk up to him for it.</summary>
    [Test]
    public void It_does_not_go_after_somebody_to_cast()
    {
        Meet("spell.gaolers_grip", 0.9f, 0.3f, apart: 5.8f);
        _me.Statuses.Add(StatusKind.Root, default, _foe.Id, _world.Tick, 60, 0f);
        _foe.Statuses.Add(StatusKind.Root, default, _me.Id, _world.Tick, 60, 0f);
        for (int i = 0; i < 15; i++)
        {
            _driver.Think();
            _s.Match.Step();
            Assert.That(_me.Order.Type == OrderType.Cast && _me.Order.Slot == First, Is.False);
        }
    }

    [Test]
    public void It_steps_towards_home_and_only_from_somebody_near()
    {
        Meet("spell.candle_step", 0.2f, 1f, apart: 3f);
        float x = _me.Position.X;
        Assert.That(Cast(), Is.True);
        Assert.That(_me.Position.X, Is.LessThan(x - 4f));
        Meet("spell.candle_step", 0.2f, 1f, apart: 7.5f);
        Assert.That(Cast(seconds: 0.3f), Is.False);
    }

    [TestCase(300f, true)]
    [TestCase(1200f, false)]
    public void The_headsmans_due_it_keeps_for_the_blow_that_fells(float left, bool cast)
    {
        Meet("spell.headsmans_due", 1f, 1f, apart: 60f);
        Unit wolf = _world.Units.Spawn(TeamId.Neutral, _me.Position + new Vec2(3f, 0f), 0.6f);
        UnitId id = wolf.Id;
        wolf.Brain.AssignMonster(0, wolf.Position, _world.Tick);
        wolf.Stats.SetBase(StatId.MaxHealth, 1500f);
        wolf.RestoreFullHealth();
        for (int i = 0; i < 8; i++) _s.Match.Step();
        _world.Combat.Deal(null, wolf, DamageType.True, 1500f - left);
        Assert.That(Cast(), Is.EqualTo(cast));
        _s.Match.Step();
        Assert.That(_world.Units.TryGet(id, out Unit? left_) && !left_!.IsDead, Is.Not.EqualTo(cast));
    }

    /// <summary>The Solo's own second spell is the door.</summary>
    [Test]
    public void Whole_again_at_home_it_takes_the_door_back_to_its_lane_but_not_for_the_first_walk()
    {
        var (s, bots) = BotMatchTests.Seat(5, seed: 9, (u, seat, phase) => new UtilityBot(u, seat, phase, UtilityBotTests.Instant));
        (_s, _world, _me) = (s, s.World, s.Team1.First(u => Content.Claimants.Get(u.Archetype).Role == ClaimantRole.Solo));
        _driver = new BotDriver(_world, new[] { bots.First(b => b.Unit == _me.Id) });
        int door = Enumerable.Range(First, 2).Single(i => Content.Spells[Content.Spells.Advised(ClaimantRole.Solo, i - First)].Id == "spell.servants_door");
        Assert.That(Cast(door, seconds: 80f), Is.False, "the first walk");
        while (_world.Tick <= 90 * 30) _s.Match.Step();
        Vec2 out_ = _me.Position;
        Assert.That(Cast(door), Is.False, "in its lane");

        (_me.Position, _me.Order) = (_me.RespawnPoint + new Vec2(20f, 0f), UnitOrder.None);
        Assert.That(Cast(door), Is.False, "on its way there");
        (_me.Position, _me.Order) = (_me.RespawnPoint, UnitOrder.None);
        _me.Stats.AddModifier(new StatModifier(StatId.MoveSpeed, ModifierKind.PercentMult, -0.99f, _world.NewModifierSource()));
        _world.Combat.Deal(null, _me, DamageType.True, 0.5f * _me.Health);
        Assert.That(Cast(door, seconds: 0.4f), Is.False, "not healed yet");
        _me.RestoreFullHealth();
        Assert.That(Cast(door), Is.True);
        for (int i = 0; i < 100; i++) _s.Match.Step();
        Assert.That(Vec2.Distance(_me.Position, _me.RespawnPoint), Is.GreaterThan(50f), "at a Bulwark of its own");
    }
}
