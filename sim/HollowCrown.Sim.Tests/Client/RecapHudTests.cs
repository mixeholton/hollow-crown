using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The death recap (M10): the server's word to whoever fell, and what the player reads.</summary>
public class RecapHudTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>A match of three a side with a client for each of the named seats, and nobody else moving.</summary>
    private sealed class Rig
    {
        public readonly Loopback Loop = new Loopback();
        public readonly MatchServer Server;
        public readonly ClientLink[] Links;
        private double _time;

        public Rig(params (TeamId Team, int Pick)[] seats)
        {
            Server = new MatchServer(Content, MatchConfig.Standard(3, 3), Loop, new ServerOptions { Bots = null });
            Loop.Server = Server;
            Links = seats.Select(s => new ClientLink(Content, Loop.Join(s.Team, s.Pick))).ToArray();
            Tick(5);
        }

        public Unit One(int pick) => Server.Session.Team1[pick];
        public Unit Two(int pick) => Server.Session.Team2[pick];

        public void Tick(int ticks = 1)
        {
            for (int t = 0; t < ticks; t++)
            {
                Server.Tick();
                Loop.Pump();
                _time += 1.0 / 30;
                foreach (ClientLink link in Links) link.Frame(_time);
            }
        }

        /// <summary>One of theirs of this kind.</summary>
        public Unit Of(string archetype)
        {
            foreach (Unit u in Server.World.Units) if (u.Team == TeamId.Team2 && u.Archetype == archetype) return u;
            throw new ArgumentException(archetype);
        }

        public void Hit(Unit? by, Unit on, float amount, DamageType type = DamageType.True, string ability = "") => Server.World.Combat.Deal(by, on, type, amount, ability);
    }

    private static string[] Read(RecapHud hud) => Enumerable.Range(0, hud.Count).SelectMany(s =>
        new[] { $"{hud[s].Name} {hud[s].Amount}" }.Concat(Enumerable.Range(hud[s].First, hud[s].Count).Select(hud.Part)
            .Select(p => $"- {p.Name} {p.Amount} x{p.Hits}{(p.Killed ? " killed" : "")}"))).ToArray();

    [Test]
    public void Whoever_falls_is_told_and_nobody_else_until_it_is_back()
    {
        var rig = new Rig((TeamId.Team1, 0), (TeamId.Team1, 1), (TeamId.Team2, 0));
        RecapHud hud = rig.Links[0].Recap;
        Assert.That((hud.Shown, hud.Version, rig.Links[0].Session.Recap == null), Is.EqualTo((false, 0, true)));
        Unit me = rig.One(0);
        rig.Hit(rig.Two(1), me, 100f, DamageType.True, "kesh.betrayal");
        rig.Tick(30);
        Assert.That(hud.Shown, Is.False, "hurt is not dead");
        float left = me.Health;
        rig.Hit(rig.Two(1), me, 1e6f);
        rig.Tick(2);
        Assert.That((hud.Shown, hud.Version, hud.Title), Is.EqualTo((true, 1, "Killed by Quill")));
        Assert.That(hud.Summary, Is.EqualTo($"{100 + Math.Ceiling(left)} damage in 1 seconds"));
        Assert.That(Read(hud), Is.EqualTo(new[] { $"Quill {100 + Math.Ceiling(left)}", $"- Attacks {Math.Ceiling(left)} x1 killed", "- Betrayal 100 x1" }));
        Assert.That(rig.Links.Skip(1).All(l => l.Session.Recap == null && !l.Recap.Shown && l.Session.Stats.Refused == 0), Is.True, "nor a friend, nor the enemy");

        while (me.IsDead)
        {
            Assert.That(hud.Shown, Is.True);
            rig.Tick();
        }
        Assert.That((hud.Shown, hud.Version), Is.EqualTo((false, 1)));
        rig.Tick(10);
        rig.Hit(rig.Two(0), me, 1e6f);
        rig.Tick(2);
        Assert.That((hud.Shown, hud.Version, hud.Title, hud.Summary.EndsWith(" in 0.1 seconds")), Is.EqualTo((true, 2, "Killed by Sir Grael", true)));
    }

    [Test]
    public void An_old_recap_is_not_shown_for_a_new_death()
    {
        var rig = new Rig((TeamId.Team1, 0));
        var hud = new RecapHud(Content, rig.Server.Wire);
        rig.Hit(rig.Two(1), rig.One(0), 1e6f);
        rig.Tick(2);
        DeathRecap told = rig.Links[0].Session.Recap!;
        hud.Update(told, told.Tick - 1, dead: false);
        Assert.That(hud.Shown, Is.False, "the word can be here before the picture of it");
        hud.Update(null, told.Tick, dead: true);
        Assert.That(hud.Shown, Is.False, "the word has not come yet");
        hud.Update(told, told.Tick + 1, dead: true);
        Assert.That((hud.Shown, hud.Version), Is.EqualTo((true, 1)));
        hud.Update(told, told.Tick + 2, dead: true);
        Assert.That((hud.Shown, hud.Version), Is.EqualTo((true, 1)), "told once");
        hud.Update(told, told.Tick + 100, dead: false);
        hud.Update(told, told.Tick + 101, dead: true);
        Assert.That(hud.Shown, Is.False);
    }

    /// <summary>What a client makes of these hits, the last of them deadly.</summary>
    private static RecapHud After(Action<Rig> hits)
    {
        var rig = new Rig((TeamId.Team1, 0));
        rig.One(0).Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 10_000);
        rig.One(0).RestoreFullHealth();
        hits(rig);
        rig.Tick(2);
        return rig.Links[0].Recap;
    }

    [Test]
    public void The_most_harmful_come_first_and_the_rest_are_one()
    {
        RecapHud hud = After(rig =>
        {
            Unit me = rig.One(0);
            for (int tier = 1; tier <= 4; tier++) rig.Hit(rig.Of("bulwark.tier" + tier), me, 10f * tier);
            rig.Hit(rig.Of("throne"), me, 5f);
            rig.Hit(null, me, 4f);
            rig.Hit(rig.Two(2), me, 700f, ability: "quill.blot");
            rig.Hit(rig.Two(0), me, 900f);
            rig.Hit(rig.Two(1), me, 1e6f);
        });
        Assert.That(Enumerable.Range(0, hud.Count).Select(i => hud[i].Name).Take(4), Is.EqualTo(new[] { "Quill", "Sir Grael", "Rook", "Bulwark" }));
        Assert.That((hud.Count, hud[4].Name, hud[4].Count, hud[4].Amount), Is.EqualTo((RecapHud.MaxSources + 1, RecapHud.Others, 0, 9)));
        Assert.That((hud[3].Amount, hud[3].Count, hud.Part(hud[3].First).Name, hud.Part(hud[3].First).Amount), Is.EqualTo((100, 1, RecapHud.Attacks, 100)), "Bulwarks of every tier are one");
        Assert.That(Enumerable.Range(0, hud.Count).Sum(i => hud[i].Amount), Is.EqualTo(hud.Total));
        Assert.That(Enumerable.Range(0, hud.Count).Sum(i => hud[i].Share), Is.EqualTo(1f).Within(1e-4f));
        Assert.That(hud[1].Share, Is.EqualTo(900f / hud.Total).Within(1e-4f));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = hud[5]);
    }

    [Test]
    public void Five_have_a_place_each()
    {
        RecapHud hud = After(rig =>
        {
            Unit me = rig.One(0);
            rig.Hit(rig.Two(2), me, 700f);
            rig.Hit(rig.Two(0), me, 900f);
            rig.Hit(rig.Of("bulwark.tier1"), me, 50f);
            rig.Hit(rig.Of("throne"), me, 20f);
            rig.Hit(rig.Two(1), me, 1e6f);
        });
        Assert.That(Enumerable.Range(0, hud.Count).Select(i => (hud[i].Name, hud[i].Count)), Is.EqualTo(new[] { ("Quill", 1), ("Sir Grael", 1), ("Rook", 1), ("Bulwark", 1), ("Throne", 1) }));
    }

    [Test]
    public void What_came_from_nobody_known_is_last_however_much_it_was()
    {
        RecapHud hud = After(rig =>
        {
            rig.Hit(null, rig.One(0), 9000f);
            rig.Hit(rig.Two(1), rig.One(0), 1e6f);
        });
        Assert.That(Enumerable.Range(0, hud.Count).Select(i => (hud[i].Name, hud[i].Count)), Is.EqualTo(new[] { ("Quill", 1), (RecapHud.Others, 0) }));
        Assert.That(hud[1].Amount, Is.EqualTo(9000));
    }

    [Test]
    public void One_ability_is_one_part_whatever_it_does_and_the_least_are_put_together()
    {
        RecapHud hud = After(rig =>
        {
            Unit me = rig.One(0), kesh = rig.Two(1);
            rig.Hit(kesh, me, 100f, DamageType.True, "kesh.betrayal");
            rig.Hit(kesh, me, 100f, DamageType.True, "kesh.betrayal");
            rig.Hit(kesh, me, 3f, DamageType.Physical, "kesh.betrayal");
            rig.Hit(kesh, me, 90f, DamageType.True, "kesh.turncloak");
            rig.Hit(kesh, me, 80f, DamageType.True, "kesh.smoke_step");
            rig.Hit(kesh, me, 30f, DamageType.True, "spell.kings_brand");
            rig.Hit(kesh, me, 20f, DamageType.True, "device.rusty_shackle");
            rig.Hit(kesh, me, 1e6f, DamageType.True, "kesh.knife_flurry");
        });
        Assert.That(Read(hud).Skip(1).Select(l => l.Split(" killed")[0]).Skip(1), Is.EqualTo(new[] { $"- Betrayal {200 + hud.Physical} x2", "- Turncloak 90 x1", "- Smoke Step 80 x1", "- Others 50 x2" }));
        Assert.That((hud.Part(0).Ability, hud.Part(4).Ability), Is.EqualTo(("kesh.knife_flurry", "")));
        Assert.That(Enumerable.Range(0, 5).Select(i => hud.Part(i).Killed), Is.EqualTo(new[] { true, false, false, false, false }));
        Assert.That(hud.Count, Is.EqualTo(1));
    }

    [Test]
    public void The_most_harmful_is_told_in_the_most_parts()
    {
        Assert.That(Enumerable.Range(0, 5).Select(RecapHud.Room), Is.EqualTo(new[] { 5, 4, 3, 2, 2 }));
        string[] abilities = Content.Abilities.Ids.Take(6).ToArray();
        RecapHud hud = After(rig =>
        {
            Unit me = rig.One(0);
            for (int i = 0; i < 6; i++)
            {
                rig.Hit(rig.Two(0), me, 100f + i, ability: abilities[i]);
                rig.Hit(rig.Two(1), me, 50f + i, ability: abilities[i]);
            }
            rig.Hit(rig.Two(0), me, 1e6f);
        });
        Assert.That((hud[0].Count, hud[1].Count, hud[1].First), Is.EqualTo((5, 4, 5)));
        Assert.That((hud.Part(0).Ability, hud.Part(5).Ability, hud.Part(5).Amount), Is.EqualTo((RecapHud.Attack, abilities[5], 55)));
        Assert.That((hud.Part(8).Name, hud.Part(8).Amount, hud.Part(8).Hits), Is.EqualTo((RecapHud.Others, 50 + 51 + 52, 3)));
    }

    [TestCase(DamageType.Physical, 0.7f, "Mostly physical damage: armor helps")]
    [TestCase(DamageType.Magic, 0.7f, "Mostly magic damage: resist helps")]
    [TestCase(DamageType.Physical, 0.6f, "")]
    [TestCase(DamageType.Magic, 0.6f, "")]
    [TestCase(DamageType.True, 0.9f, "")]
    public void It_says_what_would_have_helped_if_anything(DamageType type, float share, string advice)
    {
        RecapHud hud = After(rig =>
        {
            Unit me = rig.One(0);
            me.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.Armor, 0);
            me.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.Resist, 0);
            DamageType other = type == DamageType.True ? DamageType.Physical : DamageType.True;
            rig.Hit(rig.Two(1), me, me.Health * share, type);
            rig.Hit(rig.Two(1), me, 1e6f, other);
        });
        Assert.That(hud.Advice, Is.EqualTo(advice));
        int most = type == DamageType.Physical ? hud.Physical : type == DamageType.Magic ? hud.Magic : hud.True;
        Assert.That(most / (float)hud.Total, Is.EqualTo(share).Within(0.01f));
        Assert.That(hud.Physical + hud.Magic + hud.True, Is.EqualTo(hud.Total));
    }

    [Test]
    public void A_killing_blow_of_nobody_in_particular()
    {
        RecapHud hud = After(rig => rig.Hit(null, rig.One(0), 1e6f, DamageType.Physical));
        Assert.That((hud.Shown, hud.Title, hud[0].Name), Is.EqualTo((true, "You were killed", RecapHud.Others)));
        hud = After(rig => rig.Hit(null, rig.One(0), 1e6f, DamageType.True));
        Assert.That((hud.Title, hud.Advice), Is.EqualTo(("Burnt in their fountain", "Only its own side can stand in a fountain")));
        hud = After(rig => rig.Hit(rig.Of("bulwark.tier2"), rig.One(0), 1e6f));
        Assert.That(hud.Title, Is.EqualTo("Killed by a Bulwark"), "it has no kill, but it did it");
        hud = After(rig =>
        {
            rig.Hit(rig.Two(0), rig.One(0), 10f);
            rig.Hit(rig.Of("bulwark.tier2"), rig.One(0), 1e6f);
        });
        Assert.That(hud.Title, Is.EqualTo("Killed by Sir Grael"), "as the kill feed says");
    }

    /// <summary>A recap as the server might send it: six abilities of an Ember Hound, the least of them deadly.</summary>
    [Test]
    public void An_ember_hound_has_its_article_and_the_killing_blow_is_told_among_the_rest_too()
    {
        var wire = new WireContent(Content);
        string[] abilities = Content.Abilities.Ids.Take(6).ToArray();
        var w = new BitWriter(new byte[256]);
        w.WriteBits((uint)MessageType.DeathRecap, 8);
        w.WriteVarUInt(900);
        w.WriteRanged(30, 0, DeathRecap.Seconds * SimInfo.TicksPerSecond);
        w.WriteVarUInt(0);
        w.WriteRanged(6, 0, DeathRecap.MaxLines);
        for (int i = 0; i < 6; i++)
        {
            w.WriteVarUInt((uint)wire.ArchetypeIndex("monster.ember_hound"));
            w.WriteVarUInt((uint)wire.AbilityIndex(abilities[i]));
            w.WriteRanged((int)DamageType.Magic, 0, (int)DamageType.True);
            w.WriteVarUInt((uint)(10 + i));
            w.WriteRanged(1, 0, DeathRecap.MaxHits);
            w.WriteBool(i == 0);
        }
        var hud = new RecapHud(Content, wire);
        hud.Update(DeathRecap.TryRead(new BitReader(w.Buffer, w.ByteCount), wire), 901, dead: true);
        Assert.That((hud.Shown, hud.Title, hud.Total), Is.EqualTo((true, "Killed by an Ember Hound", 75)));
        Assert.That((hud.Part(4).Name, hud.Part(4).Amount, hud.Part(4).Killed), Is.EqualTo((RecapHud.Others, 21, true)));
        Assert.That(hud.Part(3).Killed, Is.False);
    }

    [Test]
    public void One_that_makes_no_sense_is_dropped()
    {
        var rig = new Rig((TeamId.Team1, 0));
        ClientSession session = rig.Links[0].Session;
        session.OnReceived([(byte)MessageType.DeathRecap, 1, 2], 3);
        Assert.That((session.Recap == null, session.Stats.Refused), Is.EqualTo((true, 1)));
    }

    [Test]
    public void A_frame_without_news_allocates_nothing()
    {
        var rig = new Rig((TeamId.Team1, 0));
        rig.Hit(rig.Two(1), rig.One(0), 1e6f);
        rig.Tick(2);
        RecapHud hud = rig.Links[0].Recap;
        DeathRecap told = rig.Links[0].Session.Recap!;
        hud.Update(told, told.Tick + 3, dead: true);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (uint i = 0; i < 1000; i++) hud.Update(told, told.Tick + 4 + i, dead: true);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
