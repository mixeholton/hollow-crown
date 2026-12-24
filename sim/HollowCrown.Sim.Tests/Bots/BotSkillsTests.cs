using System;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>When a bot casts what works around itself: only on somebody it reaches (docs/BLUEPRINT.md §6.1).</summary>
public class BotSkillsTests
{
    /// <summary>What strikes around the caster, at its own radius; the rest from 6 m, where a fight has begun.</summary>
    [TestCase("ysolt.solar_wind", 3f)]
    [TestCase("gawen.stave", 2.5f)]
    [TestCase("tobias.toll", 3.5f)]
    [TestCase("tobias.last_bell", 5f)]
    [TestCase("vesper.lights_out", 6f)]
    [TestCase("blaise.kings_silence", 6f)]
    [TestCase("tobias.bronze_hymn", 6f)]
    [TestCase("brakka.mortar_skin", 6f)]
    [TestCase("wren.last_rites", 6f)]
    [TestCase("sorrel.dead_queens_garden", 6f)]
    public void What_strikes_around_it_is_cast_only_on_whom_it_reaches(string id, float reach)
    {
        AbilityDefinition ability = MatchFactoryTests.Content().Abilities.Get(id);
        Assert.That(BotSkills.SelfReach(ability, 1), Is.EqualTo(reach));
        Assert.That((Casts(ability, reach - 0.1f), Casts(ability, reach + 0.1f)), Is.EqualTo((true, false)));
    }

    private sealed class Once : IBot
    {
        public Action<BotContext> Run = _ => { };
        public Once(UnitId unit) { Unit = unit; }
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public void Think(BotContext context) => Run(context);
    }

    /// <summary>Whether a bot with this ability alone casts it with an enemy Claimant so far away.</summary>
    private static bool Casts(AbilityDefinition ability, float metres)
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        Unit me = session.Team1[0], foe = session.Team2[0];
        foe.Position = me.Position + new Vec2(0f, metres); // up: the Throne stands to the right
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int i = 0; i < 3; i++) session.Match.Step(); // vision catches up
        bool? cast = null;
        bot.Run = c =>
        {
            for (int slot = 0; slot < AbilitySlots.Count; slot++) c.Me.Abilities[slot] = default;
            c.Me.Abilities[1] = new BotAbility { Definition = ability, Rank = 1, ReadyAtTick = 0 };
            c.Me.Resource = 1e6f;
            c.Me.Casting = false;
            Sighting target = Enumerable.Range(0, c.Perception.Count).Select(i => c.Perception[i]).Single(s => s.Id == foe.Id);
            cast = BotSkills.TryCast(c, c.Me, target);
        };
        driver.Think();
        return cast!.Value;
    }
}
