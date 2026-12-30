using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Sidony's likenesses as her player, her friends and her enemies have them on the screen, and as bots see and play them.</summary>
public class PlayerLikenessTests
{
    private const string Sidony = "claimant.sidony";
    private const int SelfPortrait = 0, OtherOne = 2, Gallery = 3;
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly ClaimantKits Kits = new ClaimantKits(Content, Wire);

    /// <summary>One against one on open ground, seen from both sides.</summary>
    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        public readonly UnitScene Mine = new UnitScene(new UnitLooks(Content, Wire)), Theirs = new UnitScene(new UnitLooks(Content, Wire));
        public readonly ClientMatchView Known = new ClientMatchView(Content, Wire, TeamId.Team2);
        public readonly PlayerControls Keys;
        public readonly TeamPerception Server = new TeamPerception(TeamId.Team2, MatchFactory.UnitCapacity);
        private readonly SnapshotInterpolator _mine = new SnapshotInterpolator(), _theirs = new SnapshotInterpolator();
        private readonly SnapshotHistory _toMe = new SnapshotHistory(), _toThem = new SnapshotHistory();
        public readonly Snapshot Seen = new Snapshot(), Told = new Snapshot();

        public Rig(string who = Sidony, string foe = "claimant.grael")
        {
            MatchConfig config = MatchConfig.Standard(1, 5);
            (config.Team1, config.Team2) = (new[] { who }, new[] { foe });
            Session = MatchFactory.Create(Content, config);
            foreach (Unit u in new[] { Me, Foe })
            {
                EconomySystem.GrantExperience(u, Progression.TotalExperienceFor(6));
                for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
                u.RestoreFullHealth();
                u.RestoreFullResource();
            }
            (Me.Position, Foe.Position) = (new Vec2(100f, 64f), new Vec2(104f, 64f));
            Keys = new PlayerControls(Kits, Me.Id, TeamId.Team1);
            Step(3);
        }

        public World World => Session.World;
        public Unit Me => Session.Team1[0];
        public Unit Foe => Session.Team2[0];
        public Unit One => Me.BodyAt(1)!;

        public void Step(int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                Session.Match.Step();
                _toMe.Capture(World, TeamId.Team1, Wire);
                _toThem.Capture(World, TeamId.Team2, Wire);
                Told.Capture(World, TeamId.Team2, Wire);
                Assert.That(Known.Update(Told), Is.True);
                Server.Update(World);
                Assert.That(_mine.Update(_toMe, (uint)World.Tick, World.Tick) && _theirs.Update(_toThem, (uint)World.Tick, World.Tick), Is.True);
                Mine.Update(_mine);
                Theirs.Update(_theirs);
            }
            Seen.Capture(World, TeamId.Team1, Wire);
            Assert.That(Hud.Update(Seen, Me.Id), Is.True);
            Keys.Frame(Mine, true, new Vec2(110f, 64f));
        }

        public void Cast(int slot, Vec2 at)
        {
            World.Commands.Enqueue(Command.Cast(Me.Id, slot, at));
            Step(2);
        }
    }

    [Test]
    public void There_is_one_to_lead_only_while_it_is_there()
    {
        var rig = new Rig();
        rig.Keys.LeadOther();
        Assert.That((rig.Keys.IsSplit, rig.Keys.Led, rig.Keys.Leads(0), rig.Hud.IsThere(1), rig.Hud.Healths), Is.EqualTo((false, 0, false, false, 1)));
        rig.Cast(SelfPortrait, rig.Me.Position);
        rig.Keys.LeadOther();
        Assert.That((rig.Keys.IsSplit, rig.Keys.Led, rig.Keys.Leads(1), rig.Keys.Leads(2), rig.Hud.IsThere(1), rig.Hud.IsThere(2), rig.Hud.Healths), Is.EqualTo((true, 2, true, false, true, false, 1)));
        rig.Keys.Secondary();
        Assert.That(rig.Keys.Command(rig.Keys.CommandCount - 1).Body, Is.EqualTo(2));
        rig.Keys.LeadOther();
        Assert.That(rig.Keys.Led, Is.EqualTo(1), "past the one that is not there");
        rig.Keys.LeadOther();
        rig.World.Combat.Deal(null, rig.One, DamageType.True, 1e6f);
        rig.Step(2);
        Assert.That((rig.Keys.Led, rig.Keys.IsSplit), Is.EqualTo((0, false)), "it was led, and is no more");
        rig.Cast(Gallery, rig.Me.Position);
        rig.Step(12);
        var led = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            rig.Keys.LeadOther();
            led.Add(rig.Keys.Led);
        }
        Assert.That(led, Is.EqualTo(new[] { 2, 3, 1, 2 }));
    }

    [Test]
    public void Without_a_likeness_the_panel_says_there_is_nobody_to_be()
    {
        var rig = new Rig();
        Assert.That((rig.Hud.Ability(OtherOne).State, rig.Hud.Ability(OtherOne).Barred), Is.EqualTo((AbilityState.Blocked, HudBar.Likeness)));
        rig.Cast(SelfPortrait, rig.Me.Position);
        Assert.That((rig.Hud.Ability(OtherOne).State, rig.Hud.Ability(OtherOne).Barred), Is.EqualTo((AbilityState.Ready, HudBar.None)));
    }

    [Test]
    public void Her_player_sees_which_is_which_and_her_enemy_two_of_one_look()
    {
        var rig = new Rig();
        rig.Cast(SelfPortrait, rig.Me.Position);
        Assert.That((rig.Mine[rig.Mine.Find(rig.Me.Id)].Body, rig.Mine[OtherBodies.Find(rig.Mine, rig.Me.Id, 1)].Id), Is.EqualTo((0, rig.One.Id)));
        var hers = Enumerable.Range(0, rig.Theirs.Count).Select(i => rig.Theirs[i]).Where(u => u.Team == TeamId.Team1 && u.Kind == UnitKind.Claimant).ToList();
        Assert.That(hers.Select(u => (u.Archetype, u.Body)), Is.EqualTo(new[] { (Wire.ArchetypeIndex(Sidony), 0), (Wire.ArchetypeIndex(Sidony), 0) }));
    }

    [Test]
    public void It_is_drawn_and_sounds_as_she_does()
    {
        var looks = new UnitLooks(Content, Wire);
        var book = new SoundBook(Content, Wire);
        int her = Wire.ArchetypeIndex(Sidony);
        foreach (string id in new[] { "body.sidony_likeness", "body.sidony_second" })
        {
            int its = Wire.ArchetypeIndex(id);
            Assert.That((looks[its].Id, looks[its].Kind, looks[its].Height, looks[its].Radius), Is.EqualTo((Sidony, UnitKind.Claimant, looks[her].Height, looks[her].Radius)));
            Assert.That((book.OfAttack(its), book.OfWindup(its)), Is.EqualTo((book.OfAttack(her), book.OfWindup(her))));
        }
        Assert.That(looks[Wire.ArchetypeIndex("body.fen")].Id, Is.EqualTo("body.fen"));
    }

    /// <summary>Its enemy sees a likeness come apart, and has it on the map no longer; the same for a bot of theirs.</summary>
    [Test]
    public void One_that_came_apart_in_sight_is_forgotten()
    {
        var rig = new Rig();
        rig.Cast(SelfPortrait, rig.Me.Position);
        rig.Step(3);
        UnitId shown = rig.One.Guise;
        Assert.That((Known(rig, shown), Heeds(rig, shown)), Is.EqualTo((true, true)));
        rig.World.Combat.Deal(null, rig.One, DamageType.True, 1e6f);
        rig.Step();
        Assert.That((rig.Told.Fell(shown, (uint)rig.World.Tick - 1), rig.Told.Fell(shown, (uint)rig.World.Tick)), Is.EqualTo((true, false)));
        Assert.That((Known(rig, shown), Heeds(rig, shown)), Is.EqualTo((false, false)));
        Assert.That((Known(rig, rig.Me.Guise), Heeds(rig, rig.Me.Guise)), Is.EqualTo((true, true)));
    }

    /// <summary>It breaks in the tick in which it is lost from sight: nobody saw that, no player and no bot.</summary>
    [Test]
    public void One_that_came_apart_as_it_went_out_of_sight_is_kept_in_mind()
    {
        var rig = new Rig();
        rig.Cast(SelfPortrait, rig.Me.Position);
        rig.Step(3);
        while (rig.World.Tick % global::HollowCrown.Sim.Vision.VisionSystem.UpdateTicks != 0) rig.Step(); // the next tick looks round
        UnitId shown = rig.One.Guise;
        rig.Foe.Position = new Vec2(30f, 64f);
        rig.World.Combat.Deal(null, rig.One, DamageType.True, 1e6f);
        rig.Step();
        Assert.That((rig.Told.Fell(shown, 0), Known(rig, shown), Heeds(rig, shown)), Is.EqualTo((false, true, true)));
    }

    /// <summary>Called again at once, it may go by the same id: the old fall is no fall of the new one, who only walks into the dark.</summary>
    [Test]
    public void One_called_soon_after_another_broke_did_not_fall()
    {
        var rig = new Rig();
        rig.Cast(SelfPortrait, rig.Me.Position);
        rig.Step(3);
        UnitId shown = rig.One.Guise;
        rig.World.Combat.Deal(null, rig.One, DamageType.True, 1e6f);
        rig.Step();
        Assert.That(FellOnScreen(rig, shown), Is.True, "torn in sight");
        do Likenesses.Call(rig.World, rig.Me, 2, 600); while (rig.One.Guise != shown);
        rig.Step(3);
        Assert.That((rig.Theirs.Find(shown) >= 0, Known(rig, shown)), Is.EqualTo((true, true)));
        rig.Foe.Position = new Vec2(30f, 64f);
        for (int t = 0; rig.Theirs.Find(shown) >= 0; t++)
        {
            Assert.That(t, Is.LessThan(6));
            rig.Step();
        }
        Assert.That(rig.Told.Fell(shown, 0), Is.True, "the first is still told of");
        Assert.That((FellOnScreen(rig, shown), Known(rig, shown), Heeds(rig, shown)), Is.EqualTo((false, true, true)));
    }

    private static bool FellOnScreen(Rig rig, UnitId id) => rig.Theirs.GoneFell(Enumerable.Range(0, rig.Theirs.GoneCount).Single(i => rig.Theirs.Gone(i) == id));

    /// <summary>In the dark it goes unheard of; long after, with the other seen again, it is taken for what it was.</summary>
    [Test]
    public void One_lost_in_the_dark_is_kept_in_mind_a_while()
    {
        var rig = new Rig();
        rig.Cast(SelfPortrait, rig.Me.Position);
        rig.Step(3);
        UnitId shown = rig.One.Guise;
        Vec2 near = rig.Foe.Position;
        rig.Foe.Position = new Vec2(30f, 64f);
        rig.Step(6);
        rig.World.Combat.Deal(null, rig.One, DamageType.True, 1e6f);
        rig.Step(6);
        Assert.That(rig.Told.Fell(shown, 0), Is.False, "nobody saw it");
        Assert.That((Known(rig, shown), Heeds(rig, shown), Known(rig, rig.Me.Guise)), Is.EqualTo((true, true, true)));
        rig.Foe.Position = near;
        rig.Step(20);
        Assert.That((Known(rig, shown), Heeds(rig, shown)), Is.EqualTo((true, true)), "it may have walked off");
        rig.Step((int)TeamPerception.LikenessMemoryTicks);
        Assert.That((Known(rig, shown), Heeds(rig, shown), Known(rig, rig.Me.Guise), Heeds(rig, rig.Me.Guise)), Is.EqualTo((false, false, true, true)));
    }

    private static bool Known(Rig rig, UnitId id) => Enumerable.Range(0, rig.Known.Count).Any(i => rig.Known[i].View.Id == id);
    private static bool Heeds(Rig rig, UnitId id) => Enumerable.Range(0, rig.Server.Count).Any(i => rig.Server[i].Id == id);

    [Test]
    public void A_bot_of_theirs_sees_as_many_as_there_are_counts_one_and_is_not_told_which()
    {
        var rig = new Rig();
        rig.Cast(Gallery, rig.Me.Position);
        rig.Step(15);
        var hers = Enumerable.Range(0, rig.Server.Count).Select(i => rig.Server[i]).Where(u => u.Team == TeamId.Team1 && u.Role == UnitRole.Claimant).ToList();
        Assert.That(hers.Select(u => (u.Body, u.Bodies, u.IsPerson, u.IsLikeness)), Is.EqualTo(new[] { (0, 3, true, false), (1, 3, false, false), (2, 3, false, false) }));
        Assert.That(hers.Select(u => u.Id.Index), Is.Ordered);
        foreach (Sighting u in hers) Assert.That(u.Position, Is.EqualTo(new[] { rig.Me, rig.One, rig.Me.BodyAt(2)! }.Single(b => b.Guise == u.Id).Position));
    }

    /// <summary>The bots of her own side know: nobody mends a likeness, and it does not weigh as one of them.</summary>
    [Test]
    public void A_bot_of_hers_knows_which_is_which()
    {
        var rig = new Rig();
        rig.Cast(SelfPortrait, rig.Me.Position);
        var own = new TeamPerception(TeamId.Team1, MatchFactory.UnitCapacity);
        own.Update(rig.World);
        Sighting her = Enumerable.Range(0, own.Count).Select(i => own[i]).Single(u => u.Id == rig.Me.Id), its = Enumerable.Range(0, own.Count).Select(i => own[i]).Single(u => u.Id == rig.One.Id);
        Assert.That((her.IsLikeness, her.Bodies, her.IsPerson, its.IsLikeness, its.Bodies, its.IsPerson), Is.EqualTo((false, 1, true, true, 3, false)));
        var friend = new BotSelf { Id = new UnitId(200, 1), Team = TeamId.Team1, Position = rig.One.Position };
        Assert.That(own[BotSkills.NearestAlliedClaimant(own, friend, 9f)].Id, Is.EqualTo(rig.Me.Id));
        int Neediest() => (int)typeof(BotSkills).GetMethod("NeediestAlly", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, new object[] { own, friend, 9f })!;
        rig.World.Combat.Deal(null, rig.One, DamageType.True, rig.One.Health / rig.One.Frailty / 2f);
        own.Update(rig.World);
        Assert.That(Neediest(), Is.EqualTo(-1), "the likeness is hurt, she is not");
        rig.World.Combat.Deal(null, rig.Me, DamageType.True, rig.Me.Health / 3f);
        own.Update(rig.World);
        Assert.That(own[Neediest()].Id, Is.EqualTo(rig.Me.Id));
    }

    [TestCase(0.5f, 0.9f, true)]
    [TestCase(0.7f, 0.65f, true, TestName = "And one a little worse off will do: it is not the one they are after")]
    [TestCase(0.5f, 0.35f, false, TestName = "Not for one that is much worse off")]
    [TestCase(0.8f, 1f, false, TestName = "Not while she is well")]
    public void Struck_and_hurt_she_is_the_other_one(float her, float its, bool trades)
    {
        var rig = new Rig();
        rig.Cast(SelfPortrait, rig.Me.Position);
        rig.World.Combat.Deal(null, rig.One, DamageType.True, rig.One.Health * (1f - its) / rig.One.Frailty);
        rig.World.Combat.Deal(rig.Foe, rig.Me, DamageType.True, rig.Me.Health * (1f - her));
        UnitId before = rig.Me.Guise;
        foreach (bool client in new[] { false, true })
        {
            var self = new BotSelf();
            rig.Seen.Capture(rig.World, TeamId.Team1, Wire);
            if (client) Assert.That(new ClientSelf(Content, Wire).Fill(self, rig.Seen, rig.Me.Id), Is.True);
            else self.CopyFrom(rig.Me, rig.World.Tick);
            Assert.That((self.HasLikeness, self.OtherCount, Math.Round(self.LikenessShare, 2), Math.Round(self.Health / self.MaxHealth, 2)), Is.EqualTo((true, 0, Math.Round(its, 2), Math.Round(her, 2))), $"client {client}");
        }
        var driver = new BotDriver(rig.World, new IBot[] { new Trades(rig.Me.Id) });
        driver.Think();
        rig.Step();
        Assert.That(rig.Me.Guise != before, Is.EqualTo(trades));
    }

    private sealed class Trades : IBot
    {
        public Trades(UnitId unit) => Unit = unit;
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public void Think(BotContext context) => BotSkills.TryTrade(context, context.Me);
    }

    /// <summary>
    /// A whole piece of a match with a Sidony on either side, played by bots: what each side's client makes of its snapshots is
    /// what the server's bots of that side go by, and she does what she can.
    /// </summary>
    [Test]
    public void Bots_play_her_and_a_client_perceives_her_as_the_server_does()
    {
        var match = new LiveMatch(7, Sidony); // in which one breaks as it goes out of sight
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        var views = teams.Select(t => new ClientMatchView(Content, Wire, t)).ToArray();
        var clients = teams.Select(t => new ClientPerception(Content, Wire, t)).ToArray();
        var servers = teams.Select(t => new TeamPerception(t, MatchFactory.UnitCapacity)).ToArray();
        var sent = new Snapshot();
        Unit[] painters = match.Session.Team1.Concat(match.Session.Team2).Where(u => u.HasLikenesses).ToArray();
        Assert.That(painters, Has.Length.EqualTo(2));
        int called = 0, traded = 0, twice = 0;
        var ready = new long[2, 2];
        while (match.World.Tick < 15_000 && !match.World.IsOver)
        {
            match.Step();
            for (int p = 0; p < 2; p++)
            {
                if (painters[p].Abilities[SelfPortrait].ReadyAtTick > ready[p, 0]) called++;
                if (painters[p].Abilities[OtherOne].ReadyAtTick > ready[p, 1]) traded++;
                (ready[p, 0], ready[p, 1]) = (painters[p].Abilities[SelfPortrait].ReadyAtTick, painters[p].Abilities[OtherOne].ReadyAtTick);
            }
            for (int t = 0; t < 2; t++)
            {
                servers[t].Update(match.World);
                sent.Capture(match.World, teams[t], Wire);
                Assert.That(views[t].Update(sent), Is.True);
                clients[t].Fill(views[t]);
                TeamPerception client = clients[t].Perception, server = servers[t];
                Assert.That(client.Count, Is.EqualTo(server.Count), $"tick {server.Tick}, {teams[t]}");
                for (int i = 0; i < server.Count; i++)
                {
                    Sighting s = server[i], c = client[i];
                    if ((c.Id, c.Visible, c.SeenAtTick, c.Body, c.Bodies, c.IsLikeness) != (s.Id, s.Visible, s.SeenAtTick, s.Body, s.Bodies, s.IsLikeness))
                        Assert.Fail($"tick {server.Tick}, {teams[t]}: {s.Id} {s.Visible} {s.SeenAtTick} body {s.Body} of {s.Bodies} {s.IsLikeness}, and to the client {c.Id} {c.Visible} {c.SeenAtTick} body {c.Body} of {c.Bodies} {c.IsLikeness}");
                    if (s.Team != teams[t] && s.Bodies > 1) twice++;
                }
            }
        }
        TestContext.Progress.WriteLine($"called {called}, traded {traded}, seen in several {twice}");
        Assert.That((called > 5, traded > 0, twice > 100), Is.EqualTo((true, true, true)), $"called {called}, traded {traded}, seen in several {twice}");
    }
}
