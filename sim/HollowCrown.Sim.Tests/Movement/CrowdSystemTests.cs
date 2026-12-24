using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Movement;

/// <summary>Bodies take up room: who gives way to whom, how fast, and that nobody is held up by it for long.</summary>
public class CrowdSystemTests
{
    private const float Radius = 0.5f, Speed = 3f, Step = Speed / 30f, Apart = 2f * Radius * CrowdSystem.Packing;

    private World _world = null!;
    private Match _match = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);
    private static Vec2[] Rect(float x0, float y0, float x1, float y1) => new[] { V(x0, y0), V(x1, y0), V(x1, y1), V(x0, y1) };

    [SetUp]
    public void SetUp() => Build(true);

    private void Build(bool crowd, params Vec2[][] walls)
    {
        _world = new World(unitCapacity: 64, seed: 1) { Navigation = NavGrid.Build(40, 20, Rect(0, 0, 40, 20), walls) };
        _match = new Match(_world, crowd
            ? new ISimSystem[] { new CommandSystem(), new MovementSystem(), new CrowdSystem() }
            : new ISimSystem[] { new CommandSystem(), new MovementSystem() });
    }

    private Unit Spawn(Vec2 at, UnitRole role = UnitRole.Expendable, TeamId team = TeamId.Team1, float range = 1f)
    {
        Unit u = _world.Units.Spawn(team, at, Radius);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, Speed);
        u.Stats.SetBase(StatId.AttackRange, range);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private static bool Near((float, float) p, (float, float) q) => Math.Abs(p.Item1 - q.Item1) < 1e-3f && Math.Abs(p.Item2 - q.Item2) < 1e-3f;

    private void Hold(Unit unit) =>
        unit.ApplyStatus(StatusKind.Root, _world.NewModifierSource(), UnitId.None, _world.Tick, 100000, 0f, DamageType.True, 0);

    // ---------------------------------------------------------------- Levies

    [Test]
    public void Levies_in_the_very_same_place_part_alike_until_there_is_a_gap_between_them()
    {
        Unit a = Spawn(V(20, 10)), b = Spawn(V(20, 10));
        Run(1);
        Assert.That(Vec2.Distance(a.Position, V(20, 10)), Is.InRange(0.01f, Step * CrowdSystem.MaxPush + 1e-4f), "not at one bound");
        Run(60);
        Assert.That(Vec2.Distance(a.Position, b.Position), Is.EqualTo(Apart).Within(0.02f));
        Assert.That(Vec2.Distance((a.Position + b.Position) * 0.5f, V(20, 10)), Is.LessThan(0.01f));
        Vec2 rest = a.Position;
        Run(30);
        Assert.That(Vec2.Distance(a.Position, rest), Is.LessThan(0.01f), "and then they stand still");
    }

    [Test]
    public void One_that_walks_gives_way_more_than_one_that_stands()
    {
        // 0.05 m too near once it has walked, so that neither is held to the furthest one is moved in a tick.
        Unit stands = Spawn(V(20, 10)), walks = Spawn(V(20f - Apart + 0.05f + Step, 10));
        Vec2 alone = V(walks.Position.X - Step, 10);
        walks.Order = UnitOrder.MoveTo(V(12, 10)); // away from the other, so nothing but the shared room moves it off its line
        Run(1);
        float shared = Apart - (20f - alone.X);
        Assert.That(stands.Position.X - 20f, Is.EqualTo(shared * (1f - CrowdSystem.WalkersPart)).Within(1e-3f));
        Assert.That(alone.X - walks.Position.X, Is.EqualTo(Math.Min(shared * CrowdSystem.WalkersPart, Step * CrowdSystem.MaxPush)).Within(1e-3f));
    }

    [Test]
    public void Two_alike_share_it_and_one_that_cannot_move_or_never_does_leaves_all_of_it_to_the_other()
    {
        const float gap = Apart - 0.1f; // each pair stands 0.1 m too near
        Unit a = Spawn(V(5, 5)), b = Spawn(V(5 + gap, 5));
        Unit free = Spawn(V(10, 5)), held = Spawn(V(10 + gap, 5));
        Unit beside = Spawn(V(15, 5)), claimant = Spawn(V(15 + gap, 5), UnitRole.Claimant);
        Unit under = Spawn(V(20, 5)), bulwark = Spawn(V(20 + gap, 5), UnitRole.Structure);
        Hold(held);
        Run(1);
        Assert.That((5f - a.Position.X, b.Position.X - 5f - gap), Is.EqualTo((0.05f, 0.05f)).Using<(float, float)>(Near));
        Assert.That((10f - free.Position.X, held.Position.X - 10f - gap), Is.EqualTo((0.1f, 0f)).Using<(float, float)>(Near));
        Assert.That((15f - beside.Position.X, claimant.Position.X - 15f - gap), Is.EqualTo((0.1f, 0f)).Using<(float, float)>(Near));
        Assert.That((20f - under.Position.X, bulwark.Position.X - 20f - gap), Is.EqualTo((0.1f, 0f)).Using<(float, float)>(Near));
    }

    [TestCase(1.03f, 0.05f)] // 3 cm short of its foe it is as good as there: the two share it
    [TestCase(0.5f, 0.05f)]
    [TestCase(1.5f, 0.07f)] // still walking: it gives way more
    public void One_near_enough_to_fight_counts_as_standing(float gap, float gives)
    {
        const float y = 10f - Apart + 0.1f; // 0.1 m too near
        Unit stands = Spawn(V(20, 10)), fights = Spawn(V(20, y)), foe = Spawn(V(20, y - 2f * Radius - gap), UnitRole.Structure, TeamId.Team2);
        fights.Stats.SetBase(StatId.MoveSpeed, 1e-4f); // so that it is where it was put
        fights.Order = UnitOrder.AttackUnit(foe.Id);
        Run(1);
        Assert.That(stands.Position.Y - 10f, Is.EqualTo(0.1f - gives).Within(2e-3f));
    }

    [TestCase(TeamId.Team1, 1)]
    [TestCase(TeamId.Team2, -1)]
    public void Straight_behind_another_it_passes_and_each_team_on_its_own_side(TeamId team, int side)
    {
        Unit held = Spawn(V(20, 10), team: team), walks = Spawn(V(17, 10), team: team);
        Hold(held);
        walks.Order = UnitOrder.MoveTo(V(25, 10));
        float off = 0f, least = 99f;
        int ticks = 0;
        for (; walks.Order.Type != OrderType.None && ticks < 300; ticks++)
        {
            Run(1);
            if (Math.Abs(walks.Position.Y - 10f) > Math.Abs(off)) off = walks.Position.Y - 10f;
            least = Math.Min(least, Vec2.Distance(walks.Position, held.Position));
        }
        Assert.That(Vec2.Distance(walks.Position, V(25, 10)), Is.LessThan(1e-3f));
        Assert.That(ticks, Is.LessThan(8f / Step + 5), "it hardly loses time by it");
        Assert.That(least, Is.GreaterThan(Apart * 0.5f));
        Assert.That(Math.Sign(off), Is.EqualTo(side));
        Assert.That(held.Position, Is.EqualTo(V(20, 10)), "one that cannot walk is not moved");
    }

    [Test]
    public void Those_who_fight_make_room_for_those_behind()
    {
        Unit foe = Spawn(V(25, 10), UnitRole.Structure, TeamId.Team2);
        var levies = new Unit[5];
        for (int i = 0; i < levies.Length; i++)
        {
            levies[i] = Spawn(V(15 - i, 10));
            levies[i].Order = UnitOrder.AttackUnit(foe.Id);
        }
        Run(240);
        foreach (Unit u in levies) Assert.That(u.EdgeDistanceTo(foe), Is.LessThanOrEqualTo(1.05f), $"{u.Position} reaches it");
        for (int i = 0; i < levies.Length; i++)
            for (int j = 0; j < i; j++)
                Assert.That(Vec2.Distance(levies[i].Position, levies[j].Position), Is.GreaterThan(Apart * 0.9f));
    }

    [Test]
    public void No_one_is_pushed_into_a_wall()
    {
        Build(true, Rect(20, 0, 22, 20));
        for (int i = 0; i < 6; i++) Spawn(V(19.2f, 10));
        for (int t = 0; t < 90; t++)
        {
            Run(1);
            foreach (Unit u in _world.Units) Assert.That(_world.Navigation!.IsOpen(u.Position), Is.True);
        }
    }

    [Test]
    public void One_who_stands_on_the_corner_of_a_way_holds_nobody_up()
    {
        // The way goes over the wall's end, and a Claimant stands on the corner.
        Build(true, Rect(19.5f, 0, 20.5f, 10));
        Unit walks = Spawn(V(12, 4));
        walks.Order = UnitOrder.MoveTo(V(28, 4));
        Run(1);
        Hold(Spawn(walks.Path.CurrentCorner, UnitRole.Claimant));
        Run(300);
        Assert.That(Vec2.Distance(walks.Position, V(28, 4)), Is.LessThan(1e-3f));
    }

    // ---------------------------------------------------------------- Claimants

    [Test]
    public void A_Claimant_walks_as_if_nobody_were_there_and_the_Levies_part()
    {
        var walked = new Vec2[60];
        Build(false);
        Unit me = Spawn(V(17, 10), UnitRole.Claimant);
        me.Order = UnitOrder.MoveTo(V(25, 10));
        for (int t = 0; t < walked.Length; t++)
        {
            Run(1);
            walked[t] = me.Position;
        }

        Build(true);
        me = Spawn(V(17, 10), UnitRole.Claimant);
        me.Order = UnitOrder.MoveTo(V(25, 10));
        Unit levy = Spawn(V(20, 10)), friend = Spawn(V(22, 10), UnitRole.Claimant);
        float nearest = 99f;
        for (int t = 0; t < walked.Length; t++)
        {
            Run(1);
            Assert.That(me.Position, Is.EqualTo(walked[t]));
            nearest = Math.Min(nearest, Vec2.Distance(me.Position, levy.Position));
        }
        Assert.That(nearest, Is.GreaterThan(Radius));
        Assert.That(levy.Position, Is.Not.EqualTo(V(20, 10)));
        Assert.That(friend.Position, Is.EqualTo(V(22, 10)), "one who walks by moves no Claimant");
    }

    [Test]
    public void Two_Claimants_who_stand_part_slowly()
    {
        Unit a = Spawn(V(20, 10), UnitRole.Claimant), b = Spawn(V(20.4f, 10), UnitRole.Claimant), levy = Spawn(V(19.8f, 10));
        Run(1);
        Assert.That(20f - a.Position.X, Is.EqualTo(Step * CrowdSystem.MaxClaimantPush).Within(1e-3f), "the Levy moves neither");
        Run(90);
        Assert.That(b.Position.X - a.Position.X, Is.EqualTo(Apart).Within(0.02f));
        Assert.That(b.Position.X - 20.4f, Is.EqualTo(20f - a.Position.X).Within(0.02f));
        Assert.That(levy.Position.X, Is.LessThan(a.Position.X - Apart * 0.9f));
    }

    [Test]
    public void One_who_is_casting_is_not_nudged()
    {
        GameContent content = MatchFactoryTests.Content();
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new CastingSystem(), new MovementSystem(), new CrowdSystem() });
        Unit caster = ClaimantSetup.Spawn(_world, content.Claimants.Get("claimant.quill"), TeamId.Team1, V(20, 10));
        caster.Abilities.Learn(3); // the one that takes him 0.6 s
        _world.Commands.Enqueue(Command.Cast(caster.Id, 3, V(25, 10)));
        Run(1);
        Unit friend = Spawn(V(20.4f, 10), UnitRole.Claimant);
        Run(2);
        Assert.That((caster.Casting.IsActive, caster.Position), Is.EqualTo((true, V(20, 10))));
        Assert.That(friend.Position.X, Is.GreaterThan(20.4f), "who stands beside makes room alone");
    }

    // ---------------------------------------------------------------- who takes up no room

    [Test]
    public void The_fallen_those_in_the_air_and_what_is_set_down_take_up_no_room()
    {
        Unit levy = Spawn(V(20, 10));
        Unit fallen = Spawn(V(20.2f, 10), UnitRole.Claimant), flies = Spawn(V(19.9f, 10.1f)), candle = Spawn(V(20, 10.3f), UnitRole.Device);
        _world.Combat.Deal(null, fallen, DamageType.True, 1e6f);
        flies.Displacement.Start(DisplacementKind.Dash, V(1, 0), 0.3f, 10f);
        Run(5);
        Assert.That((levy.Position, fallen.Position, candle.Position), Is.EqualTo((V(20, 10), V(20.2f, 10), V(20, 10.3f))));
        Assert.That((flies.Position.X, flies.Position.Y), Is.EqualTo((19.95f, 10.1f)).Using<(float, float)>(Near));
    }

    // ---------------------------------------------------------------- a match

    /// <summary>
    /// The owner saw them in one another still (2026-12-24) while this looked only at those deep in each other: 39 % of
    /// them then stood with a shoulder in somebody else. Now no two circles may meet.
    /// </summary>
    [Test]
    public void In_a_match_Levies_hardly_ever_stand_in_one_another()
    {
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(5, seed: 4);
        MatchSession session = MatchFactory.Create(content, config);
        var driver = new BotDriver(session.World, BotMatch.Utilities(session, content, config));
        int seen = 0, within = 0;
        for (int t = 0; t < 6 * 60 * SimInfo.TicksPerSecond; t++)
        {
            driver.Think();
            session.Match.Step();
            if (t % 30 != 0) continue;
            foreach (Unit a in session.World.Units)
            {
                if (a.Brain.Kind != BrainKind.Levy || a.IsDead) continue;
                seen++;
                foreach (Unit b in session.World.Units)
                    if (b != a && b.Brain.Kind == BrainKind.Levy && !b.IsDead && Vec2.Distance(a.Position, b.Position) < a.Radius + b.Radius)
                    {
                        within++;
                        break;
                    }
            }
        }
        Assert.That(seen, Is.GreaterThan(5000));
        Assert.That(within / (float)seen, Is.LessThan(0.02f), $"{within} of {seen}");
    }
}
