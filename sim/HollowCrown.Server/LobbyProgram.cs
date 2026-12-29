#if NET // not in the game, which takes the server in too (OwnServer)
using System;
using System.Linq;
using System.Runtime.InteropServices;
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
            var crowd = new Crowd(o.PerAddress);
            using var transport = new LiteNetTransport(maxConnections: o.Lobby * 2 * o.Size + 10, crowd);
            var failures = new Failures(o.Reports, Console.WriteLine);
            var lobby = new Lobby(content, transport, new LobbyOptions
            {
                MaxRooms = o.Lobby, TeamSize = o.Size, RoomsPerAddress = (o.PerAddress + 2) / 3, Log = Console.WriteLine,
                Failed = (room, error) => failures.Keep(RoomCode.ToText(room.Code), error, room.Match),
            });
            transport.Start(lobby, Program.IsBad(o) ? 0 : o.Port);
            using LinkProxy? proxy = Program.BadLink(o, transport);
            Console.WriteLine($"server: private {o.Size}v{o.Size} matches, {o.Lobby} at once, listening on UDP {proxy?.Port ?? transport.Port}, key {LiteNetTransport.Key}" + Program.Says(proxy, o));
            using var cancel = new CancellationTokenSource();
            Program.CancelWith(cancel, o);
            var host = new LobbyHost(lobby, transport, Console.WriteLine);
            using PosixSignalRegistration term = PosixSignalRegistration.Create(PosixSignal.SIGTERM, signal => signal.Cancel = Stop(host, cancel));
            long every = (long)o.StatsEvery * ServerHost.TicksPerSecond;
            host.Run(cancel.Token, () =>
            {
                if (every > 0 && host.Times.Count % every == 0 && lobby.Rooms.Count > 0) Console.WriteLine(Line(lobby, host, crowd));
            });
            Console.WriteLine(Line(lobby, host, crowd));
            return 0;
        }

        /// <summary>Whoever runs the server asks it to stop: the first time it plays its matches out, the second it stops.</summary>
        private static bool Stop(LobbyHost host, CancellationTokenSource cancel)
        {
            if (host.IsRetiring) cancel.Cancel();
            else host.Retire();
            return true;
        }

        private static string Line(Lobby lobby, LobbyHost host, Crowd crowd) => FormattableString.Invariant(
            $"lobby: {lobby.Rooms.Count} rooms, {lobby.Rooms.Count(r => r.Match != null)} begun, {lobby.Rooms.Sum(r => r.Players)} players; tick p50 {host.Times.Within(0.5):F2} ms, p99 {host.Times.Within(0.99):F2}, worst {host.Times.Worst:F2}; {host.DroppedTicks} ticks dropped, {host.Stalls}, {lobby.Refused} refused, {crowd.TurnedAway} turned away");
    }
}
#endif
