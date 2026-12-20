using System;
using System.Collections.Generic;
using LiteNetLib;

namespace HollowCrown.Server
{
    /// <summary>
    /// <see cref="IServerTransport"/> over LiteNetLib (docs/BLUEPRINT.md §3): UDP, with snapshots that fit one datagram
    /// sent unreliable-sequenced (a late one is dropped by the library, and the client refuses it anyway) and
    /// everything else reliable-ordered. Events reach the server only inside <see cref="Poll"/>, on the caller's
    /// thread. A connection must give <see cref="Key"/>; seats are the server's business, not the transport's.
    /// </summary>
    public sealed class LiteNetTransport : IServerTransport, IDisposable
    {
        /// <summary>What a client's connection request must carry: the game and the protocol version.</summary>
        public static readonly string Key = Net.Protocol.ConnectionKey;

        private readonly EventBasedNetListener _listener = new EventBasedNetListener();
        private readonly NetManager _manager;
        private readonly Dictionary<int, NetPeer> _peers = new Dictionary<int, NetPeer>();
        private readonly byte[] _receive = new byte[64 * 1024];
        private readonly int _maxConnections;
        private MatchServer? _server;

        /// <param name="maxConnections">Connections accepted at once: the seats, and a few spare for refusals.</param>
        public LiteNetTransport(int maxConnections)
        {
            if (maxConnections < 1) throw new ArgumentOutOfRangeException(nameof(maxConnections));
            _maxConnections = maxConnections;
            _manager = new NetManager(_listener) { AutoRecycle = true };
            _listener.ConnectionRequestEvent += request =>
            {
                if (_manager.ConnectedPeersCount < _maxConnections) request.AcceptIfKey(Key);
                else request.Reject();
            };
            _listener.PeerConnectedEvent += peer =>
            {
                _peers[peer.Id] = peer;
                _server?.OnConnected(peer.Id);
            };
            _listener.PeerDisconnectedEvent += (peer, info) =>
            {
                _peers.Remove(peer.Id);
                _server?.OnDisconnected(peer.Id);
            };
            _listener.NetworkReceiveEvent += (peer, reader, channel, method) =>
            {
                int count = reader.AvailableBytes;
                if (count > _receive.Length) return; // nothing valid is this big
                reader.GetBytes(_receive, count);
                _server?.OnReceived(peer.Id, _receive, count);
            };
        }

        /// <summary>The port it listens on (useful after starting on port 0, which picks a free one).</summary>
        public int Port => _manager.LocalPort;

        public int Connections => _manager.ConnectedPeersCount;

        /// <summary>
        /// LiteNetLib's link simulation: latency and loss on what this end receives. Does nothing with the NuGet
        /// package, which is built without it (measured: 50 % loss and 300 ms asked, every packet came in 6 ms;
        /// <c>LiteNetClientTests</c> keeps watch). Lossy links in tests go through a proxy instead (docs/PROGRESS.md M5).
        /// </summary>
        public void Simulate(int minLatencyMs, int maxLatencyMs, int lossPercent)
        {
            _manager.SimulateLatency = maxLatencyMs > 0;
            _manager.SimulationMinLatency = minLatencyMs;
            _manager.SimulationMaxLatency = maxLatencyMs;
            _manager.SimulatePacketLoss = lossPercent > 0;
            _manager.SimulationPacketLossChance = lossPercent;
        }

        /// <summary>Starts listening on <paramref name="port"/> (0 for any free port) and sends events to <paramref name="server"/>.</summary>
        public void Start(MatchServer server, int port)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            if (!_manager.Start(port)) throw new InvalidOperationException($"could not listen on port {port}");
        }

        /// <summary>Hands every event that has arrived to the server, on this thread.</summary>
        public void Poll() => _manager.PollEvents();

        public int MaxUnreliableBytes(int peer) =>
            _peers.TryGetValue(peer, out NetPeer? p) ? p.GetMaxSinglePacketSize(DeliveryMethod.Sequenced) : 0;

        public void Send(int peer, byte[] data, int count, bool reliable)
        {
            if (!_peers.TryGetValue(peer, out NetPeer? p)) return;
            p.Send(data, 0, count, reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Sequenced);
        }

        public void Disconnect(int peer, byte[]? data, int count)
        {
            if (!_peers.TryGetValue(peer, out NetPeer? p)) return;
            if (data == null) _manager.DisconnectPeer(p);
            else _manager.DisconnectPeer(p, data, 0, count);
        }

        public void Dispose() => _manager.Stop();
    }
}
