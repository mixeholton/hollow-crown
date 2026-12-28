#if NET // not in the game, which takes the server in too (OwnServer)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using HollowCrown.Sim.Core;

namespace HollowCrown.Server
{
    /// <summary>What a <see cref="LinkProxy"/> has carried and dropped, each way.</summary>
    public struct LinkStats
    {
        public long ToServer, ToServerDropped;
        public long ToClients, ToClientsDropped;
        public int Clients;
    }

    /// <summary>
    /// A bad network on purpose (docs/BLUEPRINT.md §3, chaos testing): a UDP relay between clients and the server
    /// that holds each datagram for a one-way delay drawn from [min, max] milliseconds (so jitter reorders them, as
    /// the internet does) and drops a share of them, each way. Clients connect to <see cref="Port"/>; each client
    /// gets its own socket towards the server, so the server sees one address per client, as without the proxy.
    /// LiteNetLib's own simulation is not in its NuGet build, and a proxy also tests the real resends.
    /// Runs on a thread of its own; not for production (a datagram is copied per hop).
    /// </summary>
    public sealed class LinkProxy : IDisposable
    {
        private sealed class Route
        {
            public EndPoint Client = null!;
            public Socket Back = null!;
        }

        private struct Held
        {
            public Route Route;
            public bool ToServer;
            public byte[] Data;
            public int Count;
        }

        private readonly Socket _front;
        private readonly IPEndPoint _server;
        private readonly Dictionary<EndPoint, Route> _routes = new Dictionary<EndPoint, Route>();
        private readonly List<Socket> _readable = new List<Socket>();
        private readonly PriorityQueue<Held, (long Due, long Order)> _held = new PriorityQueue<Held, (long, long)>();
        private readonly byte[] _receive = new byte[64 * 1024];
        private readonly Pcg32 _random;
        private readonly object _lock = new object();
        private readonly Thread _thread;
        private volatile bool _running = true;
        private long _sequence; // ties in due time go out in arrival order
        private int _minMs, _maxMs, _lossPercent;
        private LinkStats _stats;

        /// <param name="server">Where the server listens.</param>
        /// <param name="port">Where clients connect (0: any free port).</param>
        public LinkProxy(IPEndPoint server, int port, int minLatencyMs, int maxLatencyMs, int lossPercent, ulong seed = 1)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            SetConditions(minLatencyMs, maxLatencyMs, lossPercent);
            _random = new Pcg32(seed, 77);
            _front = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            _front.Bind(new IPEndPoint(IPAddress.Any, port));
            _thread = new Thread(Loop) { IsBackground = true, Name = "link proxy" };
            _thread.Start();
        }

        public int Port => ((IPEndPoint)_front.LocalEndPoint!).Port;

        public LinkStats Stats
        {
            get
            {
                lock (_lock) return _stats;
            }
        }

        /// <summary>Changes the link from now on; datagrams already held keep their time.</summary>
        public void SetConditions(int minLatencyMs, int maxLatencyMs, int lossPercent)
        {
            if (minLatencyMs < 0 || maxLatencyMs < minLatencyMs) throw new ArgumentOutOfRangeException(nameof(maxLatencyMs), "0 <= min <= max");
            if (lossPercent < 0 || lossPercent > 100) throw new ArgumentOutOfRangeException(nameof(lossPercent));
            lock (_lock)
            {
                _minMs = minLatencyMs;
                _maxMs = maxLatencyMs;
                _lossPercent = lossPercent;
            }
        }

        private void Loop()
        {
            var clock = Stopwatch.StartNew();
            while (_running)
            {
                _readable.Clear();
                _readable.Add(_front);
                foreach (Route r in _routes.Values) _readable.Add(r.Back);
                long next = _held.TryPeek(out _, out var head) ? head.Due : long.MaxValue;
                long waitUs = next == long.MaxValue ? 1000 : Math.Clamp((next - clock.ElapsedMilliseconds) * 1000, 0, 1000);
                try
                {
                    Socket.Select(_readable, null, null, (int)waitUs);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (SocketException)
                {
                    _readable.Clear();
                }
                foreach (Socket s in _readable) Drain(s, clock);
                SendDue(clock);
            }
        }

        private void Drain(Socket socket, Stopwatch clock)
        {
            while (_running)
            {
                int count;
                Route route;
                try
                {
                    if (socket.Available == 0) return;
                    if (socket == _front)
                    {
                        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        count = socket.ReceiveFrom(_receive, ref from);
                        route = RouteFor(from);
                    }
                    else
                    {
                        count = socket.Receive(_receive);
                        route = null!;
                        foreach (Route r in _routes.Values)
                            if (r.Back == socket) route = r;
                        if (route == null) return;
                    }
                }
                catch (SocketException)
                {
                    return; // e.g. the server's port closed: nothing to carry
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                Hold(route, toServer: socket == _front, count, clock);
            }
        }

        private Route RouteFor(EndPoint client)
        {
            if (_routes.TryGetValue(client, out Route? route)) return route;
            var back = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            back.Bind(new IPEndPoint(_server.Address.Equals(IPAddress.Loopback) ? IPAddress.Loopback : IPAddress.Any, 0));
            back.Connect(_server);
            route = new Route { Client = client, Back = back };
            _routes[client] = route;
            lock (_lock) _stats.Clients = _routes.Count;
            return route;
        }

        private void Hold(Route route, bool toServer, int count, Stopwatch clock)
        {
            int min, max, loss;
            lock (_lock)
            {
                min = _minMs;
                max = _maxMs;
                loss = _lossPercent;
                if (toServer) _stats.ToServer++;
                else _stats.ToClients++;
            }
            if (loss > 0 && _random.NextInt(100) < loss)
            {
                lock (_lock)
                {
                    if (toServer) _stats.ToServerDropped++;
                    else _stats.ToClientsDropped++;
                }
                return;
            }
            int delayMs = min + (max > min ? _random.NextInt(max - min + 1) : 0);
            var data = new byte[count];
            Buffer.BlockCopy(_receive, 0, data, 0, count);
            long due = clock.ElapsedMilliseconds + delayMs;
            // By due time (whole milliseconds, so many share one), then arrival: with no jitter the order is kept.
            _held.Enqueue(new Held { Route = route, ToServer = toServer, Data = data, Count = count }, (due, _sequence++));
        }

        private void SendDue(Stopwatch clock)
        {
            long now = clock.ElapsedMilliseconds;
            while (_held.TryPeek(out Held h, out var head) && head.Due <= now)
            {
                _held.Dequeue();
                try
                {
                    if (h.ToServer) h.Route.Back.Send(h.Data, 0, h.Count, SocketFlags.None);
                    else _front.SendTo(h.Data, 0, h.Count, SocketFlags.None, h.Route.Client);
                }
                catch (SocketException)
                {
                    // the other end is gone: the datagram is lost, as it would be
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }

        public void Dispose()
        {
            _running = false;
            _thread.Join(2000);
            _front.Dispose();
            foreach (Route r in _routes.Values) r.Back.Dispose();
        }
    }
}
#endif
