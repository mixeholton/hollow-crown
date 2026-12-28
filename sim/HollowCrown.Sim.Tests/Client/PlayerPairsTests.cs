using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>
/// Two keys in turn: the first of Ursel's three basic keys only begins, the second casts what the two make. Her kit: 0 a
/// direction, 1 a point, 2 an ally, 3 a point, 8 a point, 9 and 10 herself.
/// </summary>
public class PlayerPairsTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly ClaimantKits Kits = new ClaimantKits(Content, Wire);
    private static readonly UnitId Me = new UnitId(3, 1), Friend = new UnitId(4, 1);
    private static readonly Vec2 Here = new Vec2(10, 10), Ground = new Vec2(14, 12);
    private static readonly int Cook = Archetype("claimant.ursel");
    private PlayerControls _keys = null!;

    private static int Archetype(string who) => Enumerable.Range(0, Wire.ArchetypeCount).First(a => Wire.Archetype(a) == who);

    [SetUp]
    public void SetUp()
    {
        _keys = new PlayerControls(Kits, Me, TeamId.Team1);
        Array.Fill(_keys.Modes, CastMode.Quick);
        Frame();
    }

    private void Frame(int? who = null) => _keys.Frame(who ?? Cook, Here, true, Ground, new Pointed(Friend, TeamId.Team1, new Vec2(9, 12)));

    private int[] Slots() => Enumerable.Range(0, _keys.CommandCount).Select(i => _keys.Command(i)).Where(c => c.Type == CommandType.Cast).Select(c => c.Slot).ToArray();

    private void Press(params int[] keys)
    {
        foreach (int key in keys) _keys.AbilityDown(key, false);
    }

    [TestCase(0, 0, 0)]
    [TestCase(1, 1, 1)]
    [TestCase(2, 2, 2)]
    [TestCase(0, 1, 8)]
    [TestCase(1, 0, 8)]
    [TestCase(0, 2, 9)]
    [TestCase(2, 0, 9)]
    [TestCase(1, 2, 10)]
    [TestCase(2, 1, 10)]
    public void The_first_key_sends_nothing_and_the_second_what_the_two_make(int first, int second, int cast)
    {
        Press(first);
        Assert.That((_keys.CommandCount, _keys.Begun, _keys.IsAiming, _keys.Aiming), Is.EqualTo((0, first, true, -1)));
        Press(second);
        Assert.That(Slots(), Is.EqualTo(new[] { cast }));
        Assert.That((_keys.Begun, _keys.IsAiming, _keys.Asked.What, _keys.Asked.Slot), Is.EqualTo((-1, false, AskedFor.Cast, cast)));
        Assert.That(Kits[Cook]![cast], Is.Not.Null);
    }

    [Test]
    public void The_ultimate_the_traps_and_the_spells_take_one_press_and_leave_what_was_begun()
    {
        _keys.Hold(0, Content.Spells[0]);
        Press(0, 3, SpellCatalogue.FirstSlot);
        Assert.That((Slots(), _keys.Begun), Is.EqualTo((new[] { 3, SpellCatalogue.FirstSlot }, 0)));
        Press(1);
        Assert.That(Slots().Last(), Is.EqualTo(8));
    }

    [Test]
    public void It_waits_through_walking_and_fighting_and_Escape_drops_it()
    {
        Press(2);
        _keys.Secondary();
        _keys.MapOrder(new Vec2(40, 40));
        _keys.AttackMoveKey();
        _keys.Primary();
        _keys.Stop();
        _keys.Recall();
        _keys.LevelUp(1);
        Frame();
        Assert.That((_keys.Begun, Slots().Length), Is.EqualTo((2, 0)));
        _keys.Cancel();
        Assert.That((_keys.Begun, _keys.IsAiming), Is.EqualTo((-1, false)));
        Press(0);
        Assert.That((_keys.Begun, Slots().Length), Is.EqualTo((0, 0)), "a new first one");
    }

    /// <summary>What the two make is aimed as any ability is, with the settings of the key pressed last.</summary>
    [Test]
    public void Its_second_key_says_how_it_is_aimed()
    {
        (_keys.Modes[0], _keys.Modes[1]) = (CastMode.QuickWithIndicator, CastMode.Normal);
        Press(0, 1);
        Assert.That((_keys.Aiming, Slots().Length, _keys.Asked.What), Is.EqualTo((8, 0, AskedFor.Aim)));
        _keys.AbilityUp(0);
        _keys.AbilityUp(1);
        Assert.That((_keys.Aiming, Slots().Length), Is.EqualTo((8, 0)), "a click sends it");
        _keys.Primary();
        Assert.That((_keys.Aiming, Slots()), Is.EqualTo((-1, new[] { 8 })));

        _keys.ClearCommands();
        Press(1, 0);
        _keys.AbilityUp(1);
        Assert.That((_keys.Aiming, Slots().Length), Is.EqualTo((8, 0)), "the other key let go");
        _keys.AbilityUp(0);
        Assert.That((_keys.Aiming, Slots()), Is.EqualTo((-1, new[] { 8 })));
        _keys.AbilityUp(0);
        Assert.That(Slots(), Has.Length.EqualTo(1));
    }

    [Test]
    public void A_second_key_that_casts_at_once_does_so_whichever_it_is_of_the_two()
    {
        (_keys.Modes[0], _keys.Modes[1]) = (CastMode.Quick, CastMode.Normal);
        Press(1, 0);
        Assert.That((_keys.Aiming, Slots()), Is.EqualTo((-1, new[] { 8 })));
        Press(0, 1);
        Assert.That((_keys.Aiming, Slots().Length), Is.EqualTo((8, 1)), "and the other waits for the click");
    }

    [Test]
    public void To_begin_anew_drops_an_aim()
    {
        _keys.Modes[1] = CastMode.Normal;
        Press(0, 1, 2);
        Assert.That((_keys.Aiming, _keys.Begun), Is.EqualTo((-1, 2)));
    }

    [Test]
    public void With_the_self_cast_key_it_is_for_herself()
    {
        Press(2);
        _keys.AbilityDown(2, selfCast: true);
        Assert.That((_keys.Command(0).Slot, _keys.Command(0).Target), Is.EqualTo((2, Me)));
        Press(2, 2);
        Assert.That(_keys.Command(1).Target, Is.EqualTo(Friend));
    }

    [Test]
    public void Nobody_else_waits_for_a_second_key()
    {
        Press(0);
        Frame(Archetype("claimant.quill"));
        Assert.That(_keys.Begun, Is.EqualTo(-1), "begun as somebody else");
        Press(0, 1);
        Assert.That((_keys.Begun, Slots()), Is.EqualTo((-1, new[] { 0, 1 })));
        Frame(0);
        Press(0);
        Assert.That(_keys.Begun, Is.EqualTo(-1));
    }

    [Test]
    public void What_is_not_learned_begins_nothing()
    {
        _keys.Learned(1, false);
        Press(1);
        Assert.That((_keys.Begun, _keys.Asked.What, _keys.Asked.Slot, _keys.CommandCount), Is.EqualTo((-1, AskedFor.Cast, 1, 0)));
        _keys.Learned(1, true);
        Press(1);
        Assert.That(_keys.Begun, Is.EqualTo(1));
    }

    private sealed class Match
    {
        public readonly MatchSession Session;
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        private readonly Snapshot _snapshot = new Snapshot();

        public Match(string who, int level = 6)
        {
            MatchConfig config = MatchConfig.Standard(1, 3);
            config.Team1 = new[] { who };
            Session = MatchFactory.Create(Content, config);
            EconomySystem.GrantExperience(Me, Progression.TotalExperienceFor(level));
            Me.RestoreFullResource();
        }

        public Unit Me => Session.Team1[0];

        public void Show()
        {
            Session.Match.Step();
            _snapshot.Capture(Session.World, TeamId.Team1, Wire);
            Assert.That(Hud.Update(_snapshot, Me.Id), Is.True);
        }
    }

    /// <summary>The panel shows under each key what it would cast now.</summary>
    [Test]
    public void The_panel_shows_what_the_second_key_would_make()
    {
        var match = new Match("claimant.ursel");
        match.Show();
        OwnHud hud = match.Hud;
        Assert.That(Enumerable.Range(0, 8).Select(hud.SlotOf), Is.EqualTo(Enumerable.Range(0, 8)));
        hud.Begun = 1;
        Assert.That(Enumerable.Range(0, 8).Select(hud.SlotOf), Is.EqualTo(new[] { 8, 1, 10, 3, 4, 5, 6, 7 }));
        hud.Begun = 0;
        Assert.That(Enumerable.Range(0, 3).Select(hud.SlotOf), Is.EqualTo(new[] { 0, 8, 9 }));
        var other = new Match("claimant.quill");
        other.Show();
        other.Hud.Begun = 1;
        Assert.That(other.Hud.SlotOf(0), Is.Zero);
    }

    [Test]
    public void It_knows_the_rank_and_the_wait_of_what_two_make()
    {
        var match = new Match("claimant.ursel");
        match.Show();
        Assert.That((match.Hud.Ability(8).State, match.Hud.Ability(8).CanLevel), Is.EqualTo((AbilityState.Unlearned, false)));
        for (int i = 0; i < 2; i++)
            for (int slot = 0; slot < 2; slot++) match.Me.Abilities.Learn(slot);
        match.Show();
        Assert.That((match.Hud.Ability(8).State, match.Hud.Ability(8).Rank, match.Hud.Ability(9).State), Is.EqualTo((AbilityState.Ready, 2, AbilityState.Unlearned)));
        Assert.That(match.Hud.Ability(8).Definition!.Id, Is.EqualTo("ursel.fat_in_the_fire"));
        match.Session.World.Commands.Enqueue(Command.Cast(match.Me.Id, 8, match.Me.Position + new Vec2(2f, 0f)));
        match.Show();
        Assert.That(match.Hud.Ability(8).Casting, Is.True);
        for (int i = 0; i < 8; i++) match.Show();
        Assert.That((match.Hud.Ability(8).State, match.Hud.Ability(0).State), Is.EqualTo((AbilityState.Cooling, AbilityState.Ready)));
        Assert.That(match.Hud.Ability(8).CooldownSeconds, Is.InRange(11f, 11.5f));
    }

    [Test]
    public void A_key_that_makes_nothing_yet_says_why()
    {
        var match = new Match("claimant.ursel");
        match.Me.Abilities.Learn(0);
        match.Show();
        var keys = new PlayerControls(Kits, match.Me.Id, TeamId.Team1);
        string Say(int key)
        {
            keys.Frame(Cook, match.Me.Position, true, match.Me.Position, Pointed.None);
            keys.AbilityDown(key, false);
            match.Hud.Why.Hear(keys, match.Hud);
            return match.Hud.Why.Text;
        }
        Assert.That(Say(0), Is.Empty);
        Assert.That(Say(1), Is.EqualTo("Both of the two must be learned first"));
        keys.Learned(1, false);
        Assert.That(Say(1), Is.EqualTo("Not learned yet: click the + over it"));
    }
}
