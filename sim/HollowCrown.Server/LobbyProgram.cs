using System;
using System.Linq;
using System.Threading;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Server
{
    /// <summary>The server's program with <c>--lobby</c>: private matches until it is stopped.</summary>
    internal static class LobbyProgram
    {
        public static int Run(Program.Options o, GameContent content)
        {
            // Each room's seats, and a few connections more: for hellos to be turned away.
            using var transport = new LiteNetTransport(maxConnections: o.Lobby * 2 * o.Size + 10);
            var failures = new Failures(o.Reports, Console.WriteLine);
            var lobby = new Lobby(content, transport, new LobbyOptions
            {
                MaxRooms = o.Lobby, TeamSize = o.Size, Log = Console.WriteLine,
                Failed = (room, error) => failures.Keep(RoomCode.ToText(room.Code), error, room.Match),
            });
            transport.Start(lobby, Program.IsBad(o) ? 0 : o.Port);
            using LinkProxy? proxy = Program.BadLink(o, transport);
            Console.WriteLine($"server: private {o.Size}v{o.Size} matches, {o.Lobby} at once, listening on UDP {proxy?.Port ?? transport.Port}, key {LiteNetTransport.Key}" + Program.Says(proxy, o));
            using var cancel = new CancellationTokenSource();
            Program.CancelWith(cancel, o);
            var host = new LobbyHost(lobby, transport);
            long every = (long)o.StatsEvery * ServerHost.TicksPerSecond;
            host.Run(cancel.Token, () =>
            {
                if (every > 0 && host.Times.Count % every == 0 && lobby.Rooms.Count > 0) Console.WriteLine(Line(lobby, host));
            });
            Console.WriteLine(Line(lobby, host));
            return 0;
        }

        private static string Line(Lobby lobby, LobbyHost host) => FormattableString.Invariant(
            $"lobby: {lobby.Rooms.Count} rooms, {lobby.Rooms.Count(r => r.Match != null)} begun, {lobby.Rooms.Sum(r => r.Players)} players; tick p50 {host.Times.Within(0.5):F2} ms, p99 {host.Times.Within(0.99):F2}, worst {host.Times.Worst:F2}; {host.DroppedTicks} ticks dropped, {lobby.Refused} refused");
    }
}
