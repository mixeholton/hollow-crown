using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Cecily, the Organist: three notes make the chord of her great organ (docs/BLUEPRINT.md §13).</summary>
public class CecilyTests
{
    private const int Low = 0, Middle = 1, High = 2, Organ = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.cecily");

    private void Play(params OrganNote[] notes)
    {
        foreach (OrganNote note in notes) typeof(ChordState).GetMethod("Play", Any)!.Invoke(_rig.Me.Chord, new object[] { note });
    }

    /// <summary>What the organ does to an enemy and to a friend in it after these notes.</summary>
    private (float Hurt, long Stunned, float Shield) Sound(params OrganNote[] notes)
    {
        SetUp();
        Unit foe = _rig.Foe(4f), friend = _rig.Friend(5f);
        foe.Stats.SetBase(StatId.Resist, 0);
        Play(notes);
        _rig.Land("cecily.full_organ", _rig.Me, foe);
        long stunned = 0;
        for (int i = 0; i < foe.Statuses.Count; i++) if (foe.Statuses.At(i).Kind == StatusKind.Stun) stunned = foe.Statuses.At(i).ExpiresAt - _rig.World.Tick;
        return (5000f - foe.Health, stunned, friend.Shields.Total);
    }

    [Test]
    public void Each_ability_is_a_note_and_the_fourth_drives_out_the_first()
    {
        ChordState chord = _rig.Me.Chord;
        Assert.That(chord.Count, Is.Zero);
        _rig.Cast(Low, V(5f));
        _rig.Run(8);
        _rig.Cast(Middle, V(5f));
        _rig.Run(8);
        _rig.Cast(High, _rig.Me.Position);
        _rig.Run(8);
        Assert.That((chord.First, chord.Second, chord.Third, chord.Count), Is.EqualTo((OrganNote.Low, OrganNote.Middle, OrganNote.High, 3)));
        Play(OrganNote.High);
        Assert.That((chord.First, chord.Second, chord.Third), Is.EqualTo((OrganNote.Middle, OrganNote.High, OrganNote.High)));
        Assert.That((chord.Of(OrganNote.Low), chord.Of(OrganNote.Middle), chord.Of(OrganNote.High)), Is.EqualTo((0, 1, 2)));
    }

    [Test]
    public void The_chord_is_of_the_notes_played()
    {
        float plain = Sound().Hurt;
        Assert.That(plain, Is.EqualTo(120f).Within(0.01f), "without a note it is only loud");
        Assert.That(Sound(OrganNote.Low), Is.EqualTo((190f, 0L, 0f)).Within(0.01f));
        Assert.That(Sound(OrganNote.Low, OrganNote.Low, OrganNote.Low), Is.EqualTo((350f, 0L, 0f)).Within(0.01f));
        Assert.That(Sound(OrganNote.Middle, OrganNote.Middle), Is.EqualTo((120f, 33L, 0f)).Within(0.01f));
        Assert.That(Sound(OrganNote.High, OrganNote.High, OrganNote.High), Is.EqualTo((120f, 0L, 270f)).Within(0.01f));
        Assert.That(Sound(OrganNote.High, OrganNote.Low, OrganNote.Middle), Is.EqualTo((190f, 18L, 80f)).Within(0.01f), "one of each");
    }

    [Test]
    public void Once_sounded_the_notes_are_gone()
    {
        Sound(OrganNote.Low, OrganNote.Low, OrganNote.Middle);
        Assert.That(_rig.Me.Chord.Count, Is.Zero);
        Play(OrganNote.Low);
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That(_rig.Me.Chord.Count, Is.Zero, "nor does she take any with her into death");
    }

    [Test]
    public void The_organ_reaches_where_she_aims_it_after_a_breath()
    {
        Unit foe = _rig.Foe(8f), near = _rig.Foe(2f);
        Play(OrganNote.Middle);
        _rig.Cast(Organ, V(8f));
        _rig.Run(8);
        Assert.That(foe.Health, Is.EqualTo(5000f));
        _rig.Run(10);
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.Stun), near.Health), Is.EqualTo((true, true, 5000f)));
    }

    [Test]
    public void The_pipe_goes_through_four_the_voice_falls_late_and_the_reed_guards()
    {
        Unit[] row = Enumerable.Range(0, 5).Select(i => _rig.Foe(3f + i)).ToArray();
        _rig.Cast(Low, V(8f));
        _rig.Run(25);
        Assert.That(row.Select(u => u.Health < 5000f), Is.EqualTo(new[] { true, true, true, true, false }));
        _rig.Cast(Middle, V(7f));
        _rig.Run(12);
        Assert.That(row[4].Health, Is.EqualTo(5000f), "time to step aside");
        _rig.Run(12);
        Assert.That((row[4].Health < 5000f, _rig.Has(row[4], StatusKind.Slow)), Is.EqualTo((true, true)));
        float speed = _rig.Me.Stats.Get(StatId.MoveSpeed);
        _rig.Cast(High, _rig.Me.Position);
        _rig.Run(2);
        Assert.That((_rig.Me.Shields.Total > 50f, _rig.Me.Stats.Get(StatId.MoveSpeed) > speed), Is.EqualTo((true, true)));
    }
}
