using System;
using System.Buffers;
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
/// reliable ones always arrive, in order.
/// </summary>
internal sealed class Loopback : IServerTransport
{
    private sealed class Link : IClientTransport
    {
        private readonly Loopback _loop;
        public readonly int Peer;
        public ClientSession? Session;
        public bool Up;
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
            // Pooled, so a client's sends cost nothing here and its own allocation can be measured.
            byte[] copy = ArrayPool<byte>.Shared.Rent(count);
            Buffer.BlockCopy(data, 0, copy, 0, count);
            _loop._toServer.Add((Peer, copy, count));
        }
    }

    private readonly List<Link> _links = new List<Link>();
    private readonly List<(int Peer, byte[] Data, int Count)> _toServer = new List<(int, byte[], int)>();
    private readonly List<(int Peer, byte[] Data, bool Reliable)> _toClients = new List<(int, byte[], bool)>();
    private readonly List<(int Peer, byte[]? Data)> _hangUps = new List<(int, byte[]?)>();
    private readonly Pcg32 _random = new Pcg32(11, 5);

    public MatchServer? Server { get; set; }
    /// <summary>Percent of unreliable messages lost, each way.</summary>
    public int LossPercent { get; set; }
    /// <summary>Delivers each pump's unreliable snapshots newest first, so every older one arrives late.</summary>
    public bool Reorder { get; set; }
    public int Unreliable { get; set; } = 1200;
    public int Sent;

    private bool Lost() => LossPercent > 0 && _random.NextInt(100) < LossPercent;

    /// <summary>A client on this loopback, connected at the next pump.</summary>
    public ClientSession Join(TeamId team, int pick, WireContent? wire = null, ulong token = 0)
    {
        var link = new Link(this, peer: 100 + _links.Count);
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
        Server!.OnDisconnected(link.Peer);
        session.OnDisconnected(null, 0);
    }

    /// <summary>Connects new links and delivers everything queued both ways, until nothing is left.</summary>
    public void Pump()
    {
        for (int round = 0; round < 8; round++)
        {
            bool any = false;
            foreach (Link link in _links)
            {
                if (link.Up || link.Session!.State != ClientState.Connecting) continue;
                link.Up = true;
                Server!.OnConnected(link.Peer);
                link.Session.OnConnected();
                any = true;
            }
            var toServer = _toServer.ToArray();
            _toServer.Clear();
            foreach (var (peer, data, count) in toServer)
            {
                Server!.OnReceived(peer, data, count);
                ArrayPool<byte>.Shared.Return(data);
                any = true;
            }
            var toClients = _toClients.ToArray();
            _toClients.Clear();
            if (Reorder)
            {
                // Reliable ones keep their order; unreliable ones go last, newest first.
                var reliable = Array.FindAll(toClients, m => m.Reliable);
                var unreliable = Array.FindAll(toClients, m => !m.Reliable);
                Array.Reverse(unreliable);
                toClients = [.. reliable, .. unreliable];
            }
            foreach (var (peer, data, _) in toClients)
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
                Server!.OnDisconnected(peer);
                link.Session!.OnDisconnected(data, data?.Length ?? 0);
                any = true;
            }
            if (!any) return;
        }
    }

    // ---------------- IServerTransport ----------------

    public int MaxUnreliableBytes(int peer) => Unreliable;

    public void Send(int peer, byte[] data, int count, bool reliable)
    {
        if (!reliable && Lost()) return;
        _toClients.Add((peer, data.AsSpan(0, count).ToArray(), reliable));
    }

    public void Disconnect(int peer, byte[]? data, int count)
    {
        // Both ends hear of it at the next pump, as with a real transport.
        _hangUps.Add((peer, data?.AsSpan(0, count).ToArray()));
    }
}
