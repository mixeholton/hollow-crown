using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The page at the end of a match (M10): the server's word, and what the player reads.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ReportHudTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private readonly Loopback _loop = new Loopback();
    private readonly MatchServer _server;
    private double _now;

    public ReportHudTests()
    {
        _server = new MatchServer(Content, MatchConfig.Standard(3, 3), _loop, new ServerOptions { Bots = null });
        _loop.Server = _server;
    }

    private ClientLink Join(TeamId team, int pick) => new ClientLink(Content, _loop.Join(team, pick));

    private void Run(double seconds, params ClientLink[] links)
    {
        for (int t = 0; t < (int)Math.Round(seconds * 30); t++)
        {
            _server.Tick();
            _loop.Pump();
            _now += 1.0 / 30;
            foreach (ClientLink link in links) link.Frame(_now);
        }
    }

    private void End(MatchResult result) =>
        typeof(World).GetMethod("End", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!.Invoke(_server.World, new object[] { result });

    [Test]
    public void It_comes_to_both_sides_a_moment_after_the_end_and_stays()
    {
        ClientLink one = Join(TeamId.Team1, 1), two = Join(TeamId.Team2, 0);
        Run(1, one, two);
        Unit me = _server.Session.Team1[1], foe = _server.Session.Team2[0];
        _server.World.Combat.Deal(me, foe, DamageType.True, 1e6f);
        Run(1, one, two);
        Assert.That((one.Session.Report, one.Report.Shown, one.Report.Count), Is.EqualTo(((MatchReport?)null, false, 0)), "nobody is told before");
        Fell(TeamId.Team2);
        _loop.Pump();
        one.Frame(_now);
        two.Frame(_now);
        Assert.That((one.Session.Report != null, two.Session.Report != null, one.Session.Stats.Refused), Is.EqualTo((true, true, 0)));
        Run(ReportHud.After - 0.2, one, two);
        Assert.That((one.Report.Shown, ClientNotice.Of(one, _now).Title), Is.EqualTo((false, "Victory")), "one sees the Throne fall");
        _loop.Leave(one.Session);
        Run(0.4, one, two);
        Assert.That((one.Report.Shown, two.Report.Shown, ClientNotice.Of(one, _now).IsNone), Is.EqualTo((true, true, true)), "also when the server is gone");
        Assert.That((one.Report.Title, two.Report.Title), Is.EqualTo(("Victory", "Defeat")));
        string third = HudText.ShortName(Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i]).Single(c => c.Id == _server.Session.Team1[2].Archetype).Name);
        string clock = HudText.Clock(one.Session.Report!.Tick / 30.0);
        Assert.That((one.Report.Detail, two.Report.Detail), Is.EqualTo(($"The enemy's Throne has fallen after {clock}", $"Your Throne has fallen after {clock}")));
        Assert.That(Enumerable.Range(0, 6).Select(i => (one.Report[i].Name, one.Report[i].Side, one.Report[i].Score)).Take(4), Is.EqualTo(new[]
        {
            ("Brakka", BarSide.Ally, "0 / 0 / 0"), ("Lady Vesper", BarSide.Own, "1 / 0 / 0"), (third, BarSide.Ally, "0 / 0 / 0"), ("Sir Grael", BarSide.Enemy, "0 / 1 / 0"),
        }));
        Assert.That((two.Report[0].Name, two.Report[0].Side, two.Report[4].Name, two.Report[4].Side), Is.EqualTo(("Sir Grael", BarSide.Own, "Lady Vesper", BarSide.Enemy)), "the own side first");
        Run(60, one);
        Assert.That(one.Report.Shown, Is.True);
    }

    /// <summary>The Orchard Bulwarks of a side from the outermost in, then its Throne.</summary>
    private void Fell(TeamId side)
    {
        for (int tier = 1; tier <= 5; tier++) // 4: the Throne's guards
        {
            foreach (Unit u in _server.World.Units)
                if (u.Team == side && (tier == 5 ? u.Brain.Kind == BrainKind.Throne
                        : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                    _server.World.Combat.Deal(null, u, DamageType.True, 1e7f);
            _server.Tick();
        }
    }

    private ReportHud Told(MatchReport report, TeamId team, UnitId me, double now = 100)
    {
        var hud = new ReportHud(Content, _server.Wire);
        hud.Update(report, me, team, 0);
        hud.Update(report, me, team, now);
        return hud;
    }

    private MatchReport Captured(MatchResult result)
    {
        End(result);
        var report = new MatchReport();
        report.Capture(_server.World, _server.Wire);
        return report;
    }

    [Test]
    public void Numbers_are_put_into_words_and_the_best_of_all_are_marked()
    {
        World world = _server.World;
        for (int i = 0; i < 40; i++) _server.Tick();
        MatchSession s = _server.Session;
        s.Team2[1].Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 90_000f);
        s.Team2[1].RestoreFullHealth();
        world.Combat.Deal(s.Team1[0], s.Team2[1], DamageType.True, 12_345f);
        world.Combat.Deal(s.Team2[0], s.Team1[2], DamageType.True, 40f);
        world.Combat.Heal(s.Team1[0], s.Team1[2], 7f);
        global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(s.Team1[0], 4000f);
        world.Combat.Heal(s.Team2[2], s.Team2[1], 7f);
        world.Combat.Deal(s.Team1[0], s.Team2[2], DamageType.True, 1e6f);
        world.Combat.Deal(s.Team1[1], s.Team2[0], DamageType.True, 1e6f);
        _server.Tick();
        ReportHud hud = Told(Captured(MatchResult.Draw), TeamId.Team1, s.Team1[0].Id);
        Assert.That((hud.Title, hud.Count, hud.OwnCount), Is.EqualTo(("Draw", 6, 3)));
        ReportRow me = hud[0], vesper = hud[2], quill = hud[4];
        Assert.That((quill[ReportColumn.Taken], me[ReportColumn.Healed], vesper[ReportColumn.Taken], me[ReportColumn.Buildings], me[ReportColumn.LastHits]), Is.EqualTo(("12,345", "7", "40", "0", "0")));
        Assert.That((me.Level, me[ReportColumn.Damage].Length, s.Team1[0].Stats.Level > 3), Is.EqualTo((s.Team1[0].Stats.Level.ToString(), 6, true)));
        Assert.That(Best(hud, ReportColumn.Damage), Is.EqualTo(new[] { 0 }));
        Assert.That(Best(hud, ReportColumn.Taken), Is.EqualTo(new[] { 4 }));
        Assert.That(Best(hud, ReportColumn.Healed), Is.EqualTo(new[] { 0, 5 }), "both");
        Assert.That(Best(hud, ReportColumn.Buildings), Is.Empty, "nothing is no feat");
        Assert.That(Best(hud, ReportColumn.Gold), Is.EqualTo(new[] { 0, 1 }));
        int gold = Enumerable.Range(0, 3).Sum(i => world.Tally[i].Gold), start = Content.Economy.StartingGold;
        Assert.That((hud.Own, hud.Enemy), Is.EqualTo((FormattableString.Invariant($"Your team: 2 kills, {gold:N0} gold"), FormattableString.Invariant($"Enemies: 0 kills, {3 * start:N0} gold"))));
        Assert.That((hud[3].Side, hud[3].Name), Is.EqualTo((BarSide.Enemy, "Sir Grael")));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = hud[6]);
        Assert.That(Enum.GetValues<ReportColumn>().Select(ReportHud.Heading), Is.Unique.And.All.Not.Empty);
        Assert.That(Enum.GetValues<ReportColumn>().Length, Is.EqualTo(ReportRow.Columns));
    }

    private static int[] Best(ReportHud hud, ReportColumn column) => Enumerable.Range(0, hud.Count).Where(i => hud[i].IsBest(column)).ToArray();

    [Test]
    public void One_kill_is_a_kill_and_what_is_carried_has_its_own_id()
    {
        MatchSession s = _server.Session;
        for (int i = 0; i < 5; i++) _server.Tick();
        _server.World.Combat.Deal(s.Team2[0], s.Team1[0], DamageType.True, 1e6f);
        s.Team2[1].Regalia.GetType().GetMethod("Put", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!.Invoke(s.Team2[1].Regalia, new object[] { 1, Content.Regalia[7], new global::HollowCrown.Sim.Stats.ModifierSource(77), 1L });
        _server.Tick();
        ReportHud hud = Told(Captured(MatchResult.Team1Won), TeamId.Team2, s.Team2[1].Id);
        Assert.That((hud.Own.StartsWith("Your team: 1 kill, "), hud.Title), Is.EqualTo((true, "Defeat")));
        Assert.That(Enumerable.Range(0, Inventory.Slots).Select(p => hud[1].Regalia(p)), Is.EqualTo(new[] { "", Content.Regalia[7].Id, "", "", "", "" }.Take(Inventory.Slots)));
        Assert.That((hud[1].Side, hud[0].Regalia(1)), Is.EqualTo((BarSide.Own, "")));
    }

    [Test]
    public void It_is_put_into_words_once()
    {
        for (int i = 0; i < 5; i++) _server.Tick();
        MatchReport report = Captured(MatchResult.Team1Won);
        var hud = new ReportHud(Content, _server.Wire);
        hud.Update(null, UnitId.None, TeamId.Team1, 0);
        Assert.That((hud.Shown, hud.Count), Is.EqualTo((false, 0)));
        hud.Update(report, UnitId.None, TeamId.Team1, 50);
        hud.Update(report, UnitId.None, TeamId.Team1, 50 + ReportHud.After - 0.01);
        Assert.That(hud.Shown, Is.False);
        hud.Update(report, UnitId.None, TeamId.Team1, 50 + ReportHud.After);
        Assert.That(hud.Shown, Is.True);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) hud.Update(report, UnitId.None, TeamId.Team1, 60 + i);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void The_report_alone_says_that_it_is_over()
    {
        ClientLink one = Join(TeamId.Team2, 0);
        Run(1, one);
        Assert.That((one.Session.IsOver, one.Session.Result), Is.EqualTo((false, MatchResult.Ongoing)));
        var w = new BitWriter(new byte[2048]);
        MatchReport report = Captured(MatchResult.Team1Won);
        Assert.That(report.Write(w), Is.True);
        one.Session.OnReceived(w.Buffer, w.ByteCount);
        Assert.That((one.Session.IsOver, one.Session.Result, one.Session.Latest!.Result), Is.EqualTo((true, MatchResult.Team1Won, MatchResult.Ongoing)));
        Assert.That(ClientNotice.Of(one, _now).Title, Is.EqualTo("Defeat"));
    }

    [Test]
    public void A_report_that_is_none_is_counted_and_not_taken()
    {
        ClientLink one = Join(TeamId.Team1, 0);
        Run(1, one);
        one.Session.OnReceived(new byte[] { (byte)MessageType.MatchReport, 1, 2, 3 }, 4);
        Assert.That((one.Session.Report, one.Session.Stats.Refused), Is.EqualTo(((MatchReport?)null, 1)));
    }
}
