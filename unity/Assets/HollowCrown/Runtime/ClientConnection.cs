using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.View
{
    /// <summary>
    /// The Unity client's way to a match server over UDP: a <see cref="ClientSession"/> on a
    /// <see cref="LiteNetClientTransport"/>, the <see cref="ClientLink"/> that turns it into something to draw, and the
    /// <see cref="UnitScene"/> drawn from it. Plain C#, so EditMode tests drive it without play mode;
    /// <see cref="ClientRunner"/> drives it from a scene.
    /// </summary>
    public sealed class ClientConnection : IDisposable
    {
        private readonly LiteNetClientTransport _transport = new LiteNetClientTransport();

        private readonly SeatMemory? _memory;
        private readonly bool _home;
        private readonly GameContent _content;
        private int _reconnects;

        /// <param name="seats">
        /// The folder where the seat's token is kept while the match lasts, so that the game started again gets the seat
        /// back (<see cref="SeatMemory"/>); null to remember nothing.
        /// </param>
        /// <param name="wish">Which private match, on a server of those (<see cref="HomePage"/>): the seat is then only asked for, and whether there is one to come back to is said here.</param>
        public ClientConnection(GameContent content, string host, int port, TeamId team, int pick, string? seats = null, MatchWish? wish = null)
        {
            var wire = new WireContent(content);
            (_content, _home) = (content, wish != null);
            if (seats != null) _memory = wish != null ? SeatMemory.OfLobby(seats, host, port) : new SeatMemory(seats, host, port, team, pick);
            Session = new ClientSession(wire, _transport, team, pick, wish != null ? wish.Value.Token : _memory?.Token ?? 0);
            if (wish is MatchWish asked) (Session.Room, Session.Bots) = (asked.Room, asked.Bots);
            Link = new ClientLink(content, Session);
            Scene = new UnitScene(new UnitLooks(content, wire));
            Looks = new EffectLooks(content, wire);
            Stops = new StopScene(Looks);
            Field = new FieldScene(Looks);
            Casts = new CastScene(Looks);
            Arcs = new ArcScene(content, wire);
            Towers = new TowerScene(content, Link.View, Scene.Looks);
            Kits = new ClaimantKits(content, wire);
            _transport.Connect(Session, host, port);
        }

        public ClientSession Session { get; }
        public ClientLink Link { get; }
        /// <summary>The units to draw, as of the last <see cref="Frame"/>.</summary>
        public UnitScene Scene { get; }
        /// <summary>The missiles and the circles on the ground to draw, as of the last <see cref="Frame"/>.</summary>
        public FieldScene Field { get; }
        /// <summary>Where casts land, as of the last <see cref="Frame"/>.</summary>
        public CastScene Casts { get; }
        /// <summary>The lines lightning runs along, as of the last <see cref="Frame"/>.</summary>
        public ArcScene Arcs { get; }
        /// <summary>What has been left on the units, as of the last <see cref="Frame"/>.</summary>
        public MarksScene Marks { get; } = new MarksScene();
        /// <summary>How far the Bulwarks near the player reach and which shoots at it, as of the last <see cref="Frame"/>.</summary>
        public TowerScene Towers { get; private set; }
        /// <summary>What shows that a hit landed, as of the last <see cref="Frame"/>.</summary>
        public HitScene Hits { get; } = new HitScene();
        /// <summary>Who holds their breath as an ultimate hits, as of the last <see cref="Frame"/>.</summary>
        public StopScene Stops { get; }
        public EffectLooks Looks { get; }
        /// <summary>What to tell the player over the game, as of the last <see cref="Frame"/>.</summary>
        public ClientNotice Notice { get; private set; }
        /// <summary>Every Claimant's kit by wire archetype, for the player's controls.</summary>
        public ClaimantKits Kits { get; }

        /// <summary>
        /// Takes in what arrived, connects again if the connection has ended, runs <see cref="ClientLink.Frame"/> and updates <see cref="Scene"/>, the player's own
        /// Claimant where it is predicted (<see cref="ClientLink.Own"/>): true when there is something to draw.
        /// </summary>
        public bool Frame(double now)
        {
            _transport.Poll();
            _memory?.Keep(Session);
            _transport.Keep(now);
            ClientMatchView side = Link.View;
            bool drawn = Link.Frame(now);
            if (Link.View != side) Towers = new TowerScene(_content, Link.View, Scene.Looks); // the seat is on the other side
            Scene.Update(Link.Interpolator, Link.Own);
            if (Session.Stats.Reconnects != _reconnects)
            {
                _reconnects = Session.Stats.Reconnects;
                Hits.Reset(); // hurt while nobody looked
                Stops.Reset();
            }
            Snapshot? newest = Session.Latest;
            Field.Update(Link.Interpolator, Scene, newest);
            Casts.Update(Link.Interpolator, Scene, newest);
            Marks.Update(newest, Link.Interpolator.RenderTick);
            Arcs.Update(Scene, Casts, Marks);
            Hits.Update(Link.Interpolator, Scene, newest, Session.Claimant);
            Stops.Update(Link.Interpolator, Scene, newest, Hits);
            Towers.Update(Scene, Session.Claimant, Link.Hud.AimedAtBy);
            Notice = ClientNotice.Of(Link, now, _home);
            return drawn;
        }

        public void Dispose()
        {
            _transport.Disconnect();
            _transport.Dispose();
        }
    }
}
