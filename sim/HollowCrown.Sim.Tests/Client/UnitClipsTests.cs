using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Which clip shows what a unit does, and where in it (docs/THEME.md §5).</summary>
public class UnitClipsTests
{
    private const double Frame = 1 / 60.0;
    private static readonly ClipSet Set = ClipSet.Vesper;

    private UnitClips _clips = null!;
    private SceneUnit _unit;
    private double _now;
    private float _size;

    [SetUp]
    public void SetUp()
    {
        _clips = new UnitClips();
        _unit = new SceneUnit { Id = new UnitId(3, 1), Kind = UnitKind.Claimant };
        _now = 100;
        _size = 1f;
    }

    /// <summary>One frame, its act a frame older, walking at <paramref name="speed"/> metres a second.</summary>
    private ClipPose Next(float speed = 0f)
    {
        _now += Frame;
        _unit.Position += new Vec2((float)(speed * Frame), 0f);
        if (_unit.Act != ActKind.None) _unit.ActAge += (float)Frame;
        return Now();
    }

    private ClipPose Now()
    {
        _clips.Begin(_now);
        return _clips.Pose(in _unit, Set, _size);
    }

    private ClipPose Run(double seconds, float speed = 0f)
    {
        ClipPose pose = default;
        for (int i = 0; i < (int)Math.Round(seconds / Frame); i++) pose = Next(speed);
        return pose;
    }

    private void Begin(ActKind act, int slot = 0, float windup = 0f, float age = 0f)
    {
        _unit.Act = act;
        _unit.ActSlot = slot;
        _unit.ActWindup = windup;
        _unit.ActAge = age;
    }

    [Test]
    public void One_who_does_nothing_stands_and_breathes()
    {
        var times = new List<float>();
        for (int i = 0; i < 300; i++)
        {
            ClipPose pose = Next();
            Assert.That((pose.Clip, pose.Weight, pose.Shown), Is.EqualTo((Clip.Idle, 1f, true)));
            Assert.That(pose.Time, Is.InRange(0f, Set[Clip.Idle].Length));
            times.Add(pose.Time);
        }
        Assert.That(times.Max() - times.Min(), Is.GreaterThan(2.2f), "all of the clip, round and round");
        _unit.Id = new UnitId(4, 1);
        Assert.That(Math.Abs(Now().Time - times[^1]), Is.GreaterThan(0.05f), "a neighbour breathes in its own time");
    }

    /// <summary>One round of the run a stride of ground, at any speed; speed is evened out, so a frame without a step stops nobody.</summary>
    [TestCase(2f, 1f)]
    [TestCase(3.3f, 1f)]
    [TestCase(3.3f, 1.2f)]
    [TestCase(3.3f, 0.8f)]
    [TestCase(6f, 1f)]
    public void A_run_goes_round_with_the_ground_covered(float speed, float size)
    {
        _size = size;
        Run(0.5);
        Assert.That(Run(0.5, speed).Clip, Is.EqualTo(Clip.Run));
        float before = Next(speed).Time, round = 0f, ground = 0f;
        for (int i = 0; i < 120; i++)
        {
            ClipPose pose = Next(i % 2 == 0 ? 2 * speed : 0f); // new places come every second frame
            ground += i % 2 == 0 ? (float)(2 * speed * Frame) : 0f;
            Assert.That(pose.Clip, Is.EqualTo(Clip.Run), $"frame {i}");
            round += (pose.Time - before + Set[Clip.Run].Length) % Set[Clip.Run].Length;
            before = pose.Time;
        }
        Assert.That(round / Set[Clip.Run].Length, Is.EqualTo(ground / (Set.Stride * size)).Within(0.01), "the bigger, the longer the stride");
        Assert.That(Run(0.3).Clip, Is.EqualTo(Clip.Idle), "and stands when it stops");
    }

    [Test]
    public void A_creep_is_no_run_and_a_jump_home_neither()
    {
        Assert.That(Run(1, 0.6f).Clip, Is.EqualTo(Clip.Idle));
        Run(1, 3f);
        Assert.That(Run(0.5, 0.6f).Clip, Is.EqualTo(Clip.Run), "one that runs already goes on until it all but stands");
        Run(1);
        _unit.Position = new Vec2(80, 80);
        _unit.Snapped = true;
        Assert.That(Next().Clip, Is.EqualTo(Clip.Idle));
        _unit.Snapped = false;
        Assert.That(Next().Clip, Is.EqualTo(Clip.Idle));
    }

    /// <summary>Whatever the attack speed, the clip's blow is seen as the blow falls, and the rest goes on at that pace.</summary>
    [TestCase(0.1f)]
    [TestCase(8f / 30f)]
    [TestCase(0.6f)]
    public void An_attacks_blow_is_seen_when_it_falls(float windup)
    {
        Next();
        ClipTiming attack = Set[Clip.Attack];
        float cycle = attack.Length * windup / attack.Blow;
        for (float share = 0.02f; share < 1f; share += 0.02f)
        {
            Begin(ActKind.Attack, windup: windup, age: cycle * share);
            ClipPose pose = Now();
            Assert.That(pose.Clip, Is.EqualTo(Clip.Attack));
            Assert.That(pose.Time, Is.EqualTo(attack.Length * share).Within(1e-4));
        }
        Begin(ActKind.Attack, windup: windup, age: cycle * 1.01f);
        Assert.That(Now().Clip, Is.EqualTo(Clip.Idle), "and then it is over");
    }

    [Test]
    public void An_attack_that_lands_at_once_begins_at_its_blow()
    {
        Next();
        Begin(ActKind.Attack);
        Assert.That(Now().Time, Is.EqualTo(Set[Clip.Attack].Blow).Within(1e-5));
        Begin(ActKind.Attack, age: 0.2f);
        Assert.That(Now().Time, Is.EqualTo(Set[Clip.Attack].Blow + 0.2f).Within(1e-5));
    }

    [Test]
    public void Walking_away_breaks_off_what_follows_a_blow_but_not_the_wind_up()
    {
        Run(0.5, 3.3f);
        Begin(ActKind.Attack, windup: 0.3f, age: 0.1f);
        Assert.That(Next(3.3f).Clip, Is.EqualTo(Clip.Attack), "it has only just stopped");
        Run(0.1);
        Assert.That(Run(0.2, 3.3f).Clip, Is.EqualTo(Clip.Run));
    }

    [TestCase(0, Clip.Q)]
    [TestCase(1, Clip.W)]
    [TestCase(2, Clip.E)]
    [TestCase(3, Clip.R)]
    [TestCase(8, Clip.Q)]
    [TestCase(9, Clip.E)]
    [TestCase(10, Clip.W)]
    public void Each_ability_has_its_clip_to_its_end(int slot, Clip clip)
    {
        Next();
        Begin(ActKind.Cast, slot);
        Assert.That((Now().Clip, Now().Time), Is.EqualTo((clip, 0f)));
        Begin(ActKind.Cast, slot, age: Set[clip].Length - 0.01f);
        Assert.That(Now().Time, Is.EqualTo(Set[clip].Length - 0.01f).Within(1e-5));
        Begin(ActKind.Cast, slot, age: Set[clip].Length + 0.01f);
        Assert.That(Now().Clip, Is.EqualTo(Clip.Idle));
    }

    [Test]
    public void A_slot_without_a_clip_shows_nothing_new()
    {
        Next();
        foreach (int slot in new[] { 4, 5, 6, 7 })
        {
            Begin(ActKind.Cast, slot);
            Assert.That(Now().Clip, Is.EqualTo(Clip.Idle));
        }
    }

    [Test]
    public void A_cast_on_the_walk_is_seen_and_the_walk_taken_up_again()
    {
        Run(0.5, 3.3f);
        Begin(ActKind.Cast, 0);
        Assert.That(Run(0.2, 3.3f).Clip, Is.EqualTo(Clip.Q));
        Assert.That(Run(0.1, 3.3f).Clip, Is.EqualTo(Clip.Run));
    }

    [TestCase(ActKind.Attack)]
    [TestCase(ActKind.Cast)]
    public void Whoever_strikes_or_casts_on_the_way_runs_below_the_waist(ActKind act)
    {
        Assert.That(Run(0.5, 3.3f).Legs, Is.Zero, "all of it runs");
        Begin(act, 0, windup: 0.4f);
        float before = 0f, into = 0f;
        for (int i = 0; i < 6; i++)
        {
            ClipPose p = Next(2f);
            Assert.That(p.Clip, Is.Not.EqualTo(Clip.Run));
            Assert.That(p.Legs, Is.GreaterThan(before));
            Assert.That(p.LegsTime, Is.Not.EqualTo(into));
            (before, into) = (p.Legs, p.LegsTime);
        }
        Assert.That(before, Is.EqualTo(1f).Within(1e-3f), "gone over to in a tenth of a second");
        Assert.That(Run(0.3, 0f).Legs, Is.Zero, "it stands");
        _unit.Act = ActKind.None;
        Run(0.5, 3.3f);
        Begin(act, 0, windup: 0.3f);
        Run(0.2, 3.3f);
        Assert.That(Run(0.25, 3.3f).Clip, Is.EqualTo(Clip.Run));
        Assert.That(Now().Legs, Is.Zero, "and all of it runs again");
        Begin(ActKind.Recall);
        Assert.That(Run(0.2, 3.3f).Legs, Is.Zero, "pushed along in a channel, it does not");
    }

    /// <summary>A cast with a wind-up holds the clip's first part to its end; what follows goes at the clip's own pace.</summary>
    [Test]
    public void A_wind_up_stretches_a_casts_clip_to_its_blow()
    {
        ClipTiming[] timings = Enumerable.Range(0, ClipSet.Count).Select(i => new ClipTiming(1f, i == (int)Clip.R ? 0.4f : 0f)).ToArray();
        var set = new ClipSet(2f, timings);
        ClipPose At(float age)
        {
            Begin(ActKind.Cast, 3, windup: 0.8f, age: age);
            _clips.Begin(_now += Frame);
            return _clips.Pose(in _unit, set);
        }
        At(0f);
        Assert.That(At(0.4f).Time, Is.EqualTo(0.2f).Within(1e-5));
        Assert.That(At(0.8f).Time, Is.EqualTo(0.4f).Within(1e-5));
        Assert.That(At(1.1f).Time, Is.EqualTo(0.7f).Within(1e-5));
        Assert.That(At(1.41f).Clip, Is.EqualTo(Clip.Idle));
        for (float age = 0f; age < 0.8f; age += (float)Frame) // pushed along meanwhile
        {
            _unit.Position += new Vec2((float)(3 * Frame), 0f);
            Assert.That(At(age).Clip, Is.EqualTo(Clip.R), $"to its end, {age} s in");
        }
        _unit.Position += new Vec2((float)(3 * Frame), 0f);
        Assert.That(At(0.9f).Clip, Is.EqualTo(Clip.Run));
        for (int i = 0; i < 30; i++) At(1f);
        Begin(ActKind.Cast, 0, windup: 0.8f, age: 0.5f);
        Assert.That(_clips.Pose(in _unit, set).Time, Is.Zero, "a clip that begins at its blow waits for it");
        Begin(ActKind.Attack, windup: 0.5f, age: 0.7f);
        Assert.That(_clips.Pose(in _unit, set).Time, Is.EqualTo(0.2f).Within(1e-5), "and goes on from it");
    }

    [Test]
    public void Channels_go_round_by_their_own_clock()
    {
        Next();
        Begin(ActKind.Recall, age: 5f);
        Assert.That((Now().Clip, Now().Time), Is.EqualTo((Clip.Recall, 1f)));
        Begin(ActKind.Claim, age: 2.5f);
        Assert.That((Now().Clip, Now().Time), Is.EqualTo((Clip.Claim, 0.5f)));
    }

    [Test]
    public void A_stun_goes_before_anything_and_death_before_a_stun()
    {
        Next();
        Begin(ActKind.Attack, windup: 0.3f, age: 0.1f);
        _unit.Stunned = true;
        Assert.That(Now().Clip, Is.EqualTo(Clip.Stunned));
        _unit.Dead = true;
        Assert.That(Next().Clip, Is.EqualTo(Clip.Death));
    }

    [Test]
    public void The_fallen_lies_a_while_is_taken_away_and_stands_again_when_it_returns()
    {
        Next();
        _unit.Dead = true;
        Assert.That(Next().Time, Is.EqualTo(0f));
        Assert.That(Run(0.5).Time, Is.EqualTo(0.5f).Within(1e-3));
        ClipPose down = Run(1);
        Assert.That((down.Time, down.Shown), Is.EqualTo((Set[Clip.Death].Length, true)), "it stays down");
        ClipPose lain = Run(Topple.LiesSeconds - 0.3); // 1.5 s are over, 1.3 of them its clip
        Assert.That((lain.Sunk, lain.Shown), Is.EqualTo((0f, true)));
        ClipPose sinks = Run(0.1 + Topple.SinksSeconds / 2);
        Assert.That(sinks.Sunk, Is.EqualTo(0.5f).Within(0.05f), "into the ground");
        Assert.That(sinks.Shown, Is.True);
        Assert.That(Run(Topple.SinksSeconds / 2 + 0.1).Shown, Is.False);
        Assert.That(Run(20).Shown, Is.False);
        _unit.Dead = false;
        ClipPose back = Next();
        Assert.That((back.Clip, back.Weight, back.Shown, back.Sunk), Is.EqualTo((Clip.Idle, 1f, true, 0f)), "no rising from the ground");
        _unit.Dead = true;
        Assert.That(Next().Time, Is.EqualTo(0f), "and can fall again");
    }

    [Test]
    public void One_first_seen_dead_fell_long_ago()
    {
        _unit.Dead = true;
        ClipPose pose = Now();
        Assert.That((pose.Clip, pose.Time, pose.Shown), Is.EqualTo((Clip.Death, Set[Clip.Death].Length, false)));
    }

    [Test]
    public void One_clip_goes_over_into_the_next()
    {
        ClipPose idle = Run(1);
        Begin(ActKind.Cast, 1);
        ClipPose first = Next();
        Assert.That((first.Clip, first.From, first.FromTime, first.Weight), Is.EqualTo((Clip.W, Clip.Idle, idle.Time, 0f)));
        ClipPose half = Run(0.05);
        Assert.That(half.Weight, Is.EqualTo(0.5f).Within(1e-3));
        Assert.That(half.FromTime, Is.EqualTo(idle.Time), "the one before stands still meanwhile");
        Assert.That(Run(0.06).Weight, Is.EqualTo(1f));
        Begin(ActKind.Cast, 2);
        Assert.That((Next().Clip, Now().From), Is.EqualTo((Clip.E, Clip.W)));
    }

    [Test]
    public void A_new_unit_in_a_slot_has_no_past()
    {
        Run(1, 3.3f);
        _unit.Id = new UnitId(3, 2);
        _unit.Position = new Vec2(50, 50);
        ClipPose pose = Next();
        Assert.That((pose.Clip, pose.From, pose.Weight), Is.EqualTo((Clip.Idle, Clip.Idle, 1f)));
        _unit.Id = new UnitId(3, 3);
        Begin(ActKind.Cast, 3);
        pose = Next();
        Assert.That((pose.Clip, pose.From, pose.Weight), Is.EqualTo((Clip.R, Clip.R, 1f)), "come into sight in the middle of something");
    }

    [Test]
    public void Two_frames_at_one_moment_change_nothing()
    {
        ClipPose pose = Run(1, 3.3f);
        Assert.That(Now(), Is.EqualTo(pose));
    }

    [Test]
    public void Showing_a_unit_allocates_nothing()
    {
        Run(0.1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) { Begin((ActKind)(i / 100 % 5), i / 10 % 4, 0.2f, i % 100 * 0.02f); Next(i % 200 < 100 ? 3f : 0f); }
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void Bad_timings_are_refused()
    {
        Assert.That(() => new ClipTiming(0f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => new ClipTiming(1f, 1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => new ClipTiming(1f, -0.1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => new ClipSet(2f, new ClipTiming(1f)), Throws.ArgumentException);
        Assert.That(() => new ClipSet(0f, new ClipTiming[ClipSet.Count]), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(ClipSet.ByUnit.Keys, Is.SubsetOf(Bodies().Select(b => b.Id)));
    }

    [Test]
    public void Every_Claimant_has_a_model()
    {
        Assert.That(Bodies().Select(b => b.Id), Is.SubsetOf(ClipSet.ByUnit.Keys), "each of its bodies");
    }

    /// <summary>Everybody who is to be drawn, and whose abilities they show.</summary>
    private static System.Collections.Generic.IEnumerable<(string Id, global::HollowCrown.Sim.Claimants.ClaimantDefinition Who)> Bodies()
    {
        var all = Setup.MatchFactoryTests.Content().Claimants;
        for (int i = 0; i < all.Count; i++)
        {
            yield return (all[i].Id, all[i]);
            if (all[i].Bodies is { Likeness: null } bodies) foreach (var other in bodies.Others) yield return (other.Id, all[i]); // a likeness is drawn as she is
        }
    }

    /// <summary>An ability's clip shows its blow when the server lets it fall: at the end of its wind-up, or at once.</summary>
    [Test]
    public void Every_clip_strikes_when_its_ability_does()
    {
        foreach ((string id, ClipSet set) in ClipSet.ByUnit)
        {
            var who = Bodies().First(b => b.Id == id).Who;
            var abilities = who.Abilities;
            // What two keys make borrows a movement: Q's, E's and W's in turn. Its wind-up is drawn out to the ability's, but not beyond twice as long.
            for (int pair = 0; pair < who.Pairs.Length; pair++)
                if (who.Pairs[pair].CastTime > 0f)
                    Assert.That(set[new[] { Clip.Q, Clip.E, Clip.W }[pair]].Blow, Is.InRange(who.Pairs[pair].CastTime / 2f, who.Pairs[pair].CastTime * 1.5f), $"{id}, pair {pair}");
            for (int slot = 0; slot < 4; slot++)
                Assert.That(set[Clip.Q + (byte)slot].Blow, Is.EqualTo(abilities[slot].CastTime).Within(0.6f / 30f), $"{id} {Clip.Q + (byte)slot}");
            Assert.That(set[Clip.Attack].Blow, Is.GreaterThan(0f), id);
        }
    }
}
