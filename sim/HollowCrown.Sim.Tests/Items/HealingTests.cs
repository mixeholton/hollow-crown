using System;
using System.Linq;
using System.Reflection;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>The pieces that heal: who is left alone for a while, and who is nearly down (the owner's note of 2026-12-29).</summary>
public class HealingTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private const int Second = SimInfo.TicksPerSecond;

    private MatchSession _s = null!;
    private Unit _me = null!;

    [SetUp]
    public void SetUp() => Play("claimant.grael");

    /// <summary>One in the open between the lanes, who mends by nothing but what it holds.</summary>
    private void Play(string who)
    {
        _s = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { who }, Team2 = new[] { "claimant.quill" } });
        _me = _s.Team1[0];
        _s.Match.Step();
        for (int b = 0; b < Unit.MaxBodies; b++) if (_me.BodyAt(b) is Unit body) body.Position = new Vec2(12f + b, 77f);
        _me.Stats.SetBase(StatId.HealthRegen, 0f);
    }

    private void Hold(int slot, string id)
    {
        RegaliaDefinition piece = Content.Regalia.Get("regalia." + id);
        typeof(Inventory).GetMethod("Put", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_me.Regalia, new object[] { slot, piece, default(ModifierSource), _s.World.Tick });
    }

    private void Run(double seconds)
    {
        for (int t = 0; t < (int)Math.Round(seconds * Second); t++) _s.Match.Step();
    }

    private float Max => _me.Stats.Get(StatId.MaxHealth);
    private void Strike(float share, Unit? at = null) => _s.World.Combat.Deal(_s.Team2[0], at ?? _me, DamageType.True, share * (at ?? _me).MaxHealth);

    /// <summary>What it got back in so many seconds, as a share of max health.</summary>
    private float Mended(double seconds)
    {
        float before = _me.Health;
        Run(seconds);
        return (_me.Health - before) / Max;
    }

    [TestCase("travellers_cloak", 0.02f)]
    [TestCase("banked_hearth", 0.05f)]
    public void One_that_nobody_has_struck_for_six_seconds_is_mended_by_a_share_of_its_health_each_second(string piece, float share)
    {
        Hold(0, piece);
        Strike(0.6f);
        long struck = _me.StruckAtTick;
        Run(6 - (_s.World.Tick - struck) / (double)Second - 1.0 / Second);
        Assert.That(_me.Health / Max, Is.EqualTo(0.4f).Within(1e-4f), "not a tick too soon");
        Assert.That(Mended(1), Is.EqualTo(share).Within(share * 0.02f));
        Strike(0.05f);
        Assert.That(Mended(5.9), Is.Zero.Within(1e-4f), "struck again");
        Assert.That(Mended(2), Is.GreaterThan(share * 1.8f));
        Run(60);
        Assert.That(_me.Health, Is.EqualTo(Max), "and no further than whole");
    }

    [Test]
    public void Of_two_that_mend_the_better_works_and_what_was_never_struck_is_rested()
    {
        typeof(Unit).GetProperty(nameof(Unit.Health))!.SetValue(_me, Max * 0.4f);
        Assert.That(Healing.IsRested(_me, _s.World.Tick), Is.True);
        Assert.That(Mended(1), Is.Zero.Within(1e-4f), "holding nothing");
        Hold(0, "banked_hearth");
        Hold(1, "travellers_cloak");
        Hold(2, "iron_band");
        Assert.That(Mended(1), Is.EqualTo(0.05f).Within(0.001f));
    }

    [TestCase("surgeons_needle", 0.25f)]
    [TestCase("guttering_candle", 0.25f)]
    [TestCase("last_ember", 0.3f)]
    public void One_nearly_down_is_healed_over_four_seconds_and_not_again_for_seventy_five(string piece, float share)
    {
        Hold(0, piece);
        Strike(0.7f);
        Run(1);
        Assert.That(_me.Health / Max, Is.EqualTo(0.3f).Within(1e-3f), "nearly, but not under the third tenth");
        Assert.That(_me.Regalia.RallyReadyAt, Is.Zero);
        Strike(0.01f);
        _s.Match.Step();
        long begun = _s.World.Tick;
        Assert.That(_me.Regalia.RallyReadyAt - begun, Is.EqualTo(75 * Second));
        float after = _me.Health / Max;
        Run(2);
        Assert.That(_me.Health / Max - after, Is.EqualTo(share / 2f).Within(0.003f), "half of it");
        Run(3);
        Assert.That(_me.Health / Max, Is.EqualTo(0.29f + share).Within(0.003f), "all of it, and no more");

        Hold(1, piece == "last_ember" ? "surgeons_needle" : "last_ember");
        Strike(_me.Health / Max - 0.2f);
        Run((begun + 75 * Second - _s.World.Tick - 1) / (double)Second);
        Assert.That(_me.Health / Max, Is.EqualTo(0.2f).Within(1e-3f), "nor by another of them");
        Run(5);
        Assert.That(_me.Health / Max, Is.EqualTo(0.5f).Within(0.003f), "then again, by the better of the two");
    }

    [Test]
    public void It_saves_nobody_who_is_felled_at_one_blow()
    {
        Hold(0, "last_ember");
        Strike(1f);
        Run(1);
        Assert.That((_me.IsDead, _me.Health, _me.Regalia.RallyReadyAt), Is.EqualTo((true, 0f, 0L)));
    }

    /// <summary>Odo and Fen fall when either does: each has a health of its own.</summary>
    [Test]
    public void Of_two_who_fall_together_either_may_be_nearly_down_and_both_are_healed()
    {
        Play("claimant.odo");
        Unit fen = _me.BodyAt(1)!;
        Assert.That(fen.HasOwnHealth, Is.True);
        Hold(0, "last_ember");
        Strike(0.5f);
        Strike(0.75f, fen);
        Run(5);
        Assert.That(_me.Health / _me.MaxHealth, Is.EqualTo(0.8f).Within(0.01f));
        Assert.That(fen.Health / fen.MaxHealth, Is.EqualTo(0.55f).Within(0.01f));

        Hold(1, "travellers_cloak");
        Strike(0.1f, fen);
        float odo = _me.Health;
        Run(5);
        Assert.That(_me.Health, Is.EqualTo(odo).Within(0.1f), "she was struck: neither is rested");
        Run(3);
        Assert.That(_me.Health, Is.GreaterThan(odo + 1f));
    }

    [Test]
    public void What_it_has_healed_is_part_of_the_state()
    {
        var hasher = new StateHasher();
        ulong before = hasher.Hash(_s.World);
        MethodInfo rally = typeof(Inventory).GetMethod("Rally", BindingFlags.Instance | BindingFlags.NonPublic)!;
        rally.Invoke(_me.Regalia, new object[] { 0.25f, 10L });
        ulong once = hasher.Hash(_s.World);
        rally.Invoke(_me.Regalia, new object[] { 0.3f, 10L });
        ulong better = hasher.Hash(_s.World);
        rally.Invoke(_me.Regalia, new object[] { 0.3f, 11L });
        Assert.That(new[] { before, once, better, hasher.Hash(_s.World) }.Distinct().Count(), Is.EqualTo(4));
        typeof(Inventory).GetMethod("Clear", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_me.Regalia, null);
        Assert.That(hasher.Hash(_s.World), Is.EqualTo(before), "forgotten with all it held");
    }

    [Test]
    public void Bad_content_reports_every_error()
    {
        const string json = """
        { "schema": 2, "shop": { "range": 5, "sellRefund": 0.5 },
          "regalia": [
            { "id": "a", "cost": 100, "rests": 0.11, "stats": { "armor": 1 } },
            { "id": "b", "cost": 100, "rests": -0.01, "stats": { "armor": 1 } },
            { "id": "c", "cost": 100, "rallies": 0.51, "stats": { "armor": 1 } },
            { "id": "d", "cost": 100, "rallies": -0.1, "stats": { "armor": 1 } },
            { "id": "e", "cost": 100, "kind": "draught", "lasts": 60, "rests": 0.1, "stats": { "armor": 1 } },
            { "id": "f", "cost": 100, "rallies": 0.5, "stats": { "armor": 1 } },
            { "id": "g", "cost": 100, "stats": { "attackDamage": 1 } }
          ],
          "answers": { "savesBlade": "g", "savesCandle": "f" } }
        """;
        string[] all = Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(json))!.Errors.ToArray();
        Assert.That(all.Count(e => e.Contains("rests is a share")), Is.EqualTo(2));
        Assert.That(all.Count(e => e.Contains("rallies is a share")), Is.EqualTo(2));
        Assert.That(all.Count(e => e.Contains("only what is held in a slot rests, rallies, festers, bites or has brawn")), Is.EqualTo(1));
        Assert.That(all.Count(e => e.Contains("'g' saves nobody")), Is.EqualTo(1));
        Assert.That(all, Has.Some.Contain("savesCandle"), "it gives no ability power");
        Assert.That(string.Join(" ", all), Does.Not.Contain("'f' saves nobody"));
    }
}
