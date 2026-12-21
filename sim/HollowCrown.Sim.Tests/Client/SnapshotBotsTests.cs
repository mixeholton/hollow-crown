using System;
using HollowCrown.Client;
using HollowCrown.Harness;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

public class SnapshotBotsTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>Stops its Claimant <see cref="Count"/> times a think.</summary>
    private sealed class Chatty : IBot
    {
        public Chatty(UnitId unit) => Unit = unit;
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public int Count = 2;

        public void Think(BotContext context)
        {
            for (int i = 0; i < Count; i++) context.Commands.Enqueue(Command.Stop(Unit));
        }
    }

    private static (Loopback, MatchServer, ClientSession[]) Joined()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions { Bots = null });
        loop.Server = server;
        ClientSession[] sessions = { loop.Join(TeamId.Team1, 0), loop.Join(TeamId.Team2, 0) };
        for (int i = 0; i < 5 && Array.Exists(sessions, s => s.Latest == null); i++)
        {
            loop.Pump();
            server.Tick();
            loop.Pump();
        }
        Assert.That(Array.TrueForAll(sessions, s => s.State == ClientState.Joined && s.Latest != null), Is.True);
        return (loop, server, sessions);
    }

    /// <summary>
    /// Every command a bot issues is counted once: relayed into its session's next input, unsent past a frame's
    /// room, or offline while its session is down; past its own queue it is lost and counted so; and every session
    /// sends its input.
    /// </summary>
    [Test]
    public void Each_command_is_relayed_unsent_or_offline_and_every_session_sends()
    {
        var (_, _, sessions) = Joined();
        var one = new Chatty(sessions[0].Claimant) { Count = ClientInput.MaxCommandsPerFrame + 4 };
        var two = new Chatty(sessions[1].Claimant);
        var bots = new SnapshotBots(Content, new IBot[] { two, one }, sessions); // matched by Claimant, not order
        int sent = sessions[0].Stats.InputsSent + sessions[1].Stats.InputsSent;
        bots.Think();
        Assert.That((bots.Issued, bots.Relayed, bots.Unsent, bots.Offline), Is.EqualTo((22L, 18L, 4L, 0L)));
        Assert.That(sessions[0].Stats.InputsSent + sessions[1].Stats.InputsSent, Is.EqualTo(sent + 2), "each session sent its input");
        Assert.That(bots[0].Bot, Is.SameAs(one));
        sessions[1].OnDisconnected(null, 0);
        bots.Think();
        Assert.That((bots.Issued, bots.Relayed, bots.Unsent, bots.Offline, bots.Overflowed), Is.EqualTo((44L, 34L, 8L, 2L, 0L)));
        one.Count = 70; // past the bot's own queue of 64
        bots.Think();
        Assert.That((bots.Issued, bots.Relayed, bots.Unsent, bots.Offline, bots.Overflowed), Is.EqualTo((110L, 50L, 56L, 4L, 6L)));
    }

    [Test]
    public void A_session_no_bot_plays_is_refused()
    {
        var (_, _, sessions) = Joined();
        Assert.Throws<ArgumentException>(() => new SnapshotBots(Content, new IBot[] { new Chatty(sessions[0].Claimant) }, sessions));
        Assert.Throws<ArgumentNullException>(() => new SnapshotBots(Content, null!, sessions));
    }
}
