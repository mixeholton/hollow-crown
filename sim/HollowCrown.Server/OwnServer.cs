using System;
using System.Threading;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Server
{
    /// <summary>
    /// The match server inside the game, for whoever plays without friends: matches against bots, practice and the
    /// tutorial, with nothing else installed and no network. It is the same server on a thread of its own, joined as any
    /// other is, but only from this computer. It begins to listen at once and to answer when it has read the content.
    /// </summary>
    public sealed class OwnServer : IDisposable
    {
        public const string Host = "127.0.0.1";

        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private readonly LiteNetTransport _transport = new LiteNetTransport(12);
        private readonly Func<GameContent> _content;
        private readonly Action<string>? _log;
        private readonly Action<Exception>? _failed;
        private readonly Thread _thread;
        private volatile LobbyHost? _host;

        /// <param name="content">Reads it anew, for this server alone: called on its thread, as the others are.</param>
        /// <param name="failed">Told what broke a match off, or the whole server.</param>
        public OwnServer(Func<GameContent> content, Action<string>? log = null, Action<Exception>? failed = null)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            (_log, _failed) = (log, failed);
            _transport.Start(new Nobody(), 0, onlyHere: true);
            Port = _transport.Port;
            _thread = new Thread(Run) { IsBackground = true, Name = "Hollow Crown server" };
            _thread.Start();
        }

        /// <summary>One that was free.</summary>
        public int Port { get; }
        /// <summary>How long its ticks took; null until it has begun.</summary>
        public TickTimes? Times => _host?.Times;
        public long DroppedTicks => _host?.DroppedTicks ?? 0;
        /// <summary>When it stood still; null until it has begun.</summary>
        public StallWatch? Stalls => _host?.Stalls;
        public bool IsRunning => _thread.IsAlive;

        private void Run()
        {
            try
            {
                var lobby = new Lobby(_content(), _transport, new LobbyOptions { MaxRooms = 10, Log = _log, Failed = (_, error) => _failed?.Invoke(error) });
                _transport.Serve(lobby); // whoever has knocked meanwhile is let in now
                var host = _host = new LobbyHost(lobby, _transport, _log);
                host.Run(_cancel.Token);
            }
            catch (Exception e) // the game goes on without it, and says that there is no answer
            {
                _failed?.Invoke(e);
            }
            finally
            {
                _transport.Dispose();
            }
        }

        /// <summary>Ends it, and whatever was played on it; waits a moment for that.</summary>
        public void Dispose()
        {
            _cancel.Cancel();
            _thread.Join(2000);
        }

        /// <summary>Before the lobby is there nothing is polled, so nothing is heard.</summary>
        private sealed class Nobody : IServerEvents
        {
            public void OnConnected(int peer) { }
            public void OnDisconnected(int peer) { }
            public void OnReceived(int peer, byte[] data, int count) { }
        }
    }
}
