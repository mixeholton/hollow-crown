using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the game is started with (M7, tools/play.sh).</summary>
public class LaunchOptionsTests
{
    private static LaunchOptions Parse(string line) => LaunchOptions.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries), "-hc-other");

    [Test]
    public void Without_options_it_is_the_page_to_start_on_on_the_whole_screen_and_no_server_is_named()
    {
        LaunchOptions o = Parse("HollowCrown.exe -logFile -hcx.txt -batchmode 3-9");
        Assert.That((o.Host, o.Port, o.Team, o.Pick, o.Width, o.Height, o.Picture, o.PictureAfter), Is.EqualTo(("127.0.0.1", 7770, TeamId.Team1, 0, 0, 0, (string?)null, 20)));
        Assert.That((o.Alone, o.Lobby, o.Film), Is.EqualTo((true, false, (string?)null)));
        Assert.That((Parse("-hc-join here").Alone, Parse("-hc-lobby here").Alone, Parse("-hc-film a.hcr").Alone), Is.EqualTo((false, false, false)));
        Assert.That((Parse("-hc-code new").Room, Parse("-hc-code learn").Learns, Parse("-hc-code new").Alone), Is.EqualTo((0u, true, true)));
    }

    [Test]
    public void Every_option_is_read_among_others()
    {
        LaunchOptions o = Parse("HollowCrown.exe -hc-join match.example:9000 -screen-width 5 -hc-other thing -hc-seat 2-3 -hc-window 1280x720 -hc-picture p.png -hc-picture-after 45 -logFile x");
        Assert.That((o.Host, o.Port, o.Team, o.Pick, o.Width, o.Height, o.Picture, o.PictureAfter), Is.EqualTo(("match.example", 9000, TeamId.Team2, 2, 1280, 720, "p.png", 45)));
        o = Parse("-hc-join 10.0.0.5");
        Assert.That((o.Host, o.Port, o.Settings), Is.EqualTo(("10.0.0.5", 7770, (string?)null)));
        Assert.That(Parse("-hc-settings mine -hc-picture p.png").Settings, Is.EqualTo("mine"));
        Assert.That((o.Reports, o.Fails, o.IsCheck), Is.EqualTo(((string?)null, (Mishap?)null, false)));
        o = Parse("-hc-reports there -hc-fail STOP -hc-measure m.txt");
        Assert.That((o.Reports, o.Fails, o.IsCheck, Parse("-hc-picture p.png").IsCheck), Is.EqualTo(("there", (Mishap?)Mishap.Stop, true, true)));
        Assert.That((Parse("-hc-fail error").Fails, Parse("-hc-fail quit").Fails), Is.EqualTo(((Mishap?)Mishap.Error, (Mishap?)Mishap.Quit)));
    }

    /// <summary>The name given is the Claimant whose seat it is in the line-up the server plays.</summary>
    [Test]
    public void Every_Claimant_has_a_seat_by_name()
    {
        MatchConfig standard = MatchConfig.Standard(5, 7);
        foreach (string id in standard.Team1.Concat(standard.Team2))
        {
            LaunchOptions o = Parse("-hc-join here -hc-seat " + id.Substring("claimant.".Length));
            Assert.That((o.Team == TeamId.Team1 ? standard.Team1 : standard.Team2)[o.Pick], Is.EqualTo(id));
        }
        Assert.That((Parse("-hc-join here -hc-seat VESPER").Team, Parse("-hc-seat Vesper -hc-join here").Pick), Is.EqualTo((TeamId.Team1, 2)));
        Assert.That((Parse("-hc-join here -hc-seat 1-1").Team, Parse("-hc-join here -hc-seat 1-1").Pick), Is.EqualTo((TeamId.Team1, 0)));
        Assert.That((Parse("-hc-join here -hc-seat 2-5").Team, Parse("-hc-join here -hc-seat 2-5").Pick), Is.EqualTo((TeamId.Team2, 4)));
    }

    [TestCase("-hc-seat ahri", "vesper, ilse")]
    [TestCase("-hc-seat ahri", "grael")]
    [TestCase("-hc-seat 3-1", "the team")]
    [TestCase("-hc-seat 0-1", "the team")]
    [TestCase("-hc-seat 1-0", "the place")]
    [TestCase("-hc-seat 1-6", "the place")]
    [TestCase("-hc-seat 1-2-3", "no Claimant")]
    [TestCase("-hc-seat", "needs a value")]
    [TestCase("-hc-seat -hc-window 1280x720", "-hc-seat needs a value")]
    [TestCase("-hc-join :7770", "a host")]
    [TestCase("-hc-join here:0", "the port")]
    [TestCase("-hc-join here:65536", "the port")]
    [TestCase("-hc-join here:", "the port")]
    [TestCase("-hc-window 1280", "WIDTHxHEIGHT")]
    [TestCase("-hc-fail badly", "'error', 'stop' or 'quit'")]
    [TestCase("-hc-window 1280x720x3", "WIDTHxHEIGHT")]
    [TestCase("-hc-window 319x720", "the width")]
    [TestCase("-hc-window 1280x239", "the height")]
    [TestCase("-hc-window 16385x720", "the width")]
    [TestCase("-hc-picture-after 3601", "-hc-picture-after")]
    [TestCase("-hc-picture", "needs a value")]
    [TestCase("-hc-seats vesper", "unknown option -hc-seats")]
    [TestCase("-hc-other", "needs a value")]
    [TestCase("-hc-lobby :9", "-hc-lobby needs a host")]
    [TestCase("-hc-lobby here -hc-code BCDFA", "five letters")]
    [TestCase("-hc-code new -hc-join here", "-hc-code goes with neither")]
    [TestCase("-hc-code new -hc-film a.hcr", "-hc-code goes with neither")]
    [TestCase("-hc-seat vesper", "-hc-seat needs -hc-join")]
    [TestCase("-hc-seat vesper -hc-code new", "-hc-seat needs -hc-join")]
    [TestCase("-hc-film a.hcr -hc-lobby here", "nothing else")]
    [TestCase("-hc-film a.hcr -hc-measure b", "nothing else")]
    [TestCase("-hc-film a.hcr -hc-choose nell", "nothing else")]
    public void A_slip_is_said_and_not_guessed_at(string line, string says) =>
        Assert.That(Assert.Throws<ArgumentException>(() => Parse(line))!.Message, Does.Contain(says));

    [Test]
    public void The_smallest_and_largest_values_are_good()
    {
        LaunchOptions o = Parse("-hc-window 320x240 -hc-join h:1 -hc-picture-after 0");
        Assert.That((o.Width, o.Height, o.Port, o.PictureAfter), Is.EqualTo((320, 240, 1, 0)));
        o = Parse("-hc-window 16384x16384 -hc-join h:65535 -hc-picture-after 3600");
        Assert.That((o.Width, o.Height, o.Port, o.PictureAfter), Is.EqualTo((16384, 16384, 65535, 3600)));
    }

    [Test]
    public void It_starts_with_the_page_of_private_matches_or_straight_in_one()
    {
        LaunchOptions o = Parse("-hc-lobby match.example:9000");
        Assert.That((o.Lobby, o.Host, o.Port, o.Room), Is.EqualTo((true, "match.example", 9000, (uint?)null)));
        Assert.That((Parse("-hc-code New -hc-lobby here").Room, Parse("-hc-code New -hc-lobby here").Learns), Is.EqualTo((0u, false)));
        Assert.That((Parse("-hc-code Learn -hc-lobby here").Room, Parse("-hc-code Learn -hc-lobby here").Learns), Is.EqualTo((0u, true)));
        Assert.That(Parse("-hc-lobby here -hc-code bcdfg").Room, Is.EqualTo(RoomCode.TryParse("BCDFG", out uint room) ? room : 0));
        Assert.That((Parse("-hc-join here").Lobby, Parse("").Room), Is.EqualTo((false, (uint?)null)));
    }

    [Test]
    public void A_recorded_match_is_looked_at_from_a_seat()
    {
        LaunchOptions o = LaunchOptions.Parse(new[] { "-hc-film", "C:/A b/c.hcr", "-hc-seat", "2-3" });
        Assert.That((o.Film, o.Team, o.Pick, Parse("").Film), Is.EqualTo(("C:/A b/c.hcr", TeamId.Team2, 2, (string?)null)));
    }

    [Test]
    public void It_can_be_told_whom_to_choose_on_the_page()
    {
        Assert.That(LaunchOptions.Parse(new[] { "-hc-choose", "Nell" }).Choose, Is.EqualTo("claimant.nell"));
        Assert.That(LaunchOptions.Parse(System.Array.Empty<string>()).Choose, Is.Null);
        Assert.That((LaunchOptions.Parse(new[] { "-hc-measure", "Costs.txt" }).Measure, LaunchOptions.Parse(System.Array.Empty<string>()).Measure), Is.EqualTo(("Costs.txt", (string?)null)));
    }
}
