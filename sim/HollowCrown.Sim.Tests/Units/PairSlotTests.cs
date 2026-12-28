using System;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Units;

/// <summary>More abilities than keys: what two of a Claimant's first three make has a slot of its own, and a rank between theirs.</summary>
public class PairSlotTests
{
    private static ClaimantRig Fresh()
    {
        var rig = new ClaimantRig("claimant.ursel");
        for (int slot = 0; slot < AbilitySlots.Count; slot++)
            if (rig.Me.Abilities[slot].Definition is AbilityDefinition d) rig.Me.Abilities.Assign(slot, d);
        return rig;
    }

    private static int[] Pairs(Unit u) => Enumerable.Range(AbilitySlots.FirstPair, AbilitySlots.Pairs).Select(s => u.Abilities[s].Rank).ToArray();

    [Test]
    public void Every_two_of_the_first_three_have_one_slot_whichever_comes_first()
    {
        for (int one = 0; one < AbilitySlots.Ultimate; one++)
        {
            Assert.That(AbilitySlots.PairOf(one, one), Is.EqualTo(one), "one twice is that one");
            for (int other = one + 1; other < AbilitySlots.Ultimate; other++)
            {
                int pair = AbilitySlots.PairOf(one, other);
                Assert.That(AbilitySlots.PairOf(other, one), Is.EqualTo(pair));
                Assert.That(AbilitySlots.PartsOf(pair), Is.EqualTo((one, other)));
            }
        }
        Assert.That(new[] { AbilitySlots.PairOf(0, 1), AbilitySlots.PairOf(0, 2), AbilitySlots.PairOf(1, 2) }, Is.EqualTo(new[] { 8, 9, 10 }));
    }

    [Test]
    public void The_slots_of_each_kind_do_not_overlap()
    {
        int[] traps = Enumerable.Range(DeviceCatalogue.FirstSlot, DeviceCatalogue.MostDevices).ToArray(), spells = Enumerable.Range(0, AbilitySlots.Count).Where(SpellCatalogue.IsSlot).ToArray(),
            own = Enumerable.Range(-2, AbilitySlots.Count + 4).Where(AbilitySlots.IsOwn).ToArray();
        Assert.That(spells, Is.EqualTo(new[] { 6, 7 }));
        Assert.That(own, Is.EqualTo(new[] { 0, 1, 2, 3, 8, 9, 10 }));
        Assert.That(own.Concat(traps).Concat(spells), Is.EquivalentTo(Enumerable.Range(0, AbilitySlots.Count)));
        Assert.That(Enumerable.Range(-2, AbilitySlots.Count + 4).Where(AbilitySlots.IsPair), Is.EqualTo(new[] { 8, 9, 10 }));
    }

    [Test]
    public void What_two_make_is_learned_with_the_second_of_them_and_its_rank_lies_halfway()
    {
        Unit me = Fresh().Me;
        Assert.That(Pairs(me), Is.EqualTo(new[] { 0, 0, 0 }));
        me.Abilities.Learn(0);
        Assert.That(Pairs(me), Is.EqualTo(new[] { 0, 0, 0 }), "one alone makes nothing");
        me.Abilities.Learn(2);
        Assert.That(Pairs(me), Is.EqualTo(new[] { 0, 1, 0 }));
        me.Abilities.Learn(1);
        me.Abilities.Learn(0);
        Assert.That(Pairs(me), Is.EqualTo(new[] { 1, 1, 1 }), "2 and 1: rounded down");
        me.Abilities.Learn(0);
        Assert.That(Pairs(me), Is.EqualTo(new[] { 2, 2, 1 }));
        for (int i = 0; i < 5; i++)
            for (int slot = 0; slot < AbilitySlots.Ultimate; slot++) me.Abilities.Learn(slot);
        Assert.That(Pairs(me), Is.EqualTo(new[] { 5, 5, 5 }));
        Assert.That(me.Abilities[AbilitySlots.Ultimate].Rank, Is.Zero);
    }

    [Test]
    public void It_takes_no_point_of_its_own()
    {
        ClaimantRig rig = Fresh();
        rig.Me.Abilities.Learn(0);
        rig.Me.Abilities.Learn(1);
        int points = rig.Me.SkillPoints;
        Assert.That(points, Is.GreaterThan(0));
        for (int pair = AbilitySlots.FirstPair; pair < AbilitySlots.Count; pair++)
        {
            Assert.That(rig.Me.Abilities.Learn(pair), Is.False);
            Assert.That(Progression.MaxRankAt(pair, 18), Is.Zero);
            rig.World.Commands.Enqueue(Command.LevelUp(rig.Me.Id, pair));
        }
        rig.Run(1);
        Assert.That((rig.Me.SkillPoints, Pairs(rig.Me)[0]), Is.EqualTo((points, 1)));
        rig.World.Commands.Enqueue(Command.LevelUp(rig.Me.Id, 2));
        rig.Run(1);
        Assert.That((rig.Me.SkillPoints, Pairs(rig.Me)), Is.EqualTo((points - 1, new[] { 1, 1, 1 })), "but grows with the order that raises one of its two");
    }

    [Test]
    public void Whoever_has_none_casts_none()
    {
        var rig = new ClaimantRig("claimant.pell");
        for (int pair = AbilitySlots.FirstPair; pair < AbilitySlots.Count; pair++)
        {
            Assert.That((rig.Me.Abilities[pair].Definition, rig.Me.Abilities[pair].Rank), Is.EqualTo(((AbilityDefinition?)null, 0)));
            rig.Cast(pair, ClaimantRig.V(3));
        }
        long refused = rig.World.Commands.Rejected;
        rig.Run(2);
        Assert.That(rig.World.Commands.Rejected - refused, Is.EqualTo(AbilitySlots.Pairs));
        Assert.That(rig.Me.Casting.IsActive, Is.False);
    }

    [Test]
    public void A_kit_is_what_the_keys_cast_and_then_what_two_make()
    {
        ClaimantCatalogue roster = ClaimantCatalogueTests.Roster();
        ClaimantDefinition cook = roster.Get("claimant.ursel"), other = roster.Get("claimant.pell");
        Assert.That(Enumerable.Range(0, cook.KitCount).Select(cook.Kit), Is.EqualTo(cook.Abilities.Concat(cook.Pairs)));
        Assert.That((cook.HasPairs, cook.KitCount, other.HasPairs, other.KitCount), Is.EqualTo((true, 7, false, 4)));
    }

    [TestCase("", null)]
    [TestCase("\"pairs\": [\"ursel.broth\", \"ursel.spitting_pan\", \"ursel.fat_in_the_fire\"],", null)]
    [TestCase("\"pairs\": [\"ursel.broth\", \"ursel.spitting_pan\"],", "pairs must be 3 abilities")]
    [TestCase("\"pairs\": [],", "pairs must be 3 abilities")]
    [TestCase("\"pairs\": [\"ursel.broth\", \"ursel.spitting_pan\", \"ursel.gruel\"],", "unknown ability 'ursel.gruel'")]
    public void They_are_three_or_none(string pairs, string? error) =>
        Check(pairs, "\"ursel.flare_up\", \"ursel.spilt_dripping\", \"ursel.packed_in_salt\", \"ursel.everything_on_the_stove\"", error);

    [Test]
    public void They_need_all_four_keys_to_have_something() =>
        Check("\"pairs\": [\"ursel.broth\", \"ursel.spitting_pan\", \"ursel.fat_in_the_fire\"],", "\"ursel.flare_up\", \"ursel.spilt_dripping\"", "pairs must be 3 abilities, beside 4 others");

    private static void Check(string pairs, string abilities, string? error)
    {
        string json = $$"""
        { "schema": 1, "claimants": [ { "id": "x", "name": "X", "role": "Mid", "strengths": ["Mage"], "races": ["Human"], "difficulty": "Easy", {{pairs}} "radius": 0.5, "sight": 10,
          "stats": { "maxHealth": [500, 1], "attackDamage": [50, 1], "attackSpeed": [0.6, 0], "attackRange": [5, 0], "moveSpeed": [3, 0] }, "abilities": [{{abilities}}] } ] }
        """;
        string[] errors = Array.Empty<string>();
        try
        {
            ClaimantCatalogue.Load(json, ClaimantCatalogueTests.Abilities());
        }
        catch (ContentException e)
        {
            errors = e.Errors.ToArray();
        }
        Assert.That(errors, Has.Length.EqualTo(error == null ? 0 : 1), string.Join("\n", errors));
        if (error != null) Assert.That(errors[0], Does.Contain(error));
    }
}
