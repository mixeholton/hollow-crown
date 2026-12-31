using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Playtest (12): what is heard, when, how loud and from where (docs/THEME.md §6).</summary>
public class SoundSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly SoundBook Book = new SoundBook(Content, Wire);

    private static int Of(Cue cue) => (int)cue;
    private static int Of(string name)
    {
        for (int i = 0; i < Book.Count; i++) if (Book[i] == name) return i;
        throw new KeyNotFoundException(name);
    }

    /// <summary>A few units, and every frame's sounds as the client hears them.</summary>
    private sealed class Rig
    {
        public readonly World World = new World(64, seed: 1);
        public readonly Unit Me, Foe, Levy;
        public readonly SnapshotHistory History = new SnapshotHistory();
        public readonly UnitScene Units = new UnitScene(new UnitLooks(Content, Wire));
        public readonly HitScene Hits = new HitScene();
        public readonly SnapshotInterpolator Now = new SnapshotInterpolator();
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        public readonly EventsHud Events = new EventsHud(Content, Wire);
        public readonly SoundScene Sounds = new SoundScene(Book, new EffectLooks(Content, Wire));
        public readonly ScoreHud Score = new ScoreHud(Content, Wire);
        public readonly PingsHud Pings = new PingsHud();
        public Vec2 Ear = new Vec2(10f, 10f);
        private readonly Match _match;
        private readonly Blows _blows = new Blows();

        public Rig()
        {
            Me = Spawn(TeamId.Team1, 10f, "claimant.vesper");
            Foe = Spawn(TeamId.Team2, 40f, "claimant.grael");
            Levy = Spawn(TeamId.Team2, 14f, "levy.footman");
            Levy.GoldBounty = 21;
            _match = new Match(World, new ISimSystem[] { new CommandSystem(), _blows, new DeathSystem(), new VisionSystem() });
            Frame();
            Frame();
        }

        public Unit Spawn(TeamId team, float x, string archetype)
        {
            Unit u = World.Units.Spawn(team, new Vec2(x, 10f), 0.5f);
            u.Archetype = archetype;
            u.Role = archetype.StartsWith("claimant") ? UnitRole.Claimant : UnitRole.Expendable;
            u.Stats.SetBase(StatId.MaxHealth, 1000);
            u.RestoreFullHealth();
            return u;
        }

        public void Hit(Unit by, Unit at, float amount) => World.Combat.Deal(by, at, DamageType.True, amount);

        /// <summary>One tick with these blows, drawn as it is.</summary>
        public Dictionary<string, SceneSound> Frame(Action? blows = null)
        {
            _blows.Do = blows;
            _match.Step();
            Snapshot s = History.Capture(World, TeamId.Team1, Wire);
            Hud.Update(s, Me.Id);
            return Draw(World.Tick);
        }

        /// <summary>Ticks that nobody draws, as in a window that slept.</summary>
        public void Asleep(int ticks, Action blows)
        {
            _blows.Do = blows;
            for (int i = 0; i < ticks; i++)
            {
                _match.Step();
                Hud.Update(History.Capture(World, TeamId.Team1, Wire), Me.Id);
            }
        }

        public Dictionary<string, SceneSound> Draw(double at)
        {
            Assert.That(Now.Update(History, (uint)World.Tick, at), Is.True);
            Assert.That(History.TryGet((uint)World.Tick, out Snapshot newest), Is.True);
            Units.Update(Now);
            Hits.Update(Now, Units, newest, Me.Id);
            Score.Update(newest, Me.Id);
            Pings.Update(newest, Score);
            Sounds.Update(Now, Units, newest, Hits, Hud, Events, Ear, Pings);
            var heard = new Dictionary<string, SceneSound>();
            for (int i = 0; i < Sounds.Count; i++) heard.Add(Book[Sounds[i].Sound], Sounds[i]);
            return heard;
        }

        private sealed class Blows : ISimSystem
        {
            public Action? Do;
            public string Name => "Blows";
            public SimPhase Phase => SimPhase.Combat;
            public void Tick(World world) => Do?.Invoke();
        }
    }

    // ---------------------------------------------------------------- the book

    [Test]
    public void Every_ability_and_every_Claimant_has_a_sound_of_its_own()
    {
        var names = Enumerable.Range(0, Book.Count).Select(i => Book[i]).ToArray();
        Assert.That(names, Is.Unique);
        Assert.That(Enum.GetValues<Cue>().Select(c => Book[(int)c].Replace(".", "")), Is.EqualTo(Enum.GetNames<Cue>().Select(n => n.ToLowerInvariant())), "in the order of the cues");
        for (int i = 1; i < Wire.AbilityCount; i++) Assert.That(Book[Book.OfAbility(i)], Is.EqualTo(Wire.Ability(i)));
        Assert.That((Book.OfAbility(0), Book.OfAbility(-1), Book.OfAbility(Wire.AbilityCount)), Is.EqualTo((-1, -1, -1)));
        Assert.That(Book[Book.OfWindup(Wire.ArchetypeIndex("claimant.vesper"))], Is.EqualTo("cast.vesper"));
        Assert.That((Book.OfWindup(Wire.ArchetypeIndex("levy.footman")), Book.OfWindup(-1), Book.OfWindup(9999)), Is.EqualTo((-1, -1, -1)));
        Assert.That(Book[Book.OfAttack(Wire.ArchetypeIndex("claimant.grael"))], Is.EqualTo("attack.grael"));
        Assert.That((Book.OfAttack(Wire.ArchetypeIndex("levy.footman")), Book.OfAttack(-1), Book.OfAttack(9999)), Is.EqualTo((-1, -1, -1)));
        Assert.That(names.Count(n => n.StartsWith("attack.")), Is.EqualTo(Content.Claimants.Count));
        int attack = Book.OfAttack(Wire.ArchetypeIndex("claimant.grael")), cast = Book.OfWindup(Wire.ArchetypeIndex("claimant.wren"));
        Assert.That(Book.Stray(attack), Is.GreaterThan(Book.Stray(cast)), "heard so often, it strays further");
        Assert.That(Book.Gap(attack), Is.GreaterThan(Book.Gap(cast)));
        var looks = new EffectLooks(Content, Wire);
        Assert.That(Enumerable.Range(0, Wire.AbilityCount).Count(i => looks[i].IsUltimate), Is.EqualTo(Content.Claimants.Count));
        Assert.That((looks[Wire.AbilityIndex("vesper.lights_out")].IsUltimate, looks[Wire.AbilityIndex("vesper.snuff")].IsUltimate), Is.EqualTo((true, false)));
    }

    // ---------------------------------------------------------------- blows

    [Test]
    public void Blows_are_heard_once_and_the_players_own_above_others()
    {
        var rig = new Rig();
        Assert.That(rig.Frame(), Is.Empty, "nothing happens, nothing is heard");
        var heard = rig.Frame(() => rig.Hit(rig.Me, rig.Levy, 50f));
        Assert.That(heard.Keys, Is.EquivalentTo(new[] { "hit.levy" }));
        Assert.That((heard["hit.levy"].Rank, heard["hit.levy"].Gain), Is.EqualTo((SoundRank.Mine, 1f)));
        Assert.That(rig.Draw(rig.World.Tick), Is.Empty, "the same moment drawn again");
        for (int i = 0; i < 9; i++) Assert.That(rig.Frame(), Is.Empty);
        heard = rig.Frame(() => rig.Hit(rig.Foe, rig.Levy, 50f));
        Assert.That((heard["hit.levy"].Rank, heard["hit.levy"].Gain), Is.EqualTo((SoundRank.Levy, 0.6f)));

        heard = rig.Frame(() => rig.Hit(rig.Me, rig.Levy, 5000f));
        Assert.That(heard.Keys, Is.EquivalentTo(new[] { "hit.levy", "gold", "fall.levy" }), "the last hit");
        rig.Units.Update(rig.Now);
        heard = rig.Frame();
        Assert.That(heard.ContainsKey("gold"), Is.False);
    }

    [Test]
    public void Who_is_killed_is_heard_to_fall_and_who_goes_out_of_sight_is_not()
    {
        var rig = new Rig();
        Unit wolf = rig.Spawn(TeamId.Neutral, 12f, "monster.wolf"), gone = rig.Spawn(TeamId.Team2, 13f, "levy.footman");
        rig.Frame();
        var heard = rig.Frame(() => { rig.Hit(rig.Foe, rig.Levy, 5000f); });
        Assert.That(heard.Keys, Is.EquivalentTo(new[] { "fall.levy" }));
        heard = rig.Frame(() => rig.Hit(rig.Foe, wolf, 5000f));
        Assert.That(heard.Keys, Is.EquivalentTo(new[] { "fall.monster" }));
        for (int i = 0; i < 5; i++) rig.Frame();
        rig.World.Units.Despawn(gone.Id);
        Assert.That(rig.Frame(), Is.Empty);
        rig.Foe.Position = new Vec2(15f, 10f);
        rig.Frame();
        heard = rig.Frame(() => rig.Hit(rig.Me, rig.Foe, 5000f));
        Assert.That(heard.Keys, Is.SupersetOf(new[] { "fall.claimant", "hit.big" }));
        Assert.That(rig.Sounds.Fight, Is.EqualTo(1f));
    }

    [Test]
    public void What_hurts_the_player_is_heard_first_and_a_weak_heart_after()
    {
        var rig = new Rig();
        var heard = rig.Frame(() => rig.Hit(rig.Levy, rig.Me, 20f));
        Assert.That(heard.Keys, Is.EquivalentTo(new[] { "hurt.me" }));
        Assert.That((heard["hurt.me"].Rank, heard["hurt.me"].Pan), Is.EqualTo((SoundRank.Danger, 0f)));
        Assert.That(rig.Sounds.Fight, Is.Zero, "a Levy is no fight");
        float light = heard["hurt.me"].Gain;
        for (int i = 0; i < 10; i++) rig.Frame();
        rig.Foe.Position = new Vec2(15f, 10f);
        rig.Frame();
        heard = rig.Frame(() => rig.Hit(rig.Foe, rig.Me, 780f)); // a fifth left
        Assert.That(heard["hurt.me"].Gain, Is.GreaterThan(light));
        Assert.That(rig.Sounds.Fight, Is.EqualTo(1f));
        int beats = 0;
        for (int i = 0; i < 150; i++) if (rig.Frame().ContainsKey("danger.heart")) beats++;
        Assert.That(beats, Is.InRange(4, 5), "once a second");
        Assert.That(rig.Sounds.Fight, Is.EqualTo(1f - 150f / 30f / SoundScene.FightSeconds).Within(0.02f));
        for (int i = 0; i < 40; i++) rig.Frame();
        Assert.That(rig.Sounds.Fight, Is.Zero);
        rig.Hit(rig.Me, rig.Foe, 5000f);
        for (int i = 0; i < 200; i++) rig.Frame();
        rig.Frame(() => rig.Hit(rig.Levy, rig.Me, 1f));
        Assert.That(rig.Sounds.Fight, Is.Zero, "the only foe near is dead");
        rig.Hit(rig.Foe, rig.Me, 120f);
        beats = 0;
        for (int i = 0; i < 150; i++) if (rig.Frame().ContainsKey("danger.heart")) beats++;
        Assert.That(beats, Is.InRange(6, 8), "and faster");
        heard = rig.Frame(() => rig.Hit(rig.Foe, rig.Me, 5000f));
        Assert.That(heard.Keys, Does.Contain("death"));
        Assert.That(heard.Keys, Does.Not.Contain("fall.claimant"));
        for (int i = 0; i < 60; i++) Assert.That(rig.Frame().Keys, Has.None.EqualTo("danger.heart"));
    }

    private static bool Voice(Dictionary<string, SceneSound> heard) => heard.Keys.Any(k => k.StartsWith("voice."));

    /// <summary>"More sounds from the characters", but not with every blow.</summary>
    [Test]
    public void A_Claimant_cries_out_when_it_is_hit_hard_and_not_again_at_once()
    {
        var rig = new Rig();
        rig.Foe.Position = new Vec2(15f, 10f);
        rig.Frame();
        int me = Book.OfVoice(Wire.ArchetypeIndex("claimant.vesper"), VoiceKind.Hurt);
        Assert.That(Voice(rig.Frame(() => rig.Hit(rig.Foe, rig.Me, 100f))), Is.False, "a scratch");
        var heard = rig.Frame(() => { rig.Hit(rig.Foe, rig.Me, 200f); rig.Hit(rig.Me, rig.Foe, 200f); });
        Assert.That((heard[Book[me]].Rank, heard["voice.grael.hurt"].Rank), Is.EqualTo((SoundRank.Mine, SoundRank.Ally)));
        Assert.That(heard["voice.grael.hurt"].Pan, Is.GreaterThan(0f), "from where it stands");
        for (int i = 0; i < SoundScene.HurtSeconds * 30 - 2; i++) Assert.That(Voice(rig.Frame()), Is.False);
        Assert.That(Voice(rig.Frame(() => rig.Hit(rig.Foe, rig.Me, 200f))), Is.False, "too soon");
        rig.Frame();
        Assert.That(rig.Frame(() => rig.Hit(rig.Foe, rig.Me, 200f)).Keys, Does.Contain("voice.vesper.hurt"));
        heard = rig.Frame(() => { rig.Hit(rig.Foe, rig.Me, 5000f); rig.Hit(rig.Foe, rig.Levy, 900f); });
        Assert.That(heard.Keys.Where(k => k.StartsWith("voice.")), Is.EqualTo(new[] { "voice.vesper.fall" }), "one falls whenever it spoke last, and a Levy has no voice");
        for (int i = 0; i < 5; i++) Assert.That(Voice(rig.Frame()), Is.False);
    }

    [Test]
    public void Every_Claimant_has_a_voice_and_what_is_none_has_not()
    {
        foreach (ClaimantDefinition c in Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i]))
            Assert.That(Enum.GetValues<VoiceKind>().Select(k => Book[Book.OfVoice(Wire.ArchetypeIndex(c.Id), k)]),
                Is.EqualTo(new[] { "effort", "hurt", "fall", "proud" }.Select(k => $"voice.{c.Id.Substring(9)}.{k}")));
        Assert.That((Book.OfVoice(Wire.ArchetypeIndex("levy.footman"), VoiceKind.Proud), Book.OfVoice(-1, VoiceKind.Hurt), Book.OfVoice(9999, VoiceKind.Hurt)), Is.EqualTo((-1, -1, -1)));
        int voice = Book.OfVoice(Wire.ArchetypeIndex("claimant.kesh"), VoiceKind.Effort);
        Assert.That((Book.Gap(voice), Book.Stray(voice)), Is.EqualTo((0.4f, 0.04f)));
        int second = Enumerable.Range(1, Wire.ArchetypeCount - 1).First(i => Wire.Body(i) > 0);
        Assert.That(Book.OfVoice(second, VoiceKind.Fall), Is.EqualTo(Book.OfVoice(Wire.FirstBody(second), VoiceKind.Fall)).And.Positive);
    }

    [Test]
    public void The_utmost_is_heard_from_the_throat_and_a_kill_pleases_a_little_after()
    {
        var foe = Cast("claimant.quill", 3, TeamId.Team1, (_, foe, _) => foe);
        int edict = Array.FindIndex(foe, h => h.ContainsKey("quill.final_edict"));
        Assert.That((foe[edict].ContainsKey("voice.quill.effort"), foe[edict]["voice.quill.effort"].Rank), Is.EqualTo((true, SoundRank.Ally)));
        Assert.That(Cast("claimant.quill", 0, TeamId.Team1, (_, f, _) => f, foeAt: 7f, atFoe: false).Any(h => h.ContainsKey("voice.quill.effort")), Is.False, "a small one is done in silence");

        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        Unit me = session.Team1[0], other = session.Team2[0];
        string mine = "voice." + me.Archetype.Substring(9) + ".proud";
        var history = new SnapshotHistory();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var now = new SnapshotInterpolator();
        var hud = new OwnHud(Content, Wire);
        var sounds = new SoundScene(Book, new EffectLooks(Content, Wire));
        var hits = new HitScene();
        List<int> When(int ticks)
        {
            var at = new List<int>();
            for (int t = 1; t <= ticks; t++)
            {
                session.Match.Step();
                Snapshot s = history.Capture(session.World, TeamId.Team1, Wire);
                hud.Update(s, me.Id);
                now.Update(history, (uint)session.World.Tick, session.World.Tick);
                units.Update(now);
                hits.Update(now, units, s, me.Id);
                sounds.Update(now, units, s, hits, hud, new EventsHud(Content, Wire), me.Position);
                for (int i = 0; i < sounds.Count; i++) if (Book[sounds[i].Sound] == mine) at.Add(t);
            }
            return at;
        }
        Assert.That(When(10), Is.Empty);
        global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(me, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(me.Stats.Level + 1) - me.Experience);
        Assert.That(When(90), Has.Count.EqualTo(1), "a level pleases too");
        session.World.Combat.Deal(me, other, DamageType.True, 1e6f);
        List<int> pleased = When(90);
        Assert.That(pleased, Has.Count.EqualTo(1));
        Assert.That(pleased[0], Is.InRange(21, 24), "0.7 s after the bell");
        for (int i = 0; i < 40 * 30; i++) session.Match.Step();
        When(2);
        session.World.Combat.Deal(me, other, DamageType.True, 1e6f);
        When(3);
        session.World.Combat.Deal(other, me, DamageType.True, 1e6f);
        Assert.That(When(90), Is.Empty, "the dead are not pleased");
    }

    [Test]
    public void Far_away_is_faint_and_from_its_side()
    {
        var rig = new Rig();
        float Gain(float x, out float pan)
        {
            for (int i = 0; i < 5; i++) rig.Frame();
            rig.Ear = new Vec2(rig.Levy.Position.X - x, 10f);
            var heard = rig.Frame(() => rig.Hit(rig.Me, rig.Levy, 1f));
            pan = heard.TryGetValue("hit.levy", out SceneSound s) ? s.Pan : 0f;
            return s.Gain;
        }
        Assert.That((Gain(0f, out float at), at), Is.EqualTo((1f, 0f)));
        Assert.That((Gain(8f, out at), at), Is.EqualTo((1f, SoundScene.MostPan / 2)));
        Assert.That((Gain(-SoundScene.WholeMetres, out at), at < -0.4f), Is.EqualTo((1f, true)));
        Assert.That(Gain(19f, out at), Is.EqualTo(0.25f).Within(1e-4f));
        Assert.That(at, Is.EqualTo(SoundScene.MostPan));
        Assert.That(Gain(28.5f, out _), Is.Zero);
    }

    [Test]
    public void The_same_sound_strays_a_little_and_not_too_often()
    {
        var rig = new Rig();
        var pitches = new HashSet<float>();
        var variants = new HashSet<int>();
        int heard = 0;
        for (int i = 0; i < 90; i++)
            if (rig.Frame(() => rig.Hit(rig.Foe, rig.Levy, 1f)).TryGetValue("hit.levy", out SceneSound s))
            {
                heard++;
                pitches.Add(s.Pitch);
                variants.Add(s.Variant % 4);
                Assert.That(s.Pitch, Is.InRange(1f - Book.Stray(s.Sound), 1f + Book.Stray(s.Sound)));
            }
        Assert.That(heard, Is.InRange(25, 45), "at most one in 0.08 s");
        Assert.That((pitches.Count > 20, variants.Count), Is.EqualTo((true, 4)));
    }

    [Test]
    public void Steps_are_heard_as_far_as_one_walks()
    {
        var rig = new Rig();
        int steps = 0;
        for (int i = 0; i < 100; i++)
        {
            rig.Me.Position += new Vec2(0f, 0.125f);
            if (rig.Frame().ContainsKey("step")) steps++;
        }
        Assert.That(steps, Is.EqualTo(10).Within(1));
        for (int i = 0; i < 5; i++) rig.Frame();
        rig.Me.Position += new Vec2(0f, 8f);
        Assert.That(rig.Frame(), Is.Empty, "blown away or gone home is no step");
    }

    // ---------------------------------------------------------------- spells

    /// <summary>One casts in the middle of the map, heard by itself, by a mate beside it, and by the enemy it is aimed at or one further off.</summary>
    private static Dictionary<string, SceneSound>[] Cast(string claimant, int slot, TeamId ears, Func<Unit, Unit, Unit, Unit> who, float foeAt = 3f, bool atFoe = true)
    {
        var middle = new Vec2(110f, 64f);
        var world = new World(64, seed: 3);
        var match = new Match(world, new ISimSystem[] { new CommandSystem(), new CastingSystem(), new AreaSystem(), new DeathSystem(), new VisionSystem() });
        Unit Spawn(string id, TeamId team, Vec2 at)
        {
            Unit u = ClaimantSetup.Spawn(world, Content.Claimants.Get(id), team, at);
            for (int s = 0; s < 4; s++) u.Abilities.Learn(s);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.Stats.SetBase(StatId.AbilityHaste, 700f);
            u.RestoreFullResource();
            return u;
        }
        Unit caster = Spawn(claimant, TeamId.Team2, middle), foe = Spawn("claimant.grael", TeamId.Team1, middle + new Vec2(foeAt, 0f));
        Unit listener = who(caster, foe, Spawn("claimant.kesh", TeamId.Team1, middle + new Vec2(foeAt, 3f)));
        var history = new SnapshotHistory();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var now = new SnapshotInterpolator();
        var hits = new HitScene();
        var hud = new OwnHud(Content, Wire);
        var sounds = new SoundScene(Book, new EffectLooks(Content, Wire));
        var all = new List<Dictionary<string, SceneSound>>();
        for (int t = 0; t < 700; t++)
        {
            if (t == 5) world.Commands.Enqueue(Command.Cast(caster.Id, slot, atFoe ? foe.Position : middle + new Vec2(-3f, 0f), atFoe ? foe.Id : default));
            match.Step();
            Snapshot s = history.Capture(world, ears, Wire);
            hud.Update(s, listener.Id);
            if (!now.Update(history, (uint)world.Tick, world.Tick)) continue;
            units.Update(now);
            hits.Update(now, units, s, listener.Id);
            sounds.Update(now, units, s, hits, hud, new EventsHud(Content, Wire), listener.Position);
            var heard = new Dictionary<string, SceneSound>();
            for (int i = 0; i < sounds.Count; i++) heard.Add(Book[sounds[i].Sound], sounds[i]);
            all.Add(heard);
        }
        return all.ToArray();
    }

    [Test]
    public void A_spell_is_heard_as_it_begins_and_as_it_goes_off_and_first_by_whom_it_is_meant_for()
    {
        static (int At, SceneSound Sound) When(Dictionary<string, SceneSound>[] all, string name)
        {
            int at = Array.FindIndex(all, h => h.ContainsKey(name));
            Assert.That(at, Is.Not.Negative, name);
            Assert.That(all.Count(h => h.ContainsKey(name)), Is.EqualTo(1), name + " once");
            return (at, all[at][name]);
        }
        var foe = Cast("claimant.quill", 3, TeamId.Team1, (_, foe, _) => foe);
        (int began, SceneSound windup) = When(foe, "cast.quill");
        (int off, SceneSound edict) = When(foe, "quill.final_edict");
        Assert.That(off - began, Is.EqualTo(18), "0.6 s");
        Assert.That(When(foe, "danger.spell").At, Is.EqualTo(began));
        Assert.That((windup.Rank, edict.Rank, edict.Gain, edict.Pan), Is.EqualTo((SoundRank.Ally, SoundRank.Danger, 1f, 0f)));
        Assert.That(windup.Pan, Is.LessThan(0f), "from where the caster stands");

        var own = Cast("claimant.quill", 3, TeamId.Team2, (caster, _, _) => caster);
        Assert.That(When(own, "ready").At, Is.GreaterThan(When(own, "quill.final_edict").At + 100), "and when it can be cast again");
        Assert.That((When(own, "cast.quill").Sound.Rank, When(own, "quill.final_edict").Sound.Rank), Is.EqualTo((SoundRank.Mine, SoundRank.Mine)));
        Assert.That(own.Any(h => h.ContainsKey("danger.spell")), Is.False);

        var aside = Cast("claimant.quill", 3, TeamId.Team1, (_, foe, _) => foe, foeAt: 6f, atFoe: false);
        Assert.That(When(aside, "quill.final_edict").Sound.Rank, Is.EqualTo(SoundRank.EnemyUltimate));
        Assert.That(aside.Any(h => h.ContainsKey("danger.spell")), Is.False);

        var small = Cast("claimant.quill", 0, TeamId.Team1, (_, foe, _) => foe, foeAt: 7f, atFoe: false);
        Assert.That((When(small, "quill.glyph_of_fire").Sound.Rank, small.Any(h => h.ContainsKey("cast.quill"))), Is.EqualTo((SoundRank.Ally, false)), "at once");
        var bash = Cast("claimant.mordaunt", 0, TeamId.Team1, (_, foe, _) => foe, foeAt: 1.5f);
        Assert.That(When(bash, "mordaunt.cleave").Sound.Rank, Is.EqualTo(SoundRank.Danger), "on the player itself");
        Assert.That(bash.Any(h => h.ContainsKey("hurt.me")), Is.True);
        var mates = Cast("claimant.mordaunt", 0, TeamId.Team1, (_, _, mate) => mate, foeAt: 1.5f);
        Assert.That(When(mates, "mordaunt.cleave").Sound.Rank, Is.EqualTo(SoundRank.Ally), "on a mate");
        var looks = new EffectLooks(Content, Wire);
        int kind = Enumerable.Range(1, Wire.AbilityCount - 1).First(i => looks[i].Helps && looks[i].RadiusAt(1) > 1f);
        string healer = "claimant." + Wire.Ability(kind).Split('.')[0];
        var helps = Cast(healer, Content.Claimants.Get(healer).Abilities.ToList().FindIndex(a => a.Id == Wire.Ability(kind)), TeamId.Team1, (_, foe, _) => foe, foeAt: 1f);
        Assert.That(When(helps, Wire.Ability(kind)).Sound.Rank, Is.Not.EqualTo(SoundRank.Danger), "what heals the enemy hurts nobody");
    }

    // ---------------------------------------------------------------- the player's own news

    [Test]
    public void What_the_player_gets_and_does_at_home_is_heard()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        Unit me = session.Team1[0];
        var history = new SnapshotHistory();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var now = new SnapshotInterpolator();
        var hud = new OwnHud(Content, Wire);
        var sounds = new SoundScene(Book, new EffectLooks(Content, Wire));
        var hits = new HitScene();
        var events = new EventsHud(Content, Wire);
        string Frame(int ticks = 1)
        {
            var heard = new List<string>();
            for (int t = 0; t < ticks; t++)
            {
                session.Match.Step();
                Snapshot s = history.Capture(session.World, TeamId.Team1, Wire);
                hud.Update(s, me.Id);
                now.Update(history, (uint)session.World.Tick, session.World.Tick);
                units.Update(now);
                hits.Update(now, units, s, me.Id);
                sounds.Update(now, units, s, hits, hud, events, me.Position);
                for (int i = 0; i < sounds.Count; i++) heard.Add(Book[sounds[i].Sound]);
            }
            return string.Join(" ", heard);
        }
        Assert.That(Frame(10), Is.Empty, "not what it starts with");
        void Do(Command c) => session.World.Commands.Enqueue(c);
        Do(Command.LevelUp(me.Id, 0));
        Assert.That(Frame(3), Is.EqualTo("learn"));
        int cheap = Enumerable.Range(0, Content.Regalia.Count).Where(i => Content.Regalia[i].Cost > 100 && Content.Regalia[i].Cost <= hud.Gold && Content.Regalia[i].FlatStats.Length > 0).First();
        Do(Command.Buy(me.Id, cheap));
        Assert.That(Frame(3), Is.EqualTo("buy"));
        Do(Command.Sell(me.Id, 0));
        Assert.That(Frame(3), Is.EqualTo("sell"));
        Do(Command.Recall(me.Id));
        Assert.That(Frame(3), Is.EqualTo("recall"));
        Assert.That(Frame(60), Is.Empty);
        Do(Command.Move(me.Id, me.Position + new Vec2(1f, 0f)));
        Assert.That(Frame(5), Does.Not.Contain("home"), "called off");
        Do(Command.Stop(me.Id));
        Do(Command.Recall(me.Id));
        Assert.That(Frame(30 * 9), Does.Contain("recall").And.Contain("home"));
        session.World.Combat.Deal(session.Team2[0], me, DamageType.True, 1e6f);
        Assert.That(Frame(3), Is.EqualTo("voice." + me.Archetype.Substring(9) + ".fall death"), "and no kill feed's bell on top");
        Assert.That(Frame(30 * 12), Does.Contain("return"));
        session.World.Combat.Deal(me, session.Team2[0], DamageType.True, 1e6f);
        Assert.That(Frame(3), Does.Contain("kill.mine"));
        Assert.That(Frame(30 * 40), Does.Not.Contain("return"), "the enemy's is not the player's");
        session.World.Combat.Deal(null, session.Team2[0], DamageType.True, 1e6f);
        Assert.That(Frame(3), Does.Contain("kill.ours"));
    }

    [Test]
    public void A_mates_death_and_a_blow_of_ones_own_are_heard_as_what_they_are()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(3, 3));
        World world = session.World;
        Unit me = session.Team1[1], foe = session.Team2[1];
        var history = new SnapshotHistory();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var now = new SnapshotInterpolator();
        var hud = new OwnHud(Content, Wire);
        var sounds = new SoundScene(Book, new EffectLooks(Content, Wire));
        var heard = new List<(long Tick, string Name, SoundRank Rank)>();
        void Run(int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                session.Match.Step();
                Snapshot s = history.Capture(world, TeamId.Team1, Wire);
                hud.Update(s, me.Id);
                now.Update(history, (uint)world.Tick, world.Tick);
                units.Update(now);
                sounds.Update(now, units, s, new HitScene(), hud, new EventsHud(Content, Wire), me.Position);
                for (int i = 0; i < sounds.Count; i++) heard.Add((world.Tick, Book[sounds[i].Sound], sounds[i].Rank));
            }
        }
        Run(10);
        world.Combat.Deal(session.Team2[0], session.Team1[0], DamageType.True, 1e6f);
        Run(3);
        Assert.That(heard.Select(h => h.Name), Does.Contain("kill.theirs").And.Not.Contain("kill.ours"));

        // Its blows on a foe that stands still, against the sim's own.
        me.Position = new Vec2(110f, 64f);
        foe.Position = me.Position + new Vec2(1.5f, 0f);
        foe.Stats.SetBase(StatId.MaxHealth, 1e5f);
        foe.RestoreFullHealth();
        Run(10); // sight is worked out a few times a second
        world.Commands.Enqueue(Command.Attack(me.Id, foe.Id));
        Run(5);
        heard.Clear();
        Run(200);
        long[] efforts = heard.Where(h => h.Rank == SoundRank.Mine && h.Name == "voice." + me.Archetype["claimant.".Length..] + ".effort").Select(h => (long)h.Tick).ToArray();
        Assert.That(efforts, Has.Length.EqualTo(1), "not with every blow: once in seven seconds");
        var swings = heard.Where(h => h.Rank == SoundRank.Mine && h.Name == "attack." + me.Archetype["claimant.".Length..]).Select(h => h.Tick).ToArray();
        var blows = Enumerable.Range(0, world.Combat.Hits.Count).Select(i => world.Combat.Hits[i]).Where(h => h.Source == me.Id && h.Tick > swings[0] - 2 && h.Tick <= world.Tick - 20).Select(h => h.Tick).ToArray();
        TestContext.Out.WriteLine($"{me.Archetype}: swings {string.Join(" ", swings)}; blows {string.Join(" ", blows)}");
        Assert.That(blows, Has.Length.GreaterThan(3));
        foreach (long blow in blows) Assert.That(swings.Count(t => blow - t >= -1 && blow - t <= 12), Is.EqualTo(1), $"one swing for the blow of {blow}");

        // Under the enemy's Bulwark: told once, as it turns on the player, not with every shot.
        Unit bulwark = me;
        foreach (Unit u in world.Units)
            if (u.Team == TeamId.Team2 && u.Archetype.StartsWith("bulwark.") && !u.IsInvulnerable && (bulwark == me || u.Position.X < bulwark.Position.X)) bulwark = u;
        me.Stats.SetBase(StatId.MaxHealth, 1e5f);
        me.RestoreFullHealth();
        me.Position = bulwark.Position + new Vec2(-4f, 0f);
        world.Commands.Enqueue(Command.Stop(me.Id));
        heard.Clear();
        Run(200);
        Assert.That((heard.Count(h => h.Name == "danger.aimed"), heard.Count(h => h.Name == "swing.bulwark") > 2), Is.EqualTo((1, true)));
    }

    // ---------------------------------------------------------------- a whole match

    /// <summary>In a match of bots, one seat's ears at 60 frames a second, a tenth of a second behind: every cast that team is told of is heard, once.</summary>
    [Test]
    public void In_a_match_every_spell_near_by_is_heard_as_it_goes_off()
    {
        var live = new LiveMatch(5);
        Unit me = live.Session.Team1[2];
        var history = new SnapshotHistory();
        var now = new SnapshotInterpolator();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var hits = new HitScene();
        var hud = new OwnHud(Content, Wire);
        var events = new EventsHud(Content, Wire);
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        var looks = new EffectLooks(Content, Wire);
        var sounds = new SoundScene(Book, looks);
        var due = new HashSet<(long Tick, int Sound)>();
        var heard = new Dictionary<int, int>();
        int casts = 0, most = 0;
        long allocated = 0;
        while (live.World.Tick < 10_500)
        {
            live.Step();
            Snapshot s = history.Capture(live.World, TeamId.Team1, Wire);
            view.Update(s);
            hud.Update(s, me.Id);
            events.Update(view);
            for (int half = 0; half < 2; half++)
            {
                double at = live.World.Tick - 3 + 0.5 * half;
                if (at < 1 || !now.Update(history, (uint)live.World.Tick, at)) continue;
                units.Update(now);
                hits.Update(now, units, s, me.Id);
                long before = GC.GetAllocatedBytesForCurrentThread();
                sounds.Update(now, units, s, hits, hud, events, me.Position);
                if (live.World.Tick > 1000) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                most = Math.Max(most, sounds.Count);
                var sounding = new HashSet<int>();
                for (int i = 0; i < sounds.Count; i++)
                {
                    SceneSound one = sounds[i];
                    Assert.That((one.Gain > 0f && one.Gain <= 1f, Math.Abs(one.Pan) <= SoundScene.MostPan, one.Pitch > 0.85f && one.Pitch < 1.15f), Is.EqualTo((true, true, true)));
                    Assert.That(sounding.Add(one.Sound), Is.True, "none twice at once");
                    heard[one.Sound] = heard.GetValueOrDefault(one.Sound) + 1;
                }
                for (int i = 0; i < s.CastCount; i++)
                {
                    CastView c = s.Cast(i);
                    long off = c.Tick + c.Windup;
                    if (off > at || off <= at - 0.5 || (c.At - me.Position).Length > 20f || at < 5) continue;
                    if (!due.Add((c.Tick, Book.OfAbility(c.Ability)))) continue;
                    casts++;
                    if (!sounding.Contains(Book.OfAbility(c.Ability))) Assert.That(c.Source, Is.Not.EqualTo(me.Id), $"{Wire.Ability(c.Ability)} of its own at {c.Tick}");
                    else heard[-1] = heard.GetValueOrDefault(-1) + 1;
                }
            }
        }
        string all = string.Join(", ", heard.Where(h => h.Key >= 0).OrderByDescending(h => h.Value).Select(h => $"{Book[h.Key]} {h.Value}"));
        TestContext.Out.WriteLine($"levels {string.Join(" ", live.Session.Team1.Concat(live.Session.Team2).Select(u => u.Stats.Level))}, {hud.Gold} gold, {hud.Deaths} deaths; {casts} casts near by, {heard[-1]} heard; at most {most} sounds at once; {all}");
        Assert.That(casts, Is.GreaterThan(60));
        Assert.That(heard[-1], Is.GreaterThan(0.95 * casts));
        Assert.That(allocated, Is.Zero, "nothing allocated");
        foreach (Cue cue in new[] { Cue.HitLevy, Cue.HitClaimant, Cue.HurtMe, Cue.SwingBulwark, Cue.Step, Cue.FallLevy, Cue.Gold, Cue.Level, Cue.Learn, Cue.Buy, Cue.Event })
            Assert.That(heard.ContainsKey(Of(cue)), Is.True, cue.ToString());
        Assert.That(heard[Of(Cue.Level)], Is.EqualTo(hud.Level - 1));
    }

    /// <summary>A Claimant falls and lies there; a likeness is gone, with a sound of its own.</summary>
    [Test]
    public void A_likeness_tears_and_no_Claimant_does()
    {
        var rig = new Rig();
        Unit her = Sim.Claimants.ClaimantSetup.Spawn(rig.World, Content.Claimants.Get("claimant.sidony"), TeamId.Team2, new Vec2(13f, 10f));
        Likenesses.Call(rig.World, her, 1, 600);
        rig.Asleep(VisionSystem.UpdateTicks, () => { });
        rig.Frame();
        Assert.That(rig.Frame(() => rig.Hit(rig.Me, her.BodyAt(1)!, 1e6f)).Keys, Does.Contain("fall.likeness").And.Not.Contain("fall.levy").And.Not.Contain("fall.claimant"));
        Assert.That(rig.Frame(() => rig.Hit(rig.Me, her, 1e6f)).Keys, Does.Contain("fall.claimant").And.Not.Contain("fall.likeness"));
    }

    [Test]
    public void After_a_long_pause_nothing_is_made_up_for()
    {
        var rig = new Rig();
        rig.Asleep(20, () => rig.Hit(rig.Foe, rig.Me, 5f));
        Assert.That(rig.Frame().Keys, Is.EquivalentTo(new[] { "hurt.me" }), "a short one is");
        rig.Asleep(60, () => { rig.Hit(rig.Foe, rig.Me, 5f); rig.Hit(rig.Foe, rig.Levy, 100f); });
        Assert.That(rig.Frame(), Is.Empty);
        Assert.That(rig.Frame(() => rig.Hit(rig.Foe, rig.Me, 5f)).Keys, Is.EquivalentTo(new[] { "hurt.me" }));
        Assert.That(rig.Draw(rig.World.Tick - 1), Is.Empty, "the clock set back");
    }

    /// <summary>Whoever fights it hears that it is not down yet, once; and not one that comes into sight half healed.</summary>
    [Test]
    public void One_healed_when_nearly_down_is_heard_once()
    {
        var rig = new Rig();
        void Rally(Unit u, long since) =>
            typeof(global::HollowCrown.Sim.Items.Inventory).GetMethod("Rally", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(u.Regalia, new object[] { 0.25f, rig.World.Tick - since });
        Rally(rig.Me, 0);
        Assert.That(rig.Frame()["rally"].Rank, Is.EqualTo(SoundRank.Mine));
        for (int i = 0; i < 119; i++) Assert.That(rig.Frame().Keys, Does.Not.Contain("rally"));
        Unit mate = rig.Spawn(TeamId.Team1, 12f, "claimant.quill");
        rig.Frame();
        Rally(mate, 0);
        Assert.That(rig.Frame()["rally"].Rank, Is.EqualTo(SoundRank.EnemyUltimate));
        for (int i = 0; i < 30; i++) rig.Frame();
        Rally(mate, 90);
        Assert.That(rig.Frame().Keys, Does.Not.Contain("rally"));
    }

    [Test]
    public void A_ping_is_heard_once_and_a_warning_sounds_otherwise()
    {
        var rig = new Rig();
        typeof(HollowCrown.Sim.Scoring.MatchScore).GetMethod("Seat", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(rig.World.Score, new object[] { rig.Me });
        rig.Frame();
        rig.World.Commands.Enqueue(Command.Ping(rig.Me.Id, new Vec2(200f, 10f), PingKind.Here));
        Dictionary<string, SceneSound> heard = rig.Frame();
        Assert.That(heard.Keys, Is.EquivalentTo(new[] { "ping" }));
        Assert.That(heard["ping"].Gain, Is.EqualTo(1f), "however far away");
        for (int i = 0; i < 5; i++) Assert.That(rig.Frame(), Is.Empty);
        rig.World.Commands.Enqueue(Command.Ping(rig.Me.Id, new Vec2(20f, 10f), PingKind.Danger));
        Assert.That(rig.Frame().Keys, Is.EquivalentTo(new[] { "ping.danger" }));
        rig.World.Commands.Enqueue(Command.Ping(rig.Me.Id, new Vec2(20f, 10f), PingKind.Here));
        Assert.That(rig.Frame().Keys, Is.EquivalentTo(new[] { "ping" }));
        rig.World.Commands.Enqueue(Command.Ping(rig.Me.Id, new Vec2(20f, 10f), PingKind.Here));
        rig.Asleep(60, () => { });
        Assert.That(rig.Frame(), Is.Empty, "nothing is made up for");
        Assert.That(rig.Frame(), Is.Empty);
    }
}
