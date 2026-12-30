using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M10: the tutorial, played in a practice match by a pupil who does as it says.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class LessonsTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private readonly MatchSession _match = PracticeGround.Create(Content, MatchConfig.Standard(3, 3));
    private readonly WireContent _wire = new WireContent(Content);
    private readonly Snapshot _snapshot = new Snapshot();
    private readonly OwnHud _hud;
    private readonly PracticeHud _practice = new PracticeHud();
    private readonly Lessons _lessons = new Lessons(Content);

    public LessonsTests()
    {
        _hud = new OwnHud(Content, _wire);
        Ticks(1);
    }

    private Unit Me => _match.Team1[0];
    private Unit Foe => _match.Team2[0];

    private void Ticks(int ticks)
    {
        for (int t = 0; t < ticks; t++)
        {
            _match.Match.Step();
            _snapshot.Capture(_match.World, TeamId.Team1, _wire);
            _hud.Update(_snapshot, Me.Id);
            _practice.Update(_snapshot, Me.Id);
            _lessons.Update(_snapshot, _hud);
        }
    }

    private void Do(Command command) => _match.World.Commands.Enqueue(command);

    /// <summary>Until this lesson is done; <paramref name="each"/> is what the pupil does meanwhile.</summary>
    private void Until(Lesson lesson, int seconds, Action? each = null)
    {
        Assert.That(_lessons.Now, Is.EqualTo(lesson));
        for (int t = 0; t < seconds * 30 && !_lessons.IsDone; t++)
        {
            if (t % 15 == 0) each?.Invoke();
            Ticks(1);
        }
        Assert.That((_lessons.Now, _lessons.IsDone, _lessons.Progress), Is.EqualTo((lesson, true, _lessons.Goal)), $"{lesson} at {_match.World.TimeSeconds:0} s");
        Ticks((int)(Lessons.PraiseSeconds * 30) + 1);
        Assert.That((_lessons.Now, _lessons.IsDone, _lessons.Progress), Is.EqualTo((lesson + 1, false, 0)), "and on to the next");
    }

    private void SkipTo(Lesson lesson)
    {
        while (_lessons.Now != lesson) _lessons.Skip();
    }

    private Unit? Nearest(Func<Unit, bool> which)
    {
        Unit? best = null;
        foreach (Unit u in _match.World.Units)
            if (u.Team == TeamId.Team2 && !u.IsDead && which(u) && (best == null || Vec2.DistanceSquared(u.Position, Me.Position) < Vec2.DistanceSquared(best.Position, Me.Position))) best = u;
        return best;
    }

    [Test]
    public void Who_does_as_it_says_comes_to_the_end()
    {
        var numbers = new List<int>();
        Ticks(60);
        Assert.That((_lessons.Now, _lessons.Progress), Is.EqualTo((Lesson.Walk, 0)), "it waits");
        numbers.Add(_lessons.Number);
        Do(Command.Move(Me.Id, Me.Position + new Vec2(-12f, 0f)));
        Until(Lesson.Walk, 10);
        numbers.Add(_lessons.Number);
        Do(Command.Attack(Me.Id, Foe.Id));
        Until(Lesson.Strike, 20);
        Do(Command.LevelUp(Me.Id, 0));
        Until(Lesson.Learn, 2);
        Until(Lesson.Cast, 20, () => Do(Command.Cast(Me.Id, 0, Foe.Position, Foe.Id)));
        Assert.That(_lessons.TakeAsk(_practice), Is.EqualTo(PracticeAsk.LeviesOn));
        Assert.That(_lessons.TakeAsk(_practice), Is.Null, "once");
        Do(Command.Practise(Me.Id, PracticeAsk.LeviesOn));
        Do(Command.Buy(Me.Id, Content.Regalia.Get("regalia.pilgrim_boots").Index));
        Until(Lesson.Buy, 2);
        Do(Command.Practise(Me.Id, PracticeAsk.LastLevel));
        Until(Lesson.LastHits, 150, () =>
        {
            if (Nearest(u => u.Brain.Kind == BrainKind.Levy) is Unit levy) Do(Command.Attack(Me.Id, levy.Id));
        });
        Until(Lesson.Bulwark, 120, () => Do(Command.Attack(Me.Id, Nearest(u => u.Brain.Kind == BrainKind.Bulwark)!.Id)));
        Do(Command.Move(Me.Id, Me.Position + new Vec2(-30f, 0f)));
        Ticks(240);
        Assert.That(_lessons.IsDone, Is.False);
        Do(Command.Recall(Me.Id));
        Until(Lesson.Recall, 20);
        numbers.Add(_lessons.Number);
        Assert.That((_lessons.Now, numbers), Is.EqualTo((Lesson.Over, new List<int> { 1, 2, Lessons.Count })));
        int seen = _lessons.Version;
        Ticks(30);
        _lessons.Skip();
        Assert.That((_lessons.Now, _lessons.Version), Is.EqualTo((Lesson.Over, seen)));
    }

    /// <summary>What happens in a tick of its own; heard twice, as a snapshot that comes again.</summary>
    private void In(Action happens)
    {
        _match.Match.Step();
        happens();
        _snapshot.Capture(_match.World, TeamId.Team1, _wire);
        _hud.Update(_snapshot, Me.Id);
        for (int i = 0; i < 2; i++) _lessons.Update(_snapshot, _hud);
    }

    private void Hits(Unit from, Unit target, float amount = 1f) => In(() => _match.World.Combat.Deal(from, target, DamageType.True, amount));

    [Test]
    public void Only_ones_own_blows_count_and_each_once()
    {
        int seen = _lessons.Version;
        SkipTo(Lesson.Strike);
        Assert.That(_lessons.Version, Is.GreaterThan(seen), "to be drawn anew");
        seen = _lessons.Version;
        Hits(_match.Team1[1], Foe);
        Assert.That((_lessons.Progress, _lessons.Version), Is.EqualTo((0, seen)), "a friend's");
        Hits(Me, Foe);
        Assert.That((_lessons.Progress, _lessons.Version > seen), Is.EqualTo((1, true)));
        Hits(Me, Foe);
        Hits(Me, _match.Team2[1]);
        Assert.That((_lessons.Progress, _lessons.IsDone), Is.EqualTo((3, true)));
        Ticks(30);
        Assert.That((_lessons.Now, _lessons.IsDone), Is.EqualTo((Lesson.Strike, true)), "praised for a moment");
        Ticks(20);
        Assert.That(_lessons.Now, Is.EqualTo(Lesson.Learn));
    }

    [Test]
    public void Gold_is_a_Levys_and_a_Bulwark_is_no_dummy()
    {
        SkipTo(Lesson.LastHits);
        Hits(Me, Foe, 1e6f);
        Assert.That(_lessons.Progress, Is.Zero, "a dummy pays nothing");
        Do(Command.Practise(Me.Id, PracticeAsk.LeviesOn));
        Ticks(75 * 30);
        Unit levy = Nearest(u => u.Brain.Kind == BrainKind.Levy)!;
        Me.Position = levy.Position + new Vec2(-3f, 0f);
        Hits(Me, levy);
        Assert.That(_lessons.Progress, Is.Zero, "it lives");
        Hits(Me, levy, 1e6f);
        Assert.That(_lessons.Progress, Is.EqualTo(1));
        SkipTo(Lesson.Bulwark);
        Hits(Me, _match.Team2[1]);
        Assert.That(_lessons.Progress, Is.Zero);
        Unit bulwark = Nearest(u => u.Brain.Kind == BrainKind.Bulwark && !u.IsInvulnerable)!;
        Me.Position = bulwark.Position + new Vec2(-3f, 0f);
        Ticks(4); // seen
        Hits(Me, bulwark);
        Assert.That(_lessons.Progress, Is.EqualTo(1));
    }

    [Test]
    public void Home_is_ones_own_fountain()
    {
        SkipTo(Lesson.Recall);
        foreach (float x in new[] { 215f, 13f })
        {
            Me.Position = new Vec2(x, 64f);
            Ticks(1);
            Assert.That(_lessons.IsDone, Is.False, x.ToString("0"));
        }
        Me.Position = new Vec2(8f, 64f);
        Ticks(1);
        Assert.That(_lessons.IsDone, Is.True);
    }

    [Test]
    public void A_friends_ability_is_not_ones_own()
    {
        Unit friend = _match.Team1[1];
        Do(Command.LevelUp(friend.Id, 0));
        SkipTo(Lesson.Cast);
        Ticks(1);
        for (int t = 0; t < 90; t++)
        {
            if (t % 15 == 0) Do(Command.Cast(friend.Id, 0, Foe.Position, Foe.Id));
            Ticks(1);
        }
        Assert.That((friend.Abilities[0].ReadyAtTick > 0, _lessons.Now, _lessons.Progress), Is.EqualTo((true, Lesson.Cast, 0)));
    }

    [Test]
    public void It_asks_for_Levies_once_there_is_a_use_for_them_and_none_are_coming()
    {
        SkipTo(Lesson.Cast);
        Assert.That(_lessons.TakeAsk(_practice), Is.Null, "not yet");
        SkipTo(Lesson.Buy);
        Assert.That(_lessons.TakeAsk(new PracticeHud()), Is.Null, "nobody to ask yet");
        Do(Command.Practise(Me.Id, PracticeAsk.LeviesOn));
        Ticks(2);
        Assert.That(_lessons.TakeAsk(_practice), Is.Null, "they come already");
        Do(Command.Practise(Me.Id, PracticeAsk.LeviesOff));
        Ticks(2);
        Assert.That(_lessons.TakeAsk(_practice), Is.Null, "the player sent them away");
        var others = new Lessons(Content);
        while (others.Now != Lesson.Buy) others.Skip();
        Assert.That((others.TakeAsk(new PracticeHud()), others.TakeAsk(_practice), others.TakeAsk(_practice)), Is.EqualTo(((PracticeAsk?)null, (PracticeAsk?)PracticeAsk.LeviesOn, (PracticeAsk?)null)));
    }

    [Test]
    public void What_was_learned_ahead_of_its_lesson_counts_and_a_leap_is_no_walk()
    {
        Do(Command.LevelUp(Me.Id, 1));
        Me.Position += new Vec2(-20f, 0f);
        Ticks(5);
        Assert.That(_lessons.Progress, Is.Zero);
        SkipTo(Lesson.Learn);
        Ticks(1);
        Assert.That(_lessons.IsDone, Is.True);
    }

    [Test]
    public void Every_lesson_has_words_and_names_the_players_own_keys()
    {
        var asked = new List<string>();
        for (; ; _lessons.Skip())
        {
            string said = Lessons.Say(_lessons.Text, key => { asked.Add(key); return "<" + key + ">"; });
            Assert.That((_lessons.Title.Length > 0, said.Length > 40, said.IndexOfAny(new[] { '[', ']' })), Is.EqualTo((true, true, -1)), _lessons.Now.ToString());
            if (_lessons.Now == Lesson.Over) break;
        }
        Assert.That(asked.Where(k => k != "Cancel" && KeyTable.IndexOf(k) < 0), Is.Empty);
        Assert.That(asked, Does.Contain("Shop").And.Contain("Recall").And.Contain("Ability3"));
        Assert.That(Lessons.Say("[Shop] and [Shop]", _ => "P"), Is.EqualTo("P and P"));
    }
}
