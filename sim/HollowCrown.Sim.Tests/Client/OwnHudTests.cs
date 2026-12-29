using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 HUD (a): the player's own panel, from snapshots alone.</summary>
public class OwnHudTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    /// <summary>A Claimant on the server and its HUD, a snapshot apart.</summary>
    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        private readonly Snapshot _snapshot = new Snapshot();

        /// <summary>When the first ability is ready, as if it had been cast (the sim lets nobody but a cast set it).</summary>
        public long ReadyAtTick;

        public Unit Me => Session.Team1[0];
        public World World => Session.World;

        public Rig(string? who = null)
        {
            MatchConfig config = MatchConfig.Standard(1, 3);
            if (who != null) config.Team1 = new[] { who };
            Session = MatchFactory.Create(Content, config);
            Show();
        }

        public void Show()
        {
            _snapshot.Capture(World, Me.Team, Wire);
            _snapshot.Private(0).CooldownTicks[0] = (int)Math.Max(0, ReadyAtTick - World.Tick);
            Assert.That(Hud.Update(_snapshot, Me.Id), Is.True);
        }

        public void Step(int ticks = 1)
        {
            for (int t = 0; t < ticks; t++) Session.Match.Step();
            Show();
        }

        public Snapshot Snapshot => _snapshot;
    }

    /// <summary>
    /// Every tick of a Medium 5v5, every Claimant: an ability is ready exactly when the server would let its cast
    /// start, may be levelled exactly when the server would let it, and the rest is the live unit's.
    /// </summary>
    [TestCase(12_000, 4UL)]
    [TestCase(36_000, 5UL, Category = "FullMatch")]
    public void It_says_what_the_server_would_answer(int ticks, ulong seed)
    {
        var match = new LiveMatch(seed);
        foreach (Unit u in match.Session.Team1.Concat(match.Session.Team2))
            EconomySystem.GrantExperience(u, Progression.TotalExperienceFor(6)); // only ultimates take time to cast
        var snapshot = new Snapshot();
        var huds = new Dictionary<UnitId, OwnHud>();
        var seen = new int[Enum.GetValues<AbilityState>().Length];
        int casting = 0, levels = 0, dead = 0, recalls = 0, doors = 0;
        long passageTicks = SimInfo.SecondsToTicks(Content.Economy.PassageSeconds);
        long recallTicks = SimInfo.SecondsToTicks(Content.Economy.RecallSeconds);
        while (match.World.Tick < ticks && !match.World.IsOver)
        {
            match.Step();
            long tick = match.World.Tick;
            if (tick == ticks / 2) match.World.Combat.Deal(null, match.Session.Team1[0], global::HollowCrown.Sim.Combat.DamageType.True, 1e6f); // whatever the bots do
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            {
                snapshot.Capture(match.World, team, Wire);
                foreach (Unit u in match.Session.Team(team))
                {
                    if (!huds.TryGetValue(u.Id, out OwnHud? hud)) huds[u.Id] = hud = new OwnHud(Content, Wire);
                    Assert.That(hud.Update(snapshot, u.Id), Is.True);
                    string at = $"tick {tick}, {u.Archetype}";
                    if (hud.IsDead) dead++;
                    Assert.That((hud.IsDead, hud.Level, hud.SkillPoints, hud.Gold), Is.EqualTo((u.IsDead, u.Stats.Level, u.SkillPoints, u.Gold)), at);
                    bool recall = u.Order.Type == OrderType.Recall;
                    // The wire carries places to the centimetre: on the very rim of a door the two may differ by a tick.
                    bool rim = match.World.Passages.Any(p => Math.Abs(Vec2.Distance(p.Door, u.Position) - global::HollowCrown.Sim.Maps.Passage.DoorRadius) < 0.01f);
                    if (u.Order.Type != OrderType.Claim && !rim) Assert.That(hud.Channel, Is.EqualTo(recall ? HudChannel.Recall : u.DoorSinceTick != 0 && !u.IsDead ? HudChannel.Passage : HudChannel.None), at);
                    if (hud.Channel == HudChannel.Passage && !rim)
                    {
                        doors++;
                        Assert.That(hud.ChannelShare, Is.EqualTo((tick - u.DoorSinceTick + 1) / (float)passageTicks).Within(1.01f / passageTicks), at);
                    }
                    if (recall && u.RecallStartTick != 0)
                    {
                        recalls++;
                        Assert.That(hud.ChannelShare, Is.EqualTo((tick - u.RecallStartTick + 1) / (float)recallTicks).Within(1e-5f), at);
                    }
                    for (int s = 0; s < AbilitySlots.Count; s++)
                    {
                        HudAbility a = hud.Ability(s);
                        AbilitySlot slot = u.Abilities[s];
                        if (!AbilitySlots.IsPair(s)) seen[(int)a.State]++; // of which most have none
                        if (a.Casting) casting++;
                        Assert.That(a.Definition, Is.SameAs(slot.Definition), at);
                        if (slot.Definition == null) Assert.That(a.State, Is.EqualTo(AbilityState.Empty), at);
                        bool canLevel = slot.Definition != null && u.SkillPoints > 0 && slot.Rank < slot.Definition.MaxRank &&
                                        slot.Rank < Progression.MaxRankAt(s, u.Stats.Level);
                        Assert.That(a.CanLevel, Is.EqualTo(canLevel), $"{at}, slot {s}");
                        if (canLevel) levels++;
                        if (!slot.IsLearned) continue;
                        float cost = slot.Definition!.Cost.At(slot.Rank);
                        if (Math.Abs(u.Resource - cost) < 1f) continue; // the wire carries whole points
                        bool starts = slot.IsReady(tick) && !u.IsDead && u.CanCast(tick) && !u.Displacement.IsActive && (u.CanMove(tick) || !slot.Definition!.NeedsFeet) && u.Resource >= cost;
                        Assert.That(a.State == AbilityState.Ready, Is.EqualTo(starts), $"{at}, slot {s} is {a.State}");
                        Assert.That(a.CooldownShare, Is.InRange(0f, 1f), at);
                        Assert.That(a.CooldownShare > 0f, Is.EqualTo(a.State == AbilityState.Cooling), at);
                    }
                }
            }
        }
        TestContext.Progress.WriteLine($"{string.Join(", ", Enum.GetValues<AbilityState>().Select(s => $"{s} {seen[(int)s]}"))}, casting {casting}, may level {levels}, dead {dead}, recalling {recalls}, at a door {doors}");
        Assert.That(seen[(int)AbilityState.Empty], Is.AtMost(100), "whoever plays has eight, from the first visit to the shop");
        Assert.That(seen.Skip(1), Has.All.GreaterThan(0), "every other state came up");
        Assert.That(new[] { casting, levels, dead, recalls, doors }, Has.All.GreaterThan(0));
    }

    [Test]
    public void At_the_start_every_basic_may_be_learned_and_the_ultimate_may_not()
    {
        var rig = new Rig();
        Assert.That(rig.Hud.IsShown, Is.True);
        Assert.That(rig.Hud.Id, Is.EqualTo(rig.Me.Id));
        Assert.That(rig.Hud.SkillPoints, Is.EqualTo(1));
        for (int s = 0; s < 4; s++)
        {
            Assert.That(rig.Hud.Ability(s).State, Is.EqualTo(AbilityState.Unlearned));
            Assert.That(rig.Hud.Ability(s).CanLevel, Is.EqualTo(s != AbilitySlots.Ultimate), $"slot {s}");
            Assert.That(rig.Hud.Ability(s).Cost, Is.EqualTo(Shown(rig.Me.Abilities[s].Definition!.Cost.At(1))), "what it will cost");
        }
        Assert.That((rig.Hud.Ability(4).State, rig.Hud.Carried(Content.Devices[0])), Is.EqualTo((AbilityState.NoneCarried, 0)));
        Assert.That(rig.Hud.Ability(4).CanLevel, Is.False);
    }

    private static int Shown(float cost) => (int)MathF.Ceiling(cost);

    [Test]
    public void A_cast_sweeps_its_cooldown_from_one_to_zero()
    {
        var rig = new Rig();
        rig.Me.Abilities.Learn(0);
        rig.Step();
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Ready));
        Assert.That(rig.Hud.Ability(0).Rank, Is.EqualTo(1));
        long tick = rig.World.Tick;
        rig.ReadyAtTick = tick + 90; // three seconds
        rig.Show();
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Cooling));
        Assert.That(rig.Hud.Ability(0).CooldownShare, Is.EqualTo(1f));
        Assert.That(rig.Hud.Ability(0).CooldownSeconds, Is.EqualTo(3f).Within(1e-4f));
        rig.Step(30);
        Assert.That(rig.Hud.Ability(0).CooldownShare, Is.EqualTo(2f / 3).Within(1e-4f));
        Assert.That(rig.Hud.Ability(0).CooldownSeconds, Is.EqualTo(2f).Within(1e-4f));
        rig.ReadyAtTick = rig.World.Tick + 120; // cast anew before the HUD saw it ready
        rig.Show();
        Assert.That(rig.Hud.Ability(0).CooldownShare, Is.EqualTo(1f), "a new, longer sweep");
        rig.Step(60);
        Assert.That(rig.Hud.Ability(0).CooldownShare, Is.EqualTo(0.5f).Within(1e-4f));
        rig.Step(60);
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Ready));
        Assert.That(rig.Hud.Ability(0).CooldownShare, Is.Zero);
        rig.ReadyAtTick = rig.World.Tick + 30;
        rig.Show();
        Assert.That(rig.Hud.Ability(0).CooldownShare, Is.EqualTo(1f), "and a shorter one after it is whole too");
    }

    [Test]
    public void Joining_in_the_middle_of_a_cooldown_sweeps_from_the_abilitys_own_length()
    {
        var rig = new Rig();
        rig.Me.Abilities.Learn(0);
        long whole = SimInfo.SecondsToTicks(rig.Me.Abilities[0].Definition!.Cooldown.At(1));
        rig.ReadyAtTick = rig.World.Tick + whole / 2;
        var late = new OwnHud(Content, Wire);
        rig.Show();
        Assert.That(late.Update(rig.Snapshot, rig.Me.Id), Is.True);
        Assert.That(late.Ability(0).CooldownShare, Is.EqualTo(0.5f).Within(0.01f));
    }

    [Test]
    public void No_resource_and_no_will_are_told_apart()
    {
        var rig = new Rig();
        rig.Me.Abilities.Learn(0);
        rig.Me.AddResource(-1e6f);
        rig.Show();
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.NoResource));
        rig.Me.AddResource(rig.Hud.Ability(0).Cost);
        rig.Show();
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Ready), "just enough is enough");
        rig.Me.AddResource(-1f);
        rig.Show();
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.NoResource));
        foreach (StatusKind kind in new[] { StatusKind.Stun, StatusKind.Silence, StatusKind.KnockUp })
        {
            rig.Me.Statuses.Clear();
            rig.Me.Statuses.Add(kind, default, rig.Me.Id, rig.World.Tick, 30, 0f);
            rig.Show();
            Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Blocked), kind.ToString());
        }
        rig.Me.Statuses.Clear();
        rig.Me.RestoreFullResource();
        rig.Me.Statuses.Add(StatusKind.Slow, default, rig.Me.Id, rig.World.Tick, 30, 0.3f);
        rig.Show();
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Ready), "slowed, it still casts");
        Assert.That(rig.Me.Displacement.Start(DisplacementKind.Knockback, new Vec2(0f, 1f), 10f, 4f), Is.True);
        rig.Show();
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Blocked), "knocked back");
    }

    [Test]
    public void What_is_paid_in_blood_is_dark_when_there_is_too_little_of_it()
    {
        var rig = new Rig("claimant.lenore");
        rig.Me.Abilities.Learn(1);
        rig.Show();
        Assert.That(rig.Hud.Ability(1).State, Is.EqualTo(AbilityState.Ready));
        rig.World.Combat.Deal(null, rig.Me, global::HollowCrown.Sim.Combat.DamageType.True, rig.Me.Health - rig.Hud.Ability(1).Cost + 1f);
        rig.Show();
        Assert.That(rig.Hud.Ability(1).State, Is.EqualTo(AbilityState.NoResource));
    }

    [Test]
    public void The_bars_the_level_and_the_clock()
    {
        var rig = new Rig();
        rig.Step(45);
        Assert.That(rig.Hud.MatchSeconds, Is.EqualTo(1.5).Within(1e-9));
        Assert.That((rig.Hud.Health, rig.Hud.MaxHealth), Is.EqualTo(((int)rig.Me.Health, (int)rig.Me.Stats.Get(StatId.MaxHealth))));
        Assert.That(rig.Hud.MaxResource, Is.EqualTo((int)rig.Me.Stats.Get(StatId.MaxResource)));
        rig.World.Combat.Deal(null, rig.Me, DamageType.True, 200f);
        rig.Me.AddResource(-120f);
        rig.Step();
        Assert.That((float)rig.Hud.Health, Is.EqualTo(rig.Me.Health).Within(1f).And.LessThan(rig.Hud.MaxHealth - 190));
        Assert.That((float)rig.Hud.Resource, Is.EqualTo(rig.Me.Resource).Within(1f).And.LessThan(rig.Hud.MaxResource - 110));
        Assert.That(rig.Hud.HealthShare, Is.EqualTo(rig.Hud.Health / (float)rig.Hud.MaxHealth));
        Assert.That(rig.Hud.ResourceShare, Is.EqualTo(rig.Hud.Resource / (float)rig.Hud.MaxResource));
        EconomySystem.GrantExperience(rig.Me, 280f + 95f); // level 2, a quarter of the way to 3
        rig.Show();
        Assert.That(rig.Hud.Level, Is.EqualTo(2));
        Assert.That(rig.Hud.LevelShare, Is.EqualTo(0.25f).Within(0.01f));
        EconomySystem.GrantExperience(rig.Me, Progression.TotalExperienceFor(Progression.MaxLevel) - rig.Me.Experience);
        rig.Show();
        Assert.That(rig.Hud.Level, Is.EqualTo(Progression.MaxLevel));
        Assert.That(rig.Hud.LevelShare, Is.EqualTo(1f), "nothing more to gain");
        for (int rank = 0; rank < rig.Me.Abilities[0].Definition!.MaxRank; rank++)
        {
            Assert.That(rig.Hud.Ability(0).CanLevel, Is.True, $"rank {rank}");
            rig.Me.Abilities.Learn(0);
            rig.Show();
        }
        Assert.That(rig.Hud.SkillPoints, Is.GreaterThan(0));
        Assert.That(rig.Hud.Ability(0).CanLevel, Is.False, "at its last rank");
    }

    [Test]
    public void A_shield_beside_the_health()
    {
        var rig = new Rig();
        Assert.That(rig.Hud.Shield, Is.Zero);
        rig.Me.Shields.Add(default, 80f, rig.World.Tick + 300);
        rig.Show();
        Assert.That(rig.Hud.Shield, Is.EqualTo(80));
    }

    [Test]
    public void A_status_the_wire_does_not_carry_has_no_bit()
    {
        Assert.That(Snapshot.StatusBit(StatusKind.Stun), Is.EqualTo(1));
        foreach (StatusKind kind in Enum.GetValues<StatusKind>())
            Assert.That(Snapshot.StatusBit(kind) != 0, Is.EqualTo(Snapshot.ShownStatuses.Contains(kind)), kind.ToString());
    }

    [Test]
    public void Dead_it_counts_down_and_nothing_is_ready()
    {
        var rig = new Rig();
        rig.Me.Abilities.Learn(0);
        rig.Show();
        rig.World.Combat.Deal(null, rig.Me, DamageType.True, 1e7f);
        rig.Step(2);
        Assert.That(rig.Hud.IsDead, Is.True);
        Assert.That(rig.Hud.Health, Is.Zero);
        Assert.That(rig.Hud.HealthShare, Is.Zero);
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Blocked));
        Assert.That(rig.Hud.RespawnSeconds, Is.InRange(5f, 6f));
        float before = rig.Hud.RespawnSeconds;
        rig.Step(30);
        Assert.That(before - rig.Hud.RespawnSeconds, Is.EqualTo(1f).Within(1e-3f));
        rig.Step(180);
        Assert.That(rig.Hud.IsDead, Is.False);
        Assert.That(rig.Hud.RespawnSeconds, Is.Zero);
    }

    /// <summary>The Crown 2 s in: walking there shows no bar, taking it one that fills as the server counts.</summary>
    [Test]
    public void Claiming_shows_its_bar_from_when_the_Crown_is_in_reach()
    {
        GameContent content = GameContent.Load(path => path == "objectives/crown.json"
            ? MatchFactoryTests.Read(path).Replace("\"spawnSeconds\": 1200", "\"spawnSeconds\": 2")
            : MatchFactoryTests.Read(path));
        var wire = new WireContent(content);
        MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
        World world = session.World;
        Unit me = session.Team1[0];
        var hud = new OwnHud(content, wire);
        var snapshot = new Snapshot();
        for (int t = 0; t < 90; t++) session.Match.Step();
        world.Commands.Enqueue(Command.Claim(me.Id));
        int walking = 0, channelling = 0;
        for (int t = 0; t < 60 * 30 && world.Crown!.Carrier != me.Id; t++)
        {
            session.Match.Step();
            snapshot.Capture(world, me.Team, wire);
            hud.Update(snapshot, me.Id);
            if (me.ClaimStartTick == 0)
            {
                if (me.Order.Type == OrderType.Claim) walking++;
                Assert.That((hud.Channel, hud.ChannelShare), Is.EqualTo((HudChannel.None, 0f)), $"tick {world.Tick}");
                continue;
            }
            channelling++;
            Assert.That(hud.Channel, Is.EqualTo(HudChannel.Claim));
            Assert.That(hud.ChannelShare, Is.EqualTo((world.Tick - me.ClaimStartTick + 1) / 90f).Within(1e-5f));
        }
        Assert.That(world.Crown!.Carrier, Is.EqualTo(me.Id));
        Assert.That(walking, Is.GreaterThan(100));
        Assert.That(channelling, Is.EqualTo(89), "the 90th tick crowns");
        world.Commands.Enqueue(Command.Recall(me.Id));
        session.Match.Step();
        snapshot.Capture(world, me.Team, wire);
        hud.Update(snapshot, me.Id);
        Assert.That(hud.Channel, Is.EqualTo(HudChannel.Recall));
        Assert.That(hud.Update(snapshot, UnitId.None), Is.False);
        Assert.That((hud.Channel, hud.ChannelShare), Is.EqualTo((HudChannel.None, 0f)));
    }

    [Test]
    public void Another_Claimants_recall_is_timed_on_its_own()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(3, 3));
        Unit one = session.Team1[0], two = session.Team1[1];
        var hud = new OwnHud(Content, Wire);
        var snapshot = new Snapshot();
        void Step(int ticks)
        {
            for (int t = 0; t < ticks; t++) session.Match.Step();
            snapshot.Capture(session.World, TeamId.Team1, Wire);
        }
        session.World.Commands.Enqueue(Command.Recall(one.Id));
        session.World.Commands.Enqueue(Command.Recall(two.Id));
        Step(1);
        hud.Update(snapshot, one.Id);
        Step(60);
        hud.Update(snapshot, two.Id);
        Assert.That(hud.Channel, Is.EqualTo(HudChannel.Recall));
        Assert.That(hud.ChannelShare, Is.EqualTo(1f / SimInfo.SecondsToTicks(Content.Economy.RecallSeconds)).Within(1e-5f));
    }

    [Test]
    public void Regalia_by_slot()
    {
        var rig = new Rig();
        rig.Step(); // the starting gold comes on the first tick
        int gold = rig.Me.Gold;
        RegaliaDefinition boots = Content.Regalia.Get("regalia.pilgrim_boots");
        Assert.That(rig.World.Shop!.TryBuy(rig.World, rig.Me, boots.Index), Is.True);
        rig.Show();
        Assert.That(rig.Hud.Regalia(0), Is.SameAs(boots));
        Assert.That(rig.Hud.Regalia(1), Is.Null);
        Assert.That(rig.Hud.Gold, Is.EqualTo(gold - boots.Cost));
    }

    [Test]
    public void Without_its_Claimant_nothing_is_shown_and_another_starts_afresh()
    {
        var rig = new Rig();
        rig.Me.Abilities.Learn(0);
        rig.Step();
        Assert.That(rig.World.Shop!.TryBuy(rig.World, rig.Me, Content.Regalia.Get("regalia.pilgrim_boots").Index), Is.True);
        rig.ReadyAtTick = rig.World.Tick + 3_000;
        rig.Show();
        Assert.That(rig.Hud.Update(rig.Snapshot, rig.Session.Team2[0].Id), Is.False, "an enemy has no private block here");
        Assert.That(rig.Hud.IsShown, Is.False);
        Assert.That(rig.Hud.Ability(0).State, Is.EqualTo(AbilityState.Empty));
        Assert.That(rig.Hud.Regalia(0), Is.Null);
        rig.ReadyAtTick = rig.World.Tick + 30;
        rig.Show();
        float whole = SimInfo.SecondsToTicks(rig.Me.Abilities[0].Definition!.Cooldown.At(1));
        Assert.That(rig.Hud.Ability(0).CooldownShare, Is.EqualTo(30 / whole).Within(1e-4f), "nothing kept of the old sweep");
        Assert.That(rig.Hud.Update(rig.Snapshot, UnitId.None), Is.False);
        Assert.Throws<ArgumentNullException>(() => rig.Hud.Update(null!, rig.Me.Id));
        Assert.Throws<IndexOutOfRangeException>(() => rig.Hud.Ability(AbilitySlots.Count));
    }

    [Test]
    public void The_link_keeps_it_current()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(Content, session);
        Assert.That(link.Hud.IsShown, Is.False);
        double now = 0;
        for (int t = 0; t < 30; t++)
        {
            now += 1.0 / 30;
            loop.Now = now;
            loop.Pump();
            link.Frame(now);
            server.Tick();
        }
        Assert.That(link.Hud.IsShown, Is.True);
        Assert.That(link.Hud.Id, Is.EqualTo(session.Claimant));
        Assert.That(link.Hud.MatchSeconds, Is.EqualTo(link.LatestTick / 30.0).Within(1e-9));
    }

    [Test]
    public void It_allocates_nothing()
    {
        var rig = new Rig();
        rig.Hud.Update(rig.Snapshot, rig.Me.Id);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) rig.Hud.Update(rig.Snapshot, rig.Me.Id);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    // ---------------------------------------------------------------- names

    [TestCase("brakka.chisel_strike", "Chisel Strike")]
    [TestCase("regalia.pilgrim_boots", "Pilgrim Boots")]
    [TestCase("claimant.quill", "Quill")]
    [TestCase("plain", "Plain")]
    [TestCase("a.b.last_one", "Last One")]
    [TestCase("odd..__x_", "X")]
    [TestCase("", "")]
    public void A_name_from_an_id(string id, string name) => Assert.That(HudText.Name(id), Is.EqualTo(name));

    [TestCase("vesper.wick_bolt", 0)]
    [TestCase("vesper.wick_bolt", 1)]
    [TestCase("vesper.wick_bolt", 5)]
    [TestCase("vesper.lights_out", 2)]
    public void What_casting_takes(string id, int rank)
    {
        AbilityDefinition ability = Enumerable.Range(0, Content.Claimants.Count).SelectMany(c => Content.Claimants[c].Abilities).First(a => a?.Id == id)!;
        int at = Math.Max(1, rank);
        string reach = id == "vesper.wick_bolt" ? ", reaches 9 m" : "";
        Assert.That(HudText.Casting(ability, rank), Is.EqualTo(FormattableString.Invariant(
            $"{(rank == 0 ? "Not learned yet" : $"Rank {rank} of {ability.MaxRank}")}\nCosts {ability.Cost.At(at)}, again after {ability.Cooldown.At(at)} s{reach}")));
        Assert.That(HudText.Casting(ability, rank, 100f), Does.Contain(FormattableString.Invariant($"again after {ability.Cooldown.At(at) / 2f:0.#} s")), "haste shortens the wait");
        Assert.That(HudText.Casting(ability, rank, -100f), Is.EqualTo(HudText.Casting(ability, rank)), "as the server counts it");
    }

    /// <summary>Every stat, with what Regalia, an ability and a slow do to it, as the server has it.</summary>
    [Test]
    public void It_knows_its_own_stats()
    {
        var rig = new Rig();
        Assert.That(rig.Hud.Claimant!.Id, Is.EqualTo(MatchConfig.Standard(1, 3).Team1[0]));
        SameStats("at the start");
        int version = rig.Hud.StatsVersion;
        rig.Show();
        Assert.That(rig.Hud.StatsVersion, Is.EqualTo(version), "nothing new, nothing to write anew");
        foreach (StatId stat in Enum.GetValues<StatId>())
        {
            rig.Me.Stats.SetBase(stat, rig.Me.Stats.GetBase(stat) + 7f);
            rig.Show();
            SameStats(stat.ToString());
            Assert.That(rig.Hud.StatsVersion, Is.EqualTo(++version), stat.ToString());
        }
        rig.Me.ApplyStatus(StatusKind.Slow, rig.World.NewModifierSource(), rig.Me.Id, rig.World.Tick, 60, 0.3f);
        rig.Me.Stats.SetBase(StatId.Armor, -12.5f);
        rig.Show();
        SameStats("slowed, and its armor torn");
        Assert.That(rig.Hud.Stats(StatId.Armor), Is.EqualTo(-12.5f));

        void SameStats(string when)
        {
            foreach (StatId stat in Enum.GetValues<StatId>())
            {
                float real = stat == StatId.MoveSpeed ? rig.Me.MoveSpeed(rig.World.Tick) : rig.Me.Stats.Get(stat);
                float off = stat is StatId.MaxHealth or StatId.MaxResource ? 1f : 0.0051f;
                Assert.That(rig.Hud.Stat(stat), Is.EqualTo(real).Within(off), $"{stat} {when}");
            }
        }
    }

    [TestCase(0.0, "0:00")]
    [TestCase(59.99, "0:59")]
    [TestCase(61.0, "1:01")]
    [TestCase(2250.0, "37:30")]
    [TestCase(-3.0, "0:00")]
    public void The_match_clock(double seconds, string text) => Assert.That(HudText.Clock(seconds), Is.EqualTo(text));

    /// <summary>Whole seconds while there is time, tenths in the last: never a zero while it still waits.</summary>
    [TestCase(12.01f, "13")]
    [TestCase(1.0f, "1.0")]
    [TestCase(1.01f, "2")]
    [TestCase(0.95f, "1.0")]
    [TestCase(0.31f, "0.4")]
    [TestCase(0.3f, "0.3")]
    [TestCase(0.7f, "0.7")]
    [TestCase(0.03f, "0.1")]
    [TestCase(0f, "")]
    public void A_cooldown(float seconds, string text) => Assert.That(HudText.Cooldown(seconds), Is.EqualTo(text));

    [Test]
    public void The_same_tenths_are_the_same_text()
    {
        for (int i = -10; i < 4_000; i++)
        {
            float a = i * 0.01f, b = a + 0.01f;
            Assert.That(HudText.CooldownTenths(a) == HudText.CooldownTenths(b), Is.EqualTo(HudText.Cooldown(a) == HudText.Cooldown(b)), $"{a}");
        }
    }

    [Test]
    public void Every_ability_and_piece_of_Regalia_has_a_name()
    {
        for (int i = 0; i < Content.Regalia.Count; i++) Assert.That(HudText.Name(Content.Regalia[i].Id), Has.Length.InRange(3, 24));
        for (int c = 0; c < Content.Claimants.Count; c++)
            foreach (AbilityDefinition a in Content.Claimants[c].Abilities.Concat(Content.Claimants[c].Pairs)) Assert.That(HudText.Name(a.Id), Has.Length.InRange(3, 24));
    }
}
