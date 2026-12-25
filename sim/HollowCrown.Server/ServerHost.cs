using System;
using System.Diagnostics;
using System.Threading;

namespace HollowCrown.Server
{
    /// <summary>
    /// Runs a <see cref="MatchServer"/> on a <see cref="LiteNetTransport"/>: poll, tick when due (30 Hz, or as fast as
    /// it can for tests and soak runs) once the players it waits for are there (<see cref="MatchServer.IsWaiting"/>), until the match ends or the tick limit or a cancel. After the end it keeps
    /// polling for a moment so the last snapshots, which carry the result, reach the clients.
    /// </summary>
    public sealed class ServerHost
    {
        public const int TicksPerSecond = 30;

        private readonly MatchServer _server;
        private readonly LiteNetTransport _transport;

        public ServerHost(MatchServer server, LiteNetTransport transport)
        {
            _server = server ?? throw new ArgumentNullException(nameof(server));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        /// <summary>Polls until everybody has chosen (true) or somebody ends it before (false).</summary>
        public static bool Gather(ChoosingServer choosing, LiteNetTransport transport, CancellationToken cancel)
        {
            var clock = Stopwatch.StartNew();
            while (!cancel.IsCancellationRequested)
            {
                transport.Poll();
                choosing.Step(clock.Elapsed.TotalSeconds);
                clock.Restart();
                if (choosing.IsDone) return true;
                Thread.Sleep(5);
            }
            return false;
        }

        /// <summary>Ticks dropped because the host fell too far behind (paced runs only).</summary>
        public long DroppedTicks { get; private set; }

        /// <summary>The slowest tick seen, in milliseconds (the server's own work, not the wait).</summary>
        public double WorstTickMs { get; private set; }

        /// <param name="paced">30 ticks a second; false runs ticks back to back, polling between each.</param>
        /// <param name="afterTick">Called after each tick on the host thread, for tests and logging.</param>
        public void Run(long maxTicks, bool paced, CancellationToken cancel, TimeSpan linger, Action<MatchServer>? afterTick = null)
        {
            using FineTimer? fine = paced ? new FineTimer() : null; // until the end of the run, or Windows sleeps too long
            var clock = Stopwatch.StartNew();
            var pacer = new Pacer(TicksPerSecond, Stopwatch.Frequency);
            bool running = true;
            while (running && !cancel.IsCancellationRequested)
            {
                _transport.Poll();
                if (_server.IsWaiting)
                {
                    Thread.Sleep(1);
                    clock.Restart(); // the match's first tick comes at once when the last player is in
                    continue;
                }
                int due = paced ? pacer.Due(clock.ElapsedTicks) : 1;
                for (int i = 0; i < due && running; i++)
                {
                    long start = Stopwatch.GetTimestamp();
                    running = _server.Tick() && _server.World.Tick < maxTicks;
                    _transport.Flush();
                    WorstTickMs = Math.Max(WorstTickMs, (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
                    afterTick?.Invoke(_server);
                    _transport.Poll();
                }
                DroppedTicks = pacer.Dropped;
                if (paced && running)
                {
                    long wait = pacer.UntilNext(clock.ElapsedTicks) * 1000 / Stopwatch.Frequency;
                    if (wait > 0) Thread.Sleep((int)Math.Min(wait, 2)); // short naps: inputs are polled between them
                }
            }

            var after = Stopwatch.StartNew();
            while (after.Elapsed < linger && !cancel.IsCancellationRequested && _transport.Connections > 0)
            {
                _transport.Poll();
                Thread.Sleep(1);
            }
        }
    }
}
