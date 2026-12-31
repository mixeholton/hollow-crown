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
        /// <summary>Null for a film: nobody is at the other end.</summary>
        private readonly LiteNetClientTransport? _transport;
        private readonly SeatMemory? _memory;
        private readonly MatchShelf? _shelf;
        private readonly bool _home;
        private readonly GameContent _content;
        private int _reconnects;

        /// <param name="seats">
        /// The folder where the seat's token is kept while the match lasts, so that the game started again gets the seat
        /// back (<see cref="SeatMemory"/>); null to remember nothing.
        /// </param>
        /// <param name="wish">Which private match, on a server of those (<see cref="HomePage"/>): the seat is then only asked for, and whether there is one to come back to is said here.</param>
        /// <param name="shelf">The folder the match is kept in once it is over (<see cref="MatchShelf"/>); null to keep nothing.</param>
        /// <param name="name">What the player is called, for the others.</param>
        public ClientConnection(GameContent content, string host, int port, TeamId team, int pick, string? seats = null, MatchWish? wish = null, string? shelf = null, string name = "")
            : this(content, Seat(content, host, port, team, pick, seats, wish, out LiteNetClientTransport transport, out SeatMemory? memory), watches: false)
        {
            (_transport, _memory, _home) = (transport, memory, wish != null);
            Session.Name = name;
            if (wish is { Lessons: true }) Link.Lessons = new Lessons(content);
            if (shelf != null) _shelf = new MatchShelf(shelf);
            transport.Connect(Session, host, port);
        }

        /// <summary>What a film shows now, to draw as a match is; after a jump the film has another session, and that needs another one of these.</summary>
        public ClientConnection(GameContent content, Film film) : this(content, (film ?? throw new ArgumentNullException(nameof(film))).Session, watches: true) => _home = true;

        private static ClientSession Seat(GameContent content, string host, int port, TeamId team, int pick, string? seats, MatchWish? wish, out LiteNetClientTransport transport, out SeatMemory? memory)
        {
            transport = new LiteNetClientTransport();
            memory = seats == null ? null : wish != null ? SeatMemory.OfLobby(seats, host, port) : new SeatMemory(seats, host, port, team, pick);
            var session = new ClientSession(new WireContent(content), transport, team, pick, wish != null ? wish.Value.Token : memory?.Token ?? 0);
            if (wish is MatchWish asked) (session.Room, session.Bots, session.Practice) = (asked.Room, asked.Bots, asked.Practice);
            return session;
        }

        private ClientConnection(GameContent content, ClientSession session, bool watches)
        {
            WireContent wire = session.Wire;
            (_content, Session) = (content, session);
            Link = new ClientLink(content, Session, watches: watches);
            Scene = new UnitScene(new UnitLooks(content, wire));
            Looks = new EffectLooks(content, wire);
            Stops = new StopScene(Looks);
            Field = new FieldScene(Looks);
            Casts = new CastScene(Looks);
            Journeys = new JourneyScene(content);
            Arcs = new ArcScene(content, wire);
            Towers = new TowerScene(content, Link.View, Scene.Looks);
            Kits = new ClaimantKits(content, wire);
        }

        public ClientSession Session { get; }
        public ClientLink Link { get; }
        /// <summary>The units to draw, as of the last <see cref="Frame"/>.</summary>
        public UnitScene Scene { get; }
        /// <summary>The missiles and the circles on the ground to draw, as of the last <see cref="Frame"/>.</summary>
        public FieldScene Field { get; }
        /// <summary>Where casts land, as of the last <see cref="Frame"/>.</summary>
        public CastScene Casts { get; }
        /// <summary>Who is about to be elsewhere, as of the last <see cref="Frame"/>.</summary>
        public JourneyScene Journeys { get; }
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
        /// <summary>The file the match is in once it is over; null before, and when it could not be kept.</summary>
        public string? Kept { get; private set; }
        /// <summary>It could not be: the disk is full, or the folder not the game's to write in.</summary>
        public bool Unkept => _shelf is { Failed: true };
        /// <summary>Every Claimant's kit by wire archetype, for the player's controls.</summary>
        public ClaimantKits Kits { get; }

        /// <summary>
        /// Takes in what arrived, connects again if the connection has ended, runs <see cref="ClientLink.Frame"/> and updates <see cref="Scene"/>, the player's own
        /// Claimant where it is predicted (<see cref="ClientLink.Own"/>): true when there is something to draw.
        /// </summary>
        public bool Frame(double now)
        {
            _transport?.Poll();
            _memory?.Keep(Session);
            if (_shelf?.Keep(Session, DateTime.Now) is string kept) UnityEngine.Debug.Log($"Hollow Crown: the match is kept in {Kept = kept}");
            _transport?.Keep(now);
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
            Journeys.Update(Link.Interpolator, newest, Session.Claimant);
            Marks.Update(newest, Link.Interpolator.RenderTick);
            Arcs.Update(Scene, Casts, Marks);
            Hits.Update(Link.Interpolator, Scene, newest, Session.Claimant);
            Stops.Update(Link.Interpolator, Scene, newest, Hits);
            Towers.Update(Scene, Session.Claimant, Link.Hud.AimedAtBy);
            Notice = _transport == null && !Session.IsOver ? default : ClientNotice.Of(Link, now, _home); // nobody can be waited for in a film
            return drawn;
        }

        public void Dispose()
        {
            _transport?.Disconnect();
            _transport?.Dispose();
        }
    }
}
