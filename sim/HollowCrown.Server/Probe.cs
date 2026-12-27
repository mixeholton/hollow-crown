using System.Diagnostics;
using System.Threading;
using LiteNetLib;

namespace HollowCrown.Server
{
    /// <summary>
    /// Asks a server whether it lives, for whoever watches over it (<c>--probe PORT</c>; deploy/Dockerfile). It knocks with a
    /// key no game has. The no comes from the loop that also plays the matches, so a server that hangs does not say it.
    /// </summary>
    public static class Probe
    {
        public const string Key = "hollow-crown/probe";

        public static bool Answers(string host, int port, double seconds = 3)
        {
            var listener = new EventBasedNetListener();
            bool? answer = null;
            listener.PeerDisconnectedEvent += (_, info) => answer = info.Reason == DisconnectReason.ConnectionRejected;
            var client = new NetManager(listener) { MaxConnectAttempts = 4 }; // half a second each: one lost on the way does no harm
            if (!client.Start()) return false;
            try
            {
                client.Connect(host, port, Key);
                var clock = Stopwatch.StartNew();
                while (answer == null && clock.Elapsed.TotalSeconds < seconds)
                {
                    client.PollEvents();
                    Thread.Sleep(5);
                }
                return answer == true;
            }
            finally
            {
                client.Stop();
            }
        }
    }
}
