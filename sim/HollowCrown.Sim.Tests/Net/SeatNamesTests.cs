using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Client;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>What players are called, from the hello that says it to everybody's scoreboard (the owner's wish of 2026-12-30).</summary>
public class SeatNamesTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(MatchFactoryTests.Content());

    [TestCase("Mikkel", "Mikkel")]
    [TestCase("  Søren   Æbleø ", "Søren Æbleø")]
    [TestCase("O'Neil-7_x.", "O'Neil-7_x.")]
    [TestCase("Łukasz Žižka", "Łukasz Žižka")]
    [TestCase("<b>big</b>", "bbigb")]
    [TestCase("a\\n=\n\tb\0\u200Bc\u202Ed", "anbcd")]
    [TestCase("\u0416\u4E2D", "")]
    [TestCase("0123456789abcdefgh", "0123456789abcdef")]
    [TestCase("0123456789abcde fgh", "0123456789abcde")]
    [TestCase("   ", "")]
    [TestCase(null, "")]
    public void A_name_is_cleaned_of_what_no_label_should_show(string? typed, string name)
    {
        Assert.That(PlayerName.Clean(typed), Is.EqualTo(name));
        Assert.That(PlayerName.Clean(name), Is.EqualTo(name), "a clean one stays");
    }

    private static byte[] Bytes(Func<BitWriter, bool> write, out int count)
    {
        var buffer = new byte[256];
        var w = new BitWriter(buffer);
        Assert.That(write(w), Is.True);
        count = w.ByteCount;
        return buffer;
    }

    private static readonly string Longest = new string('\u017E', PlayerName.MaxLength);

    [Test]
    public void The_longest_names_go_over_the_wire_and_fit_what_is_kept_for_them()
    {
        var hello = new Hello
        {
            Version = uint.MaxValue, Fingerprint = ulong.MaxValue, Team = TeamId.Team2, Pick = 4, Token = ulong.MaxValue, Session = uint.MaxValue, Room = RoomCode.Last, Practice = true, Name = Longest,
        };
        byte[] b = Bytes(hello.Write, out int n);
        Assert.That(n, Is.LessThanOrEqualTo(Hello.MaxBytes));
        var back = new Hello();
        Assert.That((back.TryRead(new BitReader(b, n)), back.Name), Is.EqualTo((true, Longest)));
        hello.Name = " <i>Ann ";
        b = Bytes(hello.Write, out n);
        Assert.That((back.TryRead(new BitReader(b, n)), back.Name), Is.EqualTo((true, "iAnn")), "cleaned before it goes");

        var names = new SeatNames(5);
        for (int i = 0; i < 5; i++) (names[TeamId.Team1, i], names[TeamId.Team2, i]) = (Longest, i == 3 ? "" : "p" + i);
        b = Bytes(names.Write, out n);
        var read = new SeatNames();
        Assert.That((read.Any, read.TryRead(new BitReader(b, n)), read.Any, read.TeamSize), Is.EqualTo((false, true, true, 5)));
        for (int i = 0; i < 5; i++) Assert.That((read[TeamId.Team1, i], read[TeamId.Team2, i]), Is.EqualTo((Longest, i == 3 ? "" : "p" + i)));
        for (int i = 0; i < 5; i++) names[TeamId.Team2, i] = Longest;
        Bytes(names.Write, out n);
        Assert.That(n, Is.LessThanOrEqualTo(SeatNames.MaxBytes));
        Assert.That((read[TeamId.Team1, -1], read[TeamId.Team2, 5]), Is.EqualTo(("", "")), "nobody sits there");
        Assert.Throws<ArgumentOutOfRangeException>(() => read[TeamId.Team1, 5] = "x");
        Assert.Throws<ArgumentOutOfRangeException>(() => read.Reset(6));
        read[TeamId.Team2, 4] = "<b> Bo ";
        Assert.That(read[TeamId.Team2, 4], Is.EqualTo("b Bo"), "cleaned here as well");
    }

    /// <summary>One seat's name written letter by letter, as no client of ours would.</summary>
    private static byte[] Forged(string name, out int count) => Bytes(w =>
    {
        w.WriteBits((uint)MessageType.SeatNames, 8);
        w.WriteRanged(1, 1, 5);
        w.WriteRanged(0, 0, PlayerName.MaxLength);
        w.WriteRanged(name.Length, 0, PlayerName.MaxLength);
        foreach (char c in name) w.WriteBits(c, 9);
        return true;
    }, out count);

    [Test]
    public void A_name_that_is_not_clean_is_refused_and_nothing_changes()
    {
        var names = new SeatNames(2) { [TeamId.Team2, 1] = "Ann" };
        foreach (string bad in new[] { "<b>", " a", "a ", "a  b", "a\n" })
        {
            byte[] b = Forged(bad, out int n);
            Assert.That(names.TryRead(new BitReader(b, n)), Is.False, bad);
        }
        byte[] good = Forged("Bo", out int all);
        Assert.That(names.TryRead(new BitReader(good, all - 1)), Is.False, "cut short");
        Assert.That(names.TryRead(new BitReader(good, all + 1)), Is.False, "bytes left over");
        Assert.That((names.TeamSize, names[TeamId.Team2, 1]), Is.EqualTo((2, "Ann")));
        Assert.That((names.TryRead(new BitReader(good, all)), names.TeamSize, names[TeamId.Team2, 0]), Is.EqualTo((true, 1, "Bo")));
    }

    private static string Said(ClientSession s) => string.Join(",", new[] { TeamId.Team1, TeamId.Team2 }.SelectMany(t => Enumerable.Range(0, s.Names.TeamSize).Select(p => s.Names[t, p])));

    private static ClientSession Come(Loopback loop, TeamId team, int pick, string name, ulong token = 0)
    {
        ClientSession s = loop.Join(team, pick, Wire, token);
        s.Name = name;
        loop.Pump();
        return s;
    }

    [Test]
    public void Everybody_hears_who_comes_and_a_bot_that_takes_over_has_no_name()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(3, 3), loop, new ServerOptions { ReconnectGraceTicks = 30 });
        loop.Server = server;
        ClientSession ann = Come(loop, TeamId.Team1, 1, "Ann"), bo = Come(loop, TeamId.Team2, 2, "Bo");
        Assert.That((Said(ann), Said(bo)), Is.EqualTo((",Ann,,,,Bo", ",Ann,,,,Bo")));
        for (int t = 0; t < 10; t++) server.Tick();
        loop.Leave(bo);
        for (int t = 0; t < 20; t++) server.Tick();
        loop.Pump();
        Assert.That(Said(ann), Is.EqualTo(",Ann,,,,Bo"), "the seat waits for Bo");
        for (int t = 0; t < 20; t++) server.Tick();
        loop.Pump();
        Assert.That(Said(ann), Is.EqualTo(",Ann,,,,"));
        byte[] bad = Forged("a  b", out int count);
        loop.Send(loop.PeerOf(ann), bad, count, reliable: true);
        loop.Pump();
        Assert.That((Said(ann), ann.Stats.Refused), Is.EqualTo((",Ann,,,,", 1)));
        bo = Come(loop, TeamId.Team2, 2, "Bodil", bo.Token);
        Assert.That((Said(ann), Said(bo)), Is.EqualTo((",Ann,,,,Bodil", ",Ann,,,,Bodil")));
        Assert.That((ann.Stats.Refused, bo.Stats.Refused, server.Refused), Is.EqualTo((1, 0, 0)));
    }

    [Test]
    public void Who_leaves_before_the_match_begins_is_forgotten_at_once()
    {
        var loop = new Loopback();
        loop.Server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions { WaitForPlayers = 2 });
        ClientSession ann = Come(loop, TeamId.Team1, 0, "Ann"), other = Come(loop, TeamId.Team2, 0, "");
        loop.Leave(ann);
        loop.Pump();
        Assert.That(Said(other), Is.EqualTo(","));
    }

    [Test]
    public void Ten_with_the_longest_names_there_are_choose_and_play()
    {
        var loop = new Loopback();
        var choosing = new ChoosingServer(Content, loop, new ChoosingOptions { TeamSize = 5, Seed = 9, Room = RoomCode.Last, WaitForPlayers = 10 });
        loop.First = choosing;
        ClientSession[] all = Enumerable.Range(0, 10).Select(i => Come(loop, i < 5 ? TeamId.Team1 : TeamId.Team2, i % 5, Longest)).ToArray();
        string ten = string.Join(",", Enumerable.Repeat(Longest, 10));
        foreach (ClientSession s in all) Assert.That(Said(s), Is.EqualTo(ten));
        for (int i = 0; i < 10; i++) all[i].Choose(i + 1, true);
        loop.Pump();
        var match = new MatchServer(Content, choosing.Config(), loop, new ServerOptions());
        (loop.Server, loop.First) = (match, null);
        choosing.HandOver(match);
        loop.Pump();
        foreach (ClientSession s in all) Assert.That((s.State, Said(s)), Is.EqualTo((ClientState.Joined, ten)));
    }

    [Test]
    public void The_last_with_a_name_who_leaves_while_they_choose_is_forgotten()
    {
        var loop = new Loopback();
        loop.First = new ChoosingServer(Content, loop, new ChoosingOptions { TeamSize = 1, Seed = 9, Room = 77, WaitForPlayers = 2 });
        ClientSession ann = Come(loop, TeamId.Team1, 0, "Ann"), other = Come(loop, TeamId.Team2, 0, "");
        Assert.That(Said(other), Is.EqualTo("Ann,"));
        loop.Leave(ann);
        loop.Pump();
        Assert.That(Said(other), Is.EqualTo(","));
    }

    [Test]
    public void Where_nobody_has_a_name_nothing_is_said_of_it()
    {
        var loop = new Loopback();
        loop.Server = new MatchServer(Content, MatchConfig.Standard(3, 3), loop, new ServerOptions());
        ClientSession one = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        Assert.That((one.State, one.Names.TeamSize), Is.EqualTo((ClientState.Joined, 1)), "as at first: it heard nothing");
    }

    [Test]
    public void While_they_choose_a_name_moves_with_its_player_and_goes_with_them_into_the_match()
    {
        var loop = new Loopback();
        var choosing = new ChoosingServer(Content, loop, new ChoosingOptions { TeamSize = 3, Seed = 9, Room = 77 });
        loop.First = choosing;
        ClientSession ann = Come(loop, TeamId.Team1, 0, "Ann"), bo = Come(loop, TeamId.Team1, 0, "Bo"), cy = Come(loop, TeamId.Team2, 0, "Cy");
        Assert.That((Said(ann), Said(cy)), Is.EqualTo(("Ann,Bo,,Cy,,", "Ann,Bo,,Cy,,")));
        ann.Move(TeamId.Team2, 2);
        loop.Pump();
        loop.Leave(cy);
        loop.Pump();
        Assert.That((Said(ann), Said(bo)), Is.EqualTo((",Bo,,,,Ann", ",Bo,,,,Ann")));
        var page = new ChoosePage(Content, Wire);
        page.Update(ann);
        Assert.That(Enumerable.Range(0, page.Seats).Select(i => page.Seat(i).Player), Is.EqualTo(new[] { "", "", "Ann", "", "Bo", "" }), "the own side first");
        ann.Choose(Wire.ArchetypeIndex("claimant.nell"), true);
        bo.Choose(Wire.ArchetypeIndex("claimant.rook"), true);
        loop.Pump();
        var match = new MatchServer(Content, choosing.Config(), loop, new ServerOptions());
        (loop.Server, loop.First) = (match, null);
        choosing.HandOver(match);
        loop.Pump();
        Assert.That((ann.State, Said(ann), Said(bo)), Is.EqualTo((ClientState.Joined, ",Bo,,,,Ann", ",Bo,,,,Ann")));
    }

    /// <summary>What a level is said to give is what it gives.</summary>
    [Test]
    public void What_the_levels_gave_is_told_as_the_rules_have_it()
    {
        GameContent content = Content;
        for (int c = 0; c < content.Claimants.Count; c++)
        {
            global::HollowCrown.Sim.Claimants.ClaimantDefinition one = content.Claimants[c];
            float Of(global::HollowCrown.Sim.Stats.StatId stat)
            {
                int at = Array.IndexOf(one.Stats, stat);
                return at < 0 ? 0f : one.PerLevel[at] * 2f;
            }
            string N(float value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            string text = StatsText.Gain(one, 5, 7);
            Assert.That(text, Does.StartWith($"Level 7: +{N(Of(global::HollowCrown.Sim.Stats.StatId.MaxHealth))} health, +{N(Of(global::HollowCrown.Sim.Stats.StatId.AttackDamage))} attack"), one.Id);
            Assert.That(text.Contains("armor"), Is.EqualTo(Of(global::HollowCrown.Sim.Stats.StatId.Armor) > 0f), one.Id);
            Assert.That(text, Does.Not.Contain("+0 ").And.Not.Contain(": ,"));
        }
    }

    /// <summary>The names stand by their own Claimants, on either side's board and at the end; and everybody's level, seen or not.</summary>
    [Test]
    public void The_board_and_the_last_page_have_each_name_by_its_Claimant()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(3, 3), loop, new ServerOptions());
        loop.Server = server;
        ClientSession a = Come(loop, TeamId.Team1, 2, "Ann"), b = Come(loop, TeamId.Team2, 1, "Bo");
        ClientLink ann = new ClientLink(Content, a), bo = new ClientLink(Content, b);
        Unit hers = server.Session.Team1[2], his = server.Session.Team2[1];
        EconomySystem.GrantExperience(his, Progression.TotalExperienceFor(7));
        double now = 0;
        void Run(int ticks)
        {
            for (int t = 0; t < ticks; t++, now += 1.0 / 30)
            {
                server.Tick();
                loop.Pump();
                ann.Frame(now);
                bo.Frame(now);
            }
        }
        Run(30);
        Assert.That((ann.Hud.Player, bo.Hud.Player), Is.EqualTo(("Ann", "Bo")));
        foreach (ClientLink link in new[] { ann, bo })
        {
            Assert.That(link.Score.Count, Is.EqualTo(6));
            for (int i = 0; i < 6; i++)
            {
                ScoreLine line = link.Score[i];
                Assert.That(line.Player, Is.EqualTo(line.Unit == hers.Id ? "Ann" : line.Unit == his.Id ? "Bo" : ""), line.Name);
                Assert.That(line.Level, Is.EqualTo(line.Unit == his.Id ? 7 : 1), line.Name);
                Assert.That(link.Score.LineOf(line.Team, Wire.ArchetypeIndex(server.World.Units.TryGet(line.Unit, out Unit? u) ? u!.Archetype : "")), Is.EqualTo(i));
            }
            Assert.That(link.Score.LineOf(TeamId.Neutral, Wire.ArchetypeIndex(his.Archetype)), Is.EqualTo(-1));
            Assert.That(link.Score.LineOf(hers.Team, Wire.ArchetypeIndex(his.Archetype)), Is.EqualTo(-1));
        }
        for (int tier = 1; tier <= 5; tier++) // 4: the Throne's guards
        {
            foreach (Unit u in server.World.Units)
                if (u.Team == TeamId.Team2 && (tier == 5 ? u.Brain.Kind == BrainKind.Throne
                        : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                    server.World.Combat.Deal(null, u, DamageType.True, 1e7f);
            Run(1);
        }
        Assert.That((server.IsOver, ann.Report.Count, bo.Report.Count), Is.EqualTo((true, 6, 6)));
        foreach (ClientLink link in new[] { ann, bo })
            for (int i = 0; i < link.Report.Count; i++)
                Assert.That(link.Report[i].Player, Is.EqualTo(link.Score[i].Player), "the same order as the board");
    }
}
