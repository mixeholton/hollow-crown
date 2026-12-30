using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Summons;
using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the view draws for each unit (M6 entity views c1): looks from content, the scene each frame.</summary>
public class UnitSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    [Test]
    public void Every_archetype_on_the_wire_has_a_look_from_its_catalogue()
    {
        GameContent content = Content;
        var wire = new WireContent(content);
        var looks = new UnitLooks(content, wire);

        Assert.That(looks.Count, Is.EqualTo(wire.ArchetypeCount));
        Assert.That((looks[0].Kind, looks[0].Id), Is.EqualTo((UnitKind.Unknown, "")), "0 is the wire's unknown archetype");
        Assert.That(looks[0].Radius, Is.EqualTo(UnitLooks.UnknownRadius));
        Assert.That(looks[-1].Kind, Is.EqualTo(UnitKind.Unknown), "out of range reads as unknown");
        Assert.That(looks[wire.ArchetypeCount].Kind, Is.EqualTo(UnitKind.Unknown));

        var kinds = Enumerable.Range(1, wire.ArchetypeCount - 1).GroupBy(i => looks[i].Kind).ToDictionary(g => g.Key, g => g.Count());
        Assert.That(kinds.GetValueOrDefault(UnitKind.Claimant), Is.EqualTo(content.Claimants.Count + 5), "and Odo's other half, Sidony's likenesses, and the rest of the Duke");
        Assert.That(kinds.GetValueOrDefault(UnitKind.Levy), Is.EqualTo(content.Levies.Ids.Count + 1), "Maud's rat is as small a thing");
        Assert.That(kinds.GetValueOrDefault(UnitKind.Structure), Is.EqualTo(content.Structures.Ids.Count - 1), "all but the knight, who walks");
        Assert.That(kinds.GetValueOrDefault(UnitKind.Monster), Is.EqualTo(content.Monsters.MonsterIds.Count + 1), "and the knight");
        Assert.That(kinds.GetValueOrDefault(UnitKind.Device), Is.EqualTo(content.Devices.Count + 8), "Perrin's looking glass, Emeric's rod, Wilmot's grave, Beatrice's loaf, Griselda's doll and Nell's snare stand like one, and Fulk's hawk and Mags's magpie are struck like one");
        Assert.That(kinds.ContainsKey(UnitKind.Unknown), Is.False);

        for (int i = 1; i < wire.ArchetypeCount; i++)
        {
            UnitLook look = looks[i];
            Assert.That(look.Id, Is.EqualTo(wire.Archetype(i).StartsWith("body.sidony") ? "claimant.sidony" : wire.Archetype(i)));
            if (SummonKinds.Of(look.Id) is SummonKind summon && summon != SummonKind.None)
            {
                Assert.That((look.Radius, look.Sight), Is.EqualTo((SummonKinds.Radius(summon), 0f)), look.Id);
                continue;
            }
            if (wire.Body(i) > 0)
            {
                Sim.Claimants.ClaimantDefinition whose = content.Claimants.Get(wire.Archetype(wire.FirstBody(i)));
                Sim.Claimants.BodyDefinition body = whose.Bodies!.Others[wire.Body(i) - 1];
                Assert.That((look.Id, look.Radius, look.Size, look.Sight), Is.EqualTo((whose.Bodies.Likeness != null ? whose.Id : body.Id, body.Radius, body.Size, whose.Sight)));
                continue;
            }
            if (look.Id == Sim.Structures.KnightSystem.Id)
            {
                Sim.Structures.StructureDefinition knight = content.Structures.Get(look.Id);
                Assert.That((look.Kind, look.Radius, look.Sight, look.Armor), Is.EqualTo((UnitKind.Monster, knight.Radius, knight.Sight, knight.Armor)));
                continue;
            }
            float radius = look.Kind switch
            {
                UnitKind.Claimant => content.Claimants.Get(look.Id).Radius,
                UnitKind.Levy => content.Levies.Get(look.Id).Radius,
                UnitKind.Structure => content.Structures.Get(look.Id).Radius,
                UnitKind.Device => content.Devices.Find(look.Id)!.Radius,
                _ => content.Monsters.Monster(look.Id).Radius,
            };
            Assert.That(look.Radius, Is.EqualTo(radius), look.Id);
            Assert.That(look.Radius, Is.GreaterThan(0f), look.Id);
            float size = look.Kind == UnitKind.Claimant ? content.Claimants.Get(look.Id).Size : 1f;
            Assert.That((look.Size, look.Height), Is.EqualTo((size, UnitLooks.HeightOf(look.Id) * size)), look.Id);
            float sight = look.Kind switch
            {
                UnitKind.Claimant => content.Claimants.Get(look.Id).Sight,
                UnitKind.Levy => content.Levies.Get(look.Id).Sight,
                UnitKind.Structure => content.Structures.Get(look.Id).Sight,
                UnitKind.Device => content.Devices.Find(look.Id)!.Sight,
                _ => 0f,
            };
            Assert.That(look.Sight, Is.EqualTo(sight), look.Id);
            Assert.That(look.Sight > 0f, Is.EqualTo(look.Kind != UnitKind.Monster), look.Id);
        }
    }

    [TestCase(StatusKind.Stun, true)]
    [TestCase(StatusKind.KnockUp, true)]
    [TestCase(StatusKind.Slow, false)]
    [TestCase(StatusKind.Root, false)]
    public void Who_can_do_nothing_is_shown_so(StatusKind status, bool stunned)
    {
        var world = new World(4, seed: 1);
        Unit u = world.Units.Spawn(TeamId.Team1, new Vec2(10, 10), 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 100);
        u.RestoreFullHealth();
        u.ApplyStatus(status, world.NewModifierSource(), u.Id, world.Tick, 30, 0.3f);
        var wire = new WireContent(Content);
        var history = new SnapshotHistory();
        history.Capture(world, TeamId.Team1, wire);
        var interpolator = new SnapshotInterpolator();
        var scene = new UnitScene(new UnitLooks(Content, wire));
        Assert.That(interpolator.Update(history, (uint)world.Tick, world.Tick), Is.True);
        scene.Update(interpolator);
        Assert.That((scene.Count, scene[0].Stunned), Is.EqualTo((1, stunned)));
    }

    /// <summary>The Duke's great ability: he grows as the others climb into the coat, stands large in it, and is small again as it ends.</summary>
    [Test]
    public void Three_in_one_coat_are_taller_than_one_and_climb_up_and_down()
    {
        var rig = new ClaimantRig("claimant.duke");
        rig.Cast(AbilitySlots.Ultimate, rig.Me.Position);
        while (rig.Me.CoatUntil == 0) rig.Run(1);
        long ends = rig.Me.CoatUntil, begins = ends - rig.Me.CoatLasts, climb = (long)UnitScene.ClimbTicks;
        var wire = new WireContent(Content);
        var history = new SnapshotHistory();
        var interpolator = new SnapshotInterpolator();
        var scene = new UnitScene(new UnitLooks(Content, wire));
        float At(long tick)
        {
            while (rig.World.Tick < tick) rig.Run(1);
            history.Capture(rig.World, rig.Me.Team, wire);
            Assert.That(interpolator.Update(history, (uint)rig.World.Tick, rig.World.Tick), Is.True);
            scene.Update(interpolator);
            SceneUnit he = scene[scene.Find(rig.Me.Id)];
            Assert.That(he.Height, Is.EqualTo(scene.Looks[he.Archetype].Height * (1f + he.Swollen)).Within(1e-4f));
            return he.Swollen;
        }

        Assert.That((rig.World.Tick, At(begins)), Is.EqualTo((begins, 0f)));
        Assert.That(At(begins + climb / 2), Is.EqualTo(UnitScene.InOneCoat / 2).Within(1e-3f));
        Assert.That((At(begins + climb), At((begins + ends) / 2), At(ends - climb)), Is.EqualTo((UnitScene.InOneCoat, UnitScene.InOneCoat, UnitScene.InOneCoat)));
        Assert.That(At(ends - climb / 2), Is.EqualTo(UnitScene.InOneCoat / 2).Within(1e-3f));
        Assert.That((At(ends), At(ends + 1)), Is.EqualTo((0f, 0f)));
        Assert.That(scene.Count, Is.EqualTo(3), "all three stand there again");
        for (int i = 0; i < scene.Count; i++)
            if (scene[i].Id != rig.Me.Id) Assert.That(scene[i].Swollen, Is.Zero);
    }

    /// <summary>
    /// A 1v1 through the server, the client in Team 1's seat at 60 fps: every frame the scene holds exactly the
    /// interpolator's units, each as its snapshot shows it, and its appeared and gone lists, applied to a pool, give
    /// exactly the units drawn (a slot reused by a new unit is the old one gone and the new one come).
    /// </summary>
    [Test]
    public void Each_frame_the_scene_is_the_interpolated_units_and_its_changes_keep_a_pool_exact()
    {
        GameContent content = Content;
        var loop = new Loopback();
        var server = new MatchServer(content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(content, session);
        var scene = new UnitScene(new UnitLooks(content, session.Wire));

        var pool = new HashSet<UnitId>();
        var kinds = new Dictionary<UnitKind, int>();
        var acts = new Dictionary<ActKind, int>();
        int winding = 0;
        int frames = 0, reused = 0, appeared = 0, gone = 0, dead = 0, hidden = 0, snapped = 0, later = 0;
        var left = new HashSet<int>();
        double time = 0;
        for (int tick = 0; tick < 4 * 60 * 30; tick++)
        {
            for (int f = 0; f < 2; f++, time += 1.0 / 60)
            {
                loop.Pump();
                link.Frame(time);
                scene.Update(link.Interpolator);
                frames++;

                SnapshotInterpolator interp = link.Interpolator;
                Assert.That(scene.Count, Is.EqualTo(interp.Count));
                for (int k = 0; k < scene.Count; k++)
                {
                    SceneUnit u = scene[k];
                    InterpolatedUnit i = interp[k];
                    UnitView v = interp.From![i.Index];
                    Assert.That((u.Id, u.Position, u.Facing, u.Snapped), Is.EqualTo((i.Id, i.Position, i.Facing, i.Snapped)));
                    Assert.That((u.Archetype, u.Team, u.Dead, u.Hidden, u.Invulnerable), Is.EqualTo((v.Archetype, v.Team, v.IsDead, v.Hidden, v.Invulnerable)));
                    Assert.That((u.Act, u.ActSlot), Is.EqualTo((v.Act, v.ActSlot)));
                    Assert.That(u.Stunned, Is.EqualTo((v.Statuses & (1 << 0 | 1 << 4)) != 0), "stunned or knocked up, by bit");
                    Assert.That(u.ActWindup, Is.EqualTo(v.ActWindup / 30f).Within(1e-6f));
                    double age = v.Act == ActKind.None ? 0 : (interp.From.Tick + (interp.To == null ? 0f : interp.Alpha * (interp.To.Tick - interp.From.Tick)) - v.ActTick) / 30.0;
                    Assert.That(u.ActAge, Is.EqualTo(Math.Max(0, age)).Within(1e-3), "since when, at the moment drawn");
                    if (v.Act != ActKind.None) acts[v.Act] = acts.GetValueOrDefault(v.Act) + 1;
                    if (v.Act == ActKind.Attack && u.ActAge < u.ActWindup) winding++;
                    Assert.That(u.Radius, Is.EqualTo(scene.Looks[v.Archetype].Radius));
                    Assert.That(u.Health, Is.EqualTo(v.MaxHealth > 0 ? (float)v.Health / v.MaxHealth : 0f));
                    Assert.That(u.Shield, Is.EqualTo(v.MaxHealth > 0 ? (float)v.Shield / v.MaxHealth : 0f));
                    Assert.That((u.Resource, u.Level), Is.EqualTo((v.MaxResource > 0 ? (float)v.Resource / v.MaxResource : 0f, v.Level)));
                    UnitKind expected = v.Role == UnitRole.Claimant ? UnitKind.Claimant
                        : v.Role == UnitRole.Structure ? UnitKind.Structure
                        : v.Role == UnitRole.Device ? UnitKind.Device
                        : v.Team == TeamId.Neutral || scene.Looks[v.Archetype].Id == Sim.Structures.KnightSystem.Id ? UnitKind.Monster : UnitKind.Levy;
                    Assert.That(u.Kind, Is.EqualTo(expected), $"{u.Id} {v.Role} {v.Team}");
                    kinds[u.Kind] = kinds.GetValueOrDefault(u.Kind) + 1;
                    if (u.Dead) dead++;
                    if (u.Hidden) hidden++;
                    if (u.Snapped) snapped++;
                }

                var goneIndices = new HashSet<int>();
                for (int g = 0; g < scene.GoneCount; g++)
                {
                    Assert.That(pool.Remove(scene.Gone(g)), Is.True, "only what was there goes");
                    goneIndices.Add(scene.Gone(g).Index);
                    left.Add(scene.Gone(g).Index);
                }
                for (int a = 0; a < scene.AppearedCount; a++)
                {
                    Assert.That(pool.Add(scene.Appeared(a)), Is.True, "only what was not there comes");
                    if (goneIndices.Contains(scene.Appeared(a).Index)) reused++;
                    else if (left.Contains(scene.Appeared(a).Index)) later++;
                }
                appeared += scene.AppearedCount;
                gone += scene.GoneCount;
                Assert.That(pool.SetEquals(Enumerable.Range(0, scene.Count).Select(k => scene[k].Id)), Is.True, $"frame {frames}");
            }
            server.Tick();
        }

        TestContext.Out.WriteLine($"{frames} frames; {appeared} appeared, {gone} gone, {reused} slots reused in one frame, {later} later; " +
                                  string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")) +
                                  $"; dead {dead}, hidden {hidden}, snapped {snapped}");
        Assert.That(kinds.GetValueOrDefault(UnitKind.Claimant), Is.GreaterThan(0));
        Assert.That(kinds.GetValueOrDefault(UnitKind.Levy), Is.GreaterThan(0));
        Assert.That(kinds.GetValueOrDefault(UnitKind.Structure), Is.GreaterThan(0));
        Assert.That(acts.GetValueOrDefault(ActKind.Attack), Is.GreaterThan(1000));
        Assert.That(acts.GetValueOrDefault(ActKind.Cast), Is.GreaterThan(100));
        Assert.That(winding, Is.GreaterThan(500), "seen before the blow falls, not only after");
        Assert.That(gone, Is.GreaterThan(50), "Levies fall and leave");
        Assert.That(later, Is.GreaterThan(0), "a fallen Levy's slot taken by a new one later is a new unit");
    }

    /// <summary>
    /// The client plays Kesh, learns Turncloak and hides in an allied Levy: the scene draws him hidden while the
    /// server has him so, and plain once he is out. (Hidden on the wire is this, not brush: brush is not sent.)
    /// </summary>
    [Test]
    public void Kesh_hidden_in_a_Levy_is_drawn_hidden_and_plain_once_out()
    {
        const int Turncloak = 2;
        GameContent content = Content;
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { "claimant.kesh" };
        (Loopback loop, MatchServer server, ClientLink link) = Run(content, 30, config);
        var scene = new UnitScene(new UnitLooks(content, new WireContent(content)));
        UnitId me = link.Session.Claimant;
        Assert.That(server.World.Units.TryGet(me, out Unit? kesh), Is.True);
        Assert.That(kesh!.Archetype, Is.EqualTo("claimant.kesh"));
        double time = 1.0;
        void Step()
        {
            for (int f = 0; f < 2; f++, time += 1.0 / 60)
            {
                loop.Pump();
                link.Frame(time);
                scene.Update(link.Interpolator);
            }
            server.Tick();
        }
        bool? DrawnHidden()
        {
            for (int k = 0; k < scene.Count; k++)
                if (scene[k].Id == me) return scene[k].Hidden;
            return null;
        }

        Assert.That(link.Session.Queue(Command.LevelUp(me, Turncloak)), Is.True);
        Step();
        Assert.That(DrawnHidden(), Is.False, "in plain sight at first");
        int ticks = 0;
        for (; ticks < 6 * 60 * 30 && !kesh.Hidden.IsActive; ticks++)
        {
            if (ticks % 30 == 0)
            {
                Unit? host = null;
                foreach (Unit u in server.World.Units)
                    if (u.Team == TeamId.Team1 && u.Role == UnitRole.Expendable && !u.IsDead &&
                        (host == null || Vec2.Distance(u.Position, kesh.Position) < Vec2.Distance(host.Position, kesh.Position)))
                        host = u;
                if (host != null) link.Session.Queue(Command.Cast(me, Turncloak, host.Position, host.Id));
            }
            Step();
        }
        Assert.That(kesh.Hidden.IsActive, Is.True, "he got into a Levy");
        for (int t = 0; t < 6; t++) Step(); // the view's hundred milliseconds
        Assert.That(kesh.Hidden.IsActive, Is.True);
        Assert.That(DrawnHidden(), Is.True);
        for (ticks = 0; ticks < 3000 && kesh.Hidden.IsActive; ticks++) Step();
        Assert.That(kesh.Hidden.IsActive, Is.False, "the hiding ends");
        for (int t = 0; t < 6; t++) Step();
        Assert.That(DrawnHidden(), Is.False);
    }

    private static (Loopback, MatchServer, ClientLink) Run(GameContent content, int ticks, MatchConfig? config = null)
    {
        var loop = new Loopback();
        var server = new MatchServer(content, config ?? MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        var link = new ClientLink(content, loop.Join(TeamId.Team1, 0));
        double time = 0;
        for (int tick = 0; tick < ticks; tick++, time += 1.0 / 30)
        {
            loop.Pump();
            link.Frame(time);
            server.Tick();
        }
        return (loop, server, link);
    }

    /// <summary>
    /// The case a match rarely shows within one frame: a slot that holds another unit at the next update. Two
    /// points of one match (2 and 4 minutes in), fed one after the other, give slots whose units differ.
    /// </summary>
    [Test]
    public void A_slot_holding_a_new_unit_at_the_next_update_is_the_old_one_gone_and_the_new_one_come()
    {
        GameContent content = Content;
        ClientLink early = Run(content, 2 * 60 * 30).Item3, late = Run(content, 4 * 60 * 30).Item3;
        var scene = new UnitScene(new UnitLooks(content, new WireContent(content)));
        scene.Update(early.Interpolator);
        var before = Enumerable.Range(0, scene.Count).Select(k => scene[k].Id).ToDictionary(id => id.Index);
        scene.Update(late.Interpolator);
        var after = Enumerable.Range(0, scene.Count).Select(k => scene[k].Id).ToDictionary(id => id.Index);

        int[] replaced = before.Keys.Where(i => after.TryGetValue(i, out UnitId now) && now != before[i]).ToArray();
        Assert.That(replaced, Is.Not.Empty, "Levies' slots hold other Levies two minutes on");
        var gone = Enumerable.Range(0, scene.GoneCount).Select(scene.Gone).ToHashSet();
        var come = Enumerable.Range(0, scene.AppearedCount).Select(scene.Appeared).ToHashSet();
        foreach (int i in replaced)
        {
            Assert.That(gone, Does.Contain(before[i]));
            Assert.That(come, Does.Contain(after[i]));
        }
        Assert.That(gone, Is.EquivalentTo(before.Values.Where(id => !after.Values.Contains(id))));
        Assert.That(come, Is.EquivalentTo(after.Values.Where(id => !before.Values.Contains(id))));
        Assert.That(gone.Count, Is.EqualTo(scene.GoneCount), "each once");
        Assert.That(come.Count, Is.EqualTo(scene.AppearedCount));
    }

    [Test]
    public void With_nothing_to_draw_everything_shown_is_gone_and_nothing_is_allocated_per_update()
    {
        GameContent content = Content;
        var loop = new Loopback();
        var server = new MatchServer(content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(content, session);
        var scene = new UnitScene(new UnitLooks(content, session.Wire));
        double time = 0;
        for (int tick = 0; tick < 120; tick++, time += 1.0 / 30)
        {
            loop.Pump();
            link.Frame(time);
            scene.Update(link.Interpolator);
            server.Tick();
        }
        Assert.That(scene.Count, Is.GreaterThan(5));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) scene.Update(link.Interpolator);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        Assert.That((scene.AppearedCount, scene.GoneCount), Is.EqualTo((0, 0)), "the same frame again changes nothing");

        int shown = scene.Count;
        var empty = new SnapshotInterpolator();
        scene.Update(empty);
        Assert.That((scene.Count, scene.AppearedCount, scene.GoneCount), Is.EqualTo((0, 0, shown)));
        scene.Update(link.Interpolator);
        Assert.That((scene.Count, scene.AppearedCount, scene.GoneCount), Is.EqualTo((shown, shown, 0)), "and back");

        scene.TellAgain();
        scene.Update(link.Interpolator);
        Assert.That((scene.Count, scene.AppearedCount, scene.GoneCount), Is.EqualTo((shown, shown, 0)), "everyone has come, and nobody is told to have left");
        Assert.That(Enumerable.Range(0, shown).Select(scene.Appeared), Is.EquivalentTo(Enumerable.Range(0, shown).Select(i => scene[i].Id)));
        scene.Update(link.Interpolator);
        Assert.That((scene.AppearedCount, scene.GoneCount), Is.EqualTo((0, 0)), "once");
        scene.TellAgain();
        scene.Update(empty);
        Assert.That((scene.AppearedCount, scene.GoneCount), Is.EqualTo((0, shown)), "who did leave is told");
    }
}
