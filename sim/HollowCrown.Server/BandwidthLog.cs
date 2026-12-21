using System.Collections.Generic;
using System.Globalization;
using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Server
{
    /// <summary>
    /// The server's bandwidth lines, per client (docs/BLUEPRINT.md §3: the target is under 12 kB/s down per client
    /// at 5v5). <see cref="Report"/> is for every few seconds of a running match: the interval's rate, the match so
    /// far, and the seat's connection on the wire since it joined, with IP headers. <see cref="Final"/> sums up the match. kB is 1,000 bytes.
    /// </summary>
    public sealed class BandwidthLog
    {
        public const double TargetDownBytesPerSecond = 12_000;

        private readonly MatchServer _server;
        private readonly LiteNetTransport? _transport;
        private readonly double _target;
        private readonly long[] _lastDown, _lastUp;
        private long _lastTick;

        /// <param name="transport">For the wire figures; null leaves them out.</param>
        /// <param name="targetDown">Bytes per second down a client should stay under on average.</param>
        public BandwidthLog(MatchServer server, LiteNetTransport? transport = null, double targetDown = TargetDownBytesPerSecond)
        {
            _server = server;
            _transport = transport;
            _target = targetDown;
            int seats = 2 * server.TeamSize;
            _lastDown = new long[seats];
            _lastUp = new long[seats];
        }

        /// <summary>A line for each seat a client held since the last report (none if no time passed).</summary>
        public List<string> Report()
        {
            var lines = new List<string>();
            long ticks = _server.World.Tick - _lastTick;
            _lastTick = _server.World.Tick;
            double seconds = ticks / (double)SimInfo.TicksPerSecond;
            int seat = 0;
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
                for (int pick = 0; pick < _server.TeamSize; pick++, seat++)
                {
                    BandwidthStats b = _server.SeatBandwidth(team, pick);
                    long down = b.BytesDown - _lastDown[seat], up = b.BytesUp - _lastUp[seat];
                    _lastDown[seat] = b.BytesDown;
                    _lastUp[seat] = b.BytesUp;
                    string wire = WireSoFar(team, pick);
                    if (down == 0 && up == 0) continue; // none held it, or no second closed (also when no time passed)
                    lines.Add(F("  {0} pick {1}: down {2:F1} kB/s (match {3:F1}, p95 {4:F1}, worst {5:F1}), up {6:F2} kB/s{7}",
                        team, pick, down / seconds / 1000, b.MeanDown / 1000, b.P95Down / 1000.0, b.WorstDown / 1000.0, up / seconds / 1000, wire));
                }
            return lines;
        }

        /// <summary>One line per seat a client ever held, and one for them all against the target.</summary>
        public List<string> Final()
        {
            var lines = new List<string>();
            int clients = 0, overTarget = 0;
            long seconds = 0, down = 0, up = 0;
            int p95 = 0, worst = 0;
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
                for (int pick = 0; pick < _server.TeamSize; pick++)
                {
                    BandwidthStats b = _server.SeatBandwidth(team, pick);
                    if (b.Seconds == 0) continue;
                    clients++;
                    seconds += b.Seconds;
                    down += b.BytesDown;
                    up += b.BytesUp;
                    p95 = System.Math.Max(p95, b.P95Down);
                    worst = System.Math.Max(worst, b.WorstDown);
                    if (b.MeanDown > _target) overTarget++;
                    lines.Add(F("  {0} pick {1}: {2} s held; down mean {3:F1} kB/s, p95 {4:F1}, worst {5:F1}; up mean {6:F2}, p95 {7:F2}, worst {8:F2}{9}",
                        team, pick, b.Seconds, b.MeanDown / 1000, b.P95Down / 1000.0, b.WorstDown / 1000.0, b.MeanUp / 1000, b.P95Up / 1000.0, b.WorstUp / 1000.0,
                        WireSoFar(team, pick)));
                }
            lines.Insert(0, clients == 0
                ? "bandwidth: no client held a seat"
                : F("bandwidth: {0} clients; down mean {1:F1} kB/s per client, p95 at most {2:F1}, worst second {3:F1}; up mean {4:F2}; " +
                    "{5} of {0} over the {6:F0} kB/s target on average (payload bytes; the wire adds headers)",
                    clients, down / (double)seconds / 1000, p95 / 1000.0, worst / 1000.0, up / (double)seconds / 1000, overTarget, _target / 1000));
            return lines;
        }

        /// <summary>The connection holding the seat now, over its whole life: rates with IP headers, and what it resent.</summary>
        private string WireSoFar(TeamId team, int pick)
        {
            int peer = _server.PeerAt(team, pick);
            long since = _server.JoinedAt(team, pick);
            if (_transport == null || peer < 0 || !_transport.TryGetWire(peer, out WireStats w)) return "";
            double seconds = (_server.World.Tick - since) / (double)SimInfo.TicksPerSecond;
            if (seconds <= 0) return "";
            var (sent, received) = w.WithIpHeaders;
            return F("; its connection on the wire {0:F1} down, {1:F2} up kB/s, {2} resent", sent / seconds / 1000, received / seconds / 1000, w.PacketsLost);
        }

        private static string F(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);
    }
}
