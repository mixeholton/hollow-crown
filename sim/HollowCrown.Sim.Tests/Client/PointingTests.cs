using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the pointer is on: whole bodies as they are drawn, who comes before whom, and what the controls make of it.</summary>
public class PointingTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    /// <summary>The camera's 56 degrees down, looking north: a metre up is 0.67 m further back on the ground.</summary>
    private static readonly Vec2 Lean = new Vec2(0f, 0.6745f);
    private static readonly Vec2 Field = Content.Map.Objectives.Single(o => o.Kind == ObjectiveKind.Crown).Position;

    /// <summary>Kesh with an ally against two, on open ground, and as many Levies as a test asks for.</summary>
    private sealed class Rig
    {
        public readonly MatchSession Session = MatchFactory.Create(Content, new MatchConfig
        {
            Seed = 1, Team1 = new[] { "claimant.kesh", "claimant.wren" }, Team2 = new[] { "claimant.brakka", "claimant.vesper" },
        });
        public readonly UnitScene Scene = new UnitScene(new UnitLooks(Content, Wire));
        public readonly PlayerControls Controls;
        public readonly Unit Me, Ally, Foe, Other;

        public Rig()
        {
            (Me, Ally, Foe, Other) = (Session.Team1[0], Session.Team1[1], Session.Team2[0], Session.Team2[1]);
            Me.Position = Field + new Vec2(-6f, 0f);
            Ally.Position = Field + new Vec2(-3f, 0f);
            Foe.Position = Field;
            Other.Position = Field + new Vec2(5f, 0f);
            Controls = new PlayerControls(new ClaimantKits(Content, Wire), Me.Id, TeamId.Team1);
        }

        public Unit Levy(TeamId team, Vec2 at)
        {
            Unit levy = Session.World.Units.Spawn(team, at, Content.Levies.Get("levy.footman").Radius);
            levy.Archetype = "levy.footman";
            levy.Stats.SetBase(StatId.MaxHealth, 100f);
            levy.RestoreFullHealth();
            return levy;
        }

        public void Look()
        {
            Session.Match.Step(); // so that each side sees the other
            var history = new SnapshotHistory();
            history.Capture(Session.World, TeamId.Team1, Wire);
            var interpolator = new SnapshotInterpolator();
            interpolator.Update(history, (uint)Session.World.Tick, Session.World.Tick);
            Scene.Update(interpolator);
        }

        public UnitId At(Vec2 ground, TargetFilter filter = TargetFilter.Enemy, Vec2? lean = null)
        {
            Look();
            int at = Pointing.At(Scene, ground, lean ?? Lean, TeamId.Team1, filter, Me.Id);
            return at < 0 ? UnitId.None : Scene[at].Id;
        }

        public Command Click(Vec2 ground)
        {
            Look();
            Controls.ClearCommands();
            Controls.Frame(Scene, true, ground, null, Lean);
            Controls.Secondary();
            Assert.That(Controls.CommandCount, Is.EqualTo(1));
            return Controls.Command(0);
        }
    }

    [Test]
    public void The_pointer_is_on_a_body_from_its_feet_to_its_top()
    {
        var rig = new Rig();
        Vec2 top = Lean * (UnitLooks.ClaimantHeight * Content.Claimants.Get("claimant.brakka").Size);
        for (float up = 0f; up <= 1f; up += 0.1f) Assert.That(rig.At(rig.Foe.Position + top * up), Is.EqualTo(rig.Foe.Id), $"{up}");
        float r = rig.Foe.Radius;
        Assert.That(rig.At(rig.Foe.Position + top + new Vec2(0f, r + 0.59f)), Is.EqualTo(rig.Foe.Id), "a little over the head");
        Assert.That(rig.At(rig.Foe.Position + top + new Vec2(0f, r + 0.61f)), Is.EqualTo(UnitId.None));
        Assert.That(rig.At(rig.Foe.Position + top * 0.5f + new Vec2(r + 0.59f, 0f)), Is.EqualTo(rig.Foe.Id), "beside the hip");
        Assert.That(rig.At(rig.Foe.Position + top * 0.5f + new Vec2(-r - 0.61f, 0f)), Is.EqualTo(UnitId.None));
        Assert.That(rig.At(rig.Foe.Position - new Vec2(0f, r + 0.61f)), Is.EqualTo(UnitId.None), "nothing is drawn below its feet");
        Assert.That(rig.At(rig.Foe.Position + top, lean: Vec2.Zero), Is.EqualTo(UnitId.None), "from straight above its head is over its feet");
        Assert.That(rig.At(rig.Foe.Position, lean: Vec2.Zero), Is.EqualTo(rig.Foe.Id));
        Assert.That(rig.At(new Vec2(float.NaN, 0f)), Is.EqualTo(UnitId.None));
        Assert.That(rig.At(rig.Foe.Position, lean: new Vec2(0f, float.PositiveInfinity)), Is.EqualTo(UnitId.None));
    }

    [Test]
    public void A_Claimant_goes_before_a_Levy_unless_the_pointer_is_squarely_on_the_Levy()
    {
        var rig = new Rig();
        Unit levy = rig.Levy(TeamId.Team2, rig.Foe.Position + new Vec2(1.3f, 0f));
        Assert.That(rig.At(levy.Position), Is.EqualTo(levy.Id));
        Assert.That(rig.At(rig.Foe.Position), Is.EqualTo(rig.Foe.Id));
        Assert.That(rig.At(rig.Foe.Position + new Vec2(rig.Foe.Radius + 0.15f, 0f)), Is.EqualTo(rig.Foe.Id), "beside both");
        Assert.That(rig.At(levy.Position + new Vec2(levy.Radius + 0.34f, 0f)), Is.EqualTo(levy.Id));
        Assert.That(rig.At(levy.Position + new Vec2(levy.Radius + 0.36f, 0f)), Is.EqualTo(UnitId.None), "less room round a Levy: one walks past them all day");
        levy.Position = rig.Foe.Position;
        Assert.That(rig.At(rig.Foe.Position), Is.EqualTo(rig.Foe.Id), "one in the other");
    }

    [Test]
    public void A_friend_in_the_way_does_not_save_an_enemy()
    {
        var rig = new Rig();
        rig.Me.Position = rig.Foe.Position;
        rig.Ally.Position = rig.Foe.Position + new Vec2(0.1f, 0f);
        Command order = rig.Click(rig.Foe.Position);
        Assert.That((order.Type, order.Target), Is.EqualTo((CommandType.Attack, rig.Foe.Id)));
        Assert.That(rig.At(rig.Foe.Position, TargetFilter.Ally), Is.EqualTo(rig.Ally.Id), "and a kindness goes to the friend, not to oneself");
        rig.Ally.Position += new Vec2(9f, 0f);
        Assert.That(rig.At(rig.Foe.Position, TargetFilter.Ally), Is.EqualTo(rig.Me.Id), "oneself when nobody else is there");
        Assert.That(rig.At(rig.Me.Position, TargetFilter.Companion), Is.EqualTo(UnitId.None), "never oneself, for that one");
        rig.Foe.Position += new Vec2(0f, -9f);
        Assert.That(rig.Click(rig.Me.Position).Type, Is.EqualTo(CommandType.Move), "on friends one walks");
        Assert.That(rig.At(rig.Me.Position, TargetFilter.Any), Is.EqualTo(rig.Me.Id));

        rig.Controls.ClearCommands();
        rig.Controls.Frame(rig.Scene, false, rig.Foe.Position, null, Lean);
        rig.Controls.Secondary();
        Assert.That(rig.Controls.CommandCount, Is.Zero, "a pointer off the ground is on nobody");
    }

    [Test]
    public void Whoever_stands_before_a_Bulwark_goes_before_it()
    {
        var rig = new Rig();
        rig.Look();
        SceneUnit bulwark = Enumerable.Range(0, rig.Scene.Count).Select(i => rig.Scene[i]).First(u => u.Kind == UnitKind.Structure && u.Team == TeamId.Team1 && u.Height == UnitLooks.BulwarkHeight);
        Vec2 middle = bulwark.Position + Lean * 2f;
        Assert.That(rig.At(middle, TargetFilter.Any), Is.EqualTo(bulwark.Id));
        Assert.That(rig.At(bulwark.Position + Lean * UnitLooks.BulwarkHeight, TargetFilter.Any), Is.EqualTo(bulwark.Id), "its top");
        Unit levy = rig.Levy(TeamId.Team2, bulwark.Position + new Vec2(0f, 1.8f));
        for (int t = 0; t < 6; t++) rig.Session.Match.Step(); // sight is not reckoned every tick
        Assert.That(rig.At(levy.Position + new Vec2(levy.Radius * 0.9f, 0f), TargetFilter.Any), Is.EqualTo(levy.Id), "on the edge of the Levy, on the middle of the Bulwark");
        Assert.That(rig.At(bulwark.Position, TargetFilter.Any), Is.EqualTo(bulwark.Id));
    }

    [Test]
    public void The_fallen_are_not_pointed_at()
    {
        var rig = new Rig();
        rig.Session.World.Combat.Deal(null, rig.Foe, HollowCrown.Sim.Combat.DamageType.True, 1e6f);
        rig.Session.Match.Step();
        Assert.That(rig.At(rig.Foe.Position), Is.EqualTo(UnitId.None));
    }

    /// <summary>What is marked before the click is what the click then hits, at every place around a crowd.</summary>
    [Test]
    public void Whom_it_marks_is_whom_the_click_hits()
    {
        var rig = new Rig();
        var random = new Pcg32(7, 1);
        for (int i = 0; i < 6; i++) rig.Levy(i % 2 == 0 ? TeamId.Team2 : TeamId.Team1, Field + new Vec2(-1.5f + i * 0.6f, -(i % 3)));
        var hit = new HashSet<UnitId>();
        int walked = 0;
        for (int i = 0; i < 400; i++)
        {
            Vec2 ground = Field + new Vec2(random.NextFloat() * 6f - 3f, random.NextFloat() * 6f - 3f);
            Command order = rig.Click(ground);
            int meant = rig.Controls.Meant(rig.Scene, true, ground, Lean);
            Assert.That(meant < 0 ? UnitId.None : rig.Scene[meant].Id, Is.EqualTo(order.Type == CommandType.Attack ? order.Target : UnitId.None), $"at {ground}");
            if (order.Type == CommandType.Attack) hit.Add(order.Target);
            else walked++;
        }
        Assert.That((hit.Count, walked > 100), Is.EqualTo((4, true)), "all three Levies and Brakka, and the ground between");
    }

    [Test]
    public void While_an_ability_is_aimed_it_marks_whom_that_would_hit()
    {
        var rig = new Rig();
        Unit levy = rig.Levy(TeamId.Team1, Field + new Vec2(-3f, 4f)), rat = rig.Levy(TeamId.Team1, Field + new Vec2(-3f, -4f));
        rat.Archetype = global::HollowCrown.Sim.Summons.SummonKinds.Rat;
        Assert.That(Meant(rig.Foe), Is.EqualTo(rig.Foe.Id));
        Assert.That(Meant(rig.Ally), Is.EqualTo(UnitId.None), "a click on a friend is a walk");
        AbilityDefinition?[] kit = new ClaimantKits(Content, Wire)[rig.Scene[rig.Scene.Find(rig.Me.Id)].Archetype]!;
        int kind = Enumerable.Range(0, 4).First(s => kit[s]!.Targeting.Type == TargetingType.Unit && kit[s]!.Targeting.Filter == TargetFilter.OwnLevy);
        int spot = Enumerable.Range(0, 4).First(s => kit[s]!.Targeting.Type is TargetingType.Point or TargetingType.Direction);
        rig.Controls.AbilityDown(kind, false);
        Assert.That((Meant(levy), Meant(rig.Foe), Meant(rig.Ally)), Is.EqualTo((levy.Id, UnitId.None, UnitId.None)));
        Assert.That(rig.At(rat.Position, TargetFilter.Ally), Is.EqualTo(rat.Id));
        Assert.That(rig.At(rat.Position, TargetFilter.OwnLevy), Is.EqualTo(UnitId.None), "a rat hides nobody");
        AimPicture aim = rig.Controls.Aim(rig.Scene, new OwnHud(Content, Wire), true, Head(levy), Lean);
        Assert.That((aim.Centre, aim.Radius), Is.EqualTo((rig.Scene[rig.Scene.Find(levy.Id)].Position, levy.Radius)), "the aim is drawn on it too");
        rig.Controls.Frame(rig.Scene, true, Head(levy), null, Lean);
        rig.Controls.Primary();
        Assert.That((rig.Controls.Command(0).Type, rig.Controls.Command(0).Target), Is.EqualTo((CommandType.Cast, levy.Id)), "cast on its head");
        rig.Controls.AbilityDown(spot, false);
        Assert.That((Meant(rig.Ally), Meant(rig.Foe)), Is.EqualTo((UnitId.None, UnitId.None)), "that one goes at the ground");
        rig.Controls.Cancel();
        Assert.That(rig.Controls.Meant(rig.Scene, false, rig.Foe.Position, Lean), Is.EqualTo(-1), "off the map");
        rig.Session.World.Combat.Deal(null, rig.Me, HollowCrown.Sim.Combat.DamageType.True, 1e6f);
        Assert.That(Meant(rig.Foe), Is.EqualTo(UnitId.None), "the fallen hit nobody");

        UnitId Meant(Unit unit)
        {
            rig.Look();
            rig.Controls.Frame(rig.Scene, true, Head(unit), null, Lean);
            int at = rig.Controls.Meant(rig.Scene, true, Head(unit), Lean);
            return at < 0 ? UnitId.None : rig.Scene[at].Id;
        }

        static Vec2 Head(Unit unit) => unit.Position + Lean * 1.7f;
    }

    [Test]
    public void Pointing_allocates_nothing()
    {
        var rig = new Rig();
        rig.Look();
        Round();
        long least = long.MaxValue;
        for (int window = 0; window < 3; window++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) Round();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.That(least, Is.Zero);

        void Round()
        {
            rig.Controls.Frame(rig.Scene, true, Field, null, Lean);
            rig.Controls.Meant(rig.Scene, true, Field, Lean);
        }
    }
}
