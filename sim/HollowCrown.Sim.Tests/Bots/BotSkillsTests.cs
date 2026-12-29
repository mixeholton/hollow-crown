using System;
using System.Collections.Generic;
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
using HollowCrown.Sim.Summons;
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
    [TestCase("bram.strip_the_bark", 4f)]
    [TestCase("aldous.fumes", 3f)]
    [TestCase("lenore.open_vein", 6f)]
    [TestCase("maud.the_reckoning", 6f)]
    [TestCase("wat.the_mill_turns", 5f)]
    [TestCase("corvin.soot", 3f)]
    [TestCase("corvin.chimney_fire", 4.5f)]
    [TestCase("edith.drop_cloth", 6f)]
    [TestCase("hob.potters_wheel", 2.8f)]
    [TestCase("hob.shatter", 4f)]
    [TestCase("emeric.flash", 3f)]
    [TestCase("joan.great_wash_day", 6f)]
    [TestCase("ingram.stand_fast", 3f)]
    [TestCase("ingram.nobody_passes", 4f)]
    [TestCase("gerta.pewter", 6f)]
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
    [TestCase("lenore", "lancet")]
    [TestCase("aldous", "vitriol")]
    [TestCase("perrin", "shaft_of_light")]
    [TestCase("lambert", "pendulum")]
    [TestCase("lambert", "the_clock_stops")]
    [TestCase("edith", "pin")]
    [TestCase("hob", "thrown_pot")]
    [TestCase("rafe", "thrown_blade")]
    [TestCase("emeric", "thunderhead")]
    [TestCase("joan", "slops")]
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

    /// <summary>With rods at (5, 0) and (5, 5) from him, somebody on a line is struck at, and somebody off every line is not.</summary>
    [TestCase(3f, 0f, true)]
    [TestCase(5f, 3f, true)]
    [TestCase(2f, 2.2f, true)]
    [TestCase(2f, -1.3f, true)] // beside it, but the lightning is 1.8 m wide
    [TestCase(2f, -1.5f, false)]
    [TestCase(3.5f, 1.5f, false)]
    [TestCase(-3f, 0f, false)]
    public void It_lets_the_lightning_loose_only_at_who_stands_on_a_line(float east, float north, bool cast)
    {
        AbilityDefinition lightning = MatchFactoryTests.Content().Abilities.Get("emeric.lightning");
        Assert.That(Casts(lightning, 3f), Is.False, "no rod, no line");
        var arc = (global::HollowCrown.Sim.Summons.ArcEffect)lightning.Effects[0];
        var ends = new[] { Vec2.Zero, new Vec2(5f, 0f), new Vec2(5f, 5f) };
        Assert.That(arc.Crosses(ends, 1, new Vec2(east, north), 0.5f), Is.EqualTo(cast));
        Assert.That(arc.Crosses(ends.AsSpan(0, 1), 1, Vec2.Zero, 0.5f), Is.False);
        Assert.That(arc.Crosses(new[] { Vec2.Zero, new Vec2(8.1f, 0f) }, 1, new Vec2(3f, 0f), 0.5f), Is.False, "too far apart");
    }

    /// <summary>One rod between them: with his own he strikes, along the enemy's he does not try.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Lightning_runs_along_his_own_rods_alone(bool own)
    {
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { "claimant.emeric" };
        MatchSession session = MatchFactory.Create(content, config);
        Unit me = session.Team1[0], foe = session.Team2[0];
        EconomySystem.GrantExperience(me, Progression.TotalExperienceFor(6));
        me.Abilities.Learn(1);
        (me.Position, foe.Position) = (new Vec2(103f, 64f), new Vec2(106f, 64f));
        foreach (IEffect effect in content.Abilities.Get("emeric.rod").Effects) effect.Apply(new EffectContext(session.World, own ? me : foe, 1, new Vec2(108f, 64f), null));
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count; i++)
                if (c.Perception[i].Id == foe.Id && c.Perception[i].Visible) BotSkills.TryCast(c, c.Me, c.Perception[i]);
        };
        float mana = me.Resource;
        bool cast = false;
        for (int t = 0; t < 30; t++)
        {
            driver.Think();
            session.Match.Step();
            cast |= me.Resource < mana;
        }
        Assert.That(cast, Is.EqualTo(own));
    }

    /// <summary>Kesh climbs into a Levy of his own side to burst out over his foe: one near enough to that, and in his reach.</summary>
    [TestCase(true, 2.4f, 0f, true)]
    [TestCase(true, 1f, 1.5f, true)]
    [TestCase(true, 0f, 0f, false)] // 3 m from the foe, and the burst reaches 2.5
    [TestCase(true, 5f, 0f, false)] // out of his own reach
    [TestCase(false, 2f, 0f, false)] // the enemy's
    public void It_hides_only_in_a_Levy_beside_its_foe(bool own, float east, float north, bool cast)
    {
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { "claimant.kesh" };
        MatchSession session = MatchFactory.Create(content, config);
        Unit me = session.Team1[0], foe = session.Team2[0];
        EconomySystem.GrantExperience(me, Progression.TotalExperienceFor(6));
        me.Abilities.Learn(2);
        (me.Position, foe.Position) = (new Vec2(103f, 64f), new Vec2(106f, 64f));
        Unit far = Host(TeamId.Team1, new Vec2(100.5f, 64f)), levy = Host(own ? TeamId.Team1 : TeamId.Team2, me.Position + new Vec2(east, north));
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int i = 0; i < 3; i++) session.Match.Step(); // vision catches up
        bool did = false;
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count; i++) if (c.Perception[i].Id == foe.Id) did = BotSkills.TryCast(c, c.Me, c.Perception[i]);
        };
        driver.Think();
        session.Match.Step();
        Assert.That((did, me.Hidden.IsActive), Is.EqualTo((cast, cast)));
        if (cast) Assert.That(me.Hidden.Host, Is.EqualTo(levy.Id), "not in the one behind him");

        Unit Host(TeamId team, Vec2 at)
        {
            Unit u = session.World.Units.Spawn(team, at, 0.4f);
            u.Role = UnitRole.Expendable;
            u.Stats.SetBase(StatId.MaxHealth, 400);
            u.RestoreFullHealth();
            u.Brain.AssignLevy(new global::HollowCrown.Sim.Maps.Lane("road", new[] { at, at + new Vec2(0f, 1f) }), team);
            return u;
        }
    }

    [Test]
    public void It_sets_a_rod_and_then_strikes_along_it()
    {
        Assert.That(Casts("emeric", "rod", walks: false, lead: -1, 6f).Cast, Is.True);
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { "claimant.emeric" };
        MatchSession session = MatchFactory.Create(content, config);
        Unit me = session.Team1[0], foe = session.Team2[0];
        EconomySystem.GrantExperience(me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 2; slot++) me.Abilities.Learn(slot);
        (me.Position, foe.Position) = (new Vec2(103f, 64f), new Vec2(109f, 64f));
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count; i++)
                if (c.Perception[i].Id == foe.Id && c.Perception[i].Visible) BotSkills.TryCast(c, c.Me, c.Perception[i]);
        };
        for (int t = 0; t < 40; t++)
        {
            driver.Think();
            session.Match.Step();
        }
        Assert.That((foe.Health < foe.Stats.Get(StatId.MaxHealth), me.Abilities[1].IsReady(session.World.Tick)), Is.EqualTo((true, false)));
    }

    /// <summary>What a bot of level 6 does with an enemy, or two, standing six metres off for so many ticks.</summary>
    private static (MatchSession Session, Unit Me, Unit Foe) Fight(string who, int ticks, Action<MatchSession, Unit, Unit> before, float away = 6f)
    {
        MatchConfig config = MatchConfig.Standard(3, 3);
        config.Team1 = new[] { "claimant." + who, config.Team1[1], config.Team1[2] };
        MatchSession session = MatchFactory.Create(MatchFactoryTests.Content(), config);
        Unit me = session.Team1[0], foe = session.Team2[0];
        EconomySystem.GrantExperience(me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < AbilitySlots.Ultimate; slot++) me.Abilities.Learn(slot);
        (me.Position, foe.Position, session.Team2[1].Position) = (new Vec2(103f, 64f), new Vec2(103f + away, 64f), new Vec2(103f + away, 67f));
        before(session, me, foe);
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count; i++)
                if (c.Perception[i].Id == foe.Id && c.Perception[i].Visible) BotSkills.TryCast(c, c.Me, c.Perception[i]);
        };
        for (int t = 0; t < ticks; t++)
        {
            driver.Think();
            session.Match.Step();
        }
        return (session, me, foe);
    }

    [Test]
    public void It_draws_its_threads_tight_when_it_has_tied_some()
    {
        Assert.That(Casts(MatchFactoryTests.Content().Abilities.Get("isolde.draw_tight"), 3f), Is.False, "nobody is tied");
        var (session, me, foe) = Fight("isolde", 45, (_, _, _) => { });
        Assert.That((me.Abilities[1].IsReady(session.World.Tick), me.Abilities[2].IsReady(session.World.Tick)), Is.EqualTo((false, false)));
        Assert.That(Vec2.Distance(foe.Position, session.Team2[1].Position), Is.LessThan(1.5f));
    }

    [Test]
    public void It_comes_up_out_of_a_grave_only_beside_who_it_is_after()
    {
        void Dig(MatchSession s, Unit me, Vec2 at)
        {
            foreach (IEffect effect in s.World.Units.TryGet(me.Id, out Unit? by) ? MatchFactoryTests.Content().Abilities.Get("wilmot.dig").Effects : Array.Empty<IEffect>())
                effect.Apply(new EffectContext(s.World, by!, 1, at, null));
        }
        static bool Up(Unit me, MatchSession s) => !me.Abilities[2].IsReady(s.World.Tick);
        var (session, me, _) = Fight("wilmot", 30, (s, m, f) => Dig(s, m, f.Position + new Vec2(2f, 0f)), away: 8f);
        Assert.That((Up(me, session), Vec2.Distance(me.Position, new Vec2(113f, 64f))), Is.EqualTo((true, 0f)).Within(0.5f));
        (session, me, _) = Fight("wilmot", 30, (s, m, f) => Dig(s, m, m.Position + new Vec2(-3f, 0f)), away: 8f);
        Assert.That(Up(me, session), Is.False, "no grave is near the enemy");
        (session, me, _) = Fight("wilmot", 30, (s, m, f) => Dig(s, m, f.Position + new Vec2(2f, 0f)), away: 3f);
        Assert.That(Up(me, session), Is.False, "it is there already");
    }

    [Test]
    public void It_pays_with_its_health_only_while_enough_of_it_stays()
    {
        AbilityDefinition vein = MatchFactoryTests.Content().Abilities.Get("lenore.open_vein");
        Assert.That((Casts(vein, 3f, 0.9f), Casts(vein, 3f, BotSkills.BloodKept)), Is.EqualTo((true, false)));
        Assert.That(Casts(MatchFactoryTests.Content().Abilities.Get("wren.last_rites"), 3f, BotSkills.BloodKept), Is.True, "what costs mana, any time");
    }

    /// <summary>That ability is not to be had for the whole of the test.</summary>
    private static void Spend(Unit u, int slot) => typeof(AbilitySlot).GetProperty("ReadyAtTick")!.SetValue(u.Abilities[slot], 9999L);

    [Test]
    public void It_staves_its_cask_in_only_when_there_is_something_in_it()
    {
        static bool Staved(MatchSession s, Unit me) => me.Casting.IsActive || !me.Abilities[1].IsReady(s.World.Tick);
        var (session, me, _) = Fight("cuthbert", 6, (_, m, _) => Spend(m, 0), away: 2f);
        Assert.That(Staved(session, me), Is.False, "nothing in it");
        (session, me, _) = Fight("cuthbert", 6, (s, m, f) => { Spend(m, 0); s.World.Combat.Deal(f, m, global::HollowCrown.Sim.Combat.DamageType.True, 250f); }, away: 2f);
        Assert.That(Staved(session, me), Is.True);
    }

    [Test]
    public void It_calls_a_debt_in_when_it_has_grown()
    {
        static bool Called(float share)
        {
            var (session, me, _) = Fight("ambrose", 6, (s, m, f) =>
            {
                for (int slot = 1; slot < AbilitySlots.Ultimate; slot++) Spend(m, slot);
                if (share > 0f) typeof(DebtState).GetMethod("Lend", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(f.Debt, new object[] { m, m.Usury.Limit(m.Stats.Level) * share, s.World.Tick });
            }, away: 4f);
            return me.Casting.IsActive || !me.Abilities[0].IsReady(session.World.Tick);
        }
        Assert.That((Called(0f), Called(0.3f), Called(0.7f)), Is.EqualTo((false, false, true)));
    }

    [Test]
    public void It_strikes_the_doll_when_the_one_it_is_made_after_is_out_of_reach()
    {
        var (session, me, foe) = Fight("griselda", 60, (s, m, f) =>
        {
            Spend(m, 1);
            foreach (global::HollowCrown.Sim.Abilities.IEffect e in MatchFactoryTests.Content().Abilities.Get("griselda.likeness").Effects) e.Apply(new global::HollowCrown.Sim.Abilities.EffectContext(s.World, m, 1, f.Position, f));
        }, away: 9.5f);
        Assert.That(foe.Health, Is.LessThan(foe.Stats.Get(global::HollowCrown.Sim.Stats.StatId.MaxHealth) - 20f), "needled from out of reach");
        Assert.That(Vec2.Distance(me.Position, foe.Position), Is.GreaterThan(9f));
    }

    [Test]
    public void It_puts_its_skin_on_close_by_only()
    {
        static bool Worn(float away)
        {
            var (session, me, _) = Fight("hedda", 6, (_, m, _) => { Spend(m, 0); Spend(m, 2); }, away);
            return !me.Abilities[1].IsReady(session.World.Tick);
        }
        Assert.That((Worn(2f), Worn(8f)), Is.EqualTo((true, false)));
    }

    [Test]
    public void It_sounds_the_organ_with_a_whole_chord()
    {
        static void Play(Unit u, int notes)
        {
            for (int i = 0; i < notes; i++) typeof(ChordState).GetMethod("Play", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(u.Chord, new object[] { OrganNote.Low });
        }
        static bool Sounded(int notes)
        {
            var (session, me, _) = Fight("cecily", 5, (_, m, _) =>
            {
                m.Abilities.Learn(AbilitySlots.Ultimate);
                for (int slot = 0; slot < AbilitySlots.Ultimate; slot++) Spend(m, slot);
                Play(m, notes);
            });
            return me.Casting.IsActive || !me.Abilities[AbilitySlots.Ultimate].IsReady(session.World.Tick);
        }
        Assert.That((Sounded(2), Sounded(3)), Is.EqualTo((false, true)));
    }

    /// <summary>What two keys make it casts as it casts anything; and the whole stove only when half of what it can is still to wait for.</summary>
    [Test]
    public void It_cooks_with_two_keys_and_lights_the_whole_stove_once_most_is_served()
    {
        bool Lit(long wait, int[] waiting, params int[] forgotten)
        {
            var (session, me, _) = Fight("ursel", 6, (_, m, _) =>
            {
                m.Abilities.Learn(AbilitySlots.Ultimate);
                foreach (int slot in forgotten) m.Abilities.Assign(slot, m.Abilities[slot].Definition!);
                foreach (int slot in waiting) typeof(AbilitySlot).GetProperty("ReadyAtTick")!.SetValue(m.Abilities[slot], wait);
            }, away: 5f);
            return me.Casting.IsActive && me.Casting.Slot == AbilitySlots.Ultimate || !me.Abilities[AbilitySlots.Ultimate].IsReady(session.World.Tick);
        }
        int[] all = { 0, 1, 2, 8, 9, 10 };
        Assert.That((Lit(3000, all), Lit(40, all), Lit(3000, new int[0])), Is.EqualTo((true, false, false)));
        Assert.That(Lit(3000, new[] { 0, 1, 8 }), Is.True, "half of the six, and nothing else for a foe five metres away");
        Assert.That((Lit(3000, new[] { 0, 9 }, 1, 8, 10), Lit(3000, new[] { 0 }, 1, 8, 10)), Is.EqualTo((true, false)), "without the fat she knows three");

        var (cooked, cook, _) = Fight("ursel", 6, (_, m, _) => { foreach (int own in new[] { 0, 1, 2 }) Spend(m, own); }, away: 4f);
        Assert.That(Enumerable.Range(AbilitySlots.FirstPair, AbilitySlots.Pairs).Any(s => !cook.Abilities[s].IsReady(cooked.World.Tick)) || cook.Casting.IsActive && AbilitySlots.IsPair(cook.Casting.Slot), Is.True);
    }

    /// <summary>A loaf goes under whoever needs it most, and nowhere while nobody does.</summary>
    [Test]
    public void It_bakes_for_the_hungriest_in_reach()
    {
        static List<Unit> Loaves(MatchSession s)
        {
            var found = new List<Unit>();
            foreach (Unit u in s.World.Units) if (u.Summon.Kind == global::HollowCrown.Sim.Summons.SummonKind.Loaf) found.Add(u);
            return found;
        }
        void Hurt(MatchSession s, Unit u, float left) => s.World.Combat.Deal(null, u, global::HollowCrown.Sim.Combat.DamageType.True, u.Health * (1f - left));
        var (session, _, _) = Fight("beatrice", 10, (s, m, _) => (s.Team1[1].Position, s.Team1[2].Position) = (m.Position + new Vec2(-3f, 0f), m.Position + new Vec2(0f, 9f)));
        Assert.That(Loaves(session), Is.Empty, "nobody is hurt");
        Unit? wanted = null;
        (session, _, _) = Fight("beatrice", 10, (s, m, _) =>
        {
            (s.Team1[1].Position, s.Team1[2].Position) = (m.Position + new Vec2(-3f, 0f), m.Position + new Vec2(0f, 9f));
            Hurt(s, m, 0.7f);
            Hurt(s, s.Team1[1], 0.5f);
            Hurt(s, s.Team1[2], 0.2f); // too far off
            wanted = s.Team1[1];
        });
        Assert.That(Loaves(session).Count, Is.EqualTo(1));
        Assert.That(Vec2.Distance(Loaves(session)[0].Position, wanted!.Position), Is.LessThan(0.6f));
        Unit? self = null;
        (session, self, _) = Fight("beatrice", 10, (s, m, _) => Hurt(s, m, 0.7f));
        Assert.That(Vec2.Distance(Loaves(session)[0].Position, self.Position), Is.LessThan(0.6f), "itself, when alone");
    }

    /// <summary>A curtain is hung halfway, for behind the enemy it hides nobody; stone goes where the enemy stands.</summary>
    [TestCase("edith.curtain", 2f)]
    [TestCase("brakka.raise_wall", 4f)]
    public void It_hangs_a_curtain_between_itself_and_the_enemy(string id, float up)
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        Unit me = session.Team1[0], foe = session.Team2[0];
        Vec2 from = me.Position;
        foe.Position = from + new Vec2(0f, 4f);
        AbilityDefinition ability = MatchFactoryTests.Content().Abilities.Get(id);
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int i = 0; i < 3; i++) session.Match.Step();
        Vec2? aim = null;
        bot.Run = c =>
        {
            for (int slot = 0; slot < AbilitySlots.Count; slot++) c.Me.Abilities[slot] = default;
            c.Me.Abilities[1] = new BotAbility { Definition = ability, Rank = 1, ReadyAtTick = 0 };
            c.Me.Resource = 1e6f;
            c.Me.Casting = false;
            Sighting target = Enumerable.Range(0, c.Perception.Count).Select(i => c.Perception[i]).Single(s => s.Id == foe.Id);
            int before = c.Commands.Count;
            BotSkills.TryCast(c, c.Me, target);
            aim = c.Commands[before].Point;
        };
        driver.Think();
        Assert.That(Vec2.Distance(aim!.Value, from + new Vec2(0f, up)), Is.LessThan(0.3f));
    }

    /// <summary>What a bot with this ability alone does with an enemy 4 m up and the others where they are put: at whom it casts, or null.</summary>
    private static Command? WithOthers(string id, Action<Unit[], Unit[]> put)
    {
        var (session, _) = BotMatchTests.Seat(3, seed: 3);
        Unit[] ours = session.Team1.ToArray(), theirs = session.Team2.ToArray();
        Vec2 from = ours[0].Position;
        for (int i = 1; i < 3; i++) ours[i].Position = theirs[i].Position = new Vec2(103f, 64f);
        theirs[0].Position = from + new Vec2(0f, 4f);
        put(ours, theirs);
        var bot = new Once(ours[0].Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int i = 0; i < 3; i++) session.Match.Step();
        Command? cast = null;
        bot.Run = c =>
        {
            for (int slot = 0; slot < AbilitySlots.Count; slot++) c.Me.Abilities[slot] = default;
            c.Me.Abilities[1] = new BotAbility { Definition = MatchFactoryTests.Content().Abilities.Get(id), Rank = 1, ReadyAtTick = 0 };
            c.Me.Resource = 1e6f;
            c.Me.Casting = false;
            Sighting target = Enumerable.Range(0, c.Perception.Count).Select(i => c.Perception[i]).Single(s => s.Id == theirs[0].Id);
            int before = c.Commands.Count;
            if (BotSkills.TryCast(c, c.Me, target)) cast = c.Commands[before];
        };
        driver.Think();
        return cast;
    }

    [Test]
    public void Pell_changes_places_only_to_bring_somebody_among_his_friends()
    {
        const string Change = "pell.change_places";
        Assert.That(WithOthers(Change, (_, _) => { }), Is.Null, "alone he would stand where they do");
        Assert.That(WithOthers(Change, (us, _) => us[1].Position = us[0].Position + new Vec2(-3f, 0f)), Is.Not.Null);
        Assert.That(WithOthers(Change, (us, them) =>
        {
            us[1].Position = us[0].Position + new Vec2(-3f, 0f);
            them[1].Position = them[0].Position + new Vec2(1f, 2f);
        }), Is.Null, "he would land between two");
        Assert.That(WithOthers("pell.juggling_pin", (_, _) => { }), Is.Not.Null);
    }

    [Test]
    public void Barnaby_puts_out_with_a_friend_who_does_not_reach_them()
    {
        const string Ferry = "barnaby.ferry_over", All = "barnaby.everyone_aboard";
        void Beside(Unit[] us, float reach, float east = -1.5f)
        {
            us[1].Position = us[0].Position + new Vec2(east, 0f);
            us[1].Stats.SetBase(StatId.AttackRange, reach);
        }
        Assert.That(WithOthers(Ferry, (_, _) => { }), Is.Null, "alone he stays");
        Assert.That(WithOthers(Ferry, (us, _) => Beside(us, 6f)), Is.Null, "his friend reaches them from here");
        Assert.That(WithOthers(Ferry, (us, _) => Beside(us, 1.5f, -3.5f)), Is.Null, "too far off to come aboard");
        Vec2 from = default;
        Command? cast = WithOthers(Ferry, (us, them) =>
        {
            Beside(us, 1.5f);
            from = us[0].Position;
            them[0].Position = from + new Vec2(0f, 7.5f);
        });
        Assert.That(Vec2.Distance(cast!.Value.Point, from + new Vec2(0f, 5f)), Is.LessThan(0.01f), "part of the way");
        Assert.That(WithOthers(All, (_, _) => { }), Is.Null);
        Assert.That(WithOthers(All, (us, _) => Beside(us, 6f, -4f)), Is.Not.Null, "with everybody he always does");
    }

    [Test]
    public void Barnaby_takes_who_is_in_trouble_away_from_the_enemy()
    {
        static void Hurt(Unit u, float share) => new global::HollowCrown.Sim.Combat.CombatService().Deal(null, u, global::HollowCrown.Sim.Combat.DamageType.True, u.Health * share);
        static bool Away(Action<Unit, Unit> put, float foe = 3f, int spent = -1, bool struck = false, bool casting = false)
        {
            var (session, me, _) = Fight("barnaby", 0, (s, m, f) =>
            {
                s.Team1[1].Position = m.Position + new Vec2(-1.5f, 0f);
                if (spent >= 0) Spend(m, spent);
                put(m, s.Team1[1]);
            }, away: foe);
            var bot = new Once(me.Id);
            var driver = new BotDriver(session.World, new IBot[] { bot });
            for (int i = 0; i < 3; i++) session.Match.Step();
            bool did = false;
            Vec2 to = default;
            bot.Run = c =>
            {
                c.Me.LastAttackedAtTick = struck ? c.Tick - 1 : 0;
                c.Me.Casting = casting;
                int before = c.Commands.Count;
                did = BotSkills.TryCrossAway(c, c.Me);
                if (did) to = c.Commands[before].Point;
            };
            driver.Think();
            if (did) Assert.That((to - me.Position).Normalized.X, Is.LessThan(-0.99f), "from the enemy, not towards him");
            return did;
        }
        Assert.That(Away((_, _) => { }), Is.False, "all is well");
        Assert.That(Away((_, friend) => Hurt(friend, 0.7f)), Is.True);
        Assert.That(Away((_, friend) => Hurt(friend, 0.5f)), Is.False, "he can take some more");
        Assert.That(Away((_, friend) => Hurt(friend, 0.7f), foe: 5f), Is.False, "nobody is near");
        Assert.That(Away((_, friend) => Hurt(friend, 0.7f), spent: 1), Is.False, "the boat is out");
        Assert.That(Away((_, friend) => Hurt(friend, 0.7f), casting: true), Is.False, "one thing at a time");
        Assert.That(Away((me, _) => Hurt(me, 0.7f)), Is.False, "nobody strikes him");
        Assert.That(Away((me, _) => Hurt(me, 0.7f), struck: true), Is.True);
        Assert.That(Away((_, _) => { }, struck: true), Is.False);
    }

    /// <summary>What the tenth five's bot does with one ability at one moment, all the others spent.</summary>
    private static Command? Would(string who, int slot, Action<BotSelf, BotContext> know, float away = 2f, int lead = 0, Action<MatchSession, Unit>? before = null)
    {
        var (session, me, foe) = Fight(who, 0, (s, m, _) =>
        {
            for (int other = 0; other < AbilitySlots.Ultimate; other++) if (other != slot) Spend(m, other);
            before?.Invoke(s, m);
        }, away);
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int i = 0; i < 3; i++) session.Match.Step();
        Command? cast = null;
        bot.Run = c =>
        {
            know(c.Me, c);
            Sighting target = Enumerable.Range(0, c.Perception.Count).Select(i => c.Perception[i]).Single(s => s.Id == foe.Id);
            int had = c.Commands.Count;
            if (BotSkills.TryCast(c, c.Me, target, lead)) cast = c.Commands[had];
        };
        driver.Think();
        return cast;
    }

    [Test]
    public void Florian_waits_for_the_beat_unless_he_is_a_beginner_or_there_is_music()
    {
        const int Pirouette = 1;
        static Measure Beat(BotContext c, bool on)
        {
            Measure his = c.Me.Beat!;
            return new Measure(1000, on ? 499 : 1, his.Row, his.Sooner, his.Step, his.Flourish); // the match is three ticks old: far from any beat, or within
        }
        void Off(BotSelf me, BotContext c) => me.Beat = Beat(c, false);
        Assert.That(Would("florian", Pirouette, (me, c) => me.Beat = Beat(c, true)), Is.Not.Null);
        Assert.That(Would("florian", Pirouette, Off), Is.Null);
        Assert.That(Would("florian", Pirouette, Off, lead: -1), Is.Not.Null);
        Assert.That(Would("florian", Pirouette, (me, c) => me.Beat = new Measure(1000, c.Tick, me.Beat!.Row, me.Beat.Sooner, me.Beat.Step, me.Beat.Flourish)), Is.Null, "what he tells now is begun on the next tick");
        Assert.That(Would("florian", Pirouette, (me, c) => { Off(me, c); me.HasMusic = true; }), Is.Not.Null);
    }

    [TestCase(4, false)]
    [TestCase(2, false)]
    [TestCase(1, true)]
    [TestCase(0, true)]
    public void Fitch_loads_when_his_tubes_are_all_but_empty(int shots, bool loads) =>
        Assert.That(Would("fitch", 1, (me, _) => me.Shots = shots) != null, Is.EqualTo(loads));

    [Test]
    public void Mags_sends_her_bird_to_a_Claimant_it_does_not_sit_by()
    {
        const int OffYouGo = 2;
        Vec2 foe = new Vec2(109f, 64f);
        Command? sent = Would("mags", OffYouGo, (_, _) => { }, away: 6f);
        Assert.That(Vec2.Distance(sent!.Value.Point, foe), Is.LessThan(0.5f));
        Assert.That(Would("mags", OffYouGo, (me, _) => (me.HasBird, me.BirdAt) = (true, foe + new Vec2(0f, 2.5f)), away: 6f), Is.Null);
        Assert.That(Would("mags", OffYouGo, (me, _) => (me.HasBird, me.BirdAt) = (true, foe + new Vec2(0f, 3.5f)), away: 6f), Is.Not.Null);
        Assert.That(Would("mags", OffYouGo, (_, _) => { }, away: 6f, before: (s, _) => s.Team2[0].Role = UnitRole.Expendable), Is.Null, "one of the Levies is not worth it");
    }

    [Test]
    public void Her_rattle_is_worth_it_where_the_bird_sits()
    {
        const int Rattle = 1;
        Assert.That(Would("mags", Rattle, (_, _) => { }, away: 6f), Is.Null);
        Assert.That(Would("mags", Rattle, (me, _) => (me.HasBird, me.BirdAt) = (true, new Vec2(110f, 64f)), away: 6f), Is.Not.Null);
        Assert.That(Would("mags", Rattle, (_, _) => { }, away: 2.5f), Is.Not.Null);
    }

    [Test]
    public void Capel_goes_to_whoever_bears_something_and_then_to_whoever_is_in_need()
    {
        const int LayItOnMe = 1;
        static void Slow(MatchSession s, Unit on, Unit by) => on.ApplyStatus(global::HollowCrown.Sim.Statuses.StatusKind.Slow, s.World.NewModifierSource(), by.Id, s.World.Tick, 300, 0.3f);
        void Place(MatchSession s, Unit me)
        {
            s.Team1[1].Position = me.Position + new Vec2(-2f, 0f);
            s.Team1[2].Position = me.Position + new Vec2(-5f, 0f);
        }
        UnitId? Aimed(Action<MatchSession> then)
        {
            UnitId second = default, third = default;
            Command? cast = Would("capel", LayItOnMe, (_, _) => { }, before: (s, m) =>
            {
                Place(s, m);
                then(s);
                (second, third) = (s.Team1[1].Id, s.Team1[2].Id);
            });
            return cast == null ? null : cast.Value.Target == second ? new UnitId(1, 1) : cast.Value.Target == third ? new UnitId(2, 1) : UnitId.None;
        }
        Assert.That(Aimed(_ => { }), Is.Null, "nobody needs him");
        Assert.That(Aimed(s => Slow(s, s.Team1[2], s.Team2[0])), Is.EqualTo(new UnitId(2, 1)), "not the nearer one");
        Assert.That(Aimed(s => Slow(s, s.Team2[0], s.Team1[2])), Is.Null, "an enemy's burden is his own");
        Assert.That(Aimed(s => { Slow(s, s.Team1[1], s.Team2[0]); Slow(s, s.Team1[2], s.Team2[0]); }), Is.EqualTo(new UnitId(1, 1)));
        Assert.That(Aimed(s => s.World.Combat.Deal(null, s.Team1[1], global::HollowCrown.Sim.Combat.DamageType.True, s.Team1[1].Health * 0.3f)), Is.Null, "a scratch");
        Assert.That(Aimed(s => s.World.Combat.Deal(null, s.Team1[1], global::HollowCrown.Sim.Combat.DamageType.True, s.Team1[1].Health * 0.5f)), Is.EqualTo(new UnitId(1, 1)));
    }

    /// <summary>His base is 5 m, and 1.25 m more at the flood.</summary>
    [TestCase(true, 5.8f, false)]
    [TestCase(true, 5.0f, true)]
    [TestCase(false, 5.0f, false)]
    [TestCase(false, 5.8f, true)]
    public void Alard_has_the_flood_for_who_is_far_and_the_ebb_for_who_is_near(bool flood, float away, bool turns)
    {
        var (session, me, _) = Fight("alard", 3, (s, m, _) =>
        {
            Spend(m, 0);
            Spend(m, 2);
            s.Match.Step();
            if (m.Tide.IsFlood != flood) typeof(TideState).GetMethod("Turn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(m.Tide, new object[] { m, s.World });
        }, away);
        Assert.That((Cast(session, me, 1), me.Tide.IsFlood), Is.EqualTo((turns, turns != flood)));
    }

    [Test]
    public void With_a_Claimant_Tibb_stays()
    {
        var (session, me, foe) = Fight("tibb", 0, (_, _, _) => { }, away: 1.3f);
        Unit other = session.Team2[1];
        other.Position = me.Position + new Vec2(0f, 1.4f);
        for (int slot = 0; slot < AbilitySlots.Ultimate; slot++) Spend(me, slot);
        foreach (Unit u in new[] { foe, other })
        {
            u.Stats.SetBase(StatId.MaxHealth, 1e5f);
            u.RestoreFullHealth();
        }
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int i = 0; i < 3; i++) session.Match.Step();
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count; i++)
                if (c.Perception[i].Id == foe.Id) BotSkills.Engage(c, c.Me, c.Perception[i]);
        };
        for (int t = 0; t < 150; t++)
        {
            driver.Think();
            session.Match.Step();
        }
        Assert.That((foe.Health < foe.MaxHealth, other.Health), Is.EqualTo((true, other.MaxHealth)));
    }

    [TestCase("tibb", true)]
    [TestCase("hugh", false)]
    public void Tibb_strikes_one_Levy_and_then_the_next(string who, bool alternates)
    {
        var (session, me, foe) = Fight(who, 0, (_, _, f) => f.Position = new Vec2(103f, 90f));
        session.Team2[1].Position = new Vec2(103f, 90f);
        for (int slot = 0; slot < AbilitySlots.Ultimate; slot++) Spend(me, slot);
        var levies = new List<Unit>();
        void Levy(float east, float north, float health = 1e5f, TeamId team = TeamId.Team2)
        {
            Unit levy = session.World.Units.Spawn(team, me.Position + new Vec2(east, north), 0.3f);
            levy.Stats.SetBase(StatId.MaxHealth, health);
            levy.RestoreFullHealth();
            levies.Add(levy);
        }
        Levy(1.3f, -0.5f);
        Levy(1.3f, 0.5f);
        Levy(9f, 1.5f, 5e4f); // out of reach
        Levy(-1.2f, 0f, 5e4f, TeamId.Team1); // one of his own
        Levy(0f, 1.4f, 5e4f); // no Levy
        levies[4].Role = UnitRole.Structure;
        Levy(0f, -1.4f, 2e5f); // healthier
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        for (int i = 0; i < 3; i++) session.Match.Step();
        bot.Run = c =>
        {
            for (int i = 0; i < c.Perception.Count; i++)
                if (c.Perception[i].Id == levies[0].Id) BotSkills.Engage(c, c.Me, c.Perception[i]);
        };
        for (int t = 0; t < 200; t++)
        {
            driver.Think();
            session.Match.Step();
        }
        Assert.That(levies.Select(l => l.Health < l.MaxHealth), Is.EqualTo(new[] { true, alternates, false, false, false, false }));
        if (alternates) Assert.That((levies[0].MaxHealth - levies[0].Health) / (levies[1].MaxHealth - levies[1].Health), Is.InRange(0.6f, 1.7f));
    }

    private static bool Cast(MatchSession s, Unit u, int slot) => !u.Abilities[slot].IsReady(s.World.Tick);

    [Test]
    public void Pell_lays_his_box_first_and_brings_somebody_onto_it()
    {
        void Friend(MatchSession s, Unit me, Unit foe)
        {
            Spend(me, 0);
            s.Team1[1].Position = me.Position + new Vec2(-3f, 0f);
            s.Team2[1].Position = foe.Position + new Vec2(0f, 8f);
        }
        var (session, me, foe) = Fight("pell", 5, Friend);
        Assert.That((Cast(session, me, 2), Cast(session, me, 1)), Is.EqualTo((true, false)), "the box, and then");
        (session, me, foe) = Fight("pell", 40, Friend);
        Assert.That((Cast(session, me, 1), foe.Statuses.Has(global::HollowCrown.Sim.Statuses.StatusKind.Stun, session.World.Tick)), Is.EqualTo((true, true)));
        Assert.That(Vec2.Distance(foe.Position, new Vec2(103f, 64f)), Is.LessThan(1f));

        (session, me, _) = Fight("pell", 40, (s, m, f) => { Spend(m, 0); s.Team2[1].Position = f.Position + new Vec2(0f, 8f); });
        Assert.That((Cast(session, me, 1), Cast(session, me, 2)), Is.EqualTo((false, false)), "alone he keeps both");
        (session, me, _) = Fight("pell", 40, Friend, away: 9f);
        Assert.That((Cast(session, me, 1), Cast(session, me, 2)), Is.EqualTo((false, false)), "his trick does not reach so far");
        (session, me, _) = Fight("pell", 40, (s, m, f) => { Friend(s, m, f); Spend(m, 1); });
        Assert.That(Cast(session, me, 2), Is.False, "nor without the trick");
        (session, me, _) = Fight("pell", 40, (s, m, f) => { Friend(s, m, f); Spend(m, 2); });
        Assert.That(Cast(session, me, 1), Is.True, "without the box he does it all the same");
        (session, me, _) = Fight("pell", 5, (s, m, f) => { Friend(s, m, f); m.AddResource(80f - m.Resource); });
        Assert.That((Cast(session, me, 1) || me.Casting.IsActive, Cast(session, me, 2)), Is.EqualTo((true, false)), "nor with mana for one alone");
    }

    [Test]
    public void Mabel_lights_her_taper_for_the_one_who_needs_it_most()
    {
        const string Taper = "mabel.taper";
        Unit worst = null!;
        void Beside(Unit[] us) => (us[1].Position, us[2].Position) = (us[0].Position + new Vec2(-1.5f, 0f), us[0].Position + new Vec2(-4f, 0f));
        void Hurt(Unit u, float share) => new global::HollowCrown.Sim.Combat.CombatService().Deal(null, u, global::HollowCrown.Sim.Combat.DamageType.True, u.Health * share);
        Assert.That(WithOthers(Taper, (us, _) => Beside(us)), Is.Null, "nobody is hurt");
        Command? cast = WithOthers(Taper, (us, _) =>
        {
            Beside(us);
            Hurt(us[1], 0.2f);
            Hurt(us[2], 0.5f);
            worst = us[2];
        });
        Assert.That(cast!.Value.Target, Is.EqualTo(worst.Id));
        cast = WithOthers(Taper, (us, _) =>
        {
            Beside(us);
            Hurt(us[1], 0.2f);
            Hurt(us[2], 0.5f);
            us[2].Position = new Vec2(103f, 64f);
            worst = us[1];
        });
        Assert.That(cast!.Value.Target, Is.EqualTo(worst.Id), "the other is too far");
    }

    [Test]
    public void Nell_sets_her_snare_ahead_of_who_walks()
    {
        AbilityDefinition snare = MatchFactoryTests.Content().Abilities.Get("nell.snare");
        var stands = new Sighting(new UnitId(1, 1), TeamId.Team2, UnitRole.Claimant, BrainKind.None, null, new Vec2(20f, 20f), 0.5f, 100f, 100f, 1f, false, 1, true, 0);
        var walks = new Sighting(stands, new Vec2(0.1f, 0f));
        Assert.That(BotSkills.Ahead(new Vec2(17f, 20f), stands, snare, 1, 0), Is.EqualTo(stands.Position));
        Assert.That(BotSkills.Ahead(new Vec2(17f, 20f), walks, snare, 1, 0).X, Is.EqualTo(20f + 0.1f * (0.15f * 30f + SnareSystem.SetTicks)).Within(0.01f));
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
    private static bool Casts(AbilityDefinition ability, float metres, float health = 1f)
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
            c.Me.Health = health * c.Me.MaxHealth;
            c.Me.Casting = false;
            Sighting target = Enumerable.Range(0, c.Perception.Count).Select(i => c.Perception[i]).Single(s => s.Id == foe.Id);
            cast = BotSkills.TryCast(c, c.Me, target);
        };
        driver.Think();
        return cast!.Value;
    }
}
