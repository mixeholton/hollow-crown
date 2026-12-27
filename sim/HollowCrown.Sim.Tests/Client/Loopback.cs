using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Server;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>
/// A server and its clients joined in memory. Messages wait in a queue until <see cref="Pump"/>, so neither end is
/// called from inside the other's send. Unreliable messages can be lost and reordered (seeded, so tests repeat);
/// reliable ones always arrive, in order. With a <see cref="DelaySeconds"/>, a message waits that long after it was
/// sent (by <see cref="Now"/>), an unreliable one up to <see cref="JitterSeconds"/> more.
/// </summary>
internal sealed class Loopback : IServerTransport
{
    private sealed class Link : IClientTransport
    {
        private readonly Loopback _loop;
        public readonly int Peer;
        public ClientSession? Session;
        public bool Up;
        public string? Address;
        public Link(Loopback loop, int peer)
        {
            _loop = loop;
            Peer = peer;
        }

        public void Send(byte[] data, int count, bool reliable)
        {
            if (!Up) return;
            _loop.Sent++;
            if (!reliable && _loop.Lost()) return;
            byte[] copy = _loop.Rent(count);
            Buffer.BlockCopy(data, 0, copy, 0, count);
            _loop._toServer.Add((Peer, copy, count, _loop.Due(reliable)));
        }
    }

    private const int BufferBytes = 2048, Buffers = 64;
    private readonly List<Link> _links = new List<Link>();
    /// <summary>
    /// Made beforehand, so a client's sends cost nothing here and its own allocation can be measured. Its own: the shared
    /// pool is as full as the tests that ran before have left it.
    /// </summary>
    private readonly Stack<byte[]> _free = new Stack<byte[]>(Buffers);
    private readonly List<(int Peer, byte[] Data, int Count, double Due)> _toServer = new List<(int, byte[], int, double)>();
    private readonly List<(int Peer, byte[] Data, bool Reliable, double Due)> _toClients = new List<(int, byte[], bool, double)>();
    private readonly Pcg32 _jitter = new Pcg32(13, 7);
    private readonly List<(int Peer, byte[]? Data)> _hangUps = new List<(int, byte[]?)>();
    private readonly Pcg32 _random = new Pcg32(11, 5);

    public MatchServer? Server { get; set; }
    /// <summary>Who serves the connections before the match does; the match once it is null.</summary>
    public IServerEvents? First { get; set; }
    private IServerEvents Events => First ?? Server!;
    /// <summary>Percent of unreliable messages lost, each way.</summary>
    public int LossPercent { get; set; }
    /// <summary>Delivers each pump's unreliable snapshots newest first, so every older one arrives late.</summary>
    public bool Reorder { get; set; }
    public int Unreliable { get; set; } = 1200;
    public int Sent;
    /// <summary>The time, in seconds, that sends are stamped with and pumps deliver up to.</summary>
    public double Now { get; set; }
    /// <summary>How long each message takes, each way.</summary>
    public double DelaySeconds { get; set; }
    /// <summary>Up to this much longer for an unreliable message (so they can arrive out of order).</summary>
    public double JitterSeconds { get; set; }

    public Loopback()
    {
        for (int i = 0; i < Buffers; i++) _free.Push(new byte[BufferBytes]);
    }

    private byte[] Rent(int count) => count <= BufferBytes && _free.TryPop(out byte[]? buffer) ? buffer : new byte[Math.Max(count, BufferBytes + 1)];

    private bool Lost() => LossPercent > 0 && _random.NextInt(100) < LossPercent;

    private double Due(bool reliable) => Now + DelaySeconds + (reliable || JitterSeconds <= 0 ? 0 : JitterSeconds * _jitter.NextFloat());

    /// <summary>A client on this loopback, connected at the next pump.</summary>
    public ClientSession Join(TeamId team, int pick, WireContent? wire = null, ulong token = 0)
    {
        var link = new Link(this, peer: 100 + _links.Count) { Address = Address };
        link.Session = new ClientSession(wire ?? Server!.Wire, link, team, pick, token);
        _links.Add(link);
        return link.Session;
    }

    public int PeerOf(ClientSession session) => _links.Find(l => l.Session == session)!.Peer;

    /// <summary>The client hangs up.</summary>
    public void Leave(ClientSession session)
    {
        Link link = _links.Find(l => l.Session == session)!;
        if (!link.Up) return;
        link.Up = false;
        Events.OnDisconnected(link.Peer);
        session.OnDisconnected(null, 0);
    }

    /// <summary>Connects new links and delivers everything queued both ways that is due, until nothing is left.</summary>
    public void Pump()
    {
        for (int round = 0; round < 8; round++)
        {
            bool any = false;
            foreach (Link link in _links)
            {
                if (link.Up || link.Session!.State != ClientState.Connecting) continue;
                link.Up = true;
                Events.OnConnected(link.Peer);
                link.Session.OnConnected();
                any = true;
            }
            var toServer = _toServer.FindAll(m => m.Due <= Now);
            _toServer.RemoveAll(m => m.Due <= Now);
            foreach (var (peer, data, count, _) in toServer)
            {
                Events.OnReceived(peer, data, count);
                if (data.Length == BufferBytes) _free.Push(data);
                any = true;
            }
            var toClients = _toClients.FindAll(m => m.Due <= Now).ToArray();
            _toClients.RemoveAll(m => m.Due <= Now);
            if (Reorder)
            {
                // Reliable ones keep their order; unreliable ones go last, newest first.
                var reliable = Array.FindAll(toClients, m => m.Reliable);
                var unreliable = Array.FindAll(toClients, m => !m.Reliable);
                Array.Reverse(unreliable);
                toClients = [.. reliable, .. unreliable];
            }
            foreach (var (peer, data, _, _) in toClients)
            {
                Link? link = _links.Find(l => l.Peer == peer);
                if (link == null || !link.Up) continue;
                link.Session!.OnReceived(data, data.Length);
                any = true;
            }
            var hangUps = _hangUps.ToArray();
            _hangUps.Clear();
            foreach (var (peer, data) in hangUps)
            {
                Link? link = _links.Find(l => l.Peer == peer);
                if (link == null || !link.Up) continue;
                link.Up = false;
                Events.OnDisconnected(peer);
                link.Session!.OnDisconnected(data, data?.Length ?? 0);
                any = true;
            }
            if (!any) return;
        }
    }

    // ---------------- IServerTransport ----------------

    public int MaxUnreliableBytes(int peer) => Unreliable;

    /// <summary>Whose the next clients are; null for nobody to be counted.</summary>
    public string? Address { get; set; }

    public string? AddressOf(int peer) => _links.Find(l => l.Peer == peer)?.Address;

    public void Send(int peer, byte[] data, int count, bool reliable)
    {
        if (!reliable && Lost()) return;
        _toClients.Add((peer, data.AsSpan(0, count).ToArray(), reliable, Due(reliable)));
    }

    public void Disconnect(int peer, byte[]? data, int count)
    {
        // Both ends hear of it at the next pump, as with a real transport.
        _hangUps.Add((peer, data?.AsSpan(0, count).ToArray()));
    }
}
