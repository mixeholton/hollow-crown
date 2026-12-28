using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>The server the game brings along, joined as the game does it, over UDP.</summary>
public class OwnServerTests
{
    private static readonly WireContent Wire = new WireContent(MatchFactoryTests.Content());

    private static bool Until(Func<bool> done, LiteNetClientTransport transport, double seconds = 20)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            transport.Poll();
            if (done()) return true;
            Thread.Sleep(5);
        }
        return false;
    }

    private static ClientSession Knock(LiteNetClientTransport transport, int port, bool practice = false)
    {
        var session = new ClientSession(Wire, transport, TeamId.Team1, 0) { Practice = practice };
        transport.Connect(session, OwnServer.Host, port);
        return session;
    }

    [Test]
    public void A_match_is_played_on_it_and_whoever_knocks_before_it_is_ready_is_let_in()
    {
        using var gate = new ManualResetEventSlim(false);
        var said = new List<string>();
        using var transport = new LiteNetClientTransport();
        using (var server = new OwnServer(() =>
        {
            gate.Wait(20_000);
            return MatchFactoryTests.Content();
        }, what => { lock (said) said.Add(what); }, e => Assert.Fail(e.ToString())))
        {
            ClientSession session = Knock(transport, server.Port);
            Assert.That((Until(() => session.State != ClientState.Connecting, transport, 0.5), server.Times), Is.EqualTo((false, (TickTimes?)null)));
            gate.Set();
            Assert.That(Until(() => session.State == ClientState.Choosing, transport), Is.True, $"{session.State}");
            session.Choose(Wire.ArchetypeIndex("claimant.vesper"), true);
            Assert.That(Until(() => session.State == ClientState.Joined && session.LatestTick > 30, transport), Is.True, $"{session.State}");
            Assert.That((server.IsRunning, server.Times!.Count > 30, server.Port > 0), Is.EqualTo((true, true, true)));
            server.Dispose();
            Assert.That((server.IsRunning, Listens(OwnServer.Host, server.Port)), Is.EqualTo((false, false)));
            Assert.That(Until(() => session.State == ClientState.Refused, transport, 5), Is.True);
            Assert.That(session.Refusal, Is.EqualTo(RefusalReason.Closing));
        }
        Assert.That(said, Has.Some.Contains("begun with 1 in"));
    }

    [Test]
    public void It_is_there_for_this_computer_alone()
    {
        using var server = new OwnServer(MatchFactoryTests.Content);
        Assert.That(Probe.Answers(OwnServer.Host, server.Port, 10), Is.True);
        using var open = new LiteNetTransport(2);
        open.Start(new Lobby(MatchFactoryTests.Content(), open), 0);
        // 127.0.0.2 is this computer's too, and stands for the addresses others know it by.
        Assert.That((Listens("127.0.0.1", server.Port), Listens("127.0.0.2", server.Port), Listens("127.0.0.2", open.Port)), Is.EqualTo((true, false, true)));
    }

    /// <summary>Whether anybody takes what is sent there: the system says so when nobody does.</summary>
    private static bool Listens(string address, int port)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 500 };
        socket.Connect(IPAddress.Parse(address), port);
        socket.Send(new byte[] { 0xFF });
        try
        {
            socket.Receive(new byte[16]);
            return true;
        }
        catch (SocketException e)
        {
            return e.SocketErrorCode == SocketError.TimedOut || e.SocketErrorCode == SocketError.WouldBlock;
        }
    }

    [Test]
    public void One_that_cannot_begin_says_why_and_ends()
    {
        Exception? why = null;
        using var server = new OwnServer(() => throw new IOException("no content"), failed: e => why = e);
        var clock = Stopwatch.StartNew();
        while (server.IsRunning && clock.Elapsed.TotalSeconds < 10) Thread.Sleep(5);
        Assert.That((server.IsRunning, why?.Message, server.DroppedTicks), Is.EqualTo((false, "no content", 0L)));
        Assert.Throws<ArgumentNullException>(() => new OwnServer(null!));
    }
}
