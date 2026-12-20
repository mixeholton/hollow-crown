using System;
using HollowCrown.Net;
using LiteNetLib;

namespace HollowCrown.Client
{
    /// <summary>
    /// <see cref="IClientTransport"/> over LiteNetLib: connects to a server with <see cref="Protocol.ConnectionKey"/>
    /// and hands its events to one <see cref="ClientSession"/>, only inside <see cref="Poll"/>, on the caller's
    /// thread. Reliable sends go reliable-ordered, the rest unreliable-sequenced.
    /// </summary>
    public sealed class LiteNetClientTransport : IClientTransport, IDisposable
    {
        private readonly EventBasedNetListener _listener = new EventBasedNetListener();
        private readonly NetManager _manager;
        private readonly byte[] _receive = new byte[64 * 1024];
        private ClientSession? _session;
        private NetPeer? _peer;

        public LiteNetClientTransport()
        {
            _manager = new NetManager(_listener) { AutoRecycle = true };
            _listener.PeerConnectedEvent += peer =>
            {
                _peer = peer;
                _session?.OnConnected();
            };
            _listener.PeerDisconnectedEvent += (peer, info) =>
            {
                _peer = null;
                int count = info.AdditionalData == null ? 0 : info.AdditionalData.AvailableBytes;
                if (count > 0 && count <= _receive.Length) info.AdditionalData!.GetBytes(_receive, count);
                else count = 0;
                _session?.OnDisconnected(count > 0 ? _receive : null, count);
            };
            _listener.NetworkReceiveEvent += (peer, reader, channel, method) =>
            {
                int count = reader.AvailableBytes;
                if (count > _receive.Length) return; // nothing valid is this big
                reader.GetBytes(_receive, count);
                _session?.OnReceived(_receive, count);
            };
        }

        public bool Connected => _peer != null;

        /// <summary>Starts connecting; <paramref name="session"/> says hello once the connection is up.</summary>
        public void Connect(ClientSession session, string host, int port)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            if (!_manager.IsRunning && !_manager.Start()) throw new InvalidOperationException("could not open a socket");
            _manager.Connect(host, port, Protocol.ConnectionKey);
        }

        public void Poll() => _manager.PollEvents();

        public void Send(byte[] data, int count, bool reliable) =>
            _peer?.Send(data, 0, count, reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Sequenced);

        /// <summary>Hangs up; the session hears of it at the next poll.</summary>
        public void Disconnect() => _manager.DisconnectAll();

        public void Dispose() => _manager.Stop();
    }
}
