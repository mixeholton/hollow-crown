using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Threading;
using HollowCrown.Server;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>The bad network on purpose (docs/BLUEPRINT.md §3): raw datagrams through <see cref="LinkProxy"/>.</summary>
public class LinkProxyTests
{
    /// <summary>A UDP server that echoes every datagram back to its sender and notes who sent it.</summary>
    private sealed class Echo : IDisposable
    {
        private readonly Socket _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        private readonly Thread _thread;
        private volatile bool _running = true;
        public readonly HashSet<string> Senders = new HashSet<string>();
        public int Received;

        public Echo()
        {
            _socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            _thread = new Thread(() =>
            {
                var buffer = new byte[2048];
                while (_running)
                {
                    if (!Waits(_socket)) continue;
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int n;
                    try
                    {
                        n = _socket.ReceiveFrom(buffer, ref from);
                    }
                    catch (SocketException)
                    {
                        continue;
                    }
                    lock (Senders) Senders.Add(from.ToString()!);
                    Interlocked.Increment(ref Received);
                    _socket.SendTo(buffer, 0, n, SocketFlags.None, from);
                }
            }) { IsBackground = true };
            _thread.Start();
        }

        public IPEndPoint EndPoint => (IPEndPoint)_socket.LocalEndPoint!;

        public void Dispose()
        {
            _running = false;
            _thread.Join(1000);
            _socket.Dispose();
        }
    }

    /// <summary>
    /// Whether a datagram is there, after 50 ms at most. Not by a receive that times out: on Windows what arrives at
    /// that very moment is lost.
    /// </summary>
    private static bool Waits(Socket socket) => socket.Poll(50_000, SelectMode.SelectRead);

    private static Socket Client()
    {
        var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        s.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return s;
    }

    private static void Send(Socket client, LinkProxy proxy, int n) =>
        client.SendTo(BitConverter.GetBytes(n), new IPEndPoint(IPAddress.Loopback, proxy.Port));

    /// <summary>What comes back within <paramref name="ms"/>, in arrival order.</summary>
    private static List<int> Receive(Socket client, int expected, int ms = 2000)
    {
        var got = new List<int>();
        var buffer = new byte[2048];
        var clock = Stopwatch.StartNew();
        while (got.Count < expected && clock.ElapsedMilliseconds < ms)
        {
            if (!Waits(client)) continue;
            try
            {
                int n = client.Receive(buffer);
                Assert.That(n, Is.EqualTo(4));
                got.Add(BitConverter.ToInt32(buffer, 0));
            }
            catch (SocketException)
            {
            }
        }
        return got;
    }

    [Test]
    public void A_clear_link_carries_every_datagram_both_ways_intact_and_in_order()
    {
        using var echo = new Echo();
        using var proxy = new LinkProxy(echo.EndPoint, 0, 0, 0, 0);
        using Socket client = Client();
        for (int i = 0; i < 200; i++) Send(client, proxy, i * 7919);
        List<int> got = Receive(client, 200);
        Assert.That(got, Is.EqualTo(System.Linq.Enumerable.Range(0, 200).Select(i => i * 7919)));
        LinkStats stats = proxy.Stats;
        Assert.That((stats.ToServer, stats.ToClients, stats.ToServerDropped, stats.ToClientsDropped, stats.Clients), Is.EqualTo((200L, 200L, 0L, 0L, 1)));
    }

    [Test]
    public void Latency_holds_each_datagram_each_way()
    {
        using var echo = new Echo();
        using var proxy = new LinkProxy(echo.EndPoint, 0, 60, 60, 0);
        using Socket client = Client();
        var clock = Stopwatch.StartNew();
        Send(client, proxy, 1);
        Assert.That(Receive(client, 1), Is.EqualTo(new[] { 1 }));
        long roundTrip = clock.ElapsedMilliseconds;
        Assert.That(roundTrip, Is.InRange(118, 400), "60 ms there, 60 back");
    }

    [Test]
    public void Jitter_reorders_but_loses_nothing()
    {
        using var echo = new Echo();
        using var proxy = new LinkProxy(echo.EndPoint, 0, 0, 40, 0, seed: 9);
        using Socket client = Client();
        var got = new List<int>();
        for (int i = 0; i < 300; i++)
        {
            Send(client, proxy, i);
            // A hundred on the way at most: a socket buffer holds some 256, and a thread kept waiting would lose the rest.
            if (i % 100 == 99) got.AddRange(Receive(client, 100));
        }
        Assert.That(got, Is.EquivalentTo(System.Linq.Enumerable.Range(0, 300)), "every one came back");
        int outOfOrder = 0;
        for (int i = 1; i < got.Count; i++) if (got[i] < got[i - 1]) outOfOrder++;
        Assert.That(outOfOrder, Is.GreaterThan(10));
    }

    [Test]
    public void Loss_drops_its_share_each_way()
    {
        using var echo = new Echo();
        using var proxy = new LinkProxy(echo.EndPoint, 0, 0, 0, 30, seed: 4);
        using Socket client = Client();
        var got = new List<int>();
        for (int i = 0; i < 2000; i++)
        {
            Send(client, proxy, i);
            // Read as it comes: a full socket buffer (a few hundred datagrams) would be a loss nobody asked for.
            if (i % 50 == 49) got.AddRange(Receive(client, int.MaxValue, ms: 20));
        }
        got.AddRange(Receive(client, int.MaxValue, ms: 500));
        LinkStats stats = proxy.Stats;
        Assert.That(stats.ToServer, Is.EqualTo(2000));
        Assert.That(stats.ToServerDropped, Is.InRange(520, 680), "30 % of 2000 up");
        Assert.That(echo.Received, Is.EqualTo(2000 - stats.ToServerDropped));
        Assert.That(stats.ToClients, Is.EqualTo(echo.Received));
        Assert.That(stats.ToClientsDropped, Is.InRange(stats.ToClients * 25 / 100, stats.ToClients * 35 / 100), "and 30 % of the rest down");
        Assert.That(got.Count, Is.EqualTo(stats.ToClients - stats.ToClientsDropped));
    }

    [Test]
    public void Each_client_reaches_the_server_from_its_own_address_and_gets_only_its_own_replies()
    {
        using var echo = new Echo();
        using var proxy = new LinkProxy(echo.EndPoint, 0, 0, 0, 0);
        using Socket a = Client(), b = Client();
        for (int i = 0; i < 20; i++)
        {
            Send(a, proxy, 1000 + i);
            Send(b, proxy, 2000 + i);
        }
        List<int> toA = Receive(a, 20), toB = Receive(b, 20);
        Assert.That(toA, Has.Count.EqualTo(20).And.All.InRange(1000, 1019));
        Assert.That(toB, Has.Count.EqualTo(20).And.All.InRange(2000, 2019));
        Assert.That(echo.Senders.Count, Is.EqualTo(2));
        Assert.That(proxy.Stats.Clients, Is.EqualTo(2));
    }

    [Test]
    public void Conditions_change_at_once_and_bad_ones_are_refused()
    {
        using var echo = new Echo();
        using var proxy = new LinkProxy(echo.EndPoint, 0, 0, 0, 100);
        using Socket client = Client();
        Send(client, proxy, 1);
        Assert.That(Receive(client, 1, ms: 300), Is.Empty, "100 % loss");
        proxy.SetConditions(0, 0, 0);
        Send(client, proxy, 2);
        Assert.That(Receive(client, 1), Is.EqualTo(new[] { 2 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => proxy.SetConditions(50, 40, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => proxy.SetConditions(-1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => proxy.SetConditions(0, 0, 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => proxy.SetConditions(0, 0, -1));
    }
}
