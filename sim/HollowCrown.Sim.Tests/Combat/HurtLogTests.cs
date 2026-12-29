using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Combat;

/// <summary>The harm done to Claimants, kept for telling the fallen what felled them (M10).</summary>
public class HurtLogTests
{
    private World _world = null!;
    private Unit _me = null!, _foe = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(16, seed: 1);
        _me = One("claimant.vesper", TeamId.Team1);
        _foe = One("claimant.kesh", TeamId.Team2);
    }

    private Unit One(string id, TeamId team) => ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get(id), team, new global::HollowCrown.Sim.Core.Vec2(10f, 10f));

    private HurtLog Log => _world.Combat.Hurts;

    [Test]
    public void What_hurts_a_Claimant_is_kept_with_who_and_what_did_it()
    {
        _me.Shields.Add(new ModifierSource(9), 15f, 1000);
        DamageResult done = _world.Combat.Deal(_foe, _me, DamageType.Magic, 40f, "kesh.betrayal");
        Assert.That(Log.Count, Is.EqualTo(1));
        LoggedHurt h = Log[0];
        Assert.That((h.Tick, h.Target, h.Source, h.Ability, h.Type, h.Killed), Is.EqualTo((0L, _me.Id, "claimant.kesh", "kesh.betrayal", DamageType.Magic, false)));
        Assert.That((h.Amount, done.Absorbed), Is.EqualTo((done.Absorbed + done.HealthLost, 15f)), "what the shield took is counted");

        _world.Combat.Deal(null, _me, DamageType.True, 1e6f);
        h = Log[1];
        Assert.That((h.Source, h.Ability, h.Type, h.Killed), Is.EqualTo(("", "", DamageType.True, true)));
        Assert.That(h.Amount, Is.LessThan(1000f), "no more than there was");
    }

    [Test]
    public void Nothing_is_kept_of_other_units_own_side_and_what_did_no_harm()
    {
        Unit levy = _world.Units.Spawn(TeamId.Team1, default, 0.5f);
        levy.Stats.SetBase(StatId.MaxHealth, 100);
        levy.RestoreFullHealth();
        _world.Combat.Deal(_foe, levy, DamageType.True, 10f);
        _world.Combat.Deal(_me, _me, DamageType.True, 10f);
        _world.Combat.Deal(One("claimant.brakka", TeamId.Team1), _me, DamageType.True, 10f);
        _world.Combat.Deal(_foe, _me, DamageType.True, 0f);
        Assert.That(Log.Count, Is.Zero);
    }

    [Test]
    public void When_full_the_oldest_goes()
    {
        for (int i = 0; i < HurtLog.Capacity + 3; i++)
        {
            _me.RestoreFullHealth();
            _world.Combat.Deal(_foe, _me, DamageType.True, 1f + i % 100);
        }
        Assert.That(Log.Count, Is.EqualTo(HurtLog.Capacity));
        Assert.That((Log[0].Amount, Log[HurtLog.Capacity - 1].Amount), Is.EqualTo((4f, 1f + (HurtLog.Capacity + 2) % 100)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = Log[HurtLog.Capacity]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = Log[-1]);
    }

    /// <summary>Every ability of the roster that hurts, laid on an enemy Claimant who then walks: all it does bears its name.</summary>
    [Test]
    public void Whatever_an_ability_does_and_however_late_it_is_told_as_that_ability()
    {
        AbilityLibrary all = ClaimantCatalogueTests.Abilities();
        ClaimantCatalogue roster = ClaimantCatalogueTests.Roster();
        var hurt = new HashSet<string>();
        for (int c = 0; c < roster.Count; c++)
        {
            string name = roster[c].Id.Substring("claimant.".Length) + ".";
            foreach (string ability in all.Ids.Where(id => id.StartsWith(name, StringComparison.Ordinal)))
            {
                var rig = new ClaimantRig(roster[c].Id);
                Unit foe = ClaimantSetup.Spawn(rig.World, roster.Get("claimant.brakka"), TeamId.Team2, ClaimantRig.V(2f));
                foe.Stats.SetBase(StatId.MaxHealth, 50_000);
                foe.RestoreFullHealth();
                rig.Land(ability, rig.Me, foe);
                rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Move(foe.Id, ClaimantRig.V(7f)));
                rig.Run(150);
                HurtLog log = rig.World.Combat.Hurts;
                for (int i = 0; i < log.Count; i++)
                {
                    if (log[i].Target != foe.Id || log[i].Source != roster[c].Id) continue;
                    if (log[i].Ability != ability && log[i].Ability.StartsWith(name, StringComparison.Ordinal)) continue; // what is worn or springs is an ability of its own
                    if (log[i].Ability.Length == 0 && ability == "duke.between_your_legs") continue; // once round it they strike it
                    Assert.That(log[i].Ability, Is.EqualTo(ability), $"{log[i].Amount} {log[i].Type}");
                    hurt.Add(ability);
                }
            }
        }
        Assert.That(hurt, Has.Count.GreaterThan(100));
    }

    /// <summary>Every effect that keeps the name of its ability, however deep in the content it is written, has the right one.</summary>
    [Test]
    public void Every_effect_that_hurts_knows_its_ability()
    {
        global::HollowCrown.Sim.Setup.GameContent content = MatchFactoryTests.Content();
        var kinds = new HashSet<Type>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        void Walk(object? it, string ability)
        {
            if (it is null or string || it.GetType().IsPrimitive || it.GetType().IsEnum || !seen.Add(it)) return;
            if (it is IEnumerable many) foreach (object? one in many) Walk(one, ability);
            if (it.GetType().Namespace?.StartsWith("HollowCrown.Sim.", StringComparison.Ordinal) != true) return;
            foreach (System.Reflection.PropertyInfo p in it.GetType().GetProperties().Where(p => p.GetIndexParameters().Length == 0))
            {
                if (it is IEffect && p.Name == "Ability" && p.GetValue(it) is string told)
                {
                    Assert.That(told, Is.EqualTo(ability), it.GetType().Name);
                    kinds.Add(it.GetType());
                }
                else if (typeof(IEnumerable).IsAssignableFrom(p.PropertyType) || p.PropertyType.Namespace?.StartsWith("HollowCrown.Sim.Abilities", StringComparison.Ordinal) == true) Walk(p.GetValue(it), ability);
            }
        }
        foreach (string id in content.Abilities.Ids) Walk(content.Abilities.Get(id).Effects, id);
        Type[] all = typeof(IEffect).Assembly.GetTypes().Where(t => typeof(IEffect).IsAssignableFrom(t) && t.GetProperty("Ability")?.PropertyType == typeof(string)).ToArray();
        Assert.That(kinds, Is.EquivalentTo(all));
        Assert.That(all, Has.Length.GreaterThanOrEqualTo(12));
    }

    /// <summary>One hit that two feel, by a vow, a thread or a doll, is told as what it was.</summary>
    [TestCase("claimant.wren", "wren.vow", TeamId.Team1)]
    [TestCase("claimant.isolde", "isolde.thread", TeamId.Team2)]
    [TestCase("claimant.griselda", "griselda.likeness", TeamId.Team2)]
    public void What_is_passed_on_keeps_its_name(string who, string how, TeamId side)
    {
        var rig = new ClaimantRig(who);
        Unit Other(string id, float east) => ClaimantSetup.Spawn(rig.World, ClaimantCatalogueTests.Roster().Get(id), side, ClaimantRig.V(east));
        Unit one = Other("claimant.quill", 4f), two = Other("claimant.kesh", 5f), struck = one;
        rig.Run(4);
        rig.Land(how, rig.Me, one);
        foreach (Unit u in rig.World.Units) if (u.Summon.Kind == global::HollowCrown.Sim.Summons.SummonKind.Doll) struck = u;
        Unit by = rig.World.Units.Spawn(side == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1, ClaimantRig.V(9f), 0.5f);
        HurtLog log = rig.World.Combat.Hurts;
        int before = log.Count;
        rig.World.Combat.Deal(by, struck, DamageType.Magic, 40f, "brakka.toll");
        LoggedHurt[] told = Enumerable.Range(before, log.Count - before).Select(i => log[i]).ToArray();
        Assert.That(told.Select(h => h.Target), Is.EquivalentTo(struck == one ? new[] { one.Id, two.Id } : new[] { one.Id }));
        Assert.That(told.All(h => h.Ability == "brakka.toll" && h.Type == DamageType.Magic), Is.True);
    }

    private sealed class Spared : IDamageHook
    {
        public void BeforeMitigation(ref DamageInfo damage) { }
        public void AfterMitigation(ref DamageInfo damage) => damage.Amount = 0f;
    }

    [Test]
    public void A_blow_that_comes_to_nothing_is_not_told()
    {
        _world.Combat.AddHook(new Spared());
        _world.Combat.Deal(_foe, _me, DamageType.True, 50f);
        Assert.That(Log.Count, Is.Zero);
    }

    [Test]
    public void A_spell_and_a_trap_have_their_names_too()
    {
        global::HollowCrown.Sim.Setup.GameContent content = MatchFactoryTests.Content();
        var rig = new ClaimantRig("claimant.vesper");
        Unit foe = ClaimantSetup.Spawn(rig.World, ClaimantCatalogueTests.Roster().Get("claimant.brakka"), TeamId.Team2, ClaimantRig.V(2f));
        foreach (IEffect effect in content.Abilities.Get("spell.kings_brand").Effects) effect.Apply(new EffectContext(rig.World, rig.Me, 1, foe.Position, foe));
        foreach (IEffect effect in content.Devices.Find("device.rusty_shackle")!.OnSprung) effect.Apply(new EffectContext(rig.World, rig.Me, 1, foe.Position, foe));
        rig.Run(40);
        HurtLog log = rig.World.Combat.Hurts;
        Assert.That(Enumerable.Range(0, log.Count).Where(i => log[i].Target == foe.Id).Select(i => log[i].Ability), Is.EqualTo(new[] { "device.rusty_shackle", "spell.kings_brand" }));
    }

    [Test]
    public void What_drips_from_the_cask_is_told_as_what_ran_into_it()
    {
        var rig = new ClaimantRig("claimant.cuthbert");
        Unit foe = ClaimantSetup.Spawn(rig.World, ClaimantCatalogueTests.Roster().Get("claimant.quill"), TeamId.Team2, ClaimantRig.V(9f));
        rig.World.Combat.Deal(foe, rig.Me, DamageType.Magic, 100f, "quill.blot");
        rig.Run(60);
        HurtLog log = rig.World.Combat.Hurts;
        LoggedHurt[] told = Enumerable.Range(0, log.Count).Select(i => log[i]).Where(h => h.Target == rig.Me.Id).ToArray();
        Assert.That(told, Has.Length.EqualTo(5));
        Assert.That(told.All(h => h.Ability == "quill.blot" && h.Type == DamageType.Magic && h.Source == "claimant.quill"), Is.True);
    }
}
