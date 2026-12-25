using System;
using System.Diagnostics;
using System.Threading;

namespace HollowCrown.Server
{
    /// <summary>Runs a <see cref="Lobby"/> on a <see cref="LiteNetTransport"/>: 30 ticks a second for all its rooms, until it is called off.</summary>
    public sealed class LobbyHost
    {
        private readonly Lobby _lobby;
        private readonly LiteNetTransport _transport;

        public LobbyHost(Lobby lobby, LiteNetTransport transport)
        {
            _lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        /// <summary>How long the ticks took, all rooms together.</summary>
        public TickTimes Times { get; } = new TickTimes();
        /// <summary>Ticks dropped because the host fell too far behind.</summary>
        public long DroppedTicks { get; private set; }

        /// <param name="afterTick">Called after each tick on the host's thread.</param>
        public void Run(CancellationToken cancel, Action? afterTick = null)
        {
            using var fine = new FineTimer();
            var clock = Stopwatch.StartNew();
            var pacer = new Pacer(ServerHost.TicksPerSecond, Stopwatch.Frequency);
            while (!cancel.IsCancellationRequested)
            {
                _transport.Poll();
                for (int due = pacer.Due(clock.ElapsedTicks); due > 0; due--)
                {
                    long start = Stopwatch.GetTimestamp();
                    _lobby.Tick();
                    _transport.Flush();
                    Times.Add((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
                    afterTick?.Invoke();
                    _transport.Poll();
                }
                DroppedTicks = pacer.Dropped;
                long wait = pacer.UntilNext(clock.ElapsedTicks) * 1000 / Stopwatch.Frequency;
                if (wait > 0) Thread.Sleep((int)Math.Min(wait, 2)); // short naps: inputs are polled between them
            }
        }
    }
}
