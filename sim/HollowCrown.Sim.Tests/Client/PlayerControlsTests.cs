using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>
/// The player's controls (M6 input b): what was pressed and what the cursor points at become the commands the client
/// sends. Grael's kit: 0 an enemy unit, 1 a unit, 2 an ally unit, 3 himself. Quill's: 0, 1 and 3 points, 2 a direction.
/// </summary>
public class PlayerControlsTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);
    private static ClaimantKits? _kits;
    private static ClaimantKits Kits => _kits ??= new ClaimantKits(Content, Wire);

    private static readonly UnitId Me = new UnitId(3, 1), Friend = new UnitId(4, 1), Foe = new UnitId(9, 2), Wolf = new UnitId(20, 1);
    private static readonly Vec2 Here = new Vec2(10, 10), Ground = new Vec2(14, 12);
    private static readonly Pointed AtFoe = new Pointed(Foe, TeamId.Team2, new Vec2(12, 11));
    private static readonly Pointed AtFriend = new Pointed(Friend, TeamId.Team1, new Vec2(9, 12));
    private static readonly Pointed AtWolf = new Pointed(Wolf, TeamId.Neutral, new Vec2(13, 9));

    private static int Archetype(string claimant)
    {
        for (int a = 0; a < Wire.ArchetypeCount; a++)
            if (Wire.Archetype(a) == claimant) return a;
        throw new System.InvalidOperationException(claimant);
    }

    private static PlayerControls Controls(string claimant, out int archetype)
    {
        archetype = Archetype(claimant);
        return new PlayerControls(Kits, Me, TeamId.Team1);
    }

    private static PlayerControls Grael(Pointed pointed, bool onGround = true)
    {
        PlayerControls c = Controls("claimant.grael", out int a);
        c.Frame(a, Here, onGround, Ground, pointed);
        return c;
    }

    private const int VowSlot = 1;

    private static PlayerControls Wren(Pointed pointed)
    {
        PlayerControls c = Controls("claimant.wren", out int a);
        Assert.That(Kits[a]![VowSlot]!.Id, Is.EqualTo("wren.vow"));
        c.Frame(a, Here, true, Ground, pointed);
        return c;
    }

    private static Command[] Sent(PlayerControls c) => Enumerable.Range(0, c.CommandCount).Select(i => c.Command(i)).ToArray();

    private static Command Only(PlayerControls c)
    {
        Command[] sent = Sent(c);
        Assert.That(sent, Has.Length.EqualTo(1), string.Join("; ", sent));
        return sent[0];
    }

    [Test]
    public void A_right_click_on_the_minimap_walks_there_and_never_attacks()
    {
        PlayerControls c = Grael(AtFoe);
        c.AttackMoveKey();
        c.MapOrder(new Vec2(80, 55));
        Command sent = Only(c);
        Assert.That((sent.Type, sent.Unit, sent.Point), Is.EqualTo((CommandType.Move, Me, new Vec2(80, 55))));
        Assert.That((c.AimingAttackMove, c.Marker.Kind, c.Marker.Point), Is.EqualTo((false, MarkerKind.Move, new Vec2(80, 55))));
        c.AbilityDown(0, false);
        Assert.That(c.Aiming, Is.Zero);
        c.MapOrder(new Vec2(81, 55));
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((-1, 2)));
        c.MapOrder(new Vec2(float.NaN, 55));
        Assert.That(c.CommandCount, Is.EqualTo(2));
    }

    [Test]
    public void A_left_click_on_the_minimap_sends_only_an_aimed_attack_move()
    {
        PlayerControls c = Grael(AtFoe);
        Assert.That(c.MapConfirm(new Vec2(80, 55)), Is.False, "the camera's");
        c.AbilityDown(0, false);
        Assert.That(c.MapConfirm(new Vec2(80, 55)), Is.False);
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((0, 0)), "the aim waits");
        c.AttackMoveKey();
        Assert.That(c.MapConfirm(new Vec2(80, float.NaN)), Is.False);
        Assert.That(c.MapConfirm(new Vec2(80, 55)), Is.True);
        Command sent = Only(c);
        Assert.That((sent.Type, sent.Point, c.Marker.Kind), Is.EqualTo((CommandType.AttackMove, new Vec2(80, 55), MarkerKind.AttackMove)), "the ground there, not the foe under the cursor");
        Assert.That(c.MapConfirm(new Vec2(80, 55)), Is.False, "once");
    }

    [Test]
    public void The_kits_are_each_claimants_abilities_by_wire_archetype()
    {
        AbilityDefinition?[]? grael = Kits[Archetype("claimant.grael")];
        Assert.That(grael, Is.Not.Null);
        Assert.That(grael!.Length, Is.EqualTo(AbilitySlots.Count));
        Assert.That(grael.Take(4).Select(d => d!.Id), Is.EqualTo(Content.Claimants.Get("claimant.grael").Abilities.Select(d => d.Id)));
        Assert.That(grael.Skip(4), Is.EqualTo(new[] { Content.Devices[0].Ability, Content.Devices[1].Ability, null, null, null, null, null }), "and what everybody can carry; the spells are its own choice, and two keys in turn make nothing of his");
        Assert.That(Kits[0], Is.Null, "the unknown archetype");
        Assert.That(Kits[Archetype(Content.Levies.Ids.First())], Is.Null, "a Levy has no kit");
        Assert.That(Kits[-1], Is.Null);
        Assert.That(Kits[Wire.ArchetypeCount], Is.Null);
    }

    [Test]
    public void A_right_click_on_the_ground_moves_and_on_an_ally_too()
    {
        PlayerControls c = Grael(Pointed.None);
        c.Secondary();
        Command move = Only(c);
        Assert.That((move.Type, move.Unit, move.Point), Is.EqualTo((CommandType.Move, Me, Ground)));
        Assert.That((c.Marker.Kind, c.Marker.Point, c.Marker.Serial), Is.EqualTo((MarkerKind.Move, Ground, 1)));

        c.ClearCommands();
        c.Frame(Archetype("claimant.grael"), Here, true, Ground, AtFriend);
        c.Secondary();
        Assert.That(Only(c).Type, Is.EqualTo(CommandType.Move));
        Assert.That(c.Marker.Serial, Is.EqualTo(2), "each click a new marker");
    }

    [Test]
    public void A_right_click_on_an_enemy_or_a_monster_attacks_it()
    {
        foreach (Pointed target in new[] { AtFoe, AtWolf })
        {
            PlayerControls c = Grael(target);
            c.Secondary();
            Command attack = Only(c);
            Assert.That((attack.Type, attack.Unit, attack.Target), Is.EqualTo((CommandType.Attack, Me, target.Id)));
            Assert.That((c.Marker.Kind, c.Marker.Target, c.Marker.Point), Is.EqualTo((MarkerKind.Attack, target.Id, target.Position)));
        }
    }

    [Test]
    public void Off_the_ground_with_nothing_pointed_at_a_click_sends_nothing()
    {
        PlayerControls c = Grael(Pointed.None, onGround: false);
        c.Secondary();
        c.AttackMoveKey();
        c.Primary();
        Assert.That(c.CommandCount, Is.Zero);
        Assert.That(c.Marker.Kind, Is.EqualTo(MarkerKind.None));

        c.Frame(Archetype("claimant.grael"), Here, true, new Vec2(float.NaN, 3), Pointed.None); // a broken pick is no ground
        c.Secondary();
        Assert.That(c.CommandCount, Is.Zero);
    }

    [Test]
    public void A_frame_without_the_own_claimant_drawn_keeps_its_kit_and_place()
    {
        PlayerControls c = Grael(Pointed.None);
        var empty = new UnitScene(new UnitLooks(Content, Wire));
        c.Frame(empty, true, new Vec2(30, 30));
        c.AbilityDown(3, false); // Last Stand, on himself
        Assert.That((Only(c).Slot, Only(c).Point), Is.EqualTo((3, Here)));
    }

    [Test]
    public void Attack_move_aims_on_the_key_and_goes_on_the_left_click()
    {
        PlayerControls c = Grael(Pointed.None);
        c.AttackMoveKey();
        Assert.That((c.AimingAttackMove, c.CommandCount), Is.EqualTo((true, 0)));
        c.Primary();
        Command order = Only(c);
        Assert.That((order.Type, order.Point), Is.EqualTo((CommandType.AttackMove, Ground)));
        Assert.That((c.Marker.Kind, c.AimingAttackMove), Is.EqualTo((MarkerKind.AttackMove, false)));

        c.ClearCommands();
        c.Primary();
        Assert.That(c.CommandCount, Is.Zero, "a plain left click gives no order");
    }

    [Test]
    public void Attack_move_on_an_enemy_attacks_it_and_on_an_ally_moves_fighting()
    {
        PlayerControls c = Grael(AtFoe);
        c.AttackMoveKey();
        c.Primary();
        Assert.That((Only(c).Type, Only(c).Target), Is.EqualTo((CommandType.Attack, Foe)));

        c = Grael(AtFriend);
        c.AttackMoveKey();
        c.Primary();
        Assert.That((Only(c).Type, Only(c).Point), Is.EqualTo((CommandType.AttackMove, Ground)));
    }

    [Test]
    public void Quick_attack_move_goes_on_the_key_and_a_right_click_cancels_the_aim_and_moves()
    {
        PlayerControls c = Grael(Pointed.None);
        c.QuickAttackMove = true;
        c.AttackMoveKey();
        Assert.That((Only(c).Type, c.AimingAttackMove), Is.EqualTo((CommandType.AttackMove, false)));

        c = Grael(Pointed.None);
        c.AttackMoveKey();
        c.Secondary();
        Assert.That((Only(c).Type, c.AimingAttackMove), Is.EqualTo((CommandType.Move, false)));
    }

    [Test]
    public void Stop_stops_and_drops_any_aim()
    {
        PlayerControls c = Grael(Pointed.None);
        c.AbilityDown(1, false);
        c.Stop();
        Assert.That((Only(c).Type, c.Aiming), Is.EqualTo((CommandType.Stop, -1)));
    }

    [Test]
    public void Normal_cast_aims_on_the_key_and_casts_on_the_left_click()
    {
        PlayerControls c = Grael(AtFoe);
        c.AbilityDown(0, false);
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((0, 0)));
        c.AbilityUp(0);
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((0, 0)), "release does nothing in normal cast");
        c.Primary();
        Command cast = Only(c);
        Assert.That((cast.Type, cast.Unit, cast.Slot, cast.Target, cast.Point), Is.EqualTo((CommandType.Cast, Me, 0, Foe, AtFoe.Position)));
        Assert.That((c.Aiming, c.IsAiming), Is.EqualTo((-1, false)));
        Assert.That(c.Marker.Kind, Is.EqualTo(MarkerKind.None), "a cast is no click marker: the indicator showed it");
    }

    [Test]
    public void A_unit_cast_with_no_fitting_unit_keeps_aiming_and_a_right_click_cancels_it()
    {
        PlayerControls c = Grael(AtFriend); // slot 0 wants an enemy
        c.AbilityDown(0, false);
        c.Primary();
        Assert.That((c.CommandCount, c.Aiming), Is.EqualTo((0, 0)));
        c.Frame(Archetype("claimant.grael"), Here, true, Ground, Pointed.None);
        c.Primary();
        Assert.That((c.CommandCount, c.Aiming), Is.EqualTo((0, 0)));

        c.Secondary();
        Assert.That((Only(c).Type, c.Aiming), Is.EqualTo((CommandType.Move, -1)), "cancelled, and the right click moves");
    }

    [Test]
    public void Filters_ally_for_ally_spells_enemy_for_enemy_spells_any_unit_otherwise()
    {
        PlayerControls c = Grael(AtFriend);
        c.Modes[2] = CastMode.Quick;
        c.AbilityDown(2, false);
        Assert.That((Only(c).Slot, Only(c).Target), Is.EqualTo((2, Friend)));

        c = Grael(AtFoe);
        c.Modes[2] = CastMode.Quick;
        c.AbilityDown(2, false);
        Assert.That(c.CommandCount, Is.Zero, "an ally spell on an enemy");

        c = Grael(AtWolf);
        c.Modes[0] = CastMode.Quick;
        c.AbilityDown(0, false);
        Assert.That(Only(c).Target, Is.EqualTo(Wolf), "an enemy spell on a monster: the server's rule, any other team");
    }

    [Test]
    public void Quick_cast_casts_on_the_key_at_the_cursor()
    {
        PlayerControls c = Controls("claimant.quill", out int quill);
        c.Frame(quill, Here, true, Ground, AtFoe);
        c.Modes[0] = CastMode.Quick;
        c.AbilityDown(0, false);
        Command cast = Only(c);
        Assert.That((cast.Type, cast.Slot, cast.Point, cast.Target), Is.EqualTo((CommandType.Cast, 0, Ground, UnitId.None)),
            "a point spell aims at the ground under the cursor, not at the unit there");
        Assert.That(c.Aiming, Is.EqualTo(-1));

        c.ClearCommands();
        c.Modes[2] = CastMode.Quick;
        c.AbilityDown(2, false); // Blot: a direction
        Assert.That((Only(c).Slot, Only(c).Point), Is.EqualTo((2, Ground)));
    }

    [Test]
    public void Quick_cast_with_indicator_aims_while_held_and_casts_on_release()
    {
        PlayerControls c = Controls("claimant.quill", out int quill);
        c.Frame(quill, Here, true, Ground, Pointed.None);
        c.Modes[1] = CastMode.QuickWithIndicator;
        c.Modes[2] = CastMode.QuickWithIndicator;
        c.AbilityDown(1, false);
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((1, 0)));

        var later = new Vec2(18, 6);
        c.Frame(quill, Here, true, later, Pointed.None);
        c.AbilityUp(2);
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((1, 0)), "another key's release");
        c.AbilityUp(1);
        Assert.That((Only(c).Slot, Only(c).Point, c.Aiming), Is.EqualTo((1, later, -1)), "where the cursor is at release");
    }

    [Test]
    public void Quick_cast_with_indicator_released_off_the_ground_casts_nothing_and_stops_aiming()
    {
        PlayerControls c = Controls("claimant.quill", out int quill);
        c.Frame(quill, Here, true, Ground, Pointed.None);
        c.Modes[1] = CastMode.QuickWithIndicator;
        c.AbilityDown(1, false);
        c.Frame(quill, Here, false, Ground, Pointed.None);
        c.AbilityUp(1);
        Assert.That((c.CommandCount, c.Aiming), Is.EqualTo((0, -1)));
    }

    [Test]
    public void A_self_spell_goes_at_once_in_every_mode()
    {
        foreach (CastMode mode in new[] { CastMode.Normal, CastMode.QuickWithIndicator, CastMode.Quick })
        {
            PlayerControls c = Grael(AtFoe);
            c.Modes[3] = mode;
            c.AbilityDown(3, false);
            Command cast = Only(c);
            Assert.That((cast.Slot, cast.Point, cast.Target, c.Aiming), Is.EqualTo((3, Here, UnitId.None, -1)), mode.ToString());
        }
    }

    [Test]
    public void The_self_cast_modifier_puts_an_ally_spell_on_oneself_and_leaves_others_alone()
    {
        PlayerControls c = Wren(AtFoe);
        c.AbilityDown(VowSlot, selfCast: true);
        Command cast = Only(c);
        Assert.That((cast.Slot, cast.Target, cast.Point, c.Aiming), Is.EqualTo((VowSlot, Me, Here, -1)));

        c = Grael(AtFoe);
        c.AbilityDown(2, selfCast: true); // for another than himself
        Assert.That((c.CommandCount, c.Aiming), Is.EqualTo((0, 2)));

        c = Grael(AtFoe);
        c.AbilityDown(0, selfCast: true); // an enemy spell: the modifier means nothing
        Assert.That((c.CommandCount, c.Aiming), Is.EqualTo((0, 0)));
    }

    [Test]
    public void Another_key_moves_the_aim_and_an_empty_slot_or_cancel_drops_it()
    {
        PlayerControls c = Grael(AtFoe);
        c.AbilityDown(0, false);
        c.AttackMoveKey();
        Assert.That((c.Aiming, c.AimingAttackMove, c.IsAiming), Is.EqualTo((-1, true, true)), "attack-move takes over the aim");
        c.AbilityDown(1, false);
        Assert.That((c.Aiming, c.AimingAttackMove, c.IsAiming), Is.EqualTo((1, false, true)));
        c.AbilityDown(99, false);
        c.AbilityDown(-1, false);
        Assert.That(c.Aiming, Is.EqualTo(1), "a slot there is not changes nothing");
        c.AbilityDown(4, false);
        Assert.That(c.Aiming, Is.EqualTo(4), "a candle is aimed as an ability is");
        c.Cancel();
        Assert.That((c.Aiming, c.CommandCount), Is.EqualTo((-1, 0)));
    }

    [Test]
    public void Without_a_known_kit_ability_keys_do_nothing()
    {
        var c = new PlayerControls(Kits, Me, TeamId.Team1);
        c.Frame(0, Here, true, Ground, AtFoe);
        c.Modes[0] = CastMode.Quick;
        c.AbilityDown(0, false);
        Assert.That((c.CommandCount, c.Aiming), Is.EqualTo((0, -1)));
    }

    /// <summary>The unit straight below the pointer that anyone may be, the slow way: how far off each is, sorted.</summary>
    private static int Oracle(UnitScene scene, Vec2 point, UnitId me)
    {
        return Enumerable.Range(0, scene.Count).Where(i => !scene[i].Dead).Select(i =>
        {
            SceneUnit u = scene[i];
            float edge = Vec2.Distance(u.Position, point) - u.Radius, off = edge < 0f ? edge / u.Radius : edge;
            bool claimant = u.Kind == UnitKind.Claimant, last = u.Id == me || u.Kind == UnitKind.Structure;
            return (Place: i, Edge: edge, Room: claimant ? 0.6f : 0.35f, Off: last ? off + 1f : claimant ? off - 0.5f : off);
        }).Where(x => x.Edge <= x.Room).OrderBy(x => x.Off).ThenBy(x => x.Place).Select(x => x.Place).DefaultIfEmpty(-1).First();
    }

    /// <summary>
    /// Over 3 minutes of a 1v1 seen by Team 1's client, every 10th frame: at each unit's centre, just inside and just
    /// outside the room around it, and far off the map, it picks what the slow rule picks, never the fallen; then the controls, fed that scene, attack an enemy right-clicked and cast their own kit.
    /// </summary>
    [Test]
    public void On_a_real_scene_the_cursor_picks_the_nearest_living_body_and_the_controls_act_on_it()
    {
        GameContent content = Content;
        var loop = new Loopback();
        var server = new MatchServer(content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(content, session);
        var scene = new UnitScene(new UnitLooks(content, session.Wire));
        int points = 0, picked = 0, deadSeen = 0, lone = 0;
        double time = 0;
        for (int tick = 0; tick < 3 * 60 * 30; tick++, time += 1.0 / 30)
        {
            loop.Pump();
            link.Frame(time);
            scene.Update(link.Interpolator);
            server.Tick();
            if (tick % 10 != 0) continue;
            for (int k = 0; k < scene.Count; k++)
            {
                SceneUnit u = scene[k];
                if (u.Dead) deadSeen++;
                foreach (Vec2 p in new[] { u.Position, u.Position + new Vec2(u.Radius + 0.25f, 0), u.Position + new Vec2(0, -u.Radius - 0.35f) })
                {
                    int got = Under(p);
                    Assert.That(got, Is.EqualTo(Oracle(scene, p, session.Claimant)), $"tick {tick}, near {u.Id} at {p}");
                    if (got >= 0) Assert.That(scene[got].Dead, Is.False);
                    points++;
                    if (got >= 0) picked++;
                }
            }
            Assert.That(Under(new Vec2(-500, -500)), Is.EqualTo(-1));
            for (int k = 0; k < scene.Count; k++)
            {
                SceneUnit u = scene[k];
                if (u.Dead || Enumerable.Range(0, scene.Count).Any(j => j != k && Vec2.Distance(scene[j].Position, u.Position) < u.Radius + scene[j].Radius + 2f))
                    continue;
                lone++; // written out: the slow rule could share a mistake
                float room = u.Kind == UnitKind.Claimant ? 0.6f : 0.35f;
                Assert.That(Under(u.Position + new Vec2(0, u.Radius + room - 0.01f)), Is.EqualTo(k));
                Assert.That(Under(u.Position + new Vec2(0, u.Radius + room + 0.01f)), Is.EqualTo(-1));
            }
        }
        TestContext.Out.WriteLine($"{points} points, {picked} picked a unit, {deadSeen} fallen units drawn, {lone} lone units");
        Assert.That(lone, Is.GreaterThan(100));
        Assert.That(picked, Is.GreaterThan(points / 2));
        Assert.That(picked, Is.LessThan(points), "some points pick nothing");

        int Under(Vec2 p) => Pointing.At(scene, p, Vec2.Zero, TeamId.Team1, TargetFilter.Any, session.Claimant);

        UnitId me = session.Claimant;
        int mine = scene.Find(me);
        Assert.That(mine, Is.GreaterThanOrEqualTo(0), "the own Claimant is drawn");
        Assert.That(scene.Find(UnitId.None), Is.EqualTo(-1));
        var controls = new PlayerControls(new ClaimantKits(content, session.Wire), me, TeamId.Team1);
        int foe = Enumerable.Range(0, scene.Count).First(i => scene[i].Team == TeamId.Team2 && !scene[i].Dead);
        controls.Frame(scene, true, scene[foe].Position);
        controls.Secondary();
        Assert.That((Only(controls).Type, Only(controls).Target), Is.EqualTo((CommandType.Attack, scene[foe].Id)));

        AbilityDefinition?[] kit = new ClaimantKits(content, session.Wire)[scene[mine].Archetype]!;
        int slot = Enumerable.Range(0, 4).First(s => kit[s]!.Targeting.Type != TargetingType.Unit);
        controls.Modes[slot] = CastMode.Quick;
        var empty = new UnitScene(scene.Looks); // the own Claimant not drawn this frame: what it was is kept
        controls.ClearCommands();
        controls.Frame(empty, true, new Vec2(40, 40));
        controls.AbilityDown(slot, false);
        Command cast = Only(controls);
        Vec2 expected = kit[slot]!.Targeting.Type == TargetingType.Self ? scene[mine].Position : new Vec2(40, 40);
        Assert.That((cast.Type, cast.Slot, cast.Point), Is.EqualTo((CommandType.Cast, slot, expected)));
    }

    // ------------------------------------------------- level up, recall, claim

    [Test]
    public void Levelling_asks_for_a_point_on_an_ability_he_has_and_keeps_the_aim()
    {
        PlayerControls c = Grael(AtFoe);
        c.AbilityDown(1, false);
        c.LevelUp(3);
        Command level = Only(c);
        Assert.That((level.Type, level.Unit, level.Slot), Is.EqualTo((CommandType.LevelUp, Me, 3)));
        Assert.That((c.Aiming, c.Marker.Kind), Is.EqualTo((1, MarkerKind.None)));
        c.ClearCommands();
        foreach (int slot in new[] { 5, 99, -1 }) c.LevelUp(slot);
        Assert.That(c.CommandCount, Is.Zero, "what is carried has no ranks to raise");
        c.AttackMoveKey();
        c.LevelUp(0);
        Assert.That(c.AimingAttackMove, Is.True);
    }

    [Test]
    public void Recall_drops_any_aim()
    {
        PlayerControls c = Grael(AtFoe);
        c.AbilityDown(1, false);
        c.Recall();
        Assert.That((Only(c).Type, Only(c).Unit, c.Aiming), Is.EqualTo((CommandType.Recall, Me, -1)));
        c.AttackMoveKey();
        c.Recall();
        Assert.That(c.AimingAttackMove, Is.False);
    }

    [Test]
    public void A_right_click_on_the_Crown_where_it_lies_claims_it()
    {
        int grael = Archetype("claimant.grael");
        PlayerControls c = Grael(Pointed.None);
        void Click(Vec2 ground, Pointed at, Vec2? crown, bool onGround = true)
        {
            c.ClearCommands();
            c.Frame(grael, Here, onGround, ground, at, crown);
            c.Secondary();
        }

        Vec2 crown = Ground + new Vec2(0f, 0.99f);
        Click(Ground, Pointed.None, crown);
        Assert.That((Only(c).Type, Only(c).Unit), Is.EqualTo((CommandType.Claim, Me)));
        Assert.That((c.Marker.Kind, c.Marker.Point, c.Marker.Serial), Is.EqualTo((MarkerKind.Claim, crown, 1)));
        Click(Ground, AtFriend, crown);
        Assert.That(Only(c).Type, Is.EqualTo(CommandType.Claim), "a friend standing on it is not in the way");
        Click(Ground, AtFoe, crown);
        Assert.That(Only(c).Type, Is.EqualTo(CommandType.Attack), "an enemy on it comes first");
        Click(Ground, Pointed.None, null);
        Assert.That(Only(c).Type, Is.EqualTo(CommandType.Move), "worn, or not yet there");
        Click(Ground, Pointed.None, Ground + new Vec2(1.01f, 0f));
        Assert.That(Only(c).Type, Is.EqualTo(CommandType.Move), "past it");
        Click(Ground, Pointed.None, Ground, onGround: false);
        Assert.That(c.CommandCount, Is.Zero);
    }

    [Test]
    public void Buying_and_selling_name_the_piece_and_the_slot_and_keep_the_aim()
    {
        PlayerControls c = Controls("claimant.quill", out int quill);
        c.Frame(quill, Here, true, Ground, Pointed.None);
        c.AbilityDown(0, false);
        c.Buy(7);
        c.Sell(5);
        c.Buy(-1);
        c.Sell(-1);
        c.Sell(6);
        c.Buy(0);
        c.Sell(0);
        Assert.That(c.CommandCount, Is.EqualTo(4));
        Assert.That((c.Command(2).Type, c.Command(2).Slot, c.Command(3).Type, c.Command(3).Slot), Is.EqualTo((CommandType.Buy, 0, CommandType.Sell, 0)));
        Assert.That((c.Command(0).Type, c.Command(0).Unit, c.Command(0).Slot), Is.EqualTo((CommandType.Buy, Me, 7)));
        Assert.That((c.Command(1).Type, c.Command(1).Unit, c.Command(1).Slot), Is.EqualTo((CommandType.Sell, Me, 5)));
        Assert.That(c.Aiming, Is.EqualTo(0));
    }

    /// <summary>Over the wire: the server spends the point, sells and buys back a piece, walks to the Crown to claim it, and channels home.</summary>
    [Test]
    public void The_server_does_what_the_player_asked()
    {
        // The Crown 20 s in, not 20 minutes: the match is the same otherwise.
        GameContent content = GameContent.Load(path => path == "objectives/crown.json"
            ? MatchFactoryTests.Read(path).Replace("\"spawnSeconds\": 1200", "\"spawnSeconds\": 20")
            : MatchFactoryTests.Read(path));
        Assert.That(content.Crown.SpawnSeconds, Is.EqualTo(20f));
        var loop = new Loopback();
        var server = new MatchServer(content, MatchConfig.Standard(1, 3), loop, new ServerOptions { Bots = null });
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(content, session);
        var scene = new UnitScene(new UnitLooks(content, session.Wire));
        double now = 0;
        void Run(int ticks)
        {
            for (int t = 0; t < ticks; t++, now += 1.0 / 30)
            {
                loop.Now = now;
                loop.Pump();
                link.Frame(now);
                scene.Update(link.Interpolator);
                server.Tick();
            }
        }
        Run(10);
        Unit me = server.Session.Team1[0];
        var controls = new PlayerControls(Kits, session.Claimant, session.Team);
        void Press(System.Action what)
        {
            Vec2? crown = link.CrownOnGround;
            controls.Frame(scene, crown != null, crown ?? Vec2.Zero, crown);
            what();
            for (int i = 0; i < controls.CommandCount; i++) Assert.That(session.Queue(controls.Command(i)), Is.True);
            controls.ClearCommands();
            Run(6);
        }

        Assert.That((me.SkillPoints, me.Abilities[1].Rank), Is.EqualTo((1, 0)));
        Press(() => controls.LevelUp(1));
        Assert.That((me.SkillPoints, me.Abilities[1].Rank), Is.EqualTo((0, 1)));
        int gauntlet = content.Regalia.Get("regalia.quick_gauntlet").Index;
        Assert.That(link.Hud.Shop[gauntlet].CanBuy, Is.True);
        Press(() => controls.Buy(gauntlet));
        Assert.That(me.Regalia[0], Is.SameAs(content.Regalia[gauntlet]));
        Assert.That(me.Gold, Is.EqualTo(content.Economy.StartingGold - 300));
        Assert.That((link.Hud.Regalia(0), link.Hud.Shop.SellPrice(0)), Is.EqualTo((content.Regalia[gauntlet], 210)));
        Press(() => controls.Sell(0));
        Assert.That(me.Regalia[0], Is.Null);
        Assert.That((link.Hud.Shop.Undoes, link.Hud.Shop.UndoesSale), Is.EqualTo((content.Regalia[gauntlet], true)));
        Press(controls.Undo);
        Assert.That((me.Regalia[0], link.Hud.Shop.UndoesSale), Is.EqualTo((content.Regalia[gauntlet], false)));
        Press(() => controls.Sell(0));
        Assert.That(me.Regalia[0], Is.Null);
        Assert.That(me.Gold, Is.EqualTo(content.Economy.StartingGold - 90));
        Press(controls.Recall);
        Assert.That(me.Order.Type, Is.EqualTo(OrderType.Recall));
        Assert.That(link.CrownOnGround, Is.Null, "not there yet");

        Run(20 * 30);
        Assert.That(link.CrownOnGround, Is.Not.Null);
        Assert.That(Vec2.Distance(link.CrownOnGround!.Value, server.World.Crown!.Position), Is.LessThan(0.02f));
        Press(controls.Secondary);
        Assert.That(me.Order.Type, Is.EqualTo(OrderType.Claim));
        for (int t = 0; t < 60 && server.World.Crown.Carrier != me.Id && !me.IsDead; t++) Run(30);
        Assert.That(server.World.Crown.Carrier, Is.EqualTo(me.Id));
        Run(6);
        Assert.That(link.CrownOnGround, Is.Null, "worn");
    }

    [Test]
    public void The_buffer_holds_a_frames_commands_and_drops_the_rest()
    {
        PlayerControls c = Grael(Pointed.None);
        for (int i = 0; i < PlayerControls.MaxCommands + 3; i++) c.Secondary();
        Assert.That(c.CommandCount, Is.EqualTo(PlayerControls.MaxCommands));
        Assert.That(c.Dropped, Is.EqualTo(3));
        c.ClearCommands();
        Assert.That(c.CommandCount, Is.Zero);
    }

    [Test]
    public void A_ping_points_at_the_ground_and_leaves_the_aim_alone()
    {
        PlayerControls c = Grael(AtFoe);
        c.AttackMoveKey();
        c.Ping(PingKind.Danger);
        c.MapPing(new Vec2(90, 20), PingKind.Here);
        c.MapPing(new Vec2(float.NaN, 20), PingKind.Here);
        Assert.That((c.CommandCount, c.AimingAttackMove, c.Marker.Serial), Is.EqualTo((2, true, 0)));
        Assert.That((c.Command(0).Type, c.Command(0).Unit, c.Command(0).Point, c.Command(0).Slot), Is.EqualTo((CommandType.Ping, Me, Ground, (int)PingKind.Danger)));
        Assert.That((c.Command(1).Type, c.Command(1).Point, c.Command(1).Slot), Is.EqualTo((CommandType.Ping, new Vec2(90, 20), (int)PingKind.Here)));
        PlayerControls sky = Grael(Pointed.None, onGround: false);
        sky.Ping(PingKind.Here);
        Assert.That(sky.CommandCount, Is.Zero);
    }
}
