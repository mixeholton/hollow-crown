using System;
using System.Collections.Generic;
using System.Net;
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

        /// <summary>The answer to who is not let in: a refusal the client can read, so its player learns why.</summary>
        private static byte[] No(Net.RefusalReason reason)
        {
            var bytes = new byte[8];
            var w = new Net.BitWriter(bytes);
            new Net.Refusal { Reason = reason }.Write(w);
            Array.Resize(ref bytes, w.ByteCount);
            return bytes;
        }

        private readonly EventBasedNetListener _listener = new EventBasedNetListener();
        private readonly NetManager _manager;
        private readonly Dictionary<int, NetPeer> _peers = new Dictionary<int, NetPeer>();
        private readonly byte[] _receive = new byte[64 * 1024];
        private readonly int _maxConnections;
        private readonly Crowd? _crowd;
        private IServerEvents? _server;

        /// <param name="maxConnections">Connections accepted at once: the seats, and a few spare for refusals.</param>
        /// <param name="crowd">What one address and one connection may do; null for no limits, among friends.</param>
        public LiteNetTransport(int maxConnections, Crowd? crowd = null)
        {
            if (maxConnections < 1) throw new ArgumentOutOfRangeException(nameof(maxConnections));
            _maxConnections = maxConnections;
            _crowd = crowd;
            _manager = new NetManager(_listener, new WholeOnly()) { AutoRecycle = true, EnableStatistics = true };
            _listener.ConnectionRequestEvent += request =>
            {
                if (!request.Data.TryGetString(out string key) || key != Key) request.Reject(No(Net.RefusalReason.Version));
                else if (_manager.ConnectedPeersCount >= _maxConnections) request.Reject(No(Net.RefusalReason.ServerFull));
                else if (_crowd != null && !_crowd.HasRoomFor(request.RemoteEndPoint.Address)) request.Reject(No(Net.RefusalReason.TooMany));
                else if (request.Accept() is NetPeer peer) _crowd?.Enter(peer.Id, request.RemoteEndPoint.Address);
            };
            _listener.PeerConnectedEvent += peer =>
            {
                _peers[peer.Id] = peer;
                _server?.OnConnected(peer.Id);
            };
            _listener.PeerDisconnectedEvent += (peer, info) =>
            {
                _peers.Remove(peer.Id);
                _crowd?.Leave(peer.Id);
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

        /// <summary>Starts listening on <paramref name="port"/> (0 for any free port) and sends events to <paramref name="server"/>.</summary>
        /// <param name="onlyHere">No other computer can reach it, and no firewall asks about it.</param>
        public void Start(IServerEvents server, int port, bool onlyHere = false)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            if (!(onlyHere ? _manager.Start(IPAddress.Loopback, IPAddress.IPv6Loopback, port) : _manager.Start(port))) throw new InvalidOperationException($"could not listen on port {port}");
        }

        /// <summary>From now on events go to <paramref name="server"/>: the match, once everybody has chosen.</summary>
        public void Serve(IServerEvents server) => _server = server ?? throw new ArgumentNullException(nameof(server));

        /// <summary>Hands every event that has arrived to the server, on this thread.</summary>
        public void Poll() => _manager.PollEvents();

        public int MaxUnreliableBytes(int peer) =>
            _peers.TryGetValue(peer, out NetPeer? p) ? p.GetMaxSinglePacketSize(DeliveryMethod.Sequenced) : 0;

        public void Send(int peer, byte[] data, int count, bool reliable)
        {
            if (!_peers.TryGetValue(peer, out NetPeer? p)) return;
            p.Send(data, 0, count, reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Sequenced);
        }

        /// <summary>
        /// Everything sent so far goes out now. Call it after each tick: left alone, the library looks for something to
        /// send every 15 ms, which holds a snapshot up by as much and makes them arrive unevenly.
        /// </summary>
        public void Flush()
        {
            _manager.TriggerUpdate();
            if (_crowd == null || !_crowd.IsDue()) return;
            foreach (NetPeer peer in _peers.Values)
                if (_crowd.IsFlood(peer.Id, peer.Statistics.PacketsReceived)) _manager.DisconnectPeer(peer);
        }

        public string? AddressOf(int peer) => _crowd?.AddressOf(peer);

        public void Disconnect(int peer, byte[]? data, int count)
        {
            if (!_peers.TryGetValue(peer, out NetPeer? p)) return;
            if (data == null) _manager.DisconnectPeer(p);
            else _manager.DisconnectPeer(p, data, 0, count);
        }

        /// <summary>
        /// What one connection cost on the wire so far, by the library's count: our payload plus its own headers,
        /// acknowledgements and resends, but not the 28 bytes of IP and UDP header on each datagram (see
        /// <see cref="WireStats.WithIpHeaders"/>). False if no such connection.
        /// </summary>
        public bool TryGetWire(int peer, out WireStats stats)
        {
            if (!_peers.TryGetValue(peer, out NetPeer? p))
            {
                stats = default;
                return false;
            }
            NetStatistics s = p.Statistics;
            stats = new WireStats(s.BytesSent, s.BytesReceived, s.PacketsSent, s.PacketsReceived, s.PacketLoss);
            return true;
        }

        public void Dispose() => _manager.Stop();
    }

    /// <summary>One connection's traffic on the wire, as LiteNetLib counts it.</summary>
    public readonly struct WireStats
    {
        /// <summary>IPv4 (20 bytes) and UDP (8) headers on every datagram, which the library does not count.</summary>
        public const int IpUdpHeaderBytes = 28;

        public WireStats(long bytesSent, long bytesReceived, long packetsSent, long packetsReceived, long packetsLost)
        {
            BytesSent = bytesSent;
            BytesReceived = bytesReceived;
            PacketsSent = packetsSent;
            PacketsReceived = packetsReceived;
            PacketsLost = packetsLost;
        }

        public long BytesSent { get; }
        public long BytesReceived { get; }
        public long PacketsSent { get; }
        public long PacketsReceived { get; }
        /// <summary>Reliable packets the library had to send again.</summary>
        public long PacketsLost { get; }
        /// <summary>Bytes sent and received with each datagram's IP and UDP headers: what a network link carries.</summary>
        public (long Sent, long Received) WithIpHeaders => (BytesSent + IpUdpHeaderBytes * PacketsSent, BytesReceived + IpUdpHeaderBytes * PacketsReceived);
    }
}
