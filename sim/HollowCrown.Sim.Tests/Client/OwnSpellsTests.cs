using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The shelf of spells as the player sees it, and the keys that ask for them and cast them.</summary>
public class OwnSpellsTests
{
    private const int First = SpellCatalogue.FirstSlot;
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private MatchSession _s = null!;
    private OwnHud _hud = null!;
    private readonly Snapshot _snapshot = new Snapshot();
    private Unit Me => _s.Team1[0];
    private OwnSpells Spells => _hud.Spells;

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        _hud = new OwnHud(Content, Wire);
        Step();
    }

    private void Step()
    {
        _s.Match.Step();
        _snapshot.Capture(_s.World, Me.Team, Wire);
        Assert.That(_hud.Update(_snapshot, Me.Id), Is.True);
    }

    private static int Index(string name) => Enumerable.Range(0, Content.Spells.Count).Single(i => Content.Spells[i].Id == "spell." + name);

    private void Take(string name, int place)
    {
        _s.World.Commands.Enqueue(Command.Choose(Me.Id, Index(name), place));
        Step();
    }

    [Test]
    public void It_shows_what_is_held_and_what_suits_the_role()
    {
        Assert.That(Spells.Count, Is.EqualTo(Content.Spells.Count));
        Assert.That(Enumerable.Range(0, Spells.Count).Select(i => Spells[i]), Is.EqualTo(Enumerable.Range(0, Spells.Count).Select(i => Content.Spells[i])));
        Assert.That((Spells.Held(0), Spells.Held(1), Spells.Place), Is.EqualTo((-1, -1, 0)));
        ClaimantRole role = Content.Claimants.Get(Me.Archetype).Role;
        Assert.That(Enumerable.Range(0, Spells.Count).Where(Spells.IsAdvised), Is.EquivalentTo(new[] { Content.Spells.Advised(role, 0), Content.Spells.Advised(role, 1) }));
        Take("second_skin", 1);
        Assert.That((Spells.Held(0), Spells.Held(1)), Is.EqualTo((-1, Index("second_skin"))));
        Assert.That((Spells.PlaceOf(Index("second_skin")), Spells.PlaceOf(Index("kings_brand"))), Is.EqualTo((1, -1)));
        Assert.That(_hud.Ability(First + 1).Definition, Is.SameAs(Content.Spells[Index("second_skin")]));
    }

    [Test]
    public void It_shows_the_role_and_when_another_may_be_taken()
    {
        ClaimantRole own = Content.Claimants.Get(Me.Archetype).Role;
        Assert.That((Spells.Role, Spells.MayServe), Is.EqualTo(((ClaimantRole?)own, true)));
        int was = Spells.Version;
        _s.World.Commands.Enqueue(Command.Serve(Me.Id, ClaimantRole.Jungle));
        Step();
        Assert.That((Spells.Role, Spells.Version != was), Is.EqualTo(((ClaimantRole?)ClaimantRole.Jungle, true)));
        Assert.That(Enumerable.Range(0, Spells.Count).Where(Spells.IsAdvised), Is.EquivalentTo(new[] { Content.Spells.Advised(ClaimantRole.Jungle, 0), Content.Spells.Advised(ClaimantRole.Jungle, 1) }));
        int knife = Content.Regalia.Get("regalia.skinning_knife").Index;
        Assert.That((_hud.Shop[knife].CanBuy, _hud.Shop.HoldsHunt, _hud.Advice.Build.PlaceOf(Content.Regalia.HuntFor(Content.Claimants.Get(Me.Archetype).Strengths)!)), Is.EqualTo((true, false, 0)));
        _s.World.Commands.Enqueue(Command.Buy(Me.Id, knife));
        Step();
        Assert.That((Spells.MayServe, _hud.Shop.HoldsHunt), Is.EqualTo((false, true)), "with the hunt's own in hand");
        _s.World.Commands.Enqueue(Command.Sell(Me.Id, 0));
        Step();
        Assert.That(Spells.MayServe, Is.True);
        was = Spells.Version;
        Me.Position = new Vec2(60f, 64f);
        Step();
        Assert.That((Spells.Role, Spells.MayServe, Spells.Version != was), Is.EqualTo(((ClaimantRole?)ClaimantRole.Jungle, false, true)), "away from the shop");
        _hud.Update(_snapshot, UnitId.None);
        Assert.That((Spells.Role, Spells.MayServe), Is.EqualTo(((ClaimantRole?)null, false)));
    }

    [Test]
    public void The_player_asks_for_a_role()
    {
        PlayerControls c = Holding("second_skin");
        c.Serve(ClaimantRole.Jungle);
        Assert.That((c.CommandCount, c.Command(0).Type, c.Command(0).Slot, c.Command(0).Unit), Is.EqualTo((1, CommandType.Serve, (int)ClaimantRole.Jungle, Mine)));
        foreach (ClaimantRole role in Enum.GetValues<ClaimantRole>())
            Assert.That((HudText.Role(role).Length, HudText.Duty(role).Length > 20), Is.EqualTo((HudText.Role(role).Trim().Length, true)));
        Assert.That(Enum.GetValues<ClaimantRole>().Select(HudText.Duty).Distinct().Count(), Is.EqualTo(5));
    }

    [Test]
    public void Two_presses_fill_the_two_places_and_the_third_goes_where_the_player_says()
    {
        Take("second_skin", Spells.Place);
        Assert.That(Spells.Place, Is.EqualTo(1), "on to the empty one");
        Take("riders_haste", Spells.Place);
        Assert.That(Spells.Place, Is.EqualTo(1), "none is empty: it stays");
        Take("kings_brand", Spells.Place);
        Assert.That((Spells.Held(0), Spells.Held(1), Spells.Place), Is.EqualTo((Index("second_skin"), Index("kings_brand"), 1)));
        Spells.Pick(0);
        Take("kings_brand", Spells.Place);
        Assert.That((Spells.Held(0), Spells.Held(1), Spells.Place), Is.EqualTo((Index("kings_brand"), Index("second_skin"), 0)), "they change places");
        Spells.Pick(2);
        Spells.Pick(-1);
        Assert.That(Spells.Place, Is.Zero);
    }

    [Test]
    public void Its_version_moves_when_there_is_something_new_to_draw_and_only_then()
    {
        int was = Spells.Version;
        for (int i = 0; i < 5; i++) Step();
        Spells.Pick(0);
        Assert.That(Spells.Version, Is.EqualTo(was));
        Spells.Pick(1);
        Assert.That(Spells.Version, Is.Not.EqualTo(was));
        was = Spells.Version;
        Take("second_skin", 0);
        Assert.That(Spells.Version, Is.Not.EqualTo(was));
        was = Spells.Version;
        Assert.That(_hud.Update(_snapshot, UnitId.None), Is.False);
        Assert.That(Spells.Version, Is.Not.EqualTo(was));
        Assert.That((Spells.Held(0), Spells.Place, Enumerable.Range(0, Spells.Count).Any(Spells.IsAdvised)), Is.EqualTo((-1, 0, false)), "nobody's");
    }

    // ---------------- The keys ----------------

    private static readonly UnitId Mine = new UnitId(3, 1);
    private static readonly Pointed Foe = new Pointed(new UnitId(9, 2), TeamId.Team2, new Vec2(12, 11));

    private static PlayerControls Holding(string first, string? second = null, bool onFoe = true)
    {
        var kits = new ClaimantKits(Content, Wire);
        int archetype = Enumerable.Range(0, Wire.ArchetypeCount).First(a => Wire.Archetype(a) == "claimant.grael");
        var c = new PlayerControls(kits, Mine, TeamId.Team1);
        c.Hold(0, Content.Spells[Index(first)]);
        if (second != null) c.Hold(1, Content.Spells[Index(second)]);
        c.Frame(archetype, new Vec2(10, 10), true, new Vec2(14, 12), onFoe ? Foe : Pointed.None);
        return c;
    }

    private static Command[] Sent(PlayerControls c) => Enumerable.Range(0, c.CommandCount).Select(i => c.Command(i)).ToArray();

    [Test]
    public void Choosing_asks_for_a_spell_in_a_place_that_there_is()
    {
        PlayerControls c = Holding("second_skin");
        c.Choose(4, 1);
        Assert.That(Sent(c), Has.Length.EqualTo(1));
        Command sent = c.Command(0);
        Assert.That((sent.Type, sent.Unit, sent.Slot), Is.EqualTo((CommandType.Choose, Mine, SpellCatalogue.Code(4, 1))));
        c.Choose(-1, 0);
        c.Choose(4, 2);
        c.Choose(4, -1);
        c.LevelUp(First);
        Assert.That(c.CommandCount, Is.EqualTo(1), "and a spell takes no skill point");
    }

    [Test]
    public void One_on_oneself_goes_off_at_once_and_one_on_an_enemy_waits_for_him()
    {
        PlayerControls c = Holding("second_skin", "gaolers_grip");
        c.AbilityDown(First, false);
        Assert.That((Sent(c).Single().Type, c.Command(0).Slot), Is.EqualTo((CommandType.Cast, First)));
        c.AbilityDown(First + 1, true);
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((First + 1, 1)), "nobody grips himself");
        c.Primary();
        Assert.That((c.Command(1).Type, c.Command(1).Slot, c.Command(1).Target), Is.EqualTo((CommandType.Cast, First + 1, Foe.Id)));
        c = Holding("gaolers_grip", onFoe: false);
        c.AbilityDown(First, false);
        c.Primary();
        Assert.That(c.CommandCount, Is.Zero);
    }

    [Test]
    public void The_door_goes_where_the_minimap_is_clicked_and_what_reaches_less_far_waits()
    {
        PlayerControls c = Holding("servants_door", "funeral_bells");
        var there = new Vec2(140, 64);
        Assert.That(c.MapConfirm(there), Is.False, "nothing is aimed");
        c.AbilityDown(First + 1, false);
        Assert.That(c.MapConfirm(there), Is.False);
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((First + 1, 0)));
        c.AbilityDown(First, false);
        Assert.That(c.MapConfirm(new Vec2(float.NaN, 64)), Is.False);
        Assert.That(c.MapConfirm(there), Is.True);
        Command sent = Sent(c).Single();
        Assert.That((sent.Type, sent.Unit, sent.Slot, sent.Point, c.Aiming), Is.EqualTo((CommandType.Cast, Mine, First, there, -1)));
        Assert.That(c.MapConfirm(there), Is.False, "once");
    }

    [Test]
    public void An_empty_place_does_nothing_and_a_spell_put_away_is_aimed_no_more()
    {
        PlayerControls c = Holding("gaolers_grip");
        c.AbilityDown(First + 1, false);
        Assert.That(c.Aiming, Is.EqualTo(-1));
        c.AbilityDown(First, false);
        c.Hold(0, Content.Spells[Index("gaolers_grip")]);
        c.Hold(1, Content.Spells[Index("second_skin")]);
        Assert.That(c.Aiming, Is.EqualTo(First), "the same one, and the other place");
        c.Hold(0, null);
        Assert.That(c.Aiming, Is.EqualTo(-1));
    }

    [TestCase(TargetFilter.Rival, false, UnitKind.Claimant, true)]
    [TestCase(TargetFilter.Rival, true, UnitKind.Claimant, false)]
    [TestCase(TargetFilter.Rival, false, UnitKind.Levy, false)]
    [TestCase(TargetFilter.Rival, false, UnitKind.Structure, false)]
    [TestCase(TargetFilter.Beast, false, UnitKind.Levy, true)]
    [TestCase(TargetFilter.Beast, false, UnitKind.Monster, true)]
    [TestCase(TargetFilter.Beast, true, UnitKind.Levy, false)]
    [TestCase(TargetFilter.Beast, false, UnitKind.Claimant, false)]
    [TestCase(TargetFilter.Beast, false, UnitKind.Structure, false)]
    [TestCase(TargetFilter.OwnLevy, true, UnitKind.Levy, true)]
    [TestCase(TargetFilter.OwnLevy, false, UnitKind.Levy, false)]
    [TestCase(TargetFilter.OwnLevy, true, UnitKind.Claimant, false)]
    [TestCase(TargetFilter.OwnLevy, true, UnitKind.Structure, false)]
    [TestCase(TargetFilter.Companion, true, UnitKind.Claimant, true)]
    [TestCase(TargetFilter.Companion, true, UnitKind.Levy, true)]
    [TestCase(TargetFilter.Companion, false, UnitKind.Claimant, false)]
    public void The_pointer_is_only_on_whom_the_spell_may_strike(TargetFilter filter, bool own, UnitKind kind, bool fits) =>
        Assert.That(Pointing.Fits(filter, own, kind), Is.EqualTo(fits));

    [Test]
    public void Every_spell_says_what_it_does()
    {
        for (int i = 0; i < Content.Spells.Count; i++)
        {
            string text = AbilityText.Of(Content.Spells[i], 1, null);
            Assert.That(text, Has.Length.GreaterThan(20), Content.Spells[i].Id);
            Assert.That(text, Does.Not.Contain("Next rank"), "it comes with the level");
            TestContext.Progress.WriteLine($"{HudText.Name(Content.Spells[i].Id)}: {text.Replace('\n', ' ')}");
        }
    }
}
