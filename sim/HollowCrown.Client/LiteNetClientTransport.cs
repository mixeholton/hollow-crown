using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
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
        private readonly byte[] _receive = new byte[Recording.MaxBytes];
        private ClientSession? _session;
        private NetPeer? _peer;
        private NetPeer? _connecting;
        private readonly Func<string, Task<IPAddress[]>> _lookUp;
        private Task<IPAddress[]>? _asked;
        private IPEndPoint? _server;
        private string _host = "";
        private int _port;
        private double _nextTry = double.NegativeInfinity;

        /// <param name="lookUp">Finds the addresses of a name; the computer's own way when null.</param>
        public LiteNetClientTransport(Func<string, Task<IPAddress[]>>? lookUp = null)
        {
            _lookUp = lookUp ?? Dns.GetHostAddressesAsync;
            _manager = new NetManager(_listener) { AutoRecycle = true };
            _listener.PeerConnectedEvent += peer =>
            {
                _connecting = null;
                _peer = peer;
                _session?.OnConnected();
            };
            _listener.PeerDisconnectedEvent += (peer, info) =>
            {
                _peer = _connecting = null;
                int count = info.AdditionalData == null ? 0 : info.AdditionalData.AvailableBytes;
                if (count > 0 && count <= _receive.Length) info.AdditionalData!.GetBytes(_receive, count);
                else count = 0;
                _session?.OnDisconnected(count > 0 ? _receive : null, count);
            };
            _listener.NetworkReceiveEvent += (peer, reader, channel, method) =>
            {
                if (peer != _peer) return; // a message still in flight on a connection given up
                int count = reader.AvailableBytes;
                if (count > _receive.Length) return; // nothing valid is this big
                reader.GetBytes(_receive, count);
                _session?.OnReceived(_receive, count);
            };
        }

        public bool Connected => _peer != null;

        /// <summary>
        /// Starts connecting; <paramref name="session"/> says hello once the connection is up. The host's name is looked
        /// up while the game goes on, and once it is found not again, so coming back needs no name server, which a lost
        /// network takes along. A name without an address, or a computer without a network, ends the try
        /// (<see cref="ClientSession.OnFailed"/>), and <see cref="Keep"/> tries again.
        /// </summary>
        public void Connect(ClientSession session, string host, int port)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _port = port;
            _asked = null;
            _server = IPAddress.TryParse(host, out IPAddress? address) ? new IPEndPoint(address, port) : null;
            Open();
        }

        private void Open()
        {
            if (!_manager.IsRunning && !Begin()) _session!.OnFailed(ConnectTrouble.NoSocket);
            else if (_server != null) _connecting = _manager.Connect(_server, Protocol.ConnectionKey);
            else
            {
                try
                {
                    _asked = _lookUp(_host);
                }
                catch (Exception e) when (e is SocketException || e is ArgumentException)
                {
                    _session!.OnFailed(ConnectTrouble.NoAddress); // no name of anything
                }
            }
        }

        /// <summary>To a server on this computer nothing goes out of it, and no firewall has a reason to ask the player.</summary>
        private bool Begin() => _server != null && IPAddress.IsLoopback(_server.Address) ? _manager.Start(IPAddress.Loopback, IPAddress.IPv6Loopback, 0) : _manager.Start();

        /// <summary>The name server has answered, or nobody has: goes on to the server, or says so.</summary>
        private void Found(Task<IPAddress[]> asked)
        {
            _asked = null;
            IPAddress? best = null;
            if (asked.Status == TaskStatus.RanToCompletion)
                foreach (IPAddress address in asked.Result)
                    if (best == null || address.AddressFamily == AddressFamily.InterNetwork && best.AddressFamily != AddressFamily.InterNetwork) best = address;
            _ = asked.Exception; // seen: a lost network is no fault of the game's
            if (best == null)
            {
                _session!.OnFailed(ConnectTrouble.NoAddress);
                return;
            }
            _server = new IPEndPoint(best, _port);
            Open();
        }

        /// <summary>
        /// Comes back to the seat: the session says hello with its token once connected. After the session saw the
        /// connection end; or <paramref name="abrupt"/>, at once, as a client whose network changed: the old socket
        /// goes silently (the server sees that connection only time out, or be replaced by this one) and a new one
        /// opens. False if the session has nothing to come back to (never welcomed, or refused).
        /// </summary>
        public bool Reconnect(bool abrupt = false)
        {
            if (_session == null) throw new InvalidOperationException("never connected");
            if (abrupt)
            {
                _manager.Stop(false);
                if (_peer != null || _connecting != null || _asked != null)
                {
                    _peer = _connecting = null;
                    _asked = null;
                    _session.OnDisconnected(null, 0);
                }
            }
            if (!_session.Reconnect()) return false;
            Open();
            return true;
        }

        /// <summary>Between two tries of <see cref="Keep"/>; a try at a server that is not there lasts longer by itself.</summary>
        public const double RetrySeconds = 1.0;

        /// <summary>
        /// Call each frame, after <see cref="Poll"/>: once the connection has ended it connects again, at once and then
        /// every <see cref="RetrySeconds"/>, back to the seat or, never welcomed, as new. Not after a refusal, nor once
        /// the match is over.
        /// </summary>
        public void Keep(double now)
        {
            if (_session == null || _session.State != ClientState.Disconnected || _session.IsOver || now < _nextTry) return;
            _nextTry = now + RetrySeconds;
            if (_session.Reconnect() || _session.Retry()) Open();
        }

        public void Poll()
        {
            _manager.PollEvents();
            if (_asked is { IsCompleted: true }) Found(_asked);
        }

        /// <summary>
        /// Unreliable messages, the inputs, go at once: left alone, the library looks for something to send every 15 ms.
        /// The hello, the one reliable message, must not be hurried: the server's library accepts a connection a moment
        /// before it knows it, answers a hello that comes in that moment with "no such peer", and the connection is cut
        /// (54 of 121,913 when it was sent at once, none of 52,668 left alone).
        /// </summary>
        public void Send(byte[] data, int count, bool reliable)
        {
            if (_peer == null) return;
            _peer.Send(data, 0, count, reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Sequenced);
            if (!reliable) _manager.TriggerUpdate();
        }

        /// <summary>Hangs up; the session hears of it at the next poll.</summary>
        public void Disconnect() => _manager.DisconnectAll();

        public void Dispose()
        {
            _asked = null;
            _manager.Stop();
        }
    }
}
