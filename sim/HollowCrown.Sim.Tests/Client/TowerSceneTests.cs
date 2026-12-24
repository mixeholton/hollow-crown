using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>From the first playtest: how far Bulwarks reach, and which of them shoots at the player.</summary>
public class TowerSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private sealed class Rig
    {
        public readonly MatchSession Session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        public readonly ClientMatchView View = new ClientMatchView(Content, Wire, TeamId.Team1);
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        public readonly TowerScene Towers;
        private readonly UnitScene _units;
        private readonly SnapshotHistory _history = new SnapshotHistory();
        private readonly SnapshotInterpolator _now = new SnapshotInterpolator();

        public Rig()
        {
            var looks = new UnitLooks(Content, Wire);
            _units = new UnitScene(looks);
            Towers = new TowerScene(Content, View, looks);
        }

        public Unit Me => Session.Team1[0];

        /// <summary>An outermost Bulwark: any on this side that can be hurt at the start.</summary>
        public Unit Outer(TeamId team) => First(u => u.Team == team && u.Brain.Kind == BrainKind.Bulwark && !u.IsInvulnerable);

        public Unit First(Func<Unit, bool> which)
        {
            foreach (Unit u in Session.World.Units)
                if (which(u)) return u;
            throw new AssertionException("no such unit");
        }

        public float Reach(Unit tower) => tower.Radius + tower.Stats.Get(StatId.AttackRange) + Me.Radius;

        /// <summary>The next tick with the player held this far west of a Bulwark, as drawn.</summary>
        public void At(Unit tower, float metres, int ticks = 1)
        {
            for (int t = 0; t < ticks; t++)
            {
                Me.Position = tower.Position - new Vec2(metres, 0f);
                Session.Match.Step();
            }
            Me.Position = tower.Position - new Vec2(metres, 0f);
            Show();
        }

        public void Show()
        {
            Snapshot s = _history.Capture(Session.World, TeamId.Team1, Wire);
            View.Update(s);
            Hud.Update(s, Me.Id);
            Assert.That(_now.Update(_history, (uint)Session.World.Tick, Session.World.Tick), Is.True);
            _units.Update(_now);
            Towers.Update(_units, Me.Id, Hud.AimedAtBy);
        }
    }

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void A_ring_shows_as_one_comes_near_and_is_as_wide_as_the_Bulwark_shoots(TeamId side)
    {
        var rig = new Rig();
        Unit tower = rig.Outer(side);
        float reach = rig.Reach(tower);
        rig.At(tower, reach + TowerScene.NearMetres + 0.5f);
        Assert.That(Enumerable.Range(0, rig.Towers.Count).Select(i => rig.Towers[i].Id), Does.Not.Contain(tower.Id), "far off, nothing");
        rig.At(tower, reach + TowerScene.NearMetres / 2f);
        TowerReach half = Of(rig, tower);
        Assert.That(half.Shown, Is.EqualTo(0.5f).Within(0.02f));
        Assert.That((half.Team, half.Position, half.Aims), Is.EqualTo((side, tower.Position, false)));
        Assert.That(half.Reach, Is.EqualTo(reach).Within(1e-4f));
        rig.At(tower, reach - 1f);
        Assert.That(Of(rig, tower).Shown, Is.EqualTo(1f));
        Assert.That(rig.Towers.Own, Is.EqualTo(rig.Me.Position).Using<Vec2>((a, b) => Vec2.Distance(a, b) < 0.05f));
    }

    [Test]
    public void It_shoots_exactly_inside_the_ring_and_says_so_while_it_does()
    {
        var rig = new Rig();
        Unit tower = rig.Outer(TeamId.Team2);
        float reach = rig.Reach(tower);
        rig.At(tower, reach + 0.1f, 10);
        Assert.That((rig.Towers.Aiming, rig.Hud.AimedAtBy), Is.EqualTo((-1, UnitId.None)));
        rig.At(tower, reach - 0.1f, 10);
        Assert.That(rig.Hud.AimedAtBy, Is.EqualTo(tower.Id));
        TowerReach aiming = rig.Towers[rig.Towers.Aiming];
        Assert.That((aiming.Id, aiming.Aims, aiming.Shown), Is.EqualTo((tower.Id, true, 1f)));
        rig.Hud.Update(new Snapshot(), UnitId.None);
        Assert.That(rig.Hud.AimedAtBy, Is.EqualTo(UnitId.None), "no Claimant, no warning");
        rig.At(tower, reach + 0.1f, 10);
        Assert.That((rig.Towers.Aiming, rig.Hud.AimedAtBy), Is.EqualTo((-1, UnitId.None)), "out again");
    }

    /// <summary>Its blows grow while one stays (the owner's wish, 2026-12-24): the panel says how much, without being told.</summary>
    [Test]
    public void The_panel_knows_how_hard_the_Bulwark_hits_by_now()
    {
        var rig = new Rig();
        Unit tower = rig.Outer(TeamId.Team2);
        rig.Me.Stats.SetBase(StatId.MaxHealth, 1e6f);
        rig.Me.RestoreFullHealth();
        rig.At(tower, 30f, 5);
        Assert.That(rig.Hud.BulwarkHeat, Is.EqualTo(1f));
        float plain = tower.Stats.Get(StatId.AttackDamage);
        float most = 0f;
        for (int t = 0; t < 240; t++)
        {
            rig.At(tower, 5f);
            if (rig.Hud.AimedAtBy.IsNone) continue;
            Assert.That(rig.Hud.BulwarkHeat, Is.EqualTo(tower.Stats.Get(StatId.AttackDamage) / plain / BulwarkSystem.ClaimantDamage).Within(0.03f), $"{t}: it looks round every few ticks");
            most = rig.Hud.BulwarkHeat;
        }
        Assert.That(most, Is.EqualTo(BulwarkSystem.MostHeat / BulwarkSystem.ClaimantDamage));
        rig.At(tower, 30f, 10);
        Assert.That(rig.Hud.BulwarkHeat, Is.EqualTo(1f), "out of it");
        rig.At(tower, 5f, 8);
        Assert.That(rig.Hud.BulwarkHeat, Is.LessThan(1.1f), "and from the beginning");
        rig.Hud.Update(new Snapshot(), UnitId.None);
        Assert.That(rig.Hud.BulwarkHeat, Is.EqualTo(1f));
    }

    [Test]
    public void No_ring_for_a_Throne_a_fallen_Bulwark_the_dead_or_nobody()
    {
        var rig = new Rig();
        Unit throne = rig.First(u => u.Team == TeamId.Team1 && u.Brain.Kind == BrainKind.Throne);
        rig.At(throne, 4f);
        Assert.That(Enumerable.Range(0, rig.Towers.Count).Select(i => rig.Towers[i].Id), Does.Not.Contain(throne.Id));

        Unit tower = rig.Outer(TeamId.Team1);
        rig.At(tower, 3f);
        Of(rig, tower);
        rig.Session.World.Combat.Deal(rig.Session.Team2[0], tower, DamageType.True, 1e6f);
        rig.At(tower, 3f, 2);
        Assert.That(Enumerable.Range(0, rig.Towers.Count).Select(i => rig.Towers[i].Id), Does.Not.Contain(tower.Id));

        Unit theirs = rig.Outer(TeamId.Team2);
        rig.At(theirs, 5f, 5);
        Assert.That(rig.Towers.Count, Is.GreaterThan(0));
        rig.Session.World.Combat.Deal(theirs, rig.Me, DamageType.True, 1e6f);
        rig.Session.Match.Step();
        rig.Show();
        Assert.That(rig.Me.IsDead, Is.True);
        Assert.That((rig.Towers.Count, rig.Towers.Aiming, rig.Hud.AimedAtBy), Is.EqualTo((0, -1, UnitId.None)));
        Assert.That(() => rig.Towers[0], Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    private static TowerReach Of(Rig rig, Unit tower)
    {
        for (int i = 0; i < rig.Towers.Count; i++)
            if (rig.Towers[i].Id == tower.Id) return rig.Towers[i];
        throw new AssertionException("no ring for it");
    }
}
