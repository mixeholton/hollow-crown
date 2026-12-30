using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Hedda, the Furrier: she wears the skin of the last beast she killed.</summary>
public class HeddaTests
{
    private const int PutOn = 1, Hunt = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.hedda");

    private Unit Beast(string archetype, float east = 3f)
    {
        Unit beast = _rig.World.Units.Spawn(TeamId.Neutral, V(east), 0.5f);
        beast.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 100);
        beast.RestoreFullHealth();
        beast.Archetype = archetype;
        beast.Role = UnitRole.Expendable;
        beast.Brain.GetType().GetProperty("Kind", Any)!.SetValue(beast.Brain, BrainKind.Monster);
        return beast;
    }

    private void Kill(Unit unit, Unit? by) => _rig.World.Combat.Deal(by, unit, DamageType.True, 1e6f);

    [TestCase("monster.wolf_alpha", Pelt.Wolf)]
    [TestCase("monster.wolf", Pelt.Wolf)]
    [TestCase("monster.stone_golem", Pelt.Stone)]
    [TestCase("monster.raven", Pelt.Raven)]
    [TestCase("monster.bog_boar", Pelt.Boar)]
    [TestCase("monster.hollow_hart", Pelt.Boar)]
    [TestCase("monster.thorn_hound", Pelt.Wolf)]
    [TestCase("monster.gaoler_of_rams", Pelt.Homespun)]
    public void She_skins_what_she_kills(string beast, Pelt pelt)
    {
        Assert.That(_rig.Me.Pelts.Carried, Is.EqualTo(Pelt.Homespun));
        Kill(Beast(beast), _rig.Me);
        _rig.Run(1);
        Assert.That(_rig.Me.Pelts.Carried, Is.EqualTo(pelt));
    }

    [Test]
    public void Every_beast_of_the_Hollows_has_a_skin_she_knows()
    {
        string[] ids = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(ClaimantCatalogueTests.ContentPath("content/monsters/camps.json"))).RootElement
            .GetProperty("monsters").EnumerateArray().Select(m => m.GetProperty("id").GetString()!).ToArray();
        Assert.That(ids.Where(id => !id.Contains("gaoler")).Select(PeltRule.Of), Has.None.EqualTo(Pelt.Homespun));
    }

    [Test]
    public void The_last_counts_a_Gaoler_has_none_and_what_others_kill_is_not_hers()
    {
        Unit friend = _rig.Friend(1), levy = _rig.Foe(2);
        Kill(Beast("monster.raven"), _rig.Me);
        _rig.Run(1);
        Kill(Beast("monster.bog_boar"), friend);
        Kill(Beast("monster.gaoler_of_keys"), _rig.Me);
        Kill(levy, _rig.Me);
        _rig.Run(1);
        Assert.That((_rig.Me.Pelts.Carried, friend.Pelts.Carried), Is.EqualTo((Pelt.Raven, Pelt.Homespun)));
        _rig.Me.Role = UnitRole.Claimant;
        Kill(_rig.Me, null);
        _rig.Run(2);
        Assert.That(_rig.Me.Pelts.Carried, Is.EqualTo(Pelt.Raven), "she keeps it when she dies");
        Kill(Beast("monster.wolf"), _rig.Me);
        Assert.That(_rig.Me.Pelts.Carried, Is.EqualTo(Pelt.Raven));
    }

    [Test]
    public void Each_pelt_does_something_else_when_she_puts_it_on()
    {
        (float Speed, float Haste, float Shield, float Armor, float Resist, float Healed, bool Blinded) Wears(Pelt pelt)
        {
            _rig = new ClaimantRig("claimant.hedda");
            Unit me = _rig.Me, foe = _rig.Foe(3);
            me.Pelts.GetType().GetProperty("Carried", Any)!.SetValue(me.Pelts, pelt);
            _rig.World.Combat.Deal(null, me, DamageType.True, 300f);
            float health = me.Health;
            float Now(global::HollowCrown.Sim.Stats.StatId s) => me.Stats.Get(s);
            var before = (Now(global::HollowCrown.Sim.Stats.StatId.MoveSpeed), Now(global::HollowCrown.Sim.Stats.StatId.AttackSpeed), Now(global::HollowCrown.Sim.Stats.StatId.Armor), Now(global::HollowCrown.Sim.Stats.StatId.Resist));
            _rig.Cast(PutOn, V(0));
            _rig.Run(2);
            return (Now(global::HollowCrown.Sim.Stats.StatId.MoveSpeed) - before.Item1, Now(global::HollowCrown.Sim.Stats.StatId.AttackSpeed) - before.Item2, me.Shields.Total,
                Now(global::HollowCrown.Sim.Stats.StatId.Armor) - before.Item3, Now(global::HollowCrown.Sim.Stats.StatId.Resist) - before.Item4, me.Health - health, _rig.Has(foe, StatusKind.Blind) && foe.Health < 5000f);
        }
        var plain = Wears(Pelt.Homespun);
        Assert.That((plain.Speed > 0f, plain.Haste, plain.Shield, plain.Armor, plain.Resist, plain.Healed, plain.Blinded), Is.EqualTo((true, 0f, 0f, 0f, 0f, 0f, false)));
        var wolf = Wears(Pelt.Wolf);
        Assert.That((wolf.Speed > 0f, wolf.Haste > 0f, wolf.Shield, wolf.Armor, wolf.Resist, wolf.Healed, wolf.Blinded), Is.EqualTo((true, true, 0f, 0f, 0f, 0f, false)));
        var stone = Wears(Pelt.Stone);
        Assert.That((stone.Speed, stone.Haste, stone.Shield > 0f, stone.Armor, stone.Resist, stone.Healed, stone.Blinded), Is.EqualTo((0f, 0f, true, 15f, 0f, 0f, false)));
        var raven = Wears(Pelt.Raven);
        Assert.That((raven.Speed, raven.Haste, raven.Shield, raven.Armor, raven.Resist, raven.Healed, raven.Blinded), Is.EqualTo((0f, 0f, 0f, 0f, 0f, 0f, true)));
        var boar = Wears(Pelt.Boar);
        Assert.That((boar.Speed, boar.Haste, boar.Shield, boar.Armor, boar.Resist, boar.Healed > 70f, boar.Blinded), Is.EqualTo((0f, 0f, 0f, 0f, 15f, true, false)));
    }

    [Test]
    public void The_whole_hunt_is_all_four_at_a_higher_rank()
    {
        Unit foe = _rig.Foe(3);
        float armor = _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.Armor), resist = _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.Resist);
        _rig.Cast(Hunt, V(0));
        _rig.Run(8);
        Assert.That((_rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.Armor) - armor, _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.Resist) - resist), Is.EqualTo((25f, 25f)));
        Assert.That((_rig.Me.Shields.Total > 170f, _rig.Has(foe, StatusKind.Blind), _rig.Me.Pelts.Carried), Is.EqualTo((true, true, Pelt.Homespun)));
    }

    [Test]
    public void Nobody_else_has_a_pelt_to_put_on()
    {
        Unit friend = _rig.Friend(1);
        Assert.DoesNotThrow(() => _rig.Land("hedda.put_it_on", friend, friend));
        Assert.That(friend.Statuses.Count, Is.Zero);
    }
}
