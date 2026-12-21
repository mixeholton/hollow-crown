using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.View
{
    /// <summary>
    /// The Unity client's way to a match server over UDP: a <see cref="ClientSession"/> on a
    /// <see cref="LiteNetClientTransport"/> and the <see cref="ClientLink"/> that turns it into something to draw.
    /// Plain C#, so EditMode tests drive it without play mode; <see cref="ClientRunner"/> drives it from a scene.
    /// </summary>
    public sealed class ClientConnection : IDisposable
    {
        private readonly LiteNetClientTransport _transport = new LiteNetClientTransport();

        public ClientConnection(GameContent content, string host, int port, TeamId team, int pick)
        {
            Session = new ClientSession(new WireContent(content), _transport, team, pick);
            Link = new ClientLink(content, Session);
            _transport.Connect(Session, host, port);
        }

        public ClientSession Session { get; }
        public ClientLink Link { get; }

        /// <summary>Takes in what arrived, then runs <see cref="ClientLink.Frame"/>: true when there is something to draw.</summary>
        public bool Frame(double now)
        {
            _transport.Poll();
            return Link.Frame(now);
        }

        public void Dispose()
        {
            _transport.Disconnect();
            _transport.Dispose();
        }
    }
}
