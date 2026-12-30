using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Client;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Economy;

/// <summary>The owner, 2026-12-24: "deny your own lane creatures" (<see cref="Denying"/>).</summary>
public class DenyingTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>Both Claimants in the Crown's room, and the first Levy of the blue King's Road wave beside them; every other Levy is taken away.</summary>
    private static (MatchSession, Unit Levy) Scene(string mine = "claimant.vesper")
    {
        MatchConfig config = MatchConfig.Standard(1, 3);
        config.Team1 = new[] { mine };
        MatchSession session = MatchFactory.Create(Content, config);
        Unit? levy = null;
        while (levy == null)
        {
            session.Match.Step();
            foreach (Unit u in session.World.Units) if (u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team1) levy ??= u;
        }
        Place(session, levy);
        return (session, levy);
    }

    private static void Place(MatchSession session, Unit levy)
    {
        var others = new List<UnitId>();
        foreach (Unit u in session.World.Units) if (u.Brain.Kind == BrainKind.Levy && u != levy) others.Add(u.Id);
        foreach (UnitId id in others) session.World.Units.Despawn(id);
        levy.Stats.SetBase(StatId.MoveSpeed, 0f);
        levy.Position = new Vec2(110f, 60f);
        session.Team1[0].Position = new Vec2(108f, 60f);
        session.Team2[0].Position = new Vec2(110f, 69f);
    }

    /// <summary>Struck, or healed, to so much health.</summary>
    private static void Left(Unit unit, float health)
    {
        unit.RestoreFullHealth();
        typeof(Unit).GetProperty(nameof(Unit.Health))!.SetValue(unit, health);
    }

    [Test]
    public void One_that_is_nearly_down_may_be_struck_by_its_own_side_and_no_other_friend()
    {
        var (session, levy) = Scene();
        Unit me = session.Team1[0];
        float whole = levy.Stats.Get(StatId.MaxHealth);
        OrderType Ordered(Unit target)
        {
            me.Order = UnitOrder.None;
            session.World.Commands.Enqueue(Command.Attack(me.Id, target.Id));
            session.Match.Step();
            return me.Order.Type;
        }
        Left(levy, 0.51f * whole);
        Assert.That(Ordered(levy), Is.EqualTo(OrderType.None), "more than half is left");
        Left(levy, 0.5f * whole);
        Assert.That(Ordered(levy), Is.EqualTo(OrderType.Attack));
        Unit friend = session.World.Units.Spawn(TeamId.Team1, new Vec2(109f, 62f), 0.4f);
        friend.Stats.SetBase(StatId.MaxHealth, 100f);
        Left(friend, 1f);
        Assert.That(Ordered(friend), Is.EqualTo(OrderType.None), "only a Levy");
        Left(levy, 1f);
        levy.Order = UnitOrder.None;
        Unit other = session.World.Units.Spawn(TeamId.Team1, new Vec2(109f, 61f), 0.4f);
        session.World.Commands.Enqueue(Command.Attack(other.Id, levy.Id));
        session.Match.Step();
        Assert.That(other.Order.Type, Is.EqualTo(OrderType.None), "and only a Claimant does it");
    }

    [Test]
    public void It_pays_a_quarter_of_the_gold_and_the_enemy_half_the_experience()
    {
        var (session, levy) = Scene();
        Unit me = session.Team1[0], foe = session.Team2[0];
        Assume.That(levy.GoldBounty, Is.GreaterThan(0));
        float worth = levy.ExperienceBounty;
        int gold = (int)MathF.Round(levy.GoldBounty * 0.25f);
        Left(levy, 5f);
        var before = (me.Experience, foe.Experience, foe.Gold, me.Gold);
        session.World.Commands.Enqueue(Command.Attack(me.Id, levy.Id));
        int ticks = 0;
        UnitId id = levy.Id; // its place in the pool goes to another once it is gone
        while (session.World.Units.TryGet(id, out _) && ticks++ < 90) session.Match.Step();
        Assert.That(ticks, Is.LessThan(90), "down it goes");
        Assert.That((me.Experience, foe.Experience, foe.Gold, me.Gold), Is.EqualTo((before.Item1, before.Item2 + worth / 2f, before.Item3, before.Item4 + gold)));
        Assert.That(session.World.Tally[me.Seat].LastHits, Is.Zero, "that is for the enemy's");
        Assert.That(session.World.Combat.Hits[session.World.Combat.Hits.Count - 1].Gold, Is.EqualTo(gold), "and it is told what it got");
        session.Match.Step();
        Assert.That(me.Order.Type, Is.EqualTo(OrderType.None));

        // Too far away he gets nothing, and one killed by the enemy is worth all of it still.
        var (again, second) = Scene();
        again.Team2[0].Position = new Vec2(150f, 64f);
        again.World.Combat.Deal(again.Team1[0], second, DamageType.True, 1e5f);
        again.Match.Step();
        Assert.That(again.Team2[0].Experience, Is.Zero);
        var (third, fair) = Scene();
        third.World.Combat.Deal(third.Team2[0], fair, DamageType.True, 1e5f);
        third.Match.Step();
        Assert.That(third.Team2[0].Experience, Is.EqualTo(worth));
    }

    /// <summary>Ilse's hunt binds whom she strikes: not one of her own side.</summary>
    [Test]
    public void Whoever_binds_what_it_strikes_does_not_bind_its_own()
    {
        var (session, levy) = Scene("claimant.ilse");
        Unit ilse = session.Team1[0], foe = session.Team2[0];
        Assume.That(ilse.TetherLimit, Is.GreaterThan(0));
        foreach (Unit struck in new[] { levy, foe })
        {
            foe.Position = new Vec2(110f, 62f);
            Left(struck, 0.4f * struck.Stats.Get(StatId.MaxHealth));
            float before = struck.Health;
            session.World.Commands.Enqueue(Command.Attack(ilse.Id, struck.Id));
            for (int t = 0; t < 90 && struck.Health >= before - 5f; t++) session.Match.Step();
            Assert.That((struck.Health < before - 5f, struck.Tethers > 0), Is.EqualTo((true, struck == foe)));
        }
    }

    [Test]
    public void The_right_click_denies_only_what_the_next_blow_kills_and_an_aimed_attack_whatever_may_be()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(3, 3), loop, new ServerOptions { Bots = null });
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(Content, session);
        var scene = new UnitScene(new UnitLooks(Content, session.Wire));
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
        Unit? levy = null;
        while (levy == null)
        {
            Run(1);
            foreach (Unit u in server.World.Units) if (u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team1) levy ??= u;
        }
        Place(server.Session, levy);
        foreach (Unit foe in server.Session.Team2) foe.Position = new Vec2(200f, 64f);
        Unit friend = server.Session.Team1[1];
        friend.Position = new Vec2(110f, 66f);
        Run(10);
        var controls = new PlayerControls(new ClaimantKits(Content, session.Wire), session.Claimant, session.Team);
        int at = scene.Find(levy.Id);
        CommandType Clicked(Action press, bool stats = true)
        {
            controls.ClearCommands();
            controls.Frame(scene, true, scene[at].Position, null, default, stats ? link.Hud.Stats : null);
            press();
            return Enumerable.Range(0, controls.CommandCount).Select(i => controls.Command(i).Type).Single();
        }
        void Aimed()
        {
            controls.AttackMoveKey();
            controls.Primary();
        }
        int Meant() => controls.Meant(scene, true, scene[at].Position, default, link.Hud.Stats);
        void Down(float share)
        {
            Left(levy, share * levy.Stats.Get(StatId.MaxHealth));
            Run(8);
            at = scene.Find(levy.Id);
        }

        Left(friend, 1f);
        Run(8);
        at = scene.Find(friend.Id);
        Assert.That((Clicked(controls.Secondary), Clicked(Aimed), Meant()), Is.EqualTo((CommandType.Move, CommandType.AttackMove, -1)), "never a Claimant");
        Down(0.6f);
        Assert.That((Clicked(controls.Secondary), Clicked(Aimed), Meant()), Is.EqualTo((CommandType.Move, CommandType.AttackMove, -1)));
        Down(0.4f);
        Assert.That((Clicked(controls.Secondary), Clicked(Aimed), Meant()), Is.EqualTo((CommandType.Move, CommandType.Attack, -1)), "he walks on through his wave");
        controls.AttackMoveKey();
        Assert.That(Meant(), Is.EqualTo(at), "marked while he aims");
        controls.Cancel();
        Down(0.05f);
        Assert.That((Clicked(controls.Secondary), Clicked(Aimed), Meant()), Is.EqualTo((CommandType.Attack, CommandType.Attack, at)));
        Assert.That(Clicked(controls.Secondary, stats: false), Is.EqualTo(CommandType.Move));
        Clicked(controls.Secondary);
        Assert.That((controls.Command(0).Target, controls.Marker.Kind), Is.EqualTo((levy.Id, MarkerKind.Attack)));
        UnitId id = levy.Id;
        Assert.That(session.Queue(controls.Command(0)), Is.True);
        Run(60);
        Assert.That(server.World.Units.TryGet(id, out _), Is.False, "and down it goes");
    }
}
