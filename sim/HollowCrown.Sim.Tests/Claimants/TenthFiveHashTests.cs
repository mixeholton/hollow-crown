using System;
using System.Reflection;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the tenth five brought into the world is in its hash, and leaves a slot with the unit that had it.</summary>
public class TenthFiveHashTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static ulong Hash(Action<Unit> change, Action<World, Unit>? then = null)
    {
        var world = new World(8, seed: 7);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f);
        change(unit);
        then?.Invoke(world, unit);
        return new StateHasher().Hash(world);
    }

    private static Action<Unit> With(Func<Unit, object> state, params (string Property, object Value)[] set) => u =>
    {
        object s = state(u);
        foreach ((string property, object value) in set) s.GetType().GetProperty(property, Any)!.SetValue(s, value);
    };

    private static void Call(object on, string method, params object?[] with) => on.GetType().GetMethod(method, Any)!.Invoke(on, with);

    private static AbilityDefinition Some(string id) => ClaimantCatalogueTests.Abilities().Get(id);
    private static readonly Loading Tubes = new Loading(4, 39, 90, Some("fitch.starburst"));
    private static readonly Measure Dance = new Measure(45, 6, 3, 0.25f, Some("florian.in_step"), Some("florian.flourish"));
    private static readonly Echoing Says = new Echoing(30, 0.5f, 16f, 180);
    private static readonly Bearing Bears = new Bearing(0.5f, 240, 30);

    private static BurdenState.Load Slow => new BurdenState.Load { Kind = StatusKind.Slow, Magnitude = 0.3f, Ticks = 60, Interval = 1, DamageType = DamageType.Magic, OnHim = new ModifierSource(3) };

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        Action<Unit> Load(string p, object v) => With(u => u.Load, ("Rule", Tubes), (p, v));
        Action<Unit> Beat(string p, object v) => With(u => u.Beat, ("Rule", Dance), (p, v));
        Action<Unit> Echo(string p, object v) => With(u => u.Echo, ("Rule", Says), (p, v));
        Action<Unit> Hears(int slot, int rank, Vec2 at, long tick) => u =>
        {
            Echo("ScaredUntil", 0L)(u);
            Call(u.Echo, "Hear", slot, Some("mags.rattle"), rank, at, tick);
        };
        Action<Unit> Burden(BurdenState.Load load, long tick = 0) => u =>
        {
            With(b => b.Burden, ("Rule", Bears))(u);
            Call(u.Burden, "Take", load, tick);
        };
        BurdenState.Load But(Func<BurdenState.Load, BurdenState.Load> change) => change(Slow);
        Vec2 here = new Vec2(1, 1);
        var pairs = new (string What, Action<Unit> A, Action<Unit> B)[]
        {
            ("who loads", _ => { }, Load("Left", 0)),
            ("how many are left", Load("Left", 1), Load("Left", 2)),
            ("until when he loads", Load("LoadedAt", 3L), Load("LoadedAt", 4L)),
            ("when he last shot", Load("LastShotAt", 3L), Load("LastShotAt", 4L)),
            ("the finale", Load("FreeUntil", 3L), Load("FreeUntil", 4L)),
            ("who dances", _ => { }, Beat("Row", 0)),
            ("how many in a row", Beat("Row", 1), Beat("Row", 2)),
            ("whether in step", Beat("InStep", false), Beat("InStep", true)),
            ("when last", Beat("LastAt", 3L), Beat("LastAt", 4L)),
            ("the music", Beat("MusicUntil", 3L), Beat("MusicUntil", 4L)),
            ("who has a magpie", _ => { }, Echo("Bird", UnitId.None)),
            ("which", Echo("Bird", new UnitId(3, 1)), Echo("Bird", new UnitId(4, 1))),
            ("and which life of it", Echo("Bird", new UnitId(3, 1)), Echo("Bird", new UnitId(3, 2))),
            ("until when", Echo("BirdUntil", 3L), Echo("BirdUntil", 4L)),
            ("until when it is afraid", Echo("ScaredUntil", 3L), Echo("ScaredUntil", 4L)),
            ("what it has heard", Hears(0, 1, here, 5), Hears(1, 1, here, 5)),
            ("how well", Hears(0, 1, here, 5), Hears(0, 2, here, 5)),
            ("where", Hears(0, 1, here, 5), Hears(0, 1, new Vec2(2, 1), 5)),
            ("and there", Hears(0, 1, here, 5), Hears(0, 1, new Vec2(1, 2), 5)),
            ("when", Hears(0, 1, here, 5), Hears(0, 1, here, 6)),
            ("who bears", _ => { }, With(u => u.Burden, ("Rule", Bears))),
            ("that he bears something", With(u => u.Burden, ("Rule", Bears)), Burden(Slow)),
            ("what", Burden(Slow), Burden(But(l => { l.Kind = StatusKind.Root; return l; }))),
            ("how much", Burden(Slow), Burden(But(l => { l.Magnitude = 0.4f; return l; }))),
            ("how long", Burden(Slow), Burden(But(l => { l.Ticks = 61; return l; }))),
            ("how often", Burden(Slow), Burden(But(l => { l.Interval = 2; return l; }))),
            ("of what kind", Burden(Slow), Burden(But(l => { l.DamageType = DamageType.True; return l; }))),
            ("and on him", Burden(Slow), Burden(But(l => { l.OnHim = new ModifierSource(4); return l; }))),
            ("until when he bears it", Burden(Slow), Burden(Slow, 1)),
            ("who gangs up", _ => { }, u => With(x => x, ("Gang", new Ganging(0.15f, 1.8f)))(u)),
            ("the coat", With(u => u, ("CoatUntil", 3L)), With(u => u, ("CoatUntil", 4L))),
        };
        Assert.Multiple(() =>
        {
            foreach ((string what, Action<Unit> a, Action<Unit> b) in pairs)
            {
                ulong first = Hash(a), again = Hash(a), other = Hash(b);
                Assert.That(again, Is.EqualTo(first), what);
                Assert.That(other, Is.Not.EqualTo(first), what);
            }
        });
    }

    [Test]
    public void A_shot_that_bursts_or_is_only_an_echo_is_another()
    {
        ulong Flying(bool bursts, float strength) => Hash(_ => { }, (world, unit) =>
        {
            world.Projectiles.SpawnHoming(unit, unit, 20f, DamageType.Physical, 50f, bursts: bursts);
            foreach (var p in world.Projectiles) p.GetType().GetProperty("Strength", Any)!.SetValue(p, strength);
        });
        Assert.That(new[] { Flying(false, 1f), Flying(true, 1f), Flying(false, 0.5f) }, Is.Unique);
    }

    [Test]
    public void Nothing_of_it_is_left_in_a_unit_that_comes_after()
    {
        var world = new World(1, seed: 7);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f);
        With(u => u.Load, ("Rule", Tubes), ("Left", 2), ("LoadedAt", 9L), ("LastShotAt", 9L), ("FreeUntil", 9L))(unit);
        With(u => u.Beat, ("Rule", Dance), ("Row", 2), ("InStep", true), ("LastAt", 9L), ("MusicUntil", 9L))(unit);
        With(u => u.Echo, ("Rule", Says), ("Bird", new UnitId(3, 1)), ("BirdUntil", 9L), ("ScaredUntil", 9L))(unit);
        Call(unit.Echo, "Hear", 1, Some("mags.rattle"), 1, new Vec2(1, 1), 5L);
        With(u => u.Burden, ("Rule", Bears))(unit);
        Call(unit.Burden, "Take", Slow, 5L);
        With(u => u, ("Gang", new Ganging(0.15f, 1.8f)), ("CoatUntil", 9L))(unit);
        world.Units.Despawn(unit.Id);
        Unit next = world.Units.Spawn(TeamId.Team2, new Vec2(20, 20), 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That((next.Load.Rule, next.Load.Left, next.Load.LoadedAt, next.Load.LastShotAt, next.Load.FreeUntil), Is.EqualTo(((Loading?)null, 0, 0L, 0L, 0L)));
            Assert.That((next.Beat.Rule, next.Beat.Row, next.Beat.InStep, next.Beat.LastAt, next.Beat.MusicUntil), Is.EqualTo(((Measure?)null, 0, false, 0L, 0L)));
            Assert.That((next.Echo.Rule.IsAny, next.Echo.Bird, next.Echo.BirdUntil, next.Echo.ScaredUntil, next.Echo.At(1).At), Is.EqualTo((false, UnitId.None, 0L, 0L, 0L)));
            Assert.That((next.Burden.Rule.IsAny, next.Burden.Count, next.Burden.DroppedAt), Is.EqualTo((false, 0, 0L)));
            Assert.That((next.Gang.IsAny, next.CoatUntil), Is.EqualTo((false, 0L)));
        });
    }
}
