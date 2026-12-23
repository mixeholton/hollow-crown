using System;
using System.Collections.Generic;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Simulation;

/// <summary>
/// Map-side fairness. With the same Claimant and the same bot on both sides of the reflected Hollow Court, every
/// Team 1 unit has a Team 2 twin (same <see cref="Unit.TeamSerial"/>) at its mirror image with the same health,
/// tick after tick. Each of these broke it once and handed one side the edge: integer map points sitting on nav-cell
/// boundaries, slot-order tie-breaks in A* and in targeting, chases judged from where an earlier slot had already
/// walked, point-symmetric fountain spots, structures listed out of mirror order, and bots thinking on different ticks.
/// </summary>
public class MirrorMatchTests
{
    // How long each stays mirrored now (the first Levy clashes are near tick 2400). What still breaks it later is a
    // same-tick trade: two Levies landing killing blows on one tick resolve in slot order; and in a crowd, where everybody
    // moves everybody, rounding grows from hairs to centimetres.
    [TestCase("vesper", "medium", 2500)]
    [TestCase("grael", "dummy", 2700)]
    public void A_mirrored_one_v_one_stays_mirrored(string claimant, string bot, int ticks)
    {
        GameContent content = MatchFactoryTests.Content();
        MapDefinition map = content.Map;
        Assume.That(map.Symmetry, Is.EqualTo(MapSymmetry.Reflection));
        var config = new MatchConfig { Seed = 3, Team1 = new[] { "claimant." + claimant }, Team2 = new[] { "claimant." + claimant } };
        MatchSession session = MatchFactory.Create(content, config);
        BotMatch.Factory factory = bot == "dummy"
            ? (u, seat, phase) => new DummyBot(u, seat, phase)
            : (u, seat, phase) => new UtilityBot(u, seat, phase, BotProfile.Medium);
        var driver = new BotDriver(session.World, BotMatch.Seat(session, content, config, factory));

        var team2 = new Dictionary<int, Unit>();
        var apart = new Dictionary<int, int>();
        for (int t = 0; t < ticks; t++)
        {
            driver.Think();
            session.Match.Step();

            team2.Clear();
            foreach (Unit u in session.World.Units) if (u.Team == TeamId.Team2) team2[u.TeamSerial] = u;
            foreach (Unit u in session.World.Units)
            {
                if (u.Team != TeamId.Team1) continue;
                string at = $"tick {session.World.Tick}, {u.Role} {u.TeamSerial}";
                Assert.That(team2.TryGetValue(u.TeamSerial, out Unit? twin), Is.True, $"{at} has no twin");
                Assert.That(Vec2.Distance(twin!.Position, map.Mirror(u.Position)), Is.LessThan(0.01f),
                    $"{at} at {u.Position}, twin at {twin.Position}");
                // In a crowd the two are a hair's breadth off (float rounding), so a blow may land a tick or two apart.
                apart[u.TeamSerial] = Math.Abs(twin.Health - u.Health) < 0.01f ? 0 : apart.GetValueOrDefault(u.TeamSerial) + 1;
                Assert.That(apart[u.TeamSerial], Is.LessThanOrEqualTo(2), $"{at}: health {u.Health} against {twin.Health}");
            }
        }
    }
}
