using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M10: the player reads why a key did nothing, and nothing when it did something.</summary>
public class WhyNotTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);
    private static ClaimantKits? _kits;
    private static ClaimantKits Kits => _kits ??= new ClaimantKits(Content, Wire);

    private static int Archetype(string who) => Enumerable.Range(0, Wire.ArchetypeCount).First(a => Wire.Archetype(a) == who);

    /// <summary>A Claimant on the server, its panel and its keys, a snapshot apart. Grael's kit: 0 and 1 an enemy, 2 an ally, 3 himself.</summary>
    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        public readonly PlayerControls Keys;
        private readonly Snapshot _snapshot = new Snapshot();
        public Snapshot Seen => _snapshot;
        public int[] Cooldown { get; } = new int[AbilitySlots.Count];
        public Pointed Pointed;
        public bool OnGround = true;

        public Rig(string who = "claimant.grael", int level = 6, bool learn = true)
        {
            MatchConfig config = MatchConfig.Standard(1, 3);
            config.Team1 = new[] { who };
            Session = MatchFactory.Create(Content, config);
            EconomySystem.GrantExperience(Me, Progression.TotalExperienceFor(level));
            for (int slot = 0; learn && slot < 4; slot++) Me.Abilities.Learn(slot);
            Me.RestoreFullResource();
            Keys = new PlayerControls(Kits, Me.Id, TeamId.Team1);
            for (int i = 0; i < Keys.Modes.Length; i++) Keys.Modes[i] = CastMode.Quick;
            Show();
        }

        public Unit Me => Session.Team1[0];
        public WhyNot Why => Hud.Why;
        public Pointed Foe => new Pointed(Session.Team2[0].Id, TeamId.Team2, Me.Position);

        /// <summary>A frame with the panel as it now is.</summary>
        public void Show(int ticks = 0)
        {
            for (int t = 0; t < ticks; t++)
            {
                Session.Match.Step();
                for (int i = 0; i < Cooldown.Length; i++) Cooldown[i] = Math.Max(0, Cooldown[i] - 1);
            }
            _snapshot.Capture(Session.World, TeamId.Team1, Wire);
            for (int i = 0; i < Cooldown.Length; i++) _snapshot.Private(0).CooldownTicks[i] = Cooldown[i];
            Assert.That(Hud.Update(_snapshot, Me.Id), Is.True);
            Keys.Frame(Archetype(Me.Archetype), Me.Position, OnGround, Me.Position, Pointed);
            Why.Hear(Keys, Hud);
            Keys.ClearCommands();
        }

        /// <summary>What is said when it is pressed.</summary>
        public string Press(int slot)
        {
            Keys.AbilityDown(slot, selfCast: false);
            Why.Hear(Keys, Hud);
            Keys.ClearCommands();
            return Why.Text;
        }

        /// <summary>A point of its own into this ability.</summary>
        public void Spend(int slot)
        {
            int rank = Me.Abilities[slot].Rank;
            Session.World.Commands.Enqueue(Command.LevelUp(Me.Id, slot));
            Show(1);
            Assert.That(Me.Abilities[slot].Rank, Is.EqualTo(rank + 1));
        }

        public string Rank(int slot)
        {
            Keys.LevelUp(slot);
            Why.Hear(Keys, Hud);
            Keys.ClearCommands();
            return Why.Text;
        }
    }

    [Test]
    public void What_works_is_passed_over_in_silence()
    {
        var rig = new Rig();
        rig.Pointed = rig.Foe;
        rig.Show();
        foreach (int slot in new[] { 0, 1, 3 }) Assert.That((rig.Press(slot), rig.Why.Slot), Is.EqualTo(("", -1)), $"slot {slot}");
        rig.Keys.Recall();
        rig.Keys.AttackMoveKey();
        rig.Keys.Stop();
        rig.Keys.Secondary();
        rig.Show(1);
        Assert.That((rig.Why.Text, rig.Why.Count), Is.EqualTo(("", 0)));
    }

    [Test]
    public void It_stands_for_a_moment_and_another_press_says_it_again()
    {
        var rig = new Rig { Cooldown = { [0] = 300 } };
        rig.Show();
        Assert.That((rig.Press(0), rig.Why.Slot, rig.Why.Count), Is.EqualTo(("Still on cooldown", 0, 1)));
        int ticks = (int)Math.Round(WhyNot.Seconds * SimInfo.TicksPerSecond);
        rig.Show(ticks - 1);
        Assert.That((rig.Why.Text, rig.Why.Count), Is.EqualTo(("Still on cooldown", 1)));
        rig.Show(2);
        Assert.That((rig.Why.Text, rig.Why.Slot), Is.EqualTo(("", -1)));
        Assert.That((rig.Press(0), rig.Why.Count), Is.EqualTo(("Still on cooldown", 2)));
        Assert.That((rig.Press(0), rig.Why.Count), Is.EqualTo(("Still on cooldown", 3)));
        Assert.That((rig.Press(3), rig.Why.Slot), Is.EqualTo(("", -1)), "another key, that works");
    }

    [Test]
    public void A_cast_the_server_holds_is_no_failure()
    {
        var rig = new Rig { Cooldown = { [3] = HeldCast.WaitTicks } };
        rig.Show();
        Assert.That(rig.Press(3), Is.Empty);
        rig.Cooldown[3] = HeldCast.WaitTicks + 1;
        rig.Show();
        Assert.That(rig.Press(3), Is.EqualTo("Still on cooldown"));
        rig.Show(1);
        Assert.That(rig.Why.Text, Is.EqualTo("Still on cooldown"), "it only counts down");
        rig.Cooldown[3] = 900; // it was in time after all
        rig.Show();
        Assert.That(rig.Why.Text, Is.Empty);
    }

    [Test]
    public void What_may_pass_in_time_is_said_only_once_it_has_not()
    {
        foreach ((StatusKind kind, string said) in new[] { (StatusKind.Stun, "You are stunned"), (StatusKind.Silence, "You are silenced: no abilities"), (StatusKind.KnockUp, "You are knocked into the air") })
        {
            var rig = new Rig();
            rig.Me.ApplyStatus(kind, default, UnitId.None, rig.Session.World.Tick, 90);
            rig.Show();
            Assert.That(rig.Press(3), Is.Empty, "not yet");
            rig.Show((int)Math.Ceiling(WhyNot.HeldSeconds * SimInfo.TicksPerSecond) + 1);
            Assert.That((rig.Why.Text, rig.Why.Slot, rig.Why.Count), Is.EqualTo((said, 3, 1)));

            rig = new Rig();
            rig.Me.ApplyStatus(kind, default, UnitId.None, rig.Session.World.Tick, 90);
            rig.Show();
            rig.Press(3);
            rig.Show(3);
            rig.Cooldown[3] = 900; // it went off
            rig.Show();
            rig.Show(20);
            Assert.That((rig.Why.Text, rig.Why.Count), Is.EqualTo(("", 0)));

            rig.Keys.Recall();
            rig.Show();
            Assert.That((rig.Why.Text, rig.Why.Slot), Is.EqualTo((said, -1)), "nobody holds a recall");
        }
    }

    [Test]
    public void Rooted_or_behind_the_ballista_only_a_dash_is_barred()
    {
        var rig = new Rig("claimant.kesh");
        rig.Me.ApplyStatus(StatusKind.Root, default, UnitId.None, rig.Session.World.Tick, 90);
        rig.Pointed = rig.Foe;
        rig.Show();
        Assert.That((rig.Hud.Barred, rig.Hud.Ability(0).State, rig.Hud.Ability(1).State, rig.Hud.Ability(1).Barred), Is.EqualTo((HudBar.None, AbilityState.Ready, AbilityState.Blocked, HudBar.Root)));
        Assert.That(rig.Press(1), Is.Empty, "it may be over in time");
        rig.Show(10);
        Assert.That((rig.Why.Text, rig.Why.Slot), Is.EqualTo(("You are rooted: nothing that moves you", 1)));
        rig.Me.ApplyStatus(StatusKind.Stun, default, UnitId.None, rig.Session.World.Tick, 90);
        rig.Show();
        Assert.That(rig.Hud.Ability(1).Barred, Is.EqualTo(HudBar.Stun), "that is the greater trouble");

        rig = new Rig("claimant.rook");
        rig.Session.World.Commands.Enqueue(Command.Cast(rig.Me.Id, 3, rig.Me.Position, rig.Me.Id));
        rig.Show(30);
        Assert.That(rig.Me.BallistaDeployed, Is.True);
        int recoil = Array.FindIndex(Enumerable.Range(0, 4).Select(s => rig.Me.Abilities[s].Definition!.Id).ToArray(), id => id == "rook.recoil");
        rig.Press(recoil);
        rig.Show(10);
        Assert.That((rig.Why.Text, rig.Hud.Ability(3).State != AbilityState.Blocked), Is.EqualTo(("Not until your ballista is packed up", true)));
    }

    [Test]
    public void One_that_winds_up_is_on_its_way()
    {
        (string who, int slot) = Enumerable.Range(0, Content.Claimants.Count)
            .SelectMany(i => Content.Claimants[i].Abilities.Take(4).Select((a, s) => (Content.Claimants[i].Id, s, a)))
            .Where(x => x.a.Targeting.Type == TargetingType.Self || x.a.Targeting.Type == TargetingType.Point).OrderByDescending(x => x.a.CastTime).Select(x => (x.Id, x.s)).First();
        var rig = new Rig(who);
        rig.Me.ApplyStatus(StatusKind.Silence, default, UnitId.None, rig.Session.World.Tick, 4);
        rig.Show();
        rig.Press(slot);
        rig.Session.World.Commands.Enqueue(Command.Cast(rig.Me.Id, slot, rig.Me.Position + new Vec2(1, 0)));
        rig.Show(6);
        Assert.That((rig.Hud.Ability(slot).Casting, rig.Why.Text), Is.EqualTo((true, "")));
        rig.Show(12);
        Assert.That((rig.Why.Text, rig.Why.Count), Is.EqualTo(("", 0)), "it was silenced, but it began");
    }

    [Test]
    public void What_looked_well_is_looked_at_once_more()
    {
        var rig = new Rig("claimant.ysolt");
        Assert.That(rig.Press(3), Is.Empty);
        rig.Me.AddResource(-1e6f); // the cast before this one took it, and the panel hears of it late
        int held = (int)Math.Round(WhyNot.HeldSeconds * SimInfo.TicksPerSecond);
        rig.Show(held - 1);
        Assert.That(rig.Why.Text, Is.Empty, "not yet");
        rig.Show(2);
        Assert.That((rig.Why.Text, rig.Why.Slot, rig.Why.Count), Is.EqualTo(("Not enough mana", 3, 1)));
        rig.Show((int)Math.Round(WhyNot.Seconds * SimInfo.TicksPerSecond));
        Assert.That(rig.Why.Text, Is.Empty);
        rig.Me.AddResource(1e6f);
        rig.Show();
        Assert.That(rig.Press(3), Is.Empty);
        rig.Show(held + 1);
        rig.Me.AddResource(-1e6f);
        rig.Show(3);
        Assert.That((rig.Why.Text, rig.Why.Count), Is.EqualTo(("", 1)), "once, and no more");
    }

    [Test]
    public void The_dead_and_the_dashing_are_told_so()
    {
        var rig = new Rig();
        rig.Me.Displacement.Start(DisplacementKind.Dash, new Vec2(1, 0), 5f, 30f);
        rig.Show();
        Assert.That(rig.Hud.Barred, Is.EqualTo(HudBar.Moved));
        rig.Session.World.Combat.Deal(null, rig.Me, DamageType.True, 1e6f);
        rig.Show(1);
        Assert.That((rig.Press(3), rig.Hud.Barred), Is.EqualTo(("You are dead", HudBar.Dead)), "at once");
        rig.Keys.Recall();
        rig.Show();
        Assert.That((rig.Why.Text, rig.Why.Slot), Is.EqualTo(("You are dead", -1)));
    }

    [Test]
    public void What_is_missing_is_named()
    {
        var rig = new Rig("claimant.ysolt");
        rig.Me.AddResource(-1e6f);
        rig.Show();
        Assert.That(rig.Press(3), Is.EqualTo("Not enough mana"));
        Assert.That(rig.Press(DeviceSlot), Is.EqualTo("You carry none: buy one in the shop"));
        Assert.That(rig.Press(SpellCatalogue.FirstSlot), Is.EqualTo("No spell here yet: choose one in the shop, at your fountain"));

        rig = new Rig("claimant.lenore");
        int dear = Enumerable.Range(0, 4).First(s => rig.Hud.Ability(s).CostsHealth && rig.Hud.Ability(s).Cost > 0);
        rig.Session.World.Combat.Deal(null, rig.Me, DamageType.True, rig.Me.Health - 1f);
        rig.Show();
        Assert.That(rig.Press(dear), Is.EqualTo("Not enough health"));
    }

    private static int DeviceSlot => Content.Devices[0].Slot;

    [Test]
    public void The_unlearned_say_what_opens_them()
    {
        var rig = new Rig(level: 1, learn: false);
        Assert.That(rig.Press(0), Is.EqualTo("Not learned yet: click the + over it"));
        Assert.That(rig.Press(3), Is.EqualTo("Not learned yet: from level 6"));
        rig.Spend(0);
        Assert.That(rig.Press(1), Is.EqualTo("Not learned yet"), "no point to spend");
    }

    [Test]
    public void A_point_that_cannot_be_spent_says_why()
    {
        var rig = new Rig(level: 1, learn: false);
        Assert.That(rig.Rank(0), Is.Empty);
        Assert.That(rig.Rank(3), Is.EqualTo("Not yet: from level 6"));
        rig.Spend(0);
        Assert.That((rig.Rank(0), rig.Why.Slot), Is.EqualTo(("No points to spend: you get one with each level", 0)));
        Assert.That(rig.Rank(DeviceSlot), Is.EqualTo("This one takes no points"));

        rig = new Rig(level: 4, learn: false);
        rig.Spend(0);
        rig.Spend(0);
        Assert.That(rig.Rank(0), Is.EqualTo("Not yet: from level 5"));

        rig = new Rig(level: Progression.MaxLevel, learn: false);
        for (int i = 0; i < 5; i++) rig.Spend(0);
        Assert.That(rig.Rank(0), Is.EqualTo("It is at its highest rank"));
    }

    [Test]
    public void Nothing_under_the_pointer_says_whom_to_point_at()
    {
        var rig = new Rig();
        Assert.That((rig.Press(0), rig.Press(1), rig.Press(2)), Is.EqualTo(("Point at an enemy", "Point at an enemy", "Point at another ally")));
        rig.Cooldown[0] = 300;
        rig.Show();
        Assert.That(rig.Press(0), Is.EqualTo("Still on cooldown"), "that first");

        // Aimed first, the click says it, and the aim goes on.
        rig = new Rig();
        rig.Keys.Modes[0] = CastMode.Normal;
        Assert.That(rig.Press(0), Is.Empty);
        rig.Keys.Primary();
        rig.Why.Hear(rig.Keys, rig.Hud);
        Assert.That((rig.Why.Text, rig.Keys.Aiming), Is.EqualTo(("Point at an enemy", 0)));
        rig.Keys.Modes[0] = CastMode.QuickWithIndicator;
        rig.Keys.AbilityUp(0);
        rig.Why.Hear(rig.Keys, rig.Hud);
        Assert.That((rig.Why.Text, rig.Why.Count, rig.Keys.Aiming), Is.EqualTo(("Point at an enemy", 2, -1)));
        rig.Show(60);
        rig.Cooldown[0] = 300;
        rig.Show();
        Assert.That(rig.Press(0), Is.Empty, "held, it aims");
        rig.Cooldown[0] = 0;
        rig.Show();
        rig.Keys.AbilityUp(0);
        rig.Why.Hear(rig.Keys, rig.Hud);
        Assert.That((rig.Why.Text, rig.Why.Count), Is.EqualTo(("Point at an enemy", 3)), "let go, it casts");

        rig = new Rig("claimant.quill") { OnGround = false };
        rig.Show();
        Assert.That(rig.Press(0), Is.EqualTo("Point at the ground"));

        foreach ((TargetFilter filter, string words) in new[] { (TargetFilter.Rival, "Point at an enemy Claimant"), (TargetFilter.Beast, "Point at a monster or an enemy Levy") })
        {
            int spell = Enumerable.Range(0, Content.Spells.Count).First(i => Content.Spells[i].Targeting.Type == TargetingType.Unit && Content.Spells[i].Targeting.Filter == filter);
            rig = new Rig();
            Assert.That(rig.Session.World.Shop!.TryChoose(rig.Me, SpellCatalogue.Code(spell, 1)), Is.True);
            rig.Show();
            rig.Keys.Hold(1, Content.Spells[spell]);
            Assert.That(rig.Press(SpellCatalogue.FirstSlot + 1), Is.EqualTo(words));
        }
    }

    [Test]
    public void An_aim_says_what_a_click_will_not_mend()
    {
        var rig = new Rig { Cooldown = { [0] = 300 } };
        for (int i = 0; i < 4; i++) rig.Keys.Modes[i] = CastMode.Normal;
        rig.Show();
        Assert.That((rig.Press(0), rig.Keys.Aiming), Is.EqualTo(("Still on cooldown", 0)), "and shows its reach");
        Assert.That(rig.Press(1), Is.Empty);
        rig.Me.AddResource(-1e6f);
        rig.Show(30);
        Assert.That(rig.Why.Text, Is.Empty, "nothing was cast yet");
        rig.Me.AddResource(1e6f);
        rig.Me.ApplyStatus(StatusKind.Stun, default, UnitId.None, rig.Session.World.Tick, 90);
        rig.Show();
        Assert.That(rig.Press(1), Is.Empty);
        rig.Show(20);
        Assert.That(rig.Why.Text, Is.Empty, "it may be over before the click");
        rig.Session.World.Combat.Deal(null, rig.Me, DamageType.True, 1e6f);
        rig.Show(1);
        Assert.That(rig.Press(1), Is.EqualTo("You are dead"));
    }

    [Test]
    public void A_press_is_known_for_what_it_asked()
    {
        var rig = new Rig();
        PlayerControls keys = rig.Keys;
        (AskedFor, int) Asked(Action press)
        {
            int before = keys.Asked.Serial;
            press();
            return keys.Asked.Serial == before ? (AskedFor.Nothing, 0) : (keys.Asked.What, keys.Asked.Slot);
        }
        Assert.That(Asked(() => keys.AbilityDown(2, selfCast: true)), Is.EqualTo((AskedFor.CastAtNothing, 2)), "not on himself");
        var wren = new Rig("claimant.wren");
        keys = wren.Keys;
        Assert.That(Asked(() => keys.AbilityDown(VowSlot, selfCast: true)), Is.EqualTo((AskedFor.CastAtSelf, VowSlot)));
        wren.Pointed = new Pointed(wren.Me.Id, TeamId.Team1, wren.Me.Position);
        wren.Show();
        Assert.That(Asked(() => keys.AbilityDown(VowSlot, selfCast: false)), Is.EqualTo((AskedFor.CastAtSelf, VowSlot)), "pointed at");
        keys = rig.Keys;
        Assert.That(Asked(() => keys.AbilityDown(3, false)), Is.EqualTo((AskedFor.Cast, 3)));
        Assert.That(Asked(() => keys.AbilityDown(SpellCatalogue.FirstSlot, false)), Is.EqualTo((AskedFor.Cast, SpellCatalogue.FirstSlot)));
        Assert.That(Asked(() => keys.LevelUp(1)), Is.EqualTo((AskedFor.Rank, 1)));
        Assert.That(Asked(keys.Recall), Is.EqualTo((AskedFor.Recall, -1)));
        foreach (Action other in new Action[] { keys.Stop, keys.AttackMoveKey, keys.Primary, keys.Secondary, keys.Cancel }) Assert.That(Asked(other).Item1, Is.EqualTo(AskedFor.Nothing));

        int far = Enumerable.Range(0, Content.Spells.Count).First(i => Content.Spells[i].Targeting.Type == TargetingType.Point && Content.Spells[i].Targeting.Range >= 300f);
        int slot = SpellCatalogue.FirstSlot + 1;
        keys.Hold(1, Content.Spells[far]);
        keys.Modes[slot] = CastMode.Normal;
        Assert.That(Asked(() => keys.AbilityDown(slot, false)), Is.EqualTo((AskedFor.Aim, slot)));
        Assert.That(Asked(() => keys.MapConfirm(new Vec2(60, 60))), Is.EqualTo((AskedFor.Cast, slot)), "across the map");
    }

    private const int VowSlot = 1, RiseSlot = 2;

    [Test]
    public void Without_a_grave_or_company_or_the_right_one_to_point_at_it_says_so()
    {
        var rig = new Rig("claimant.wilmot");
        Assert.That((rig.Hud.Ability(RiseSlot).Definition!.Id, rig.Hud.Ability(RiseSlot).State, rig.Hud.Ability(RiseSlot).Barred, rig.Hud.Barred), Is.EqualTo(("wilmot.up_again", AbilityState.Blocked, HudBar.Grave, HudBar.None)));
        rig.Press(RiseSlot);
        rig.Show(12);
        Assert.That(rig.Why.Text, Is.EqualTo("No grave within reach to come up from"));
        void Dig(Unit who, float off)
        {
            foreach (IEffect dig in Content.Abilities.Get("wilmot.dig").Effects) dig.Apply(new EffectContext(rig.Session.World, who, 1, rig.Me.Position + new Vec2(off, 0f), null));
            rig.Show();
        }
        Dig(rig.Session.Team2[0], 2f);
        rig.Show(4);
        Assert.That(Enumerable.Range(0, rig.Seen.Count).Count(i => Wire.Archetype(rig.Seen[i].Archetype) == global::HollowCrown.Sim.Summons.SummonKinds.Grave), Is.EqualTo(1), "he sees it");
        Dig(rig.Me, 14.2f);
        Assert.That(rig.Hud.Ability(RiseSlot).State, Is.EqualTo(AbilityState.Blocked), "the enemy's, and one too far");
        rig.Cooldown[RiseSlot] = 60;
        rig.Show();
        Assert.That(rig.Hud.Ability(RiseSlot).State, Is.EqualTo(AbilityState.Cooling), "that first");
        rig.Cooldown[RiseSlot] = 0;
        rig.Me.ApplyStatus(StatusKind.Stun, default, UnitId.None, rig.Session.World.Tick, 90);
        rig.Show();
        Assert.That(rig.Hud.Ability(RiseSlot).Barred, Is.EqualTo(HudBar.Stun), "and that");
        rig.Me.Statuses.Clear();
        Dig(rig.Me, 13.8f);
        Assert.That((rig.Hud.Ability(RiseSlot).State, rig.Hud.Ability(RiseSlot).Barred), Is.EqualTo((AbilityState.Ready, HudBar.None)));

        rig = new Rig("claimant.wren");
        rig.Pointed = new Pointed(rig.Me.Id, TeamId.Team1, rig.Me.Position);
        rig.Show();
        Assert.That((rig.Hud.Ability(VowSlot).State, rig.Hud.Ability(VowSlot).Alone), Is.EqualTo((AbilityState.Ready, true)), "a Levy will do");
        Assert.That(rig.Press(VowSlot), Is.EqualTo("Nobody near to bind to you"));
        Unit friend = rig.Session.World.Units.Spawn(TeamId.Team1, rig.Me.Position + new Vec2(6.6f, 0f), 0.5f);
        friend.Role = UnitRole.Claimant;
        friend.Stats.SetBase(StatId.MaxHealth, 100);
        friend.RestoreFullHealth();
        rig.Show();
        Assert.That(rig.Hud.Ability(VowSlot).Alone, Is.True, "too far");
        rig.Pointed = new Pointed(friend.Id, TeamId.Team1, friend.Position);
        rig.Show();
        Assert.That(rig.Press(VowSlot), Is.Empty, "but not to be cast at");
        rig.Pointed = new Pointed(rig.Me.Id, TeamId.Team1, rig.Me.Position);
        friend.Position = rig.Me.Position + new Vec2(6.3f, 0f);
        rig.Show();
        Assert.That(rig.Hud.Ability(VowSlot).Alone, Is.False);
        Assert.That(rig.Press(VowSlot), Is.Empty);
        friend.Role = UnitRole.Expendable;
        rig.Session.Team2[0].Position = rig.Me.Position + new Vec2(1f, 0f);
        rig.Show(4);
        Assert.That(rig.Hud.Ability(VowSlot).Alone, Is.True, "neither a Levy nor an enemy is company");

        rig = new Rig("claimant.kesh");
        Assert.That(rig.Press(2), Is.EqualTo("Point at a Levy of your own"));
    }

    [Test]
    public void New_controls_and_a_lost_seat_begin_with_silence()
    {
        var rig = new Rig { Cooldown = { [0] = 300 } };
        rig.Show();
        rig.Press(0);
        var others = new PlayerControls(Kits, rig.Me.Id, TeamId.Team1);
        rig.Why.Hear(others, rig.Hud);
        Assert.That(rig.Why.Text, Is.EqualTo("Still on cooldown"), "a moment longer");
        others.Frame(Archetype("claimant.grael"), rig.Me.Position, true, rig.Me.Position, Pointed.None);
        others.AbilityDown(0, false);
        rig.Why.Hear(others, rig.Hud);
        Assert.That(rig.Why.Count, Is.EqualTo(2), "its first press counts");
        rig.Me.ApplyStatus(StatusKind.Stun, default, UnitId.None, rig.Session.World.Tick, 90);
        rig.Show();
        Assert.That(rig.Hud.Barred, Is.EqualTo(HudBar.Stun));
        var snapshot = new Snapshot();
        snapshot.Capture(rig.Session.World, TeamId.Team2, Wire);
        Assert.That(rig.Hud.Update(snapshot, rig.Me.Id), Is.False);
        Assert.That((rig.Why.Text, rig.Hud.Barred), Is.EqualTo(("", HudBar.None)));
        others.AbilityDown(SpellCatalogue.FirstSlot, false);
        rig.Why.Hear(others, rig.Hud);
        Assert.That(rig.Why.Text, Is.Empty);
    }

    /// <summary>
    /// Against the real server, over a line that takes its time, under stuns, silences, roots and an empty purse of mana: a
    /// press either brings the ability about, or the player is told why not. Never both, never neither.
    /// </summary>
    [TestCase("claimant.grael", 0)]
    [TestCase("claimant.quill", 30)]
    [TestCase("claimant.lenore", 60)]
    [TestCase("claimant.brakka", 60)]
    [TestCase("claimant.kesh", 30)]
    [TestCase("claimant.rook", 60)]
    [TestCase("claimant.wren", 30)]
    [TestCase("claimant.wilmot", 30)]
    public void Every_press_does_something_or_says_why_not(string who, int delayMs)
    {
        var loop = new Loopback { DelaySeconds = delayMs / 1000.0 };
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { who };
        var server = new MatchServer(Content, config, loop, new ServerOptions());
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(Content, session);
        double time = 0;
        var random = new Pcg32(21, 4);
        PlayerControls? keys = null;
        for (; time < 1; ) Tick();
        Assert.That(server.World.Units.TryGet(session.Claimant, out Unit? mine), Is.True);
        Unit me = mine!;
        me.Position = new Vec2(12f, 77f); // out of the fountain, which would burn whoever is to be hit
        EconomySystem.GrantExperience(me, Progression.TotalExperienceFor(9));
        keys = new PlayerControls(Kits, me.Id, me.Team);
        for (int i = 0; i < keys.Modes.Length; i++) keys.Modes[i] = CastMode.Quick;
        Unit post = server.World.Units.Spawn(TeamId.Team2, me.Position + new Vec2(1.5f, 0), 0.4f); // somebody to hit
        post.Role = UnitRole.Expendable;
        post.Stats.SetBase(StatId.MaxHealth, 1e6f);
        post.RestoreFullHealth();
        int did = 0, told = 0;
        for (int n = 0; n < 100; n++)
        {
            for (int t = random.NextInt(20); t > 0; t--) Tick();
            if (random.NextInt(5) == 0) me.ApplyStatus(random.NextInt(3) switch { 0 => StatusKind.Stun, 1 => StatusKind.Silence, _ => StatusKind.Root }, default, UnitId.None, server.World.Tick, 3 + random.NextInt(40));
            if (random.NextInt(12) == 0) me.AddResource(-1e6f);
            if (random.NextInt(2) == 0) me.AddResource(1e6f);
            if (random.NextInt(8) == 0) me.Abilities.Learn(random.NextInt(4));
            for (int t = 3 + delayMs / 30 + random.NextInt(6); t > 0; t--) Tick(); // the panel knows of it
            post.Position = me.Position + new Vec2(1.5f, 0); // wherever Wren has pushed it
            me.Order = UnitOrder.None;
            int slot = random.NextInt(5);
            int whom = random.NextInt(5);
            Pointed at = whom == 0 ? Pointed.None : whom == 1 ? new Pointed(me.Id, me.Team, me.Position) : new Pointed(post.Id, post.Team, post.Position);
            long ready = me.Abilities[slot].ReadyAtTick;
            int rank = me.Abilities[slot].Rank;
            keys.Frame(Archetype(who), me.Position, true, me.Position + new Vec2(1, 0.5f), at);
            keys.AbilityDown(slot, selfCast: false);
            bool goes = false;
            for (int t = 0; t < 24; t++)
            {
                Tick();
                goes |= me.Abilities[slot].ReadyAtTick != ready || me.Abilities[slot].Rank != rank || me.Casting.IsActive && me.Casting.Slot == slot || me.Order.Type == OrderType.Cast && me.Order.Slot == slot; // or walks to where it can
            }
            bool said = link.Hud.Why.Text.Length > 0;
            string state = $"order {me.Order.Type}, held {me.HeldCast.IsActive}, barred {link.Hud.Barred}, pointed {at.Id}";
            Assert.That(said, Is.Not.EqualTo(goes), $"press {n}, slot {slot}, tick {server.World.Tick}: {link.Hud.Why.Text}, {link.Hud.Ability(slot).State}, {state}");
            if (goes) did++;
            else told++;
        }
        TestContext.Progress.WriteLine($"WHY {who} {delayMs} ms: {did} went off, {told} told why not");
        Assert.That(Math.Min(did, told), Is.GreaterThan(6));

        void Tick()
        {
            loop.Now = time;
            loop.Pump();
            if (keys != null)
            {
                link.Hud.Why.Hear(keys, link.Hud);
                for (int i = 0; i < keys.CommandCount; i++) session.Queue(keys.Command(i));
                keys.ClearCommands();
            }
            link.Frame(time);
            loop.Pump();
            server.Tick();
            time += SimInfo.SecondsPerTick;
        }
    }
}
