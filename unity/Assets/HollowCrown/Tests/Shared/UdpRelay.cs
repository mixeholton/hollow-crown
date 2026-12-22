using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace HollowCrown.Tests
{
    /// <summary>
    /// Stands between one client and a server on this computer and passes everything on, until the network is
    /// <see cref="Cut"/>: then nothing gets through either way and nobody is told, as when a cable is pulled.
    /// </summary>
    public sealed class UdpRelay : IDisposable
    {
        private readonly Socket _near = Open(), _far = Open();
        private readonly Thread _in, _out;
        private volatile EndPoint? _client;
        private volatile bool _cut, _closed;

        public UdpRelay(int serverPort)
        {
            var server = new IPEndPoint(IPAddress.Loopback, serverPort);
            _in = new Thread(() => Pass(_near, _far, from => { _client = from; return server; })) { IsBackground = true };
            _out = new Thread(() => Pass(_far, _near, _ => _client)) { IsBackground = true };
            _in.Start();
            _out.Start();
        }

        /// <summary>Where the client connects.</summary>
        public int Port => ((IPEndPoint)_near.LocalEndPoint).Port;

        public bool Cut
        {
            get => _cut;
            set => _cut = value;
        }

        private static Socket Open()
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 200 };
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            return socket;
        }

        private void Pass(Socket from, Socket to, Func<EndPoint, EndPoint?> whereTo)
        {
            var buffer = new byte[64 * 1024];
            while (!_closed)
            {
                try
                {
                    EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                    int count = from.ReceiveFrom(buffer, ref sender);
                    EndPoint? target = whereTo(sender);
                    if (!_cut && target != null) to.SendTo(buffer, count, SocketFlags.None, target);
                }
                catch (SocketException)
                {
                    // Nothing for a while, or Windows saying that an earlier packet found nobody.
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }

        public void Dispose()
        {
            _closed = true;
            _near.Close();
            _far.Close();
            _in.Join(1000);
            _out.Join(1000);
        }
    }
}
