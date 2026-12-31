using System;
using System.Linq;
using HollowCrown.Client;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Playtest (12): which layers of the music play when, and what makes room for what (docs/THEME.md §6).</summary>
public class MusicSceneTests
{
    private static string Playing(MusicScene m, float above = 0.02f) =>
        string.Join(" ", Enum.GetValues<MusicLayer>().Where(l => m.Gain(l) > above));

    private static MusicScene After(float seconds, bool inMatch = true, bool dead = false, double at = 60, float fight = 0, BarSide crown = BarSide.Neutral, MusicScene? m = null)
    {
        m ??= new MusicScene();
        for (float t = 0; t < seconds; t += 0.02f) m.Update(0.02f, inMatch, dead, at, fight, crown);
        return m;
    }

    [Test]
    public void The_music_follows_the_match()
    {
        Assert.That(Playing(After(10)), Is.EqualTo("Wind Drone Plucks"));
        Assert.That(Playing(After(10, inMatch: false, at: 2000, fight: 1, crown: BarSide.Ally)), Is.EqualTo("Wind Drone Plucks"));
        Assert.That(Playing(After(10, fight: 1), 0.2f), Is.EqualTo("Wind Drone Fight"));
        Assert.That(Playing(After(10, at: 1199.9)), Is.EqualTo("Wind Drone Plucks"));
        Assert.That(Playing(After(10, at: 1200)), Is.EqualTo("Wind Drone Plucks Late"));
        Assert.That(Playing(After(10, at: 1300, crown: BarSide.Enemy)), Is.EqualTo("Wind Drone Plucks Late CrownTheirs"), "minor");
        Assert.That(Playing(After(10, at: 1300, crown: BarSide.Ally)), Is.EqualTo("Wind Drone Plucks Late CrownOurs"), "major");
        Assert.That(Playing(After(10, dead: true, fight: 1)), Is.EqualTo("Wind Drone"));
        Assert.That(After(10, dead: true).Gain(MusicLayer.Drone), Is.LessThan(0.5f));
        Assert.That(Enum.GetValues<MusicLayer>().Select(MusicScene.Name), Is.Unique);
        Assert.That(Enum.GetValues<MusicLayer>(), Has.Length.EqualTo(MusicScene.Layers));
    }

    [Test]
    public void It_goes_into_a_fight_quickly_and_everything_else_glides()
    {
        MusicScene m = After(8);
        float before = m.Gain(MusicLayer.Plucks);
        m.Update(0.1f, true, false, 60, 1f, BarSide.Neutral);
        Assert.That(m.Gain(MusicLayer.Fight), Is.EqualTo(0.1f / MusicScene.QuickSeconds).Within(1e-4f));
        Assert.That(before - m.Gain(MusicLayer.Plucks), Is.EqualTo(0.1f / MusicScene.SlowSeconds).Within(1e-4f));
        After(3, fight: 1, m: m);
        Assert.That(m.Gain(MusicLayer.Fight), Is.EqualTo(1f));
        m.Update(0.1f, true, false, 60, 0f, BarSide.Neutral);
        Assert.That(m.Gain(MusicLayer.Fight), Is.EqualTo(1f - 0.1f / MusicScene.SlowSeconds).Within(1e-4f));
        m.Update(-5f, true, false, 60, 0f, BarSide.Neutral);
        Assert.That(m.Gain(MusicLayer.Fight), Is.EqualTo(1f - 0.1f / MusicScene.SlowSeconds).Within(1e-4f));
        Assert.That(After(8, crown: BarSide.Enemy, m: After(8, crown: BarSide.Ally)).Gain(MusicLayer.CrownOurs), Is.Zero, "never both thirds for long");
    }

    /// <summary>"The background music is a bit annoying": the same minute of it went round some twenty-five times a match.</summary>
    [Test]
    public void A_tune_is_heard_in_one_round_of_three_and_each_in_its_turn()
    {
        var m = new MusicScene();
        var heard = new System.Collections.Generic.List<string>();
        for (int round = 0; round < 10; round++)
        {
            for (float at = 0.02f; at < 58f; at += 0.5f)
            {
                m.Turn(at);
                m.Update(0.5f, true, false, 60, 0f, BarSide.Neutral);
                if (at > 6f) Assert.That(m.Round, Is.EqualTo(round));
            }
            heard.Add(Playing(m));
        }
        string[] first = heard.Take(9).ToArray();
        Assert.That(first, Is.EqualTo(new[] { "Wind Drone Plucks", "Wind Drone", "Wind Drone", "Wind Drone SecondPlucks", "Wind Drone", "Wind Drone", "Wind Drone ThirdPlucks", "Wind Drone", "Wind Drone" }));
        Assert.That(heard[9], Is.EqualTo(heard[0]));
        m.Turn(57.6f);
        m.Turn(57.6f);
        Assert.That(m.Round, Is.EqualTo(9), "no time has passed");
    }

    [Test]
    public void The_lower_makes_room_for_the_higher()
    {
        var room = new SoundRoom();
        SoundRank[] ranks = Enum.GetValues<SoundRank>();
        Assert.That(ranks.Select(room.For), Is.All.EqualTo(1f));
        room.Heard(SoundRank.Levy);
        room.Heard(SoundRank.Ally);
        Assert.That(ranks.Select(room.For), Is.All.EqualTo(1f), "those are not worth it");
        room.Heard(SoundRank.Mine);
        Assert.That(ranks.Select(room.For), Is.EqualTo(new[] { 0.7f, 0.7f, 0.7f, 0.7f, 1f, 1f }));
        room.Heard(SoundRank.Danger);
        Assert.That(ranks.Select(room.For), Is.EqualTo(new[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 1f }));
        room.Update(SoundRoom.HoldSeconds);
        Assert.That(room.For(SoundRank.Levy), Is.EqualTo(0.5f).Within(1e-4f), "held");
        room.Update(SoundRoom.BackSeconds / 2);
        Assert.That(room.For(SoundRank.Levy), Is.EqualTo(0.75f).Within(1e-4f));
        room.Update(1f);
        Assert.That(ranks.Select(room.For), Is.All.EqualTo(1f));
    }
}
