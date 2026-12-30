using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>What has been left on a unit is told to whoever sees that unit, whole or as a change, and drawn as a picture over it.</summary>
public class SnapshotMarksTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly byte[] Buffer = new byte[64 * 1024];

    private MatchSession _session = null!;
    private World _world = null!;
    private Unit _me = null!, _mate = null!, _foe = null!;

    /// <summary>One Claimant against another on the lane, where they see each other, each with a friend at home.</summary>
    private void Stand(string who, string mate = "claimant.sorrel", string foe = "claimant.brakka")
    {
        _session = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { who, mate, "claimant.quill" }, Team2 = new[] { foe, "claimant.rook", "claimant.vesper" } });
        _world = _session.World;
        (_me, _mate, _foe) = (_session.Team1[0], _session.Team1[1], _session.Team2[0]);
        (_me.Position, _mate.Position, _foe.Position) = (new Vec2(108f, 64f), new Vec2(106.5f, 64f), new Vec2(110f, 64f));
        Step(4);
    }

    private void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++) _session.Match.Step();
    }

    private void Do(string ability, Unit on, int rank = 1)
    {
        foreach (IEffect effect in Content.Abilities.Get(ability).Effects) effect.Apply(new EffectContext(_world, _me, rank, on.Position, on));
    }

    private static void Set(Unit u, string property, object value) => typeof(Unit).GetProperty(property, Any)!.SetValue(u, value);

    private Snapshot Taken(TeamId team)
    {
        var s = new Snapshot();
        s.Capture(_world, team, Wire);
        return s;
    }

    private Snapshot Sent(TeamId team)
    {
        Snapshot sent = Taken(team), got = new Snapshot();
        var w = new BitWriter(Buffer);
        Assert.That(sent.Write(w), Is.True);
        Assert.That(got.TryRead(new BitReader(Buffer, w.ByteCount), Wire), Is.True);
        Assert.That(got.ContentEquals(sent), Is.True);
        return got;
    }

    private static MarkView[] Marks(Snapshot s) => Enumerable.Range(0, s.MarkCount).Select(i => s.Mark(i)).ToArray();

    /// <summary>The only mark there is, as both teams are told it.</summary>
    private MarkView Only(MarkKind kind, Unit on)
    {
        MarkView mine = Marks(Sent(TeamId.Team1)).Single(m => m.Kind == kind && m.Unit == on.Id), theirs = Marks(Sent(TeamId.Team2)).Single(m => m.Kind == kind && m.Unit == on.Id);
        Assert.That(theirs, Is.EqualTo(mine));
        return mine;
    }

    [Test]
    public void A_prophecy_says_how_much_of_it_has_come_true()
    {
        Stand("claimant.ysolt");
        Do("ysolt.foretell", _foe);
        uint now = (uint)_world.Tick;
        MarkView m = Only(MarkKind.Prophecy, _foe);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((1, 100, (uint)_foe.Prophecy.ExpiresAt)), "never none of it, or nobody would see it");
        Assert.That(m.Until, Is.GreaterThan(now + 60));
        _world.Combat.Deal(_me, _foe, global::HollowCrown.Sim.Combat.DamageType.True, _foe.Prophecy.Owed * 0.505f);
        Assert.That(Only(MarkKind.Prophecy, _foe).Amount, Is.EqualTo(50));
        var scene = new MarksScene();
        scene.Update(Sent(TeamId.Team2), m.Until - 45);
        Assert.That((scene[0].Share, scene[0].Ripe, scene[0].Colour), Is.EqualTo((0.5f, false, EffectLooks.ColourOf("ysolt.foretell"))));
        scene.Update(Sent(TeamId.Team2), m.Until - 25);
        Assert.That((scene[0].Share, scene[0].Ripe), Is.EqualTo((0.5f, true)), "its last second, however much is missing");
    }

    [Test]
    public void An_hour_says_when_and_where_to()
    {
        Stand("claimant.lambert");
        _foe.Position = new Vec2(110.0137f, 63.9871f); // no place the wire can say exactly
        Vec2 marked = _foe.Position;
        Do("lambert.mark_the_hour", _foe);
        _foe.Position = marked + new Vec2(0f, 2f);
        MarkView m = Only(MarkKind.Hour, _foe);
        Assert.That((m.Amount, m.Of, m.Until - _world.Tick), Is.EqualTo((0, 75, 75)));
        Assert.That(Vec2.Distance(m.Place, marked), Is.LessThan(0.01f));

        var scene = new MarksScene();
        scene.Update(Sent(TeamId.Team2), _world.Tick + 15);
        Assert.That((scene[0].Unit, scene[0].Picture, scene[0].Pips, scene[0].Ripe), Is.EqualTo((_foe.Id, "lambert.mark_the_hour", 0, false)));
        Assert.That(scene[0].Share, Is.EqualTo(0.8f).Within(1e-3f));
        scene.Update(Sent(TeamId.Team2), _world.Tick + 46);
        Assert.That(scene[0].Ripe, Is.True, "its last second");
        scene.Update(Sent(TeamId.Team2), _world.Tick - 15);
        Assert.That(scene[0].Share, Is.EqualTo(1f), "drawn a little before it was marked");
        scene.Update(Sent(TeamId.Team2), _world.Tick + 90);
        Assert.That(scene[0].Share, Is.Zero, "and a little after it struck");
        Step(76);
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty);
    }

    [Test]
    public void What_is_counted_is_told_as_pips()
    {
        Stand("claimant.wat");
        for (int i = 0; i < 2; i++) typeof(BlowState).GetMethod("Take", Any)!.Invoke(_me.Blows, new object[] { _foe.Id, _world.Tick });
        MarkView m = Only(MarkKind.Blows, _foe);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((2, 3, (uint)_me.Blows.ForgottenAt)));
        var scene = new MarksScene();
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene.Count, scene[0].Lit, scene[0].Pips, scene[0].Ripe, scene[0].Share), Is.EqualTo((1, 2, 3, true, -1f)), "the next is the heavy one");
        _foe.Position = new Vec2(110f, 64f);
        Step(121);
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "forgotten, though he still counts from there");

        for (int i = 0; i < 3; i++) typeof(BlowState).GetMethod("Take", Any)!.Invoke(_me.Blows, new object[] { _foe.Id, _world.Tick });
        Assert.That((_me.Blows.Next, Marks(Sent(TeamId.Team2)).Length), Is.EqualTo((0, 0)), "all three are done, and it begins anew");
        typeof(BlowState).GetMethod("Take", Any)!.Invoke(_me.Blows, new object[] { _foe.Id, _world.Tick });
        _foe.Position = new Vec2(150f, 64f);
        Step(6);
        Assert.That((Marks(Taken(TeamId.Team1)).Length, Marks(Taken(TeamId.Team2)).Length), Is.EqualTo((0, 1)), "it went out of sight with one on it");
        _world.Combat.Deal(null, _foe, global::HollowCrown.Sim.Combat.DamageType.True, 1e6f);
        Step(1);
        Assert.That((_foe.IsDead, Marks(Taken(TeamId.Team2)).Length), Is.EqualTo((true, 0)));

        Stand("claimant.piers");
        typeof(BlowState).GetMethod("Take", Any)!.Invoke(_me.Blows, new object[] { _foe.Id, _world.Tick });
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "his heads come in turn whoever is struck");

        Stand("claimant.aldous");
        for (int i = 0; i < 4; i++) typeof(CorrosionState).GetMethod("Splash", Any)!.Invoke(_foe.Corrosion, new object[] { 0.03f, 10, _world.Tick + 90 });
        m = Only(MarkKind.Acid, _foe);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((4, 10, (uint)_world.Tick + 90)));
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Lit, scene[0].Pips, scene[0].Ripe), Is.EqualTo((4, 10, false)));

        Stand("claimant.ilse");
        typeof(Unit).GetMethod("AddTether", Any)!.Invoke(_foe, new object[] { _me, _world.Tick });
        m = Only(MarkKind.Threads, _foe);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((1, _me.TetherLimit, (uint)_foe.TetheredUntilTick)));
        Step((int)_me.TetherTicks);
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty);
    }

    [Test]
    public void A_sentence_is_told_by_the_health_left_and_passes_only_when_it_does()
    {
        Stand("claimant.mordaunt");
        Set(_foe, "Sentence", _foe.Health * 0.996f);
        Set(_foe, "SentencedBy", _me.Id);
        Set(_foe, "SentencedAtTick", _world.Tick);
        var scene = new MarksScene();
        Assert.That(Only(MarkKind.Sentence, _foe).Amount, Is.EqualTo(99));
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Picture, scene[0].Ripe), Is.EqualTo(("mordaunt.execution", false)));
        Set(_foe, "Sentence", _foe.Health * 1.4f);
        MarkView m = Only(MarkKind.Sentence, _foe);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((100, 100, 0u)));
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Share, scene[0].Ripe), Is.EqualTo((1f, true)));
    }

    [Test]
    public void Oaths_and_vows_lie_on_whom_they_bind()
    {
        Stand("claimant.grael");
        Do("grael.oath_of_advance", _foe);
        MarkView m = Only(MarkKind.Advance, _foe);
        Assert.That((m.Until, (long)m.Of), Is.EqualTo(((uint)_me.Oath.ExpiresAt, _me.Oath.ExpiresAt - _world.Tick)));
        Do("grael.oath_of_guard", _mate);
        Assert.That(Marks(Sent(TeamId.Team2)).Select(x => (x.Kind, x.Unit)), Is.EqualTo(new[] { (MarkKind.Guard, _mate.Id) }), "one oath at a time");

        (_me.Position, _mate.Position, _foe.Position) = (new Vec2(108f, 64f), new Vec2(103.5f, 64f), new Vec2(118f, 64f));
        Step(6);
        Assert.That((_world.CanSee(TeamId.Team2, _me), _world.CanSee(TeamId.Team2, _mate), _me.Oath.IsActive), Is.EqualTo((true, false, true)));
        Assert.That((Marks(Sent(TeamId.Team1)).Length, Marks(Sent(TeamId.Team2)).Length), Is.EqualTo((1, 0)), "whom they do not see they are not told of");

        Stand("claimant.wren");
        Do("wren.vow", _mate);
        Assert.That(Marks(Sent(TeamId.Team2)).Select(x => (x.Kind, x.Unit)), Is.EquivalentTo(new[] { (MarkKind.Vow, _me.Id), (MarkKind.Vow, _mate.Id) }));
    }

    [Test]
    public void Tobiass_bell_fills_and_only_Linnets_own_are_told_that_she_is_unseen()
    {
        Stand("claimant.tobias");
        Assert.That(Marks(Sent(TeamId.Team1)), Is.Empty, "an empty bell is no news");
        typeof(PealState).GetProperty("Stored", Any)!.SetValue(_me.Peal, _me.Peal.Cap * _me.Stats.Get(StatId.MaxHealth) * 0.255f);
        Assert.That(Only(MarkKind.Bell, _me).Amount, Is.EqualTo(25));

        Stand("claimant.linnet");
        Step(60);
        for (int slot = 0; slot < 4; slot++) _me.Abilities.Learn(slot);
        Assert.That(_world.CanSee(TeamId.Team2, _me), Is.True);
        Assert.That(Marks(Sent(TeamId.Team1)), Is.Empty, "seen, and for long");
        _foe.Position = new Vec2(150f, 64f);
        Step(6);
        Assert.That(Marks(Sent(TeamId.Team1)).Select(x => (x.Kind, x.Unit)), Is.EqualTo(new[] { (MarkKind.Unseen, _me.Id) }));
        MatchSession learned = _session;
        Stand("claimant.linnet");
        _foe.Position = new Vec2(150f, 64f);
        Step(6);
        Assert.That(Marks(Sent(TeamId.Team1)), Is.Empty, "she has not learned to use it");
        (_session, _world, _me, _mate, _foe) = (learned, learned.World, learned.Team1[0], learned.Team1[1], learned.Team2[0]);
        _foe.Position = new Vec2(110f, 64f);
        Step(6);
        Assert.That((_world.CanSee(TeamId.Team2, _me), Marks(Sent(TeamId.Team1)).Length, Marks(Sent(TeamId.Team2)).Length), Is.EqualTo((true, 1, 0)), "just come out: hers still, and the enemy is told nothing");
    }

    [Test]
    public void Hob_wears_his_plates_openly_and_bare_he_is_told_as_bare()
    {
        Stand("claimant.hob");
        var scene = new MarksScene();
        for (int left = 2; left >= 0; left--)
        {
            MarkView m = Only(MarkKind.Plates, _me);
            Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((left, 2, 0u)));
            scene.Update(Sent(TeamId.Team2), _world.Tick);
            Assert.That((scene[0].Picture, scene[0].Lit, scene[0].Pips, scene[0].Ripe, scene[0].Share), Is.EqualTo(("hob.kiln", left, 2, left == 0, -1f)));
            typeof(PlateState).GetProperty("Count", Any)!.SetValue(_me.Plates, left - 1);
        }
        _world.Combat.Deal(null, _me, global::HollowCrown.Sim.Combat.DamageType.True, 1e6f);
        Step(1);
        Assert.That((_me.IsDead, Marks(Taken(TeamId.Team1)).Length), Is.EqualTo((true, 0)), "the dead wear none");
    }

    [Test]
    public void A_wound_says_when_it_closes_an_edge_how_much_is_left_and_a_tub_what_is_in_it()
    {
        Stand("claimant.rolf");
        Do("rolf.on_the_hook", _foe);
        MarkView m = Only(MarkKind.Wound, _foe);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((0, 180, (uint)_foe.Wound.ClosesAt)));
        var scene = new MarksScene();
        scene.Update(Sent(TeamId.Team2), _world.Tick + 45);
        Assert.That((scene[0].Share, scene[0].Ripe), Is.EqualTo((0.75f, false)));

        Stand("claimant.rafe");
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "sharp is how it always is");
        typeof(EdgeState).GetProperty("Share", Any)!.SetValue(_me.Blade, 0.99f);
        Assert.That(Only(MarkKind.Edge, _me).Amount, Is.EqualTo(9), "not whole any more");
        typeof(EdgeState).GetProperty("Share", Any)!.SetValue(_me.Blade, 0f);
        Assert.That(Only(MarkKind.Edge, _me).Amount, Is.Zero);
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Share, scene[0].Pips, scene[0].Ripe), Is.EqualTo((0f, 0, false)));

        Stand("claimant.joan");
        _mate.ApplyStatus(global::HollowCrown.Sim.Statuses.StatusKind.Slow, _world.NewModifierSource(), _foe.Id, _world.Tick, 60, 0.3f, global::HollowCrown.Sim.Combat.DamageType.Magic, 1);
        Do("joan.wash", _mate);
        m = Only(MarkKind.Tub, _me);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((1, 4, (uint)_me.Tub.ColdAt)));
        scene.Update(Sent(TeamId.Team1), _world.Tick);
        Assert.That((scene[0].Lit, scene[0].Pips, scene[0].Ripe), Is.EqualTo((1, 4, false)));
    }

    [Test]
    public void The_fifth_five_s_are_told_too()
    {
        var scene = new MarksScene();
        Stand("claimant.osric");
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "cold is how it always is");
        typeof(HeatState).GetMethod("Add", Any)!.Invoke(_me.Heat, new object[] { 4, _world.Tick });
        MarkView m = Only(MarkKind.Heat, _me);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((4, 5, 0u)));
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Lit, scene[0].Pips, scene[0].Ripe), Is.EqualTo((4, 5, false)));
        typeof(HeatState).GetMethod("Add", Any)!.Invoke(_me.Heat, new object[] { 4, _world.Tick });
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Lit, scene[0].Ripe), Is.EqualTo((5, true)));

        Stand("claimant.agnes");
        Do("agnes.guards", _mate);
        m = Only(MarkKind.Bees, _mate);
        Assert.That((m.Amount, m.Of, m.Until, m.Other), Is.EqualTo((0, 150, (uint)_mate.Swarm.Until, UnitId.None)));
    }

    [Test]
    public void The_sixth_five_s_are_told_too()
    {
        var scene = new MarksScene();
        Stand("claimant.cuthbert");
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "an empty cask is nothing to tell");
        float health = _me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.MaxHealth);
        _world.Combat.Deal(_foe, _me, global::HollowCrown.Sim.Combat.DamageType.True, health * 0.2f); // of it 0.06 in the cask, a fifth of full
        MarkView m = Only(MarkKind.Cask, _me);
        Assert.That((m.Amount, m.Of, m.Until), Is.EqualTo((20, 100, 0u)).Within(1));
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Share, scene[0].Ripe, scene[0].Picture), Is.EqualTo((m.Amount * 0.01f, false, "cuthbert.stave_in")).Within(1e-4f));

        Stand("claimant.cecily");
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty);
        foreach (OrganNote note in new[] { OrganNote.High, OrganNote.Low, OrganNote.High }) typeof(ChordState).GetMethod("Play", Any)!.Invoke(_me.Chord, new object[] { note });
        Assert.That(Marks(Sent(TeamId.Team2)).Select(k => (k.Kind, k.Unit, k.Amount, k.Of)), Is.EqualTo(new[] { (MarkKind.LowNotes, _me.Id, 1, 3), (MarkKind.HighNotes, _me.Id, 2, 3) }));
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene.Count, scene[0].Picture, scene[1].Picture, scene[1].Lit, scene[1].Pips), Is.EqualTo((2, "cecily.deep_pipe", "cecily.high_reed", 2, 3)));
    }

    /// <summary>A bot that plays over the wire knows of its own cask and organ what one on the server does.</summary>
    [Test]
    public void A_bot_on_the_wire_knows_its_own_cask_and_notes()
    {
        var wire = new global::HollowCrown.Sim.Bots.BotSelf();
        Stand("claimant.cuthbert");
        _world.Combat.Deal(_foe, _me, global::HollowCrown.Sim.Combat.DamageType.True, 300f);
        Assert.That(new ClientSelf(Content, Wire).Fill(wire, Sent(_me.Team), _me.Id), Is.True);
        Assert.That((wire.Cask, wire.Notes), Is.EqualTo((_me.Cask.Pool, 0)).Within(0.01f * _me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.MaxHealth)));
        Stand("claimant.cecily");
        foreach (OrganNote note in new[] { OrganNote.High, OrganNote.Low, OrganNote.High }) typeof(ChordState).GetMethod("Play", Any)!.Invoke(_me.Chord, new object[] { note });
        Assert.That(new ClientSelf(Content, Wire).Fill(wire, Sent(_me.Team), _me.Id), Is.True);
        Assert.That((wire.Cask, wire.Notes), Is.EqualTo((0f, 3)));
    }

    [Test]
    public void A_thread_says_to_whom_unless_that_one_is_in_the_dark()
    {
        Stand("claimant.isolde");
        Unit other = _world.Units.Spawn(_foe.Team, _foe.Position + new Vec2(0f, 2f), 0.5f);
        other.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.MaxHealth, 1000);
        other.RestoreFullHealth();
        Step(3);
        Do("isolde.thread", _foe);
        MarkView[] marks = Marks(Sent(_me.Team)).ToArray();
        Assert.That(marks.Select(k => (k.Kind, k.Unit, k.Other)), Is.EquivalentTo(new[] { (MarkKind.Tied, _foe.Id, other.Id), (MarkKind.Tied, other.Id, _foe.Id) }));
        Assert.That(marks.Select(k => (k.Amount, k.Of, k.Until)), Is.All.EqualTo((0, 150, (uint)_foe.Thread.Until)));
        var scene = new MarksScene();
        scene.Update(Sent(_me.Team), _world.Tick);
        Assert.That((scene[0].Other, scene[0].Share), Is.EqualTo((marks[0].Other, 1f)));
        other.Position = new Vec2(150f, 64f);
        typeof(ThreadState).GetProperty("Snap", Any)!.SetValue(_foe.Thread, 100f);
        typeof(ThreadState).GetProperty("Snap", Any)!.SetValue(other.Thread, 100f);
        Step(6);
        Assert.That(Marks(Sent(_me.Team)).Select(k => (k.Unit, k.Other)), Is.EqualTo(new[] { (_foe.Id, UnitId.None) }));
        Assert.That(Marks(Sent(_foe.Team)).Length, Is.EqualTo(2), "their own side knows");
    }

    [Test]
    public void The_seventh_five_s_are_told_too()
    {
        var scene = new MarksScene();
        Stand("claimant.godwin");
        Do("godwin.shackle", _foe);
        MarkView m = Only(MarkKind.Chained, _foe);
        Assert.That((m.Other, m.Of, m.Until), Is.EqualTo((_me.Id, (int)_foe.Chain.Lasts, (uint)_foe.Chain.Until)));
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Other, scene[0].Share, scene[0].Picture), Is.EqualTo((_me.Id, 1f, "godwin.shackle")));

        Stand("claimant.griselda");
        Do("griselda.likeness", _foe);
        Step(1);
        MarkView[] both = Marks(Sent(TeamId.Team2));
        Assert.That(both.Select(k => (k.Kind, k.Other, k.Unit != _foe.Id)), Is.EqualTo(new[] { (MarkKind.Likeness, _foe.Id, true) }), "the doll leads to the one it is made after");
        Assert.That(MarksScene.PictureOf(MarkKind.Likeness), Is.EqualTo("griselda.likeness"));

        Stand("claimant.hedda");
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "homespun is nothing to tell");
        foreach ((Pelt pelt, MarkKind kind, string picture) in new[] { (Pelt.Wolf, MarkKind.WolfPelt, "hedda.wolfskin"), (Pelt.Stone, MarkKind.StonePelt, "hedda.stoneskin"), (Pelt.Raven, MarkKind.RavenPelt, "hedda.feathers"), (Pelt.Boar, MarkKind.BoarPelt, "hedda.boarhide") })
        {
            typeof(PeltState).GetProperty("Carried", Any)!.SetValue(_me.Pelts, pelt);
            m = Only(kind, _me);
            scene.Update(Sent(TeamId.Team2), _world.Tick);
            Assert.That((scene.Count, m.Until, scene[0].Picture, scene[0].Share, scene[0].Ripe), Is.EqualTo((1, 0u, picture, -1f, false)));
        }

        Stand("claimant.gisela");
        Do("gisela.strong_ale", _foe);
        Step(10); // it flies there
        foreach (bool right in new[] { false, true })
        {
            typeof(Unit).GetProperty("LeansRight", Any)!.SetValue(_foe, right);
            m = Marks(Sent(TeamId.Team1)).Single(k => k.Kind is MarkKind.LeansLeft or MarkKind.LeansRight);
            Assert.That((m.Unit, m.Kind), Is.EqualTo((_foe.Id, right ? MarkKind.LeansRight : MarkKind.LeansLeft)));
            scene.Update(Sent(TeamId.Team2), _world.Tick);
            Assert.That(Enumerable.Range(0, scene.Count).Count(i => scene[i].Picture == (right ? "gisela.leans_right" : "gisela.leans_left")), Is.EqualTo(1));
        }
        Step((int)(m.Until - _world.Tick));
        Assert.That(Marks(Sent(TeamId.Team1)).Where(k => k.Kind is MarkKind.LeansLeft or MarkKind.LeansRight), Is.Empty, "sober");
    }

    [Test]
    public void The_last_five_s_are_told_too()
    {
        var scene = new MarksScene();
        Stand("claimant.hugh");
        typeof(RollState).GetProperty("Metres", Any)!.SetValue(_me.Roll, 0.9f);
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "a step is no run");
        foreach ((float metres, int told, bool ripe) in new[] { (1.2f, 1, false), (7.9f, 7, false), (10f, 10, true) })
        {
            typeof(RollState).GetProperty("Metres", Any)!.SetValue(_me.Roll, metres);
            MarkView roll = Only(MarkKind.Roll, _me);
            Assert.That((roll.Amount, roll.Of, roll.Until), Is.EqualTo((told, 10, 0u)));
            scene.Update(Sent(TeamId.Team2), _world.Tick);
            Assert.That((scene[0].Picture, scene[0].Share, scene[0].Ripe), Is.EqualTo(("hugh.spoke", told / 10f, ripe)));
        }

        foreach ((string ability, MarkKind kind) in new[] { ("mabel.taper", MarkKind.Taper), ("mabel.every_candle", MarkKind.WindproofTaper) })
        {
            Stand("claimant.mabel");
            _me.Role = UnitRole.Claimant;
            Do(ability, _me);
            MarkView taper = Only(kind, _me);
            Assert.That((taper.Of, taper.Until), Is.EqualTo((150, (uint)_me.Taper.Until)));
            scene.Update(Sent(TeamId.Team2), _me.Taper.LitAt + 75);
            Assert.That((scene[0].Picture, scene[0].Share), Is.EqualTo((ability, 0.5f)));
        }
    }

    [Test]
    public void Whoever_is_nearly_down_and_healed_by_what_it_holds_is_seen_to_be()
    {
        Stand("claimant.ysolt");
        typeof(global::HollowCrown.Sim.Items.Inventory).GetMethod("Rally", Any)!.Invoke(_me.Regalia, new object[] { 0.25f, _world.Tick });
        MarkView rally = Only(MarkKind.Rally, _me);
        Assert.That((rally.Of, rally.Until), Is.EqualTo((120, (uint)_world.Tick + 120)));
        var scene = new MarksScene();
        scene.Update(Sent(TeamId.Team2), _world.Tick + 30);
        Assert.That((scene[0].Picture, scene[0].Share, scene[0].Colour), Is.EqualTo(("regalia.last_ember", 0.75f, 0xF0923C)));
        Step(119);
        Only(MarkKind.Rally, _me);
        Step(1);
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty);

        Stand("claimant.odo");
        typeof(global::HollowCrown.Sim.Items.Inventory).GetMethod("Rally", Any)!.Invoke(_me.Regalia, new object[] { 0.25f, _world.Tick });
        Assert.That(Marks(Sent(TeamId.Team1)).Count(m => m.Kind == MarkKind.Rally), Is.EqualTo(1), "one mark for the two of them");
    }

    [Test]
    public void Whoever_heals_less_is_seen_to_and_not_told_anew_with_every_blow()
    {
        Stand("claimant.odo");
        void Catch(long until) => typeof(FesterState).GetMethod("Catch", Any)!.Invoke(_me.Fester, new object[] { 0.4f, until });
        Step(7);
        long now = _world.Tick;
        Catch(now + 90);
        Assert.That(Marks(Sent(TeamId.Team2)).Count(m => m.Kind == MarkKind.Festering), Is.EqualTo(1), "one for all its bodies");
        MarkView mark = Marks(Sent(TeamId.Team1)).Single(m => m.Kind == MarkKind.Festering);
        Assert.That((mark.Of, mark.Until % 15, mark.Until >= now + 90, mark.Until < now + 105), Is.EqualTo((90, 0u, true, true)));
        var told = new HashSet<uint>();
        for (int t = 0; t < 15; t++)
        {
            Catch(_world.Tick + 90);
            told.Add(Marks(Sent(TeamId.Team1)).Single(m => m.Kind == MarkKind.Festering).Until);
            Step(1);
        }
        Assert.That(told, Has.Count.LessThanOrEqualTo(2), "struck every tick for half a second");
        var scene = new MarksScene();
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That((scene[0].Picture, scene[0].Colour, scene[0].Share > 0.8f), Is.EqualTo(("regalia.rusty_nail", 0xA6BE4B, true)));
        Step(90);
        Assert.That(Marks(Sent(TeamId.Team2)).Any(m => m.Kind == MarkKind.Festering), Is.False);
    }

    /// <summary>What Fitch has in his tubes, how Florian dances, what Capel bears, how long the coat holds and the bird sulks; each one's bot reads its own.</summary>
    [Test]
    public void Shots_steps_burdens_a_coat_and_a_sulking_bird_are_told()
    {
        var bot = new global::HollowCrown.Sim.Bots.BotSelf();
        var scene = new MarksScene();
        SceneMark Drawn(MarkKind kind, double tick)
        {
            Only(kind, _me);
            scene.Update(Sent(TeamId.Team2), tick);
            return Enumerable.Range(0, scene.Count).Select(i => scene[i]).Single(m => m.Kind == kind);
        }
        global::HollowCrown.Sim.Bots.BotSelf Bot()
        {
            Assert.That(new ClientSelf(Content, Wire).Fill(bot, Sent(_me.Team), _me.Id), Is.True);
            return bot;
        }

        Stand("claimant.fitch");
        MethodInfo shoot = typeof(LoadState).GetMethod("Shoot", Any)!;
        for (int left = 4; left > 0; left--)
        {
            SceneMark shots = Drawn(MarkKind.Shots, _world.Tick);
            Assert.That((shots.Lit, shots.Pips, shots.Ripe, shots.Picture, Bot().Shots), Is.EqualTo((left, 4, left == 1, "fitch.squib", left)));
            shoot.Invoke(_me.Load, new object[] { _world.Tick });
        }
        MarkView loading = Only(MarkKind.Loading, _me);
        Assert.That((loading.Of, loading.Until, Marks(Sent(TeamId.Team2)).Length, Bot().Shots), Is.EqualTo(((int)_me.Load.Rule!.Ticks, (uint)_me.Load.LoadedAt, 1, 0)));
        Assert.That(Drawn(MarkKind.Loading, _me.Load.LoadedAt - _me.Load.Rule.Ticks / 2.0).Share, Is.EqualTo(0.5f).Within(0.001f));
        Do("fitch.grand_finale", _me);
        MarkView works = Only(MarkKind.Fireworks, _me);
        Assert.That((works.Of, works.Until, Marks(Sent(TeamId.Team2)).Length, Bot().Shots), Is.EqualTo((150, (uint)_world.Tick + 150, 1, 4)));

        Stand("claimant.florian");
        Assert.That((Marks(Sent(TeamId.Team2)).Length, Bot().Beat, Bot().HasMusic), Is.EqualTo((0, _me.Beat.Rule, false)));
        MethodInfo begin = typeof(BeatState).GetMethod("Begin", Any)!, land = typeof(BeatState).GetMethod("Land", Any)!;
        for (int row = 1; row < 3; row++)
        {
            begin.Invoke(_me.Beat, new object[] { true, 0L });
            land.Invoke(_me.Beat, new object[] { _world.Tick });
            SceneMark steps = Drawn(MarkKind.Steps, _world.Tick);
            Assert.That((steps.Lit, steps.Pips, steps.Ripe, steps.Picture), Is.EqualTo((row, 3, row == 2, "florian.in_step")));
        }
        Assert.That(Only(MarkKind.Steps, _me).Until, Is.EqualTo(_world.Tick + 4 * 45 + 1));
        Do("florian.the_last_waltz", _me);
        MarkView music = Only(MarkKind.Music, _me);
        Assert.That((music.Of, music.Until, Bot().HasMusic), Is.EqualTo((180, (uint)_world.Tick + 180, true)));
        _me.Position = _mate.Position + new Vec2(-3f, 0f);
        Step(181);
        Assert.That((Marks(Sent(TeamId.Team1)).Length, Bot().HasMusic), Is.EqualTo((0, false)), "the row is forgotten and the music over");

        Stand("claimant.mags");
        Assert.That(Bot().HasBird, Is.False);
        Do("mags.off_you_go", _me);
        Step(1);
        Assert.That(_me.TryMagpie(out Vec2 at), Is.True);
        Assert.That((Bot().HasBird, Vec2.Distance(Bot().BirdAt, at) < 0.05f), Is.EqualTo((true, true)));
        Assert.That(new ClientSelf(Content, Wire).Fill(bot, Sent(_mate.Team), _mate.Id), Is.True);
        Assert.That(bot.HasBird, Is.False, "a friend's");
        typeof(EchoState).GetProperty("ScaredUntil", Any)!.SetValue(_me.Echo, _world.Tick + 90);
        Assert.That(Drawn(MarkKind.Scared, _world.Tick).Share, Is.EqualTo(0.5f));

        bool Burdened(Unit u)
        {
            var view = new ClientMatchView(Content, Wire, TeamId.Team1);
            view.Update(Sent(TeamId.Team1));
            var client = new ClientPerception(Content, Wire, TeamId.Team1);
            client.Fill(view);
            var server = new global::HollowCrown.Sim.Bots.TeamPerception(TeamId.Team1, 256);
            server.Update(_world);
            bool known = Enumerable.Range(0, client.Perception.Count).Select(i => client.Perception[i]).Single(s => s.Id == u.Id).IsBurdened;
            Assert.That(Enumerable.Range(0, server.Count).Select(i => server[i]).Single(s => s.Id == u.Id).IsBurdened, Is.EqualTo(known), "as the server has it");
            return known;
        }
        Stand("claimant.capel");
        _mate.ApplyStatus(global::HollowCrown.Sim.Statuses.StatusKind.Slow, _world.NewModifierSource(), _foe.Id, _world.Tick, 60, 0.3f);
        _mate.ApplyStatus(global::HollowCrown.Sim.Statuses.StatusKind.Blind, _world.NewModifierSource(), _foe.Id, _world.Tick, 60, 1f);
        Assert.That((Burdened(_mate), Burdened(_me)), Is.EqualTo((true, false)));
        Do("capel.lay_it_on_me", _mate);
        Assert.That(Burdened(_mate), Is.False);
        SceneMark burden = Drawn(MarkKind.Burden, _world.Tick);
        Assert.That((burden.Lit, burden.Pips, burden.Ripe, Only(MarkKind.Burden, _me).Until), Is.EqualTo((2, 6, false, (uint)_world.Tick + 240)));
        Assert.That(Drawn(MarkKind.Burden, _world.Tick + 215).Ripe, Is.True, "he drops them soon");

        Stand("claimant.duke");
        Do("duke.the_whole_duke", _me);
        MarkView coat = Only(MarkKind.Coat, _me);
        Assert.That((coat.Of, coat.Until), Is.EqualTo((240, (uint)_me.CoatUntil)));
    }

    /// <summary>Ingram's watches and Alard's tide are told on themselves, and on whom Tibb has been to, that; each one's bot reads its own there.</summary>
    [Test]
    public void A_post_a_tide_and_a_round_are_told()
    {
        var bot = new global::HollowCrown.Sim.Bots.BotSelf();
        var scene = new MarksScene();
        (string, float) Drawn(MarkKind kind, Unit on)
        {
            Only(kind, on);
            scene.Update(Sent(TeamId.Team2), _world.Tick);
            return (scene[0].Picture, scene[0].Share);
        }

        Stand("claimant.ingram");
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "no watch yet");
        Step(50);
        MarkView post = Only(MarkKind.Post, _me);
        Assert.That((post.Amount, post.Of, post.Until), Is.EqualTo((_me.Post.Watches, 5, 0u)));
        Assert.That(post.Amount, Is.InRange(1, 4));
        Assert.That(Drawn(MarkKind.Post, _me).Item1, Is.EqualTo("ingram.stand_fast"));

        Stand("claimant.alard");
        Step(1);
        for (int turn = 0; turn < 2; turn++)
        {
            MarkKind kind = turn == 0 ? MarkKind.Flood : MarkKind.Ebb;
            MarkView tide = Only(kind, _me);
            Assert.That((tide.Of, tide.Until), Is.EqualTo((180, (uint)_me.Tide.TurnsAt)));
            Assert.That(Drawn(kind, _me).Item1, Is.EqualTo(turn == 0 ? "alard.spring_tide" : "alard.wade"));
            Assert.That(new ClientSelf(Content, Wire).Fill(bot, Sent(_me.Team), _me.Id), Is.True);
            Assert.That(bot.IsFlood, Is.EqualTo(turn == 0));
            typeof(TideState).GetMethod("Turn", Any)!.Invoke(_me.Tide, new object[] { _me, _world });
        }

        Stand("claimant.tibb");
        MethodInfo visit = typeof(RoundState).GetMethod("Visit", Any)!;
        visit.Invoke(_me.Round, new object[] { _foe.Id, _world.Tick });
        MarkView visited = Only(MarkKind.Visited, _foe);
        Assert.That((visited.Of, visited.Until), Is.EqualTo((120, (uint)_me.Round.ForgottenAt)));
        Assert.That(Drawn(MarkKind.Visited, _foe).Item1, Is.EqualTo("tibb.bad_news"));
        Assert.That(new ClientSelf(Content, Wire).Fill(bot, Sent(_me.Team), _me.Id), Is.True);
        Assert.That((bot.Visited, bot.IsFlood), Is.EqualTo((_foe.Id, false)));
        Assert.That(new ClientSelf(Content, Wire).Fill(bot, Sent(_mate.Team), _mate.Id), Is.True);
        Assert.That(bot.Visited, Is.EqualTo(UnitId.None), "a friend of his sees it too, and has not been there");
        typeof(RoundState).GetProperty("ExpressUntil", Any)!.SetValue(_me.Round, _world.Tick + 5);
        Assert.That(Marks(Sent(TeamId.Team2)), Is.Empty, "every blow of his counts");
        Assert.That(new ClientSelf(Content, Wire).Fill(bot, Sent(_me.Team), _me.Id), Is.True);
        Assert.That(bot.Visited, Is.EqualTo(UnitId.None));

        typeof(RoundState).GetProperty("ExpressUntil", Any)!.SetValue(_me.Round, 0L);
        _foe.Position = new Vec2(150f, 64f);
        Step(6);
        Assert.That((Marks(Sent(_me.Team)).Length, Marks(Sent(_foe.Team)).Length), Is.EqualTo((0, 1)), "he does not see that one any more");
        _world.Combat.Deal(null, _foe, global::HollowCrown.Sim.Combat.DamageType.True, 99999f);
        Step(1);
        Assert.That((_foe.IsDead, Marks(Sent(_foe.Team)).Length), Is.EqualTo((true, 0)));

        // The other side's Tibb has been to one of ours: that is nothing to go by.
        Stand("claimant.tibb");
        visit.Invoke(_me.Round, new object[] { _mate.Id, _world.Tick });
        Only(MarkKind.Visited, _mate);
        Assert.That(new ClientSelf(Content, Wire).Fill(bot, Sent(_me.Team), _me.Id), Is.True);
        Assert.That(bot.Visited, Is.EqualTo(UnitId.None));
    }

    /// <summary>The debtor bears it, and the lender how much of the most he lends the worst of them owes; his bot reads it there.</summary>
    [Test]
    public void A_debt_is_told_on_the_debtor_and_in_the_ledger()
    {
        Stand("claimant.ambrose");
        var wire = new global::HollowCrown.Sim.Bots.BotSelf();
        Assert.That((Marks(Sent(TeamId.Team2)).Length, new ClientSelf(Content, Wire).Fill(wire, Sent(_me.Team), _me.Id), wire.LentOut), Is.EqualTo((0, true, 0f)));
        typeof(DebtState).GetMethod("Lend", Any)!.Invoke(_foe.Debt, new object[] { _me, _me.Usury.Limit(1) * 0.4f, _world.Tick });
        Step(1);
        MarkView owed = Only(MarkKind.Debt, _foe), ledger = Only(MarkKind.Ledger, _me);
        Assert.That((owed.Amount, owed.Of, owed.Until), Is.EqualTo((40, 100, (uint)_foe.Debt.LapsesAt)).Within(1));
        Assert.That((ledger.Amount, ledger.Of, ledger.Until), Is.EqualTo((owed.Amount, 100, 0u)));
        var scene = new MarksScene();
        scene.Update(Sent(TeamId.Team2), _world.Tick);
        Assert.That(Enumerable.Range(0, scene.Count).Select(i => (scene[i].Unit, scene[i].Picture)), Is.EquivalentTo(new[] { (_foe.Id, "ambrose.handful_of_coin"), (_me.Id, "ambrose.call_it_in") }));
        Assert.That((scene[0].Share, scene[1].Share), Is.EqualTo((owed.Amount * 0.01f, owed.Amount * 0.01f)).Within(1e-4f));
        Assert.That(new ClientSelf(Content, Wire).Fill(wire, Sent(_me.Team), _me.Id), Is.True);
        Assert.That(wire.LentOut, Is.EqualTo(owed.Amount * 0.01f).Within(1e-4f));
    }

    [Test]
    public void Who_is_not_seen_has_no_marks_for_the_enemy()
    {
        Stand("claimant.wren");
        Do("wren.vow", _mate);
        _foe.Position = new Vec2(150f, 64f);
        Step(6);
        Assert.That((Marks(Sent(TeamId.Team1)).Length, Marks(Sent(TeamId.Team2)).Length), Is.EqualTo((2, 0)));
    }

    [Test]
    public void A_mark_that_only_waits_costs_one_bit_and_every_change_crosses()
    {
        Stand("claimant.ysolt");
        Snapshot before = Taken(TeamId.Team2);
        Do("ysolt.foretell", _foe);
        Snapshot last = before;
        var sizes = new List<int>();
        foreach (Action change in new Action[]
        {
            () => { }, () => { }, () => _world.Combat.Deal(_me, _foe, global::HollowCrown.Sim.Combat.DamageType.True, 40f),
            () => typeof(ProphecyState).GetMethod("Clear", Any)!.Invoke(_foe.Prophecy, null),
        })
        {
            Step(1);
            change();
            Snapshot now = Taken(TeamId.Team2), got = new Snapshot();
            var w = new BitWriter(Buffer);
            Assert.That(now.WriteDelta(w, last), Is.True);
            sizes.Add(w.ByteCount);
            Assert.That(got.TryReadDelta(new BitReader(Buffer, w.ByteCount), last, Wire), Is.True);
            Assert.That((got.ContentEquals(now), got.MarkCount), Is.EqualTo((true, now.MarkCount)));
            last = now;
        }
        Assert.That(sizes[0] - sizes[1], Is.InRange(4, 12), "the mark itself, once");
    }

    [Test]
    public void Forged_marks_are_refused_and_each_part_counts()
    {
        Stand("claimant.ysolt");
        Assert.That(Forged(1, 3, 100, 30), Is.True, "the forger writes a valid mark");
        Assert.That(Forged(Last, 3, 100, 30), Is.True, "the last kind there is");
        Assert.That(Forged(Last + 1, 3, 100, 30), Is.False, "a kind there is not");
        Assert.That(Forged(1, 101, 100, 30), Is.False, "more than all");
        Assert.That(Forged(1, 3, uint.MaxValue, 30), Is.False);
        Assert.That(Forged(1, 3, 100, 0), Is.False, "over already");
        Assert.That(Forged(1, 3, 100, uint.MaxValue - 50), Is.False, "past the last tick there is");
        Assert.That(Forged(1, 3, 100, 30, count: 64), Is.False, "too many");

        Do("ysolt.foretell", _foe);
        Snapshot one = Taken(TeamId.Team2);
        var fields = typeof(Snapshot).GetField("_marks", Any)!;
        foreach ((string field, object other) in new (string, object)[]
                 { ("Unit", _me.Id), ("Kind", MarkKind.Vow), ("Amount", 7), ("Of", 9), ("Until", 5u), ("Place", new Vec2(1f, 1f)), ("Other", _me.Id) })
        {
            Snapshot two = Taken(TeamId.Team2);
            Assert.That(two.ContentEquals(one), Is.True);
            var marks = (MarkView[])fields.GetValue(two)!;
            object boxed = marks[0];
            typeof(MarkView).GetField(field)!.SetValue(boxed, other);
            marks[0] = (MarkView)boxed;
            Assert.That(two.ContentEquals(one), Is.False, field);
        }
    }

    private const int Last = (int)MarkKind.Festering;

    private static bool Forged(int kind, uint amount, uint of, uint left, int count = 1)
    {
        var w = new BitWriter(Buffer);
        w.WriteBits((uint)MessageType.Snapshot, 8);
        w.WriteVarUInt(100);
        w.WriteBits(0, 16);
        w.WriteRanged(1, 1, 2);
        w.WriteRanged(0, 0, 3);
        w.WriteRanged(0, 0, 2);
        w.WriteBool(true);
        w.WriteBool(false);
        SnapshotNewsTests.WriteNoNews(w);
        w.WriteRanged(0, 0, Snapshot.MaxLanterns);
        w.WriteRanged(0, 0, Snapshot.MaxWalls);
        w.WriteVarBits((uint)count, 4);
        for (int i = 0; i < count; i++)
        {
            w.WriteRanged(3, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt(1);
            w.WriteBits((uint)kind, 6);
            w.WriteVarBits(amount, 4);
            w.WriteVarBits(of, 4);
            w.WriteBool(true);
            w.WriteVarBits(left, 4);
            if (kind == (int)MarkKind.Hour) for (int c = 0; c < 2; c++) w.WriteQuantized(10, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
            if (kind == (int)MarkKind.Tied) w.WriteBool(false);
        }
        w.WriteVarBits(0, 4); // no strikes
        w.WriteVarBits(0, 4); // no casts
        w.WriteRanged(0, 0, Snapshot.MaxUnits);
        w.WriteRanged(0, 0, Snapshot.MaxProjectiles);
        w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(0, 0, Snapshot.MaxClaimants);
        var s = new Snapshot();
        bool read = s.TryRead(new BitReader(Buffer, w.ByteCount), Wire);
        Assert.That(s.MarkCount, Is.EqualTo(read ? count : 0));
        return read;
    }

    [Test]
    public void Every_kind_has_a_picture_and_a_colour_of_its_own()
    {
        var kinds = (MarkKind[])Enum.GetValues(typeof(MarkKind));
        Assert.That(kinds.Select(MarksScene.PictureOf).Distinct().Count(), Is.EqualTo(kinds.Length));
        foreach (MarkKind kind in kinds)
        {
            Assert.That(Picture.Of(MarksScene.PictureOf(kind)), Is.Not.Null, kind.ToString());
            Assert.That(MarksScene.ColourOf(kind), Is.Not.EqualTo(EffectLooks.NoColour), kind.ToString());
        }
        var empty = new MarksScene();
        empty.Update(null, 0);
        Assert.That(empty.Count, Is.Zero);
    }
}
