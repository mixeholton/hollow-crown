using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

public class ChoosePageTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private sealed class Rig
    {
        public readonly Loopback Loop = new Loopback();
        public readonly ChoosingServer Server;
        public readonly ClientSession Me;
        public readonly ChoosePage Page = new ChoosePage(Content, Wire);

        public Rig(int wait = 1, int seconds = 0)
        {
            Loop.First = Server = new ChoosingServer(Content, Loop, new ChoosingOptions { WaitForPlayers = wait, Seconds = seconds });
            Me = Loop.Join(TeamId.Team1, 0, Wire);
            Settle();
        }

        public void Settle()
        {
            Loop.Pump();
            Page.Update(Me);
        }

        public int At(string name)
        {
            for (int i = 0; i < Page.Count; i++) if (Page[i].Definition.Id == "claimant." + name) return i;
            throw new ArgumentException(name);
        }

        public ClientSession Other(TeamId team, int pick, string name, bool ready)
        {
            ClientSession other = Loop.Join(team, pick, Wire);
            Loop.Pump();
            other.Choose(Wire.ArchetypeIndex("claimant." + name), ready);
            Settle();
            return other;
        }
    }

    [Test]
    public void Everybody_stands_there_once_by_role_and_name()
    {
        var page = new ChoosePage(Content, Wire);
        Assert.That((page.Count, page.List.Count), Is.EqualTo((Content.Claimants.Count, Content.Claimants.Count)));
        int seen = 0;
        foreach (ClaimantRole role in Enum.GetValues<ClaimantRole>())
        {
            ChooseGroup group = page.List.Groups[(int)role];
            Assert.That((group.Head, group.Words, group.Start, group.Count), Is.EqualTo((HudText.Role(role), HudText.Duty(role), seen, Enumerable.Range(0, Content.Claimants.Count).Count(i => Content.Claimants[i].Role == role))));
            for (int i = 0; i < group.Count; i++, seen++)
            {
                Assert.That(page.List[seen], Is.EqualTo(seen), "the page counts them as it first shows them");
                Assert.That(page[seen].Definition.Role, Is.EqualTo(role));
                Assert.That(Wire.Archetype(page[seen].Archetype), Is.EqualTo(page[seen].Definition.Id));
                if (i > 0) Assert.That(page[seen].Name, Is.GreaterThan(page[seen - 1].Name).Using<string>(string.CompareOrdinal));
            }
        }
        ChooseEntry nell = Enumerable.Range(0, page.Count).Select(i => page[i]).Single(e => e.Definition.Id == "claimant.nell");
        Assert.That((nell.Name, nell.Title, nell.Strengths, nell.About), Is.EqualTo(("Nell", "the Poacher", "Assassin, Trapper", "Human. Small. Takes some practice.")));
    }

    [Test]
    public void Looking_leans_to_them_and_the_button_is_the_last_word()
    {
        var r = new Rig();
        Assert.That((r.Page.Chosen, r.Page.Ready, r.Page.Note), Is.EqualTo((-1, false, "")));
        r.Page.Look(r.At("nell"), r.Me);
        Assert.That(r.Page.Button, Is.EqualTo("Play as Nell"));
        r.Settle();
        Assert.That((r.Page.Chosen, r.Page.By(r.At("nell")), r.Server.IsDone), Is.EqualTo((r.At("nell"), Chooser.Own, false)));
        Assert.That(r.Page.Press(r.Me), Is.True);
        r.Settle();
        Assert.That(r.Server.IsDone, Is.True);
    }

    [Test]
    public void The_first_looked_at_can_be_played_without_looking_at_another()
    {
        var r = new Rig();
        Assert.That(r.Page.Press(r.Me), Is.True);
        r.Settle();
        Assert.That((r.Server.IsDone, r.Page.Chosen), Is.EqualTo((true, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => r.Page.Look(r.Page.Count, r.Me));
    }

    [Test]
    public void Who_is_taken_can_be_looked_at_and_not_played()
    {
        var r = new Rig(wait: 3);
        r.Other(TeamId.Team1, 1, "nell", ready: false);
        r.Other(TeamId.Team2, 0, "vesper", ready: true);
        Assert.That((r.Page.By(r.At("nell")), r.Page.By(r.At("vesper")), r.Page.By(r.At("rook"))), Is.EqualTo((Chooser.Ally, Chooser.Enemy, Chooser.Nobody)));
        r.Page.Look(r.At("rook"), r.Me);
        r.Settle();
        r.Page.Look(r.At("nell"), r.Me);
        r.Settle();
        Assert.That((r.Page.Looked, r.Page.Chosen, r.Page.MayPress, r.Page.Button), Is.EqualTo((r.At("nell"), r.At("rook"), false, "A friend has chosen Nell")));
        Assert.That(r.Page.Press(r.Me), Is.False);
        r.Page.Look(r.At("vesper"), r.Me);
        Assert.That(r.Page.Button, Is.EqualTo("The enemy has chosen Lady Vesper"));
        r.Page.Look(r.At("rook"), r.Me);
        Assert.That((r.Page.MayPress, r.Page.Button), Is.EqualTo((true, "Play as Rook")), "back to one's own");
    }

    [Test]
    public void The_last_word_can_be_taken_back_while_others_choose()
    {
        var r = new Rig(wait: 2);
        r.Page.Look(r.At("rook"), r.Me);
        r.Settle();
        r.Page.Press(r.Me);
        r.Settle();
        Assert.That((r.Page.Ready, r.Page.Button, r.Page.Note), Is.EqualTo((true, "Choose again", "Waiting for the others to come in")));
        r.Page.Look(r.At("nell"), r.Me);
        r.Page.Surprise(5, r.Me);
        Assert.That(r.Page.Looked, Is.EqualTo(r.At("rook")), "nothing moves while it stands");
        r.Other(TeamId.Team1, 1, "nell", ready: false);
        Assert.That(r.Page.Note, Is.EqualTo("One other is still choosing"));
        r.Page.Press(r.Me);
        r.Settle();
        Assert.That((r.Page.Ready, r.Page.Chosen, r.Server.IsDone), Is.EqualTo((false, r.At("rook"), false)));
    }

    [Test]
    public void The_note_counts_those_who_choose_and_the_seconds()
    {
        var r = new Rig(wait: 3, seconds: 30);
        r.Other(TeamId.Team1, 1, "nell", ready: false);
        r.Other(TeamId.Team1, 2, "vesper", ready: false);
        r.Server.Step(5);
        r.Settle();
        Assert.That(r.Page.Note, Is.EqualTo("2 others are still choosing, 25 seconds left"));
        r.Server.Step(24);
        r.Settle();
        Assert.That(r.Page.Note, Is.EqualTo("2 others are still choosing, 1 second left"));
    }

    /// <summary>"Ilse was a beast and I destroyed them": they were easy ones, and nothing had said so.</summary>
    [Test]
    public void The_page_says_how_strong_the_bots_are_while_a_seat_is_left_for_one()
    {
        Assert.That(new Rig().Page.Bots, Is.Empty, "nobody has said");
        string Told(BotTier? tier, int held)
        {
            var loop = new Loopback();
            var server = new ChoosingServer(Content, loop, new ChoosingOptions { TeamSize = 1, WaitForPlayers = 2, Seed = 9, Bots = tier });
            loop.First = server;
            ClientSession me = loop.Join(TeamId.Team1, 0, Wire);
            if (held > 1) loop.Join(TeamId.Team2, 0, Wire);
            for (int i = 0; i < 5; i++) loop.Pump();
            var page = new ChoosePage(Content, Wire);
            page.Update(me);
            return page.Bots;
        }
        Assert.That((Told(BotTier.Hard, 1), Told(BotTier.Easy, 1), Told(null, 1), Told(BotTier.Hard, 2)), Is.EqualTo(("Hard bots take the other seat.", "Easy bots take the other seat.", "", "")));
    }

    [Test]
    public void A_surprise_is_somebody_free_and_each_of_them_can_be_it()
    {
        var r = new Rig(wait: 2);
        r.Other(TeamId.Team2, 1, "nell", ready: true);
        var seen = new HashSet<int>();
        var random = new global::HollowCrown.Sim.Core.Pcg32(5, 1);
        for (int n = 0; n < 1000; n++)
        {
            r.Page.Surprise(random.NextUInt(), r.Me);
            r.Settle();
            seen.Add(r.Page.Looked);
        }
        Assert.That(seen, Has.Count.EqualTo(Content.Claimants.Count - 1));
        Assert.That(seen, Has.None.EqualTo(r.At("nell")));
    }

    [Test]
    public void A_surprise_is_one_of_those_shown_and_enter_looks_at_the_first()
    {
        var r = new Rig(wait: 2);
        r.Other(TeamId.Team2, 1, "mabel", ready: true);
        foreach (char c in "easy healer") r.Page.List.Type(c);
        var seen = new HashSet<string>();
        for (uint n = 0; n < 100; n++)
        {
            r.Page.Surprise(n * 2654435761u >> 8, r.Me);
            r.Settle();
            seen.Add(r.Page[r.Page.Looked].Name);
        }
        Assert.That(seen, Is.EquivalentTo(new[] { "Agnes", "Beatrice", "Sorrel" }), "all but Mabel, who is taken");
        r.Page.LookFirst(r.Me);
        Assert.That(r.Page.Looked, Is.EqualTo(r.At("agnes")));
        foreach (char c in " giant") r.Page.List.Type(c);
        r.Page.LookFirst(r.Me);
        r.Page.Surprise(1, r.Me);
        Assert.That((r.Page.List.Count, r.Page.Looked), Is.EqualTo((0, r.At("agnes"))), "nobody is like that: nothing moves");
    }

    [Test]
    public void With_nothing_new_said_it_does_nothing()
    {
        var r = new Rig();
        int version = r.Page.Version;
        for (int i = 0; i < 3; i++) r.Page.Update(r.Me);
        Assert.That(r.Page.Version, Is.EqualTo(version));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) r.Page.Update(r.Me);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void The_notice_leaves_the_place_to_the_page()
    {
        var r = new Rig();
        var link = new ClientLink(Content, r.Me);
        Assert.That(ClientNotice.Of(link, 0).IsNone, Is.True);
    }

    [Test]
    public void Each_of_them_has_a_line_on_their_craft_and_one_against_it()
    {
        for (int i = 0; i < Content.Claimants.Count; i++)
        {
            string id = Content.Claimants[i].Id;
            foreach (string line in new[] { ClaimantText.Craft(id), ClaimantText.Against(id) })
            {
                Assert.That(line, Does.EndWith(".").And.Match("^[A-Z]").And.Not.Contain("*").And.Not.Contain("armour"), id);
                Assert.That(line, Has.Length.InRange(12, 190), id);
            }
        }
        Assert.That((ClaimantText.Craft("claimant.nobody"), ClaimantText.Against("claimant.nobody")), Is.EqualTo(("", "")));
    }
}
