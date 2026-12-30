using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>Per-team snapshots, encoded in full (docs/BLUEPRINT.md §3).</summary>
public class SnapshotTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    /// <summary>A Medium 5v5 at 3:00: Levies in lane, bots fighting and shopping, some of each team in fog.</summary>
    private static MatchSession _match = null!;

    [OneTimeSetUp]
    public void PlayThreeMinutes()
    {
        var live = new LiveMatch(4);
        var session = live.Session;
        live.To(3 * 1800);
        _match = session;
    }

    private static List<Unit> Units(World world)
    {
        var all = new List<Unit>();
        foreach (Unit u in world.Units) all.Add(u);
        return all;
    }

    private static Snapshot Take(TeamId team)
    {
        var snapshot = new Snapshot();
        snapshot.Capture(_match.World, team, Wire);
        return snapshot;
    }

    private static (byte[] buffer, int bytes) Encode(Snapshot snapshot)
    {
        var buffer = new byte[64 * 1024];
        var writer = new BitWriter(buffer);
        Assert.That(snapshot.Write(writer), Is.True);
        return (buffer, writer.ByteCount);
    }

    // ---------------- What a unit is ----------------

    [Test]
    public void Every_unit_in_a_match_knows_the_content_it_was_made_from()
    {
        List<Unit> all = Units(_match.World);
        Assert.That(all.All(u => u.Archetype.Length > 0), Is.True, string.Join(", ", all.Where(u => u.Archetype.Length == 0)));
        Assert.That(_match.Team1.Select(u => u.Archetype), Is.EqualTo(Bots.Lineups.Draw(5, 4).Team1));
        Assert.That(all.Any(u => u.Archetype == "throne"), Is.True);
        Assert.That(all.Any(u => u.Archetype.StartsWith("bulwark.", StringComparison.Ordinal)), Is.True);
        Assert.That(all.Any(u => u.Archetype.StartsWith("levy.", StringComparison.Ordinal)), Is.True);
        Assert.That(all.Any(u => u.Team == TeamId.Neutral && Content.Monsters.MonsterIds.Contains(u.Archetype)), Is.True);
    }

    [Test]
    public void A_reused_slot_forgets_its_archetype()
    {
        var pool = new UnitPool(4);
        Unit a = pool.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
        a.Archetype = "claimant.vesper";
        pool.Despawn(a.Id);
        Assert.That(a.Archetype, Is.Empty);
        Assert.That(pool.Spawn(TeamId.Team1, Vec2.Zero, 0.5f).Archetype, Is.Empty);
    }

    [Test]
    public void Wire_numbers_are_sorted_ids_with_zero_for_none_and_the_same_on_every_load()
    {
        var again = new WireContent(GameContent.Load(MatchFactoryTests.Read));
        Assert.That(Wire.Archetype(0), Is.Empty);
        Assert.That(Wire.ArchetypeIndex(""), Is.Zero);
        Assert.That(Wire.ArchetypeIndex("claimant.nobody"), Is.Zero);
        var ids = Enumerable.Range(1, Wire.ArchetypeCount - 1).Select(Wire.Archetype).ToList();
        Assert.That(ids, Is.EqualTo(ids.OrderBy(x => x, StringComparer.Ordinal).ToList()));
        Assert.That(ids, Has.Count.EqualTo(Content.Claimants.Count + Content.Levies.Ids.Count + Content.Structures.Ids.Count + Content.Monsters.MonsterIds.Count + Content.Devices.Count + 14), "and Fen, two more of the Duke, the magpie, Sidony's two likenesses, the rat, the looking glass, the rod, the grave, the hawk, the loaf, the doll and the snare");
        for (int i = 0; i < Wire.ArchetypeCount; i++)
        {
            Assert.That(again.Archetype(i), Is.EqualTo(Wire.Archetype(i)));
            Assert.That(Wire.ArchetypeIndex(Wire.Archetype(i)), Is.EqualTo(i));
        }
        Assert.That(again.Fingerprint, Is.EqualTo(Content.Fingerprint));
        Assert.That(Wire.RegaliaCount, Is.EqualTo(Content.Regalia.Count));
    }

    // ---------------- What a team is shown ----------------

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void A_team_sees_all_its_own_units_and_only_the_others_it_can_see(TeamId team)
    {
        World world = _match.World;
        Snapshot s = Take(team);
        var sent = new HashSet<UnitId>(Enumerable.Range(0, s.Count).Select(i => s[i].Id));
        List<Unit> all = Units(world);
        foreach (Unit u in all)
            Assert.That(sent.Contains(u.Id), Is.EqualTo(u.Team == team || world.CanSee(team, u)), u.ToString());
        Assert.That(all.Count(u => !sent.Contains(u.Id)), Is.GreaterThan(0), "someone should be in fog at 3:00, or this test proves nothing");
        Assert.That(all.Count(u => u.Team != team && sent.Contains(u.Id)), Is.GreaterThan(0), "and someone not ours in sight");
    }

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void Each_view_matches_the_world_to_wire_precision(TeamId team)
    {
        World world = _match.World;
        Snapshot s = Take(team);
        for (int i = 0; i < s.Count; i++)
        {
            UnitView v = s[i];
            Assert.That(world.Units.TryGet(v.Id, out Unit? u), Is.True);
            string who = u!.ToString();
            Assert.That(Wire.Archetype(v.Archetype), Is.EqualTo(u.Archetype), who);
            Assert.That(v.Team, Is.EqualTo(u.Team), who);
            Assert.That(v.Role, Is.EqualTo(u.Role), who);
            Assert.That(Vec2.Distance(v.Position, u.Position), Is.LessThanOrEqualTo(0.0071f), who);
            Assert.That(v.Facing, Is.EqualTo(Quantize.ToAngle(u.Facing)), who);
            Assert.That(v.IsDead, Is.EqualTo(u.IsDead), who);
            Assert.That(v.Health, Is.EqualTo(u.IsDead ? 0 : (int)Math.Ceiling(u.Health)), who);
            Assert.That(v.MaxHealth, Is.EqualTo((int)Math.Ceiling(u.Stats.Get(StatId.MaxHealth))), who);
            Assert.That(v.Level, Is.EqualTo(u.Role == UnitRole.Claimant ? u.Stats.Level : 0), who);
            Assert.That(v.Resource, Is.EqualTo(u.Role == UnitRole.Claimant ? (int)Math.Ceiling(u.Resource) : 0), who);
            Assert.That(v.CastingSlot(s.Tick), Is.EqualTo(u.Casting.IsActive ? u.Casting.Slot : -1), who);
            Assert.That(v.Hidden, Is.EqualTo(u.Hidden.IsActive), who);
            Assert.That(Wire.LaneAt(v.Lane), Is.SameAs(u.Brain.Lane), who);
            Assert.That(v.Invulnerable, Is.EqualTo(u.IsInvulnerable), who);
            for (int k = 0; k < Snapshot.ShownStatuses.Length; k++)
                Assert.That((v.Statuses >> k & 1) != 0, Is.EqualTo(u.Statuses.Has(Snapshot.ShownStatuses[k], world.Tick)), who);
        }
        Assert.That(s.Tick, Is.EqualTo((uint)world.Tick));
        Assert.That(s.Team, Is.EqualTo(team));
        var views = Enumerable.Range(0, s.Count).Select(i => s[i]).ToArray();
        Assert.That(views.Where(v => v.Role == UnitRole.Expendable && v.Lane > 0).Select(v => v.Lane).Distinct().Count(), Is.GreaterThan(1), "Levies in more than one lane");
        Assert.That(views.Count(v => v.Role == UnitRole.Structure && v.Lane > 0), Is.GreaterThan(0), "Bulwarks with their lanes");
        Assert.That(views.Count(v => v.Invulnerable), Is.GreaterThan(0), "inner Bulwarks still protected");
        Assert.That(views.Count(v => v.Role == UnitRole.Structure && !v.Invulnerable), Is.GreaterThan(0), "and outer ones not");
    }

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void Purse_cooldowns_and_regalia_go_to_the_owning_team_only(TeamId team)
    {
        World world = _match.World;
        Snapshot s = Take(team);
        Assert.That(s.PrivateCount, Is.EqualTo(5));
        IReadOnlyList<Unit> mine = _match.Team(team);
        for (int i = 0; i < s.PrivateCount; i++)
        {
            ClaimantPrivate p = s.Private(i);
            world.Units.TryGet(s[p.View].Id, out Unit? u);
            Assert.That(mine, Does.Contain(u), "private blocks are for our own Claimants");
            Assert.That(p.Gold, Is.EqualTo(u!.Gold));
            Assert.That(p.SkillPoints, Is.EqualTo(u.SkillPoints));
            Assert.That(p.Experience, Is.EqualTo((int)Math.Ceiling(u.Experience)));
            Assert.That(p.RespawnTicks, Is.EqualTo(u.IsDead ? u.RespawnAtTick - world.Tick : 0));
            for (int a = 0; a < AbilitySlots.Count; a++)
            {
                Assert.That(p.Ranks[a], Is.EqualTo(u.Abilities[a].Rank));
                Assert.That(p.CooldownTicks[a], Is.EqualTo(Math.Max(0, u.Abilities[a].ReadyAtTick - world.Tick)));
            }
            for (int r = 0; r < HollowCrown.Sim.Items.Inventory.Slots; r++)
                Assert.That(p.Regalia[r], Is.EqualTo(u.Regalia[r] == null ? 0 : u.Regalia[r]!.Index + 1));
            Assert.That((p.Undoes, p.UndoesSale), Is.EqualTo((u.Regalia.Trades?.Last is { } last ? last.Index + 1 : 0, u.Regalia.Trades?.WasSale ?? false)));
            Assert.That(p.RallyTicks, Is.EqualTo(Math.Max(0, u.Regalia.RallyReadyAt - world.Tick)));
            Assert.That(p.DraughtTicks, Is.EqualTo(u.Regalia.DraughtTicks(world.Tick)));
            Assert.That(p.Order, Is.EqualTo(u.Order.Type));
            Assert.That(p.OrderSlot, Is.EqualTo(u.Order.Type == OrderType.Cast ? u.Order.Slot : 0));
            Assert.That(p.OrderTarget, Is.EqualTo(u.Order.Target));
            Assert.That(p.OrderPoint, Is.EqualTo(Quantize.Point(u.Order.Point)));
            Assert.That(p.HitTicksAgo, Is.EqualTo(u.LastAttackedAtTick > 0 ? world.Tick - u.LastAttackedAtTick : -1));
            Assert.That(p.MoveSpeedMm, Is.EqualTo((int)MathF.Round(u.MoveSpeed(world.Tick) * 1000f)));
            Assert.That(p.CanMove, Is.EqualTo(u.CanMove(world.Tick)));
            Assert.That(p.Displaced, Is.EqualTo(u.Displacement.IsActive));
            for (int k = 0; k < OwnStats.Count; k++)
                Assert.That(p.Stats[k], Is.EqualTo((int)MathF.Round(u.Stats.Get(OwnStats.Id(k)) * 100f)), OwnStats.Id(k).ToString());
        }
        Assert.That(Enumerable.Range(0, s.PrivateCount).Count(i => s.Private(i).MoveSpeedMm > 3000), Is.GreaterThanOrEqualTo(3), "Claimants walk at over 3 m/s, but for one or two that are slowed");
        Assert.That(Enumerable.Range(0, s.PrivateCount).Count(i => s.Private(i).Order != OrderType.None), Is.GreaterThan(0), "someone has an order");
        Assert.That(Enumerable.Range(0, s.PrivateCount).Count(i => s.Private(i).HitTicksAgo >= 0), Is.GreaterThan(0), "someone has been hit");
        Assert.That(Enumerable.Range(0, s.PrivateCount).Sum(i => s.Private(i).Gold + s.Private(i).Regalia.Sum()), Is.GreaterThan(0),
            "three minutes in, someone has gold or Regalia");
    }

    [Test]
    public void Casts_statuses_and_shields_are_shown()
    {
        var live = new LiveMatch(4);
        var session = live.Session;
        World world = session.World;
        live.To(10 * 1800);
        Unit? caster = null;
        // Only four abilities have a wind-up, all ultimates (level 6), so wait for one of them past 10:00.
        for (int i = 0; i < 5 * 1800 && caster == null; i++)
        {
            live.To(world.Tick + 1);
            caster = session.Team1.Concat(session.Team2).FirstOrDefault(u => u.Casting.IsActive && !u.Statuses.Has(StatusKind.Nearsight, world.Tick));
        }
        Assert.That(caster, Is.Not.Null, "some Claimant winds up an ultimate between 10:00 and 15:00");
        TeamId team = caster!.Team;
        Unit struck = session.Team(team).First(u => u != caster && !u.IsDead);
        struck.ApplyStatus(StatusKind.Stun, world.NewModifierSource(), caster.Id, world.Tick, 30);
        struck.ApplyStatus(StatusKind.Slow, world.NewModifierSource(), caster.Id, world.Tick, 30, 0.3f);
        struck.ApplyStatus(StatusKind.Nearsight, world.NewModifierSource(), caster.Id, world.Tick, 30, 0.5f);
        struck.Shields.Add(world.NewModifierSource(), 123.4f);

        var s = new Snapshot();
        s.Capture(world, team, Wire);
        UnitView cv = Enumerable.Range(0, s.Count).Select(i => s[i]).Single(v => v.Id == caster.Id);
        UnitView sv = Enumerable.Range(0, s.Count).Select(i => s[i]).Single(v => v.Id == struck.Id);
        Assert.That((cv.Act, cv.ActSlot, cv.ActTick + cv.ActWindup), Is.EqualTo((ActKind.Cast, caster.Casting.Slot, world.Tick + caster.Casting.TicksLeft)), "and when it goes off");
        Assert.That((cv.CastingSlot(world.Tick), cv.CastingSlot(world.Tick + caster.Casting.TicksLeft - 1), cv.CastingSlot(world.Tick + caster.Casting.TicksLeft), sv.CastingSlot(world.Tick)),
            Is.EqualTo((caster.Casting.Slot, caster.Casting.Slot, -1, -1)), "winding up until then");
        Assert.That(sv.Statuses, Is.EqualTo(1 << 0 | 1 << 2 | 1 << 5), "stun, slow and nearsight, by bit");
        Assert.That((sv.Dim, cv.Dim), Is.EqualTo((50, 0)));
        Assert.That(sv.Shield, Is.EqualTo((int)Math.Ceiling(struck.Shields.Total)));
        Assert.That(sv.Shield, Is.GreaterThanOrEqualTo(124));

        (byte[] buffer, int bytes) = Encode(s);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Wire), Is.True);
        AssertSame(back, s);
    }

    [Test]
    public void Whoever_channels_the_crown_is_seen_to()
    {
        var crown = new CrownWorld(claim: false);
        long began = crown.World.Tick + 1;
        crown.World.Commands.Enqueue(Command.Claim(crown.Wearer.Id));
        crown.Step(12);
        var s = new Snapshot();
        s.Capture(crown.World, TeamId.Team1, Wire);
        UnitView v = s[FirstIndex(s, u => u.Id == crown.Wearer.Id)];
        Assert.That((v.Act, v.ActSlot, v.ActTick, v.ActWindup), Is.EqualTo((ActKind.Claim, 0, (uint)began, 0)));
        (byte[] buffer, int bytes) = Encode(s);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Wire) && back.ContentEquals(s), Is.True);
        crown.Step(60);
        s.Capture(crown.World, TeamId.Team1, Wire);
        Assert.That(s[FirstIndex(s, u => u.Id == crown.Wearer.Id)].Act, Is.EqualTo(ActKind.None), "crowned: it is over");
    }

    // ---------------- On the wire ----------------

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void A_snapshot_round_trips_exactly(TeamId team)
    {
        Snapshot s = Take(team);
        (byte[] buffer, int bytes) = Encode(s);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Wire), Is.True);
        AssertSame(back, s);
    }

    private static void AssertSame(Snapshot got, Snapshot sent)
    {
        Assert.That(got.Tick, Is.EqualTo(sent.Tick));
        Assert.That(got.Team, Is.EqualTo(sent.Team));
        Assert.That(got.Result, Is.EqualTo(sent.Result));
        Assert.That(got.CrownStatus, Is.EqualTo(sent.CrownStatus));
        Assert.That(got.CrownSeen, Is.EqualTo(sent.CrownSeen));
        Assert.That(got.CrownPosition, Is.EqualTo(sent.CrownPosition));
        Assert.That(got.CrownCarrier, Is.EqualTo(sent.CrownCarrier));
        Assert.That(got.Count, Is.EqualTo(sent.Count));
        for (int i = 0; i < sent.Count; i++) Assert.That(got[i], Is.EqualTo(sent[i]), $"view {i}");
        Assert.That(got.ProjectileCount, Is.EqualTo(sent.ProjectileCount));
        for (int i = 0; i < sent.ProjectileCount; i++) Assert.That(got.Projectile(i), Is.EqualTo(sent.Projectile(i)), $"projectile {i}");
        Assert.That(got.AreaCount, Is.EqualTo(sent.AreaCount));
        for (int i = 0; i < sent.AreaCount; i++) Assert.That(got.Area(i), Is.EqualTo(sent.Area(i)), $"area {i}");
        Assert.That(got.LanternCount, Is.EqualTo(sent.LanternCount));
        for (int i = 0; i < sent.LanternCount; i++) Assert.That(got.Lantern(i), Is.EqualTo(sent.Lantern(i)), $"lantern {i}");
        Assert.That(got.PrivateCount, Is.EqualTo(sent.PrivateCount));
        for (int i = 0; i < sent.PrivateCount; i++)
        {
            ClaimantPrivate a = got.Private(i), b = sent.Private(i);
            Assert.That((a.View, a.Gold, a.Experience, a.SkillPoints, a.RespawnTicks), Is.EqualTo((b.View, b.Gold, b.Experience, b.SkillPoints, b.RespawnTicks)));
            Assert.That(a.Ranks, Is.EqualTo(b.Ranks));
            Assert.That(a.CooldownTicks, Is.EqualTo(b.CooldownTicks));
            Assert.That(a.Regalia, Is.EqualTo(b.Regalia));
            Assert.That((a.Undoes, a.UndoesSale), Is.EqualTo((b.Undoes, b.UndoesSale)));
            Assert.That((a.MoveSpeedMm, a.CanMove, a.Displaced), Is.EqualTo((b.MoveSpeedMm, b.CanMove, b.Displaced)));
            Assert.That(a.Stats, Is.EqualTo(b.Stats));
        }
    }

    [Test]
    public void A_full_snapshot_costs_under_twenty_two_bytes_a_unit()
    {
        // Measured over a whole Medium 5v5 (seed 4, 28.5 min): 1,304 bytes on average, 2,146 at most (131 units at 27
        // min). Too big for one datagram and about 39 KiB/s at 30 Hz, so full snapshots are for joining and
        // reconnecting, over the reliable channel (which splits them); play runs on deltas (BLUEPRINT §3).
        Snapshot s = Take(TeamId.Team1);
        (_, int bytes) = Encode(s);
        TestContext.Out.WriteLine($"full snapshot at 3:00: {s.Count} units, {bytes} bytes, {bytes / (double)s.Count:0.0} bytes a unit, {s.LanternCount} lanterns");
        // Beside the units: a lantern takes 46 bits, a line of the scoreboard up to 12 bytes, a death in the kill feed 6,
        // an own Claimant's stats (protocol 14) up to 22, its six slots of Regalia a byte each, its role and spells 2.
        // Twenty-two and no longer twenty-one since the hunters are at their camps by now: wounded monsters say more.
        Assert.That(bytes, Is.LessThan(22 * s.Count + (22 + 6 + 2) * s.PrivateCount + 7 * s.LanternCount + (12 + 6) * s.Score.SeatCount + 6 * s.Score.RecentFalls));
    }

    // ---------------- The Crown ----------------

    private sealed class CrownWorld
    {
        public readonly World World;
        public readonly Match Match;
        public readonly Unit Wearer, Rival;

        /// <param name="vision">False leaves out the vision system: the fog is there but never lifts, so nobody sees
        /// anyone of the other team. That is the only way to wear the crown unseen, since the Crowned one is otherwise
        /// visible to all (BLUEPRINT §13).</param>
        public CrownWorld(bool claim = true, bool vision = true)
        {
            MapDefinition map = Content.Map;
            World = new World(64, seed: 3) { Navigation = NavGrid.Build(map), Vision = VisionGrid.Build(map) };
            CrownSystem.Setup(World, map, CrownRules.Load("""
                { "schema": 1, "spawnSeconds": 1, "channelSeconds": 1, "claimRange": 2.5, "carrierMoveSpeed": 0,
                  "auraClaimantPower": 0, "auraLevyMoveSpeed": 0 }
                """));
            Match = new Match(World, vision
                ? new ISimSystem[] { new CommandSystem(), new MovementSystem(), new CrownSystem(), new VisionSystem() }
                : new ISimSystem[] { new CommandSystem(), new MovementSystem(), new CrownSystem() });
            Vec2 dais = World.Crown!.Dais;
            Wearer = Claimant(TeamId.Team1, dais);
            Rival = Claimant(TeamId.Team2, new Vec2(dais.X, 5f)); // far off: fog between them
            Step(40);
            Assert.That(World.Crown.Status, Is.EqualTo(CrownStatus.OnGround));
            if (!claim) return;
            World.Commands.Enqueue(Command.Claim(Wearer.Id));
            Step(60);
            Assert.That(World.Crown.Status, Is.EqualTo(CrownStatus.Carried));
        }

        private Unit Claimant(TeamId team, Vec2 at)
        {
            Unit u = World.Units.Spawn(team, at, 0.5f);
            u.Role = UnitRole.Claimant;
            u.Stats.SetBase(StatId.MaxHealth, 1000);
            u.Stats.SetBase(StatId.MoveSpeed, 5);
            u.SightRange = 10f;
            u.RestoreFullHealth();
            return u;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) Match.Step();
        }
    }

    [Test]
    public void The_crowned_one_is_shown_to_the_enemy_however_far_away()
    {
        var c = new CrownWorld();
        Assert.That(Vec2.Distance(c.Wearer.Position, c.Rival.Position), Is.GreaterThan(c.Rival.SightRange * 3));
        var s = new Snapshot();
        s.Capture(c.World, TeamId.Team2, Wire);
        Assert.That(s.CrownStatus, Is.EqualTo(CrownStatus.Carried));
        Assert.That(s.CrownSeen, Is.True);
        Assert.That(s.CrownCarrier, Is.EqualTo(c.Wearer.Id));
        Assert.That(s.CrownPosition, Is.EqualTo(Quantize.Point(c.Wearer.Position)));
        Assert.That(Enumerable.Range(0, s.Count).Any(i => s[i].Id == c.Wearer.Id), Is.True, "the wearer's unit is sent too");

        (byte[] buffer, int bytes) = Encode(s);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Wire), Is.True);
        AssertSame(back, s);
    }

    [Test]
    public void A_crown_worn_by_someone_unseen_shows_as_worn_but_not_where_or_by_whom()
    {
        var c = new CrownWorld(vision: false);
        Assert.That(c.World.CanSee(TeamId.Team2, c.Wearer), Is.False);
        var s = new Snapshot();
        s.Capture(c.World, TeamId.Team2, Wire);
        Assert.That(s.CrownStatus, Is.EqualTo(CrownStatus.Carried));
        Assert.That(s.CrownSeen, Is.False);
        Assert.That(s.CrownCarrier.IsNone, Is.True);
        Assert.That(s.CrownPosition, Is.EqualTo(Vec2.Zero));
        Assert.That(Enumerable.Range(0, s.Count).All(i => s[i].Team == TeamId.Team2), Is.True);

        (byte[] buffer, int bytes) = Encode(s);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Wire), Is.True);
        AssertSame(back, s);

        s.Capture(c.World, TeamId.Team1, Wire);
        Assert.That(s.CrownSeen, Is.True, "the wearer's own team");
        Assert.That(s.CrownCarrier, Is.EqualTo(c.Wearer.Id));
    }

    [Test]
    public void A_crown_on_the_ground_is_public_and_an_absent_one_has_no_place()
    {
        Assert.That(Take(TeamId.Team1).CrownStatus, Is.EqualTo(CrownStatus.Absent), "no crown at 3:00");

        var c = new CrownWorld(claim: false);
        var s = new Snapshot();
        s.Capture(c.World, TeamId.Team2, Wire); // the rival is far off, in fog
        Assert.That(s.CrownStatus, Is.EqualTo(CrownStatus.OnGround));
        Assert.That(s.CrownSeen, Is.True);
        Assert.That(s.CrownPosition, Is.EqualTo(Quantize.Point(c.World.Crown!.Dais)));
        Assert.That(s.CrownCarrier.IsNone, Is.True);
    }

    // ---------------- Bad input ----------------

    [Test]
    public void A_snapshot_cut_short_anywhere_is_refused()
    {
        (byte[] buffer, int bytes) = Encode(Take(TeamId.Team1));
        var back = new Snapshot();
        for (int cut = 0; cut < bytes; cut++)
        {
            Assert.That(back.TryRead(new BitReader(buffer, cut), Wire), Is.False, $"cut to {cut} of {bytes}");
            Assert.That(back.Count, Is.Zero);
        }
        Assert.That(back.TryRead(new BitReader(buffer, bytes + 1), Wire), Is.False, "a byte too many");
    }

    [Test]
    public void Every_single_bit_flip_is_refused_or_decodes_to_something_well_formed()
    {
        (byte[] buffer, int bytes) = Encode(Take(TeamId.Team2));
        var back = new Snapshot();
        int accepted = 0;
        for (int bit = 0; bit < bytes * 8; bit++)
        {
            buffer[bit >> 3] ^= (byte)(1 << (bit & 7));
            if (back.TryRead(new BitReader(buffer, bytes), Wire))
            {
                accepted++;
                AssertWellFormed(back);
            }
            buffer[bit >> 3] ^= (byte)(1 << (bit & 7));
        }
        TestContext.Out.WriteLine($"{accepted} of {bytes * 8} flips still decode (a flipped health or position is valid data)");
    }

    private static void AssertWellFormed(Snapshot s)
    {
        for (int i = 0; i < s.Count; i++)
        {
            Assert.That(s[i].Archetype, Is.InRange(0, Wire.ArchetypeCount - 1));
            Assert.That(s[i].Position.IsFinite, Is.True);
            if (i > 0) Assert.That(s[i].Id.Index, Is.GreaterThan(s[i - 1].Id.Index));
        }
        for (int i = 0; i < s.PrivateCount; i++)
        {
            ClaimantPrivate p = s.Private(i);
            Assert.That(s[p.View].Team, Is.EqualTo(s.Team));
            Assert.That(s[p.View].Role, Is.EqualTo(UnitRole.Claimant));
            Assert.That(p.Regalia.All(r => r >= 0 && r <= Wire.RegaliaCount), Is.True);
        }
    }

    [Test]
    public void Random_bytes_never_throw()
    {
        var rng = new Pcg32(21, 9);
        var buffer = new byte[2048];
        var back = new Snapshot();
        for (int round = 0; round < 20_000; round++)
        {
            int length = rng.NextInt(buffer.Length + 1);
            for (int i = 0; i < length; i++) buffer[i] = (byte)rng.NextUInt();
            if (length > 0) buffer[0] = (byte)MessageType.Snapshot;
            if (back.TryRead(new BitReader(buffer, length), Wire)) AssertWellFormed(back);
        }
    }

    [Test]
    public void Lies_a_server_bug_or_a_forger_might_tell_are_refused()
    {
        var back = new Snapshot();
        Snapshot s = Take(TeamId.Team1);

        // A private block pointing at an enemy, a unit list out of slot order, an archetype or Regalia we do not have.
        Assert.That(Rewritten(s, w => w.PrivateView = FirstIndex(s, v => v.Team != TeamId.Team1)), Is.False, "private block on an enemy");
        Assert.That(Rewritten(s, w => w.PrivateView = FirstIndex(s, v => v.Team == TeamId.Team1 && v.Role != UnitRole.Claimant)), Is.False, "private block on a Levy");
        Assert.That(Rewritten(s, w => w.SwapFirstTwo = true), Is.False, "units out of order");
        Assert.That(Rewritten(s, w => w.Archetype = Wire.ArchetypeCount), Is.False, "unknown archetype");
        Assert.That(Rewritten(s, w => w.Regalia = Wire.RegaliaCount + 1), Is.False, "unknown Regalia");
        Assert.That(Rewritten(s, w => w.Rally = 75 * 30, out Snapshot healed) && healed.Private(0).RallyTicks == 2250 && !healed.ContentEquals(s), Is.True, "healed this tick");
        Assert.That(Rewritten(s, w => w.Rally = 75 * 30 + 1), Is.False, "longer than it ever rests");
        Assert.That(Rewritten(s, w => w.Spell = Wire.SpellCount, out Snapshot taught) && taught.Private(0).Spells[1] == Wire.SpellCount, Is.True, "the last spell there is");
        Assert.That(Rewritten(s, w => w.Spell = 1, out Snapshot untaught) && !untaught.ContentEquals(taught), Is.True, "another spell is another snapshot");
        Assert.That(Rewritten(s, w => w.Spell = Wire.SpellCount + 1), Is.False, "a spell that does not exist");
        Assert.That(Rewritten(s, w => w.Calling = (int)ClaimantRole.Support, out Snapshot serves) && serves.Private(0).Calling == ClaimantRole.Support, Is.True);
        Assert.That(Rewritten(s, w => w.Calling = (int)ClaimantRole.Jungle, out Snapshot hunts) && !hunts.ContentEquals(serves), Is.True, "another role is another snapshot");
        Assert.That(Rewritten(s, w => w.Lane = Wire.LaneCount), Is.True, "the last lane there is");
        Assert.That(Rewritten(s, w => w.Lane = Wire.LaneCount + 1), Is.False, "a lane the map does not have");
        Assert.That(Rewritten(s, w => w.DuplicatePrivate = true), Is.False, "the same Claimant twice");
        Assert.That(Rewritten(s, _ => { }, out Snapshot same), Is.True, "the rewriter itself writes a valid snapshot");
        Assert.That(Rewritten(s, _ => { }, out Snapshot again) && again.ContentEquals(same), Is.True, "and the same each time");
        Assert.That(Rewritten(s, w => w.LanternRadius = 700, out Snapshot lit), Is.True);
        Assert.That((lit.LanternCount, lit.Lantern(0).RadiusCm, lit.ContentEquals(same)), Is.EqualTo((1, 700, false)));
        Assert.That(Rewritten(s, w => w.LanternRadius = 701, out Snapshot wider) && !wider.ContentEquals(lit), Is.True);
        Assert.That(Rewritten(s, w => w.LanternRadius = uint.MaxValue, out Snapshot huge), Is.False, "a radius past an int");
        Assert.That(huge.LanternCount, Is.Zero);
        Assert.That(Rewritten(s, w => w.Dim = 100, out Snapshot dark) && dark[0].Dim == 100, Is.True);
        Assert.That(Rewritten(s, w => w.Dim = 99, out Snapshot dusk) && !dusk.ContentEquals(dark), Is.True);
        Assert.That(Rewritten(s, w => w.Dim = 101), Is.False, "darker than dark");
        int otherLane = s[0].Lane == 1 ? 2 : 1;
        Assert.That(Rewritten(s, w => w.Lane = otherLane, out Snapshot moved) && !moved.ContentEquals(same), Is.True, "another lane is another snapshot");
        // Each field the comparison must not miss: it is the oracle every delta test leans on.
        Assert.That(Rewritten(s, w => w.FlipInvulnerable = true, out Snapshot flipped) && !flipped.ContentEquals(same), Is.True, "protection");
        Snapshot Acts(ActKind act, int slot, uint age, uint windup)
        {
            Assert.That(Rewritten(s, w => w.Act = (act, slot, age, windup), out Snapshot acts), Is.True);
            Assert.That((acts[0].Act, acts[0].ActSlot, acts[0].ActTick, acts[0].ActWindup), Is.EqualTo((act, slot, s.Tick - age, (int)windup)));
            return acts;
        }
        Snapshot cast = Acts(ActKind.Cast, 0, 5, 9);
        Assert.That(cast.ContentEquals(Acts(ActKind.Cast, 0, 5, 9)), Is.True);
        Assert.That(cast.ContentEquals(Acts(ActKind.Attack, 0, 5, 9)), Is.False, "what it does");
        Assert.That(cast.ContentEquals(Acts(ActKind.Cast, 1, 5, 9)), Is.False, "which ability");
        Assert.That(cast.ContentEquals(Acts(ActKind.Cast, 0, 6, 9)), Is.False, "since when");
        Assert.That(cast.ContentEquals(Acts(ActKind.Cast, 0, 5, 8)), Is.False, "when its blow falls");
        Assert.That(Rewritten(s, w => w.MoveOrder = true, out Snapshot ordered) && !ordered.ContentEquals(same), Is.True, "the order's point");
        Assert.That(Rewritten(s, w => w.LaterHit = true, out Snapshot hit) && !hit.ContentEquals(same), Is.True, "the last hit");
        Assert.That(Rewritten(s, w => w.Faster = true, out Snapshot faster) && !faster.ContentEquals(same), Is.True, "the move speed");
        Assert.That(Rewritten(s, w => w.FlipCanMove = true, out Snapshot held) && !held.ContentEquals(same), Is.True, "whether it can walk");
        Assert.That(Rewritten(s, w => w.FlipDisplaced = true, out Snapshot pushed) && !pushed.ContentEquals(same), Is.True, "whether it is being moved");
        Assert.That(Rewritten(s, w => w.OtherAim = true, out Snapshot aimed) && !aimed.ContentEquals(same), Is.True, "which Bulwark aims at it");
        for (int i = 0; i < OwnStats.Count; i++)
            Assert.That(Rewritten(s, w => w.OtherStat = i, out Snapshot stronger) && !stronger.ContentEquals(same), Is.True, OwnStats.Id(i).ToString());
        Assert.That(Rewritten(s, w => w.LastStat = OwnStats.Max) && Rewritten(s, w => w.LastStat = OwnStats.Min), Is.True, "the most and the least there is");
        Assert.That(Rewritten(s, w => w.LastStat = OwnStats.Max + 1) || Rewritten(s, w => w.LastStat = OwnStats.Min - 1), Is.False, "and past them");
        Assert.That(Rewritten(s, w => w.Speed = Snapshot.MaxMoveSpeedMm), Is.True, "the fastest speed there is");
        Assert.That(Rewritten(s, w => w.Speed = Snapshot.MaxMoveSpeedMm + 1), Is.False, "faster than any unit can walk");
        Assert.That(back.TryRead(new BitReader(new byte[] { (byte)MessageType.ClientInput, 0, 0 }, 3), Wire), Is.False, "wrong message type");
    }

    private static int FirstIndex(Snapshot s, Func<UnitView, bool> which)
    {
        for (int i = 0; i < s.Count; i++) if (which(s[i])) return i;
        throw new InvalidOperationException("no such view");
    }

    private sealed class Lie
    {
        public int PrivateView = -1, Archetype = -1, Regalia = -1, Lane = -1, Spell = -1, Calling = -1;
        public int Speed = -1, Dim = -1, OtherStat = -1;
        public uint Rally;
        public int? LastStat;
        public uint? LanternRadius;
        public (ActKind Act, int Slot, uint Age, uint Windup)? Act;
        public bool SwapFirstTwo, DuplicatePrivate, FlipInvulnerable, MoveOrder, LaterHit, Faster, FlipCanMove, FlipDisplaced, OtherAim;
    }

    /// <summary>Writes <paramref name="s"/> by hand in the wire format, with one lie, and reads it back.</summary>
    private static bool Rewritten(Snapshot s, Action<Lie> lie) => Rewritten(s, lie, out _);

    private static bool Rewritten(Snapshot s, Action<Lie> lie, out Snapshot read)
    {
        var l = new Lie();
        lie(l);
        var buffer = new byte[64 * 1024];
        var w = new BitWriter(buffer);
        w.WriteBits((uint)MessageType.Snapshot, 8);
        w.WriteVarUInt(s.Tick);
        w.WriteBits(s.InputAck, 16);
        w.WriteRanged((int)s.Team, 1, 2);
        w.WriteRanged((int)s.Result, 0, 3);
        w.WriteRanged((int)s.CrownStatus, 0, 2);
        w.WriteBool(s.CrownSeen);
        if (s.CrownStatus != CrownStatus.Absent && s.CrownSeen) Point(w, s.CrownPosition);
        w.WriteBool(false);
        SnapshotNewsTests.WriteNoNews(w);
        w.WriteRanged(l.LanternRadius.HasValue ? 1 : 0, 0, Snapshot.MaxLanterns);
        if (l.LanternRadius is uint radius)
        {
            Point(w, new Vec2(10, 10));
            w.WriteVarUInt(radius);
        }
        w.WriteRanged(0, 0, Snapshot.MaxWalls);
        w.WriteVarBits(0, 4); // no marks
        w.WriteVarBits(0, 4); // no strikes
        w.WriteVarBits(0, 4); // no casts
        w.WriteRanged(s.Count, 0, Snapshot.MaxUnits);
        for (int k = 0; k < s.Count; k++)
        {
            int i = l.SwapFirstTwo && k < 2 ? 1 - k : k;
            UnitView v = s[i];
            w.WriteRanged(v.Id.Index, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt((uint)v.Id.Generation);
            w.WriteVarUInt((uint)(k == 0 && l.Archetype >= 0 ? l.Archetype : v.Archetype));
            w.WriteRanged((int)v.Team, 0, 2);
            w.WriteRanged((int)v.Role, 0, 3);
            Point(w, v.Position);
            w.WriteBits((uint)v.Facing, Quantize.AngleBits);
            w.WriteBool(v.IsDead);
            if (!v.IsDead) w.WriteVarUInt((uint)v.Health);
            w.WriteVarUInt((uint)v.MaxHealth);
            w.WriteVarUInt((uint)v.Shield);
            if (v.Role == UnitRole.Claimant)
            {
                w.WriteVarUInt((uint)v.Resource);
                w.WriteVarUInt((uint)v.MaxResource);
                w.WriteVarUInt((uint)v.Level);
            }
            bool dim = k == 0 && l.Dim >= 0;
            int statuses = dim ? v.Statuses | Snapshot.StatusBit(StatusKind.Nearsight) : v.Statuses;
            w.WriteBits((uint)statuses, Snapshot.ShownStatuses.Length);
            if ((statuses & Snapshot.StatusBit(StatusKind.Nearsight)) != 0) w.WriteBits((uint)(dim ? l.Dim : v.Dim), 7);
            w.WriteBool(v.Hidden);
            w.WriteVarUInt((uint)(k == 0 && l.Lane >= 0 ? l.Lane : v.Lane));
            w.WriteBool(k == 0 && l.FlipInvulnerable ? !v.Invulnerable : v.Invulnerable);
            (ActKind Act, int Slot, uint Age, uint Windup) act = k == 0 && l.Act is { } told ? told : (v.Act, v.ActSlot, s.Tick - v.ActTick, (uint)v.ActWindup);
            w.WriteBits((uint)act.Act, 3);
            if (act.Act == ActKind.None) continue;
            w.WriteVarBits(act.Age, 4);
            if (act.Act == ActKind.Cast) w.WriteBits((uint)act.Slot, 4);
            if (act.Act == ActKind.Attack || act.Act == ActKind.Cast) w.WriteVarBits(act.Windup, 4);
        }
        w.WriteRanged(0, 0, Snapshot.MaxProjectiles); // the lies are elsewhere: no shots or areas
        w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(s.PrivateCount, 0, Snapshot.MaxClaimants);
        for (int i = 0; i < s.PrivateCount; i++)
        {
            ClaimantPrivate p = s.Private(i);
            int view = i == 0 && l.PrivateView >= 0 ? l.PrivateView : i == 1 && l.DuplicatePrivate ? s.Private(0).View : p.View;
            w.WriteRanged(view, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt((uint)p.Gold);
            w.WriteVarUInt((uint)p.Experience);
            w.WriteVarUInt((uint)p.SkillPoints);
            w.WriteVarUInt((uint)p.RespawnTicks);
            for (int a = 0; a < AbilitySlots.Count; a++)
            {
                w.WriteRanged(p.Ranks[a], 0, Snapshot.MaxRank);
                w.WriteVarUInt((uint)p.CooldownTicks[a]);
            }
            w.WriteRanged(i == 0 && l.Calling >= 0 ? l.Calling : (int)p.Calling, 0, ClaimantCatalogue.Roles - 1);
            for (int c = 0; c < p.Spells.Length; c++)
                w.WriteRanged(i == 0 && c == 1 && l.Spell >= 0 ? l.Spell : p.Spells[c], 0, HollowCrown.Sim.Spells.SpellCatalogue.MostSpells);
            for (int r = 0; r < HollowCrown.Sim.Items.Inventory.Slots; r++)
                w.WriteVarUInt((uint)(i == 0 && r == 0 && l.Regalia >= 0 ? l.Regalia : p.Regalia[r]) << 1); // none of them has grown
            w.WriteVarUInt((uint)p.Undoes << 1 | (p.UndoesSale ? 1u : 0u));
            w.WriteBool(false); // nor is anyone under a draught
            w.WriteVarUInt(i == 0 ? l.Rally : 0u);
            w.WriteRanged((int)p.Order, 0, (int)Snapshot.LastOrder);
            if (p.Order == OrderType.Cast) w.WriteRanged(p.OrderSlot, 0, CommandCodec.MaxCastSlot);
            w.WriteBool(!p.OrderTarget.IsNone);
            if (!p.OrderTarget.IsNone)
            {
                w.WriteRanged(p.OrderTarget.Index, 0, Snapshot.MaxUnits - 1);
                w.WriteVarUInt((uint)p.OrderTarget.Generation);
            }
            Point(w, i == 0 && l.MoveOrder ? p.OrderPoint + new Vec2(1f, 0f) : p.OrderPoint);
            w.WriteVarUInt((uint)(p.HitTicksAgo + 1 + (i == 0 && l.LaterHit ? 1 : 0)));
            w.WriteVarUInt((uint)(i == 0 && l.Speed >= 0 ? l.Speed : p.MoveSpeedMm + (i == 0 && l.Faster ? 1 : 0)));
            w.WriteBool(i == 0 && l.FlipCanMove ? !p.CanMove : p.CanMove);
            w.WriteBool(i == 0 && l.FlipDisplaced ? !p.Displaced : p.Displaced);
            UnitId aimed = i == 0 && l.OtherAim ? new UnitId(p.AimedAtBy.IsNone ? 3 : p.AimedAtBy.Index + 1, 7) : p.AimedAtBy;
            w.WriteBool(!aimed.IsNone);
            if (!aimed.IsNone)
            {
                w.WriteRanged(aimed.Index, 0, Snapshot.MaxUnits - 1);
                w.WriteVarUInt((uint)aimed.Generation);
            }
            for (int k = 0; k < OwnStats.Count; k++)
                w.WriteSigned(i == 0 && k == OwnStats.Count - 1 && l.LastStat is int last ? last : p.Stats[k] + (i == 0 && k == l.OtherStat ? 1 : 0), 6);
        }
        read = new Snapshot();
        return read.TryRead(new BitReader(buffer, w.ByteCount), Wire);
    }

    private static void Point(BitWriter w, Vec2 p)
    {
        w.WriteQuantized(p.X, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
        w.WriteQuantized(p.Y, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
    }

    [Test]
    public void Capturing_writing_and_reading_allocate_nothing()
    {
        World world = _match.World;
        var s = new Snapshot();
        var back = new Snapshot();
        var buffer = new byte[64 * 1024];
        var writer = new BitWriter(buffer);
        var reader = new BitReader(buffer, 0);
        for (int warm = 0; warm < 2; warm++)
        {
            s.Capture(world, TeamId.Team1, Wire);
            writer.Reset();
            s.Write(writer);
            reader.Reset(buffer, writer.ByteCount);
            back.TryRead(reader, Wire);
        }
        // One clean round of three will do: on a busy computer, just after a build, the first now and then was not, for
        // code that cannot allocate. What allocates by itself does so in every round.
        long least = long.MaxValue;
        for (int round = 0; round < 3; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                s.Capture(world, i % 2 == 0 ? TeamId.Team1 : TeamId.Team2, Wire);
                writer.Reset();
                s.Write(writer);
                reader.Reset(buffer, writer.ByteCount);
                back.TryRead(reader, Wire);
            }
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.That(least, Is.Zero);
        Assert.That(back.Count, Is.GreaterThan(0));
    }

    [Test]
    public void Only_the_two_teams_get_snapshots() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Snapshot().Capture(_match.World, TeamId.Neutral, Wire));
}
