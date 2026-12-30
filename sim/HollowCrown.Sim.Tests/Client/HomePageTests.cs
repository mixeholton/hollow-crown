using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The page the game starts with where private matches are played (M9), and what it leads to on a real lobby.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class HomePageTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "hc-home-" + Guid.NewGuid().ToString("N"));
    private readonly Loopback _loop = new Loopback();
    private readonly Lobby _lobby;

    public HomePageTests() => _loop.First = _lobby = new Lobby(Content, _loop, new LobbyOptions
    {
        TeamSize = 3, EmptySeconds = 1, LingerSeconds = 0.1, Match = _ => new ServerOptions { Bots = null, RecordReplay = false },
    });

    [TearDown]
    public void Clean()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private SeatMemory Memory(string host = "here", int port = 7770) => SeatMemory.OfLobby(_folder, host, port);
    private HomePage Page() => new HomePage(Memory());

    private static HomePage Typed(HomePage page, string letters)
    {
        foreach (char c in letters) page.Type(c);
        return page;
    }

    /// <summary>What the game does with a wish: a session, and the memory that follows it.</summary>
    private (ClientSession Session, SeatMemory Memory) Go(MatchWish wish)
    {
        SeatMemory memory = Memory();
        ClientSession session = _loop.Join(TeamId.Team1, 0, Wire, wish.Token);
        (session.Room, session.Bots, session.Practice) = (wish.Room, wish.Bots, wish.Practice);
        memory.Keep(session);
        _loop.Pump();
        memory.Keep(session);
        return (session, memory);
    }

    private void Begin(ClientSession session, string name)
    {
        session.Choose(Wire.ArchetypeIndex("claimant." + name), true);
        var clock = Stopwatch.StartNew();
        while (session.State != ClientState.Joined && clock.Elapsed.TotalSeconds < 20)
        {
            _lobby.Tick();
            _loop.Pump();
            Thread.Sleep(1);
        }
        Assert.That(session.State, Is.EqualTo(ClientState.Joined));
    }

    [Test]
    public void Without_a_server_for_friends_no_code_is_taken_and_the_rest_goes_on()
    {
        var page = new HomePage(Memory(), friends: false);
        Typed(page, "wxkpt");
        page.Paste("WXKPT");
        Assert.That((page.HasFriends, page.Code, page.MayJoin, page.Join()), Is.EqualTo((false, "", false, (MatchWish?)null)));
        Assert.That((page.Open()!.Value.Room, page.Waits, Page().HasFriends), Is.EqualTo((0u, true, true)));
    }

    [Test]
    public void A_code_is_typed_letter_by_letter_and_only_a_whole_one_joins()
    {
        HomePage page = Page();
        Assert.That((page.Code, page.Bots, page.Left, page.MayJoin, page.MayReturn, page.Message), Is.EqualTo(("", BotTier.Medium, "", false, false, "")));
        Assert.That((page.Join(), page.Return()), Is.EqualTo(((MatchWish?)null, (MatchWish?)null)));
        int seen = page.Version;
        Typed(page, "aey1 -");
        page.Erase();
        Assert.That((page.Code, page.Version), Is.EqualTo(("", seen)), "no code has these letters");
        Typed(page, "bCdf");
        Assert.That((page.Code, page.MayJoin, page.Join(), page.Version > seen), Is.EqualTo(("BCDF", false, (MatchWish?)null, true)));
        Typed(page, "gh");
        Assert.That((page.Code, page.MayJoin), Is.EqualTo(("BCDFG", true)), "five and no more");
        page.Erase();
        Assert.That((page.Code, page.MayJoin), Is.EqualTo(("BCDF", false)));
        page.Paste("hello there");
        page.Paste(null);
        Assert.That(page.Code, Is.EqualTo("BCDF"));
        page.Paste(" xzb-cd\r\n");
        Assert.That(page.Code, Is.EqualTo("XZBCD"));
        MatchWish wish = page.Join()!.Value;
        Assert.That((RoomCode.ToText(wish.Room), wish.Token), Is.EqualTo(("XZBCD", 0UL)));
    }

    /// <summary>Letters are the code's until the name is asked for, and then the name's until it is said.</summary>
    [Test]
    public void The_name_is_typed_where_the_code_was_and_the_code_stays()
    {
        HomePage page = Typed(Page(), "bc");
        Assert.That((page.Name, page.IsNaming), Is.EqualTo(("", false)));
        int seen = page.Version;
        page.Named();
        Assert.That(page.Version, Is.EqualTo(seen), "nothing to end");
        page.Rename();
        page.Rename();
        Assert.That((page.IsNaming, page.Version), Is.EqualTo((true, seen + 1)));
        Typed(page, " Sø<r>en \b\r");
        Assert.That((page.Name, page.Code), Is.EqualTo((" Søren ", "BC")));
        page.Erase();
        page.Erase();
        Typed(page, "\u0416x");
        page.Named();
        Assert.That((page.Name, page.IsNaming, page.Code), Is.EqualTo(("Sørex", false, "BC")));
        page.Erase();
        Assert.That((page.Name, page.Code), Is.EqualTo(("Sørex", "B")));
        page.Rename();
        page.Paste("  \u0416 ");
        Assert.That(page.Name, Is.EqualTo("Sørex"), "nothing in it");
        page.Paste(" Bodil Marie Kirstine ");
        Assert.That(page.Name, Is.EqualTo("Bodil Marie Kirs"));
        Typed(page, "t");
        for (int i = 0; i < 15; i++) page.Erase();
        Assert.That(page.Name, Is.EqualTo("B"), "never more than sixteen");
        page.Erase();
        page.Erase();
        Assert.That((page.Name, page.Code), Is.EqualTo(("", "B")));
        Typed(page, "Ann ");
        page.Open();
        Assert.That((page.Name, page.IsNaming), Is.EqualTo(("Ann", false)), "going into a match says it");
        page.Rename();
        Assert.That(page.IsNaming, Is.False, "not while the server is asked");
        Assert.That(new HomePage(Memory(), name: " <Cy> ").Name, Is.EqualTo("Cy"));
    }

    [Test]
    public void While_the_server_is_asked_nothing_else_can_be()
    {
        HomePage page = Typed(Page(), "BCDFG");
        int drawn = page.Version;
        page.Ask(BotTier.Medium);
        Assert.That(page.Version, Is.EqualTo(drawn), "those already");
        page.Ask(BotTier.Hard);
        Assert.That(page.Version, Is.EqualTo(drawn + 1), "to be drawn");
        MatchWish wish = page.Open()!.Value;
        Assert.That((wish.Room, wish.Token, wish.Bots), Is.EqualTo((0u, 0UL, BotTier.Hard)));
        Assert.That((page.Waits, page.Message, page.MayJoin), Is.EqualTo((true, "Opening a match", false)));
        page.Type('H');
        page.Erase();
        page.Paste("HHHHH");
        page.Ask(BotTier.Easy);
        Assert.That((page.Code, page.Bots, page.Open(), page.Join()), Is.EqualTo(("BCDFG", BotTier.Hard, (MatchWish?)null, (MatchWish?)null)));
        int seen = page.Version;
        page.Tell("Opening a match");
        Assert.That(page.Version, Is.EqualTo(seen));
        page.Tell("No answer");
        Assert.That((page.Message, page.Version), Is.EqualTo(("No answer", seen + 1)));
        page.Back(Memory(), "Full");
        Assert.That((page.Waits, page.Message, page.Code, page.MayJoin), Is.EqualTo((false, "Full", "BCDFG", true)));
        page.Erase();
        Assert.That(page.Message, Is.Empty, "read, and answered");
    }

    [Test]
    public void The_tutorial_is_a_match_for_practice_with_lessons()
    {
        HomePage page = Page();
        MatchWish wish = page.Learn()!.Value;
        Assert.That((wish.Practice, wish.Lessons, wish.Room, page.Message, page.Learn()), Is.EqualTo((true, true, 0u, "Opening the tutorial", (MatchWish?)null)));
        Assert.That(Page().Practise()!.Value.Lessons, Is.False);
    }

    [Test]
    public void One_opens_a_match_to_practise_in()
    {
        HomePage page = Page();
        MatchWish wish = page.Practise()!.Value;
        Assert.That((wish.Practice, wish.Room, wish.Token, page.Waits, page.Message, page.Practise()), Is.EqualTo((true, 0u, 0UL, true, "Opening a practice match", (MatchWish?)null)));
        Assert.That((Page().Open()!.Value.Practice, Typed(Page(), "BCDFG").Join()!.Value.Practice), Is.EqualTo((false, false)));
        var (mine, _) = Go(wish);
        Assert.That(_lobby.Find(mine.Room)!.IsPractice, Is.True);
    }

    [Test]
    public void One_opens_and_a_friend_joins_by_the_code()
    {
        var (mine, _) = Go(Page().Open()!.Value);
        Assert.That((mine.State, mine.Room != 0), Is.EqualTo((ClientState.Choosing, true)));
        var (friend, _) = Go(Typed(Page(), RoomCode.ToText(mine.Room)).Join()!.Value);
        Assert.That((friend.State, friend.Room, friend.Team, friend.Pick), Is.EqualTo((ClientState.Choosing, mine.Room, TeamId.Team1, 1)));
    }

    [Test]
    public void The_game_closed_in_a_match_comes_back_to_it_also_by_typing_its_code()
    {
        var (mine, memory) = Go(Page().Open()!.Value);
        Assert.That(File.Exists(memory.File), Is.False, "nothing to come back to while one chooses");
        Begin(mine, "nell");
        memory.Keep(mine);
        string code = RoomCode.ToText(mine.Room);
        _loop.Leave(mine);
        Assert.That((Memory().Token, Memory().Room, Memory("there").Token, Memory(port: 7771).Token), Is.EqualTo((mine.Token, mine.Room, 0UL, 0UL)));

        HomePage page = Page();
        Assert.That((page.Left, page.MayReturn), Is.EqualTo((code, true)));
        MatchWish typed = Typed(Page(), code).Join()!.Value, back = page.Return()!.Value;
        Assert.That((typed.Room, typed.Token), Is.EqualTo((mine.Room, mine.Token)), "its own seat, not another");
        Assert.That((page.Message, page.MayReturn), Is.EqualTo(("Coming back to " + code, false)));
        var (again, _) = Go(back);
        Assert.That((again.State, again.Claimant, again.Token), Is.EqualTo((ClientState.Joined, mine.Claimant, mine.Token)));
    }

    [Test]
    public void Another_match_tried_for_leaves_the_seat_remembered_until_one_is_in_it()
    {
        var (mine, memory) = Go(Page().Open()!.Value);
        Begin(mine, "nell");
        memory.Keep(mine);
        _loop.Leave(mine);
        uint nobodys = mine.Room == 1 ? 2u : 1u;
        var (lost, _) = Go(Typed(Page(), RoomCode.ToText(nobodys)).Join()!.Value);
        Assert.That((lost.State, lost.Refusal), Is.EqualTo((ClientState.Refused, RefusalReason.NoSuchRoom)));
        Assert.That(Memory().Token, Is.EqualTo(mine.Token), "mistyped");
        var (other, others) = Go(Page().Open()!.Value);
        Assert.That(Memory().Token, Is.EqualTo(mine.Token), "only choosing");
        Begin(other, "maud");
        others.Keep(other);
        Assert.That((Memory().Token, Memory().Room), Is.EqualTo((other.Token, other.Room)));
    }

    [Test]
    public void A_match_that_is_gone_is_forgotten_when_one_asks_for_it()
    {
        var (mine, memory) = Go(Page().Open()!.Value);
        Begin(mine, "nell");
        memory.Keep(mine);
        _loop.Leave(mine);
        for (int i = 0; i < 40; i++) _lobby.Tick();
        Assert.That(_lobby.Rooms, Is.Empty);
        HomePage page = Page();
        var (late, _) = Go(page.Return()!.Value);
        Assert.That((late.State, late.Refusal), Is.EqualTo((ClientState.Refused, RefusalReason.NoSuchRoom)));
        page.Back(Memory(), "gone");
        Assert.That((page.Left, page.MayReturn, File.Exists(memory.File)), Is.EqualTo(("", false, false)));
    }

    [Test]
    public void A_file_that_makes_no_sense_is_no_match()
    {
        Directory.CreateDirectory(_folder);
        foreach (string text in new[] { "here\n1f", "here\n1f\nBCDF", "here\n1f\nBCDFG\n", "here\n0\nBCDFG", "there\n1f\nBCDFG", "here\nx\nBCDFG" })
        {
            File.WriteAllText(Memory().File, text);
            Assert.That((Memory().Token, Memory().Room), Is.EqualTo((0UL, 0u)), text);
        }
        File.WriteAllText(Memory().File, "here\n1f\nBCDFG");
        Assert.That((Memory().Token, Page().Left), Is.EqualTo((0x1fUL, "BCDFG")));
    }

    /// <summary>One player with two windows: the second comes by the code and must not find the first one's seat.</summary>
    [Test]
    public void Two_copies_of_the_game_remember_apart_and_find_their_own_again()
    {
        SeatFolder one = SeatFolder.Take(_folder), two = SeatFolder.Take(_folder), three = SeatFolder.Take(_folder);
        Assert.That(new[] { one.Folder, two.Folder, three.Folder }, Is.EqualTo(new[] { _folder, Path.Combine(_folder, "copy-02"), Path.Combine(_folder, "copy-03") }));
        File.WriteAllText(SeatMemory.OfLobby(one.Folder, "here", 1).File, "here\n1f\nBCDFG");
        HomePage second = Typed(new HomePage(SeatMemory.OfLobby(two.Folder, "here", 1)), "BCDFG");
        Assert.That((second.Left, second.Join()!.Value.Token), Is.EqualTo(("", 0UL)));
        File.WriteAllText(SeatMemory.OfLobby(two.Folder, "here", 1).File, "here\n2f\nBCDFG");

        two.Dispose();
        two.Dispose();
        using SeatFolder again = SeatFolder.Take(_folder);
        Assert.That((again.Folder, SeatMemory.OfLobby(again.Folder, "here", 1).Token), Is.EqualTo((two.Folder, 0x2fUL)));
        one.Dispose();
        using SeatFolder first = SeatFolder.Take(_folder);
        Assert.That(first.Folder, Is.EqualTo(_folder));
        three.Dispose();
        Assert.Throws<ArgumentException>(() => SeatFolder.Take(""));
    }

    [Test]
    public void More_copies_than_are_told_apart_still_start()
    {
        SeatFolder[] all = Enumerable.Range(0, SeatFolder.Copies + 1).Select(_ => SeatFolder.Take(_folder)).ToArray();
        Assert.That(all.Select(f => f.Folder).Distinct().Count(), Is.EqualTo(SeatFolder.Copies));
        Assert.That(all[SeatFolder.Copies].Folder, Is.EqualTo(Path.Combine(_folder, "copy-10")));
        foreach (SeatFolder f in all) f.Dispose();
    }

    /// <summary>The seat may be on the other side than the one asked for: known only once the server has said so.</summary>
    [Test]
    public void The_match_is_seen_from_the_side_the_seat_is_on()
    {
        var (mine, _) = Go(Page().Open()!.Value);
        var link = new ClientLink(Content, mine);
        ClientMatchView before = link.View;
        mine.Move(TeamId.Team2, 1);
        _loop.Pump();
        Begin(mine, "nell");
        double now = 0;
        for (int i = 0; i < 10; i++)
        {
            _lobby.Tick();
            _loop.Pump();
            link.Frame(now += 1.0 / 30);
        }
        Assert.That((mine.Team, mine.Pick, before.Team, link.View.Team), Is.EqualTo((TeamId.Team2, 1, TeamId.Team1, TeamId.Team2)));
        Assert.That((link.Snapshots > 3, link.View.Tick, link.Hud.IsShown), Is.EqualTo((true, (long)link.LatestTick, true)));
        ClientMatchView view = link.View;
        link.Frame(now + 1);
        Assert.That(link.View, Is.SameAs(view), "once");
    }

    [Test]
    public void The_page_to_choose_on_shows_the_code_and_the_seats_and_moves_to_a_free_one()
    {
        var (mine, _) = Go(Page().Open()!.Value);
        var (friend, _) = Go(new MatchWish(mine.Room, 0, BotTier.Medium));
        var page = new ChoosePage(Content, Wire);
        int maud = Enumerable.Range(0, page.Count).Single(i => page[i].Definition.Id == "claimant.maud");
        friend.Choose(page[maud].Archetype, true);
        _loop.Pump();
        page.Update(mine);
        Chooser[] Who() => Enumerable.Range(0, page.Seats).Select(i => page.Seat(i).Who).ToArray();
        Assert.That((page.Code, page.Seats), Is.EqualTo((RoomCode.ToText(mine.Room), 6)));
        Assert.That(Who(), Is.EqualTo(new[] { Chooser.Own, Chooser.Ally, Chooser.Nobody, Chooser.Nobody, Chooser.Nobody, Chooser.Nobody }));
        Assert.That((page.Seat(1).Entry, page.Seat(1).Ready, page.Seat(0).Entry, page.Seat(0).Ready), Is.EqualTo((maud, true, -1, false)));
        Assert.That((page.Sit(0, mine), page.Sit(1, mine)), Is.EqualTo((false, false)), "taken");
        Assert.Throws<ArgumentOutOfRangeException>(() => page.Sit(6, mine));

        Assert.That(page.Sit(5, mine), Is.True);
        _loop.Pump();
        page.Update(mine);
        Assert.That((mine.Team, mine.Pick), Is.EqualTo((TeamId.Team2, 2)));
        Assert.That(Who(), Is.EqualTo(new[] { Chooser.Nobody, Chooser.Nobody, Chooser.Own, Chooser.Nobody, Chooser.Enemy, Chooser.Nobody }), "the own side first");
        Assert.That(page.Sit(3, mine), Is.True);
        _loop.Pump();
        Assert.That((mine.Team, mine.Pick), Is.EqualTo((TeamId.Team1, 0)));
    }

    [Test]
    public void A_report_is_told_of_until_it_is_looked_at()
    {
        var page = new HomePage(SeatMemory.OfLobby(Path.Combine(Path.GetTempPath(), "none-" + Guid.NewGuid().ToString("N")), "here", 1));
        Assert.That((page.HasReport, page.TakeReport(), page.Message), Is.EqualTo((false, false, "")));
        page.Report();
        Assert.That(page.HasReport, Is.True);
        Assert.That(page.Message, Does.Contain("on your computer").And.Contain("nothing was sent"));
        page.Type('b');
        Assert.That((page.HasReport, page.Message), Is.EqualTo((true, "")), "the button stays when the words make room");
        page.Report();
        page.Open();
        Assert.That((page.TakeReport(), page.HasReport), Is.EqualTo((false, true)), "not while it waits");
        page.Back(SeatMemory.OfLobby("none", "here", 1), "");
        int before = page.Version;
        Assert.That((page.TakeReport(), page.HasReport, page.Message, page.Version != before), Is.EqualTo((true, false, "", true)));
    }

    [Test]
    public void Without_a_private_match_there_is_no_code_and_no_moving()
    {
        var loop = new Loopback();
        loop.First = new ChoosingServer(Content, loop, new ChoosingOptions { WaitForPlayers = 1 });
        ClientSession me = loop.Join(TeamId.Team1, 0, Wire);
        loop.Pump();
        var page = new ChoosePage(Content, Wire);
        page.Update(me);
        Assert.That((page.Code, page.Seats, page.Sit(1, me)), Is.EqualTo(("", 10, false)));
    }
}
