using System;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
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

    /// <summary>
    /// Seen five ticks late, someone walks across: what is aimed ahead of him meets him, on the real server, and what is
    /// aimed at where he was seen lands behind him. Who stands is hit either way.
    /// </summary>
    [TestCase("gawen", "clothyard_shaft")]
    [TestCase("mordaunt", "shackle")]
    [TestCase("ysolt", "falling_star")]
    [TestCase("ysolt", "conjunction")]
    [TestCase("sorrel", "bramble")]
    public void Aimed_ahead_it_meets_who_walks(string who, string what)
    {
        Assert.That((Hits(who, what, walks: true, lead: 5), Hits(who, what, walks: true, lead: -1)), Is.EqualTo((true, false)));
        Assert.That((Hits(who, what, walks: false, lead: 5), Hits(who, what, walks: false, lead: -1)), Is.EqualTo((true, true)));
    }

    [Test]
    public void It_aims_no_farther_ahead_than_four_metres_and_not_out_of_reach()
    {
        AbilityDefinition storm = MatchFactoryTests.Content().Abilities.Get("gawen.arrow_storm"); // 0.4 s and 0.6 s more
        var seen = new Sighting(new Sighting(new UnitId(3, 1), TeamId.Team2, UnitRole.Claimant, BrainKind.None, null, new Vec2(10f, 0f), 0.5f, 1f, 1f, 1f, false, 1, true, 0), new Vec2(0f, 0.1f));
        Assert.That(Vec2.Distance(BotSkills.Ahead(Vec2.Zero, in seen, storm, 1, 5), new Vec2(10f, 3.5f)), Is.LessThan(1e-4f));
        seen = new Sighting(in seen, new Vec2(0f, 0.3f));
        Assert.That(BotSkills.Ahead(Vec2.Zero, in seen, storm, 1, 5), Is.EqualTo(new Vec2(10f, BotSkills.MostLead)));
        Assert.That((Casts("gawen", "arrow_storm", walks: true, lead: -1, 7.5f, off: true).Cast, Casts("gawen", "arrow_storm", walks: true, lead: 5, 7.5f, off: true).Cast),
            Is.EqualTo((true, false)), "he walks out of reach");
    }

    /// <summary>Whether what a bot casts hurts one who walks across its line at 5 m/s, or stands.</summary>
    private static bool Hits(string who, string what, bool walks, int lead) => Casts(who, what, walks, lead, 6f).Hurt;

    private static (bool Cast, bool Hurt) Casts(string who, string what, bool walks, int lead, float away, bool off = false)
    {
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { "claimant." + who };
        MatchSession session = MatchFactory.Create(content, config);
        Unit me = session.Team1[0], foe = session.Team2[0];
        EconomySystem.GrantExperience(me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < AbilitySlots.Count; slot++) me.Abilities.Learn(slot);
        foe.Stats.SetBase(StatId.MoveSpeed, 5f);
        foe.RestoreFullHealth();
        me.Position = new Vec2(103f, 64f); // the Crown's room
        foe.Position = new Vec2(103f + away, walks ? 58f : 62f);
        if (off) foe.Position = new Vec2(103f + away, 64f);
        if (walks) session.World.Commands.Enqueue(Command.Move(foe.Id, off ? new Vec2(130f, 64f) : new Vec2(103f + away, 72f)));
        var bot = new Once(me.Id) { ReactionTicks = 5 };
        var driver = new BotDriver(session.World, new IBot[] { bot });
        bool cast = false;
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count && !cast && session.World.Tick > 25; i++)
            {
                if (c.Perception[i].Id != foe.Id || !c.Perception[i].Visible) continue;
                for (int slot = 0; slot < AbilitySlots.Count; slot++) if (c.Me.Abilities[slot].Definition?.Id != who + "." + what) c.Me.Abilities[slot] = default;
                cast = BotSkills.TryCast(c, c.Me, c.Perception[i], lead);
            }
        };
        for (int t = 0; t < 90; t++)
        {
            driver.Think();
            session.Match.Step();
        }
        return (cast, cast && foe.Health < foe.Stats.Get(StatId.MaxHealth));
    }

    private sealed class Once : IBot
    {
        public Action<BotContext> Run = _ => { };
        public Once(UnitId unit) { Unit = unit; }
        public UnitId Unit { get; }
        public int ReactionTicks { get; init; }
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
