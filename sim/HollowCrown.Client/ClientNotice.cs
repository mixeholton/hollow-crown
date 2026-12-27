using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// What the client tells its player over the game: how it stands with the server while there is nothing to play,
    /// what can be done about it, and how the match ended, until the page about it comes (<see cref="ReportHud"/>).
    /// Nothing while the match runs. The texts are constants: the same notice is the same strings, and asking each
    /// frame allocates nothing.
    /// </summary>
    public readonly struct ClientNotice
    {
        /// <summary>Joined but without a snapshot for this long, the player is told; the transport gives up later.</summary>
        public const double SilentSeconds = 1.5;
        /// <summary>Not back for this long, the player is told what may be wrong.</summary>
        public const double LongSeconds = 12;

        private const string ToStart = "Escape: back to the start", OutOfGame = "Escape: leave the game";
        private const string Newest = "Get the newest game; if you have it, the server is the old one";

        private ClientNotice(string title, string detail, string escape = "")
        {
            Title = title;
            Detail = detail;
            Escape = escape;
        }

        /// <summary>The game itself did not get as far as asking a server.</summary>
        public static ClientNotice Broken { get; } = new ClientNotice("The match could not be started",
            "Start the game again. If it stays so, its files are damaged: get it anew", OutOfGame);

        public string Title { get; }
        public string Detail { get; }
        /// <summary>Where Escape leads; empty when it does what it does in a match.</summary>
        public string Escape { get; }
        public bool IsNone => Title == null;
        public bool MayLeave => !string.IsNullOrEmpty(Escape);

        /// <summary>The notice at local time <paramref name="now"/>, the time <see cref="ClientLink.Frame"/> is given.</summary>
        /// <param name="home">There is a page to go back to (<see cref="HomePage"/>); else the way out is out of the game.</param>
        public static ClientNotice Of(ClientLink link, double now, bool home = false)
        {
            if (link == null) throw new ArgumentNullException(nameof(link));
            ClientSession session = link.Session;
            string escape = home ? ToStart : OutOfGame;
            // The end stands whatever the connection does: the server closes soon after.
            if (session.IsOver) return link.Report.Shown ? default : Ending(session.Result, session.Team, escape);
            switch (session.State)
            {
                case ClientState.Joined:
                    if (session.Latest == null) return new ClientNotice("Waiting for the other players", "The match begins when everyone is in");
                    return link.SilentFor(now) > SilentSeconds ? new ClientNotice("The server is silent", "Waiting for it to answer") : default;
                case ClientState.Choosing:
                    return default; // there is a page for that
                case ClientState.Refused:
                    return new ClientNotice("The server turned you away", Reason(session), escape);
                default:
                    if (session.HasJoined)
                        return new ClientNotice("Connection lost", link.SilentFor(now) > LongSeconds ? "Still trying. Check your network: your seat is kept while the match goes on" : "Coming back to your seat", escape);
                    return session.HasChosen ? new ClientNotice("Connection lost", session.Unanswered ? Trying(session.Trouble) : "Coming back to the others", escape)
                        : new ClientNotice("Connecting", session.Unanswered ? Trying(session.Trouble) : "", escape);
            }
        }

        internal static ClientNotice Ending(MatchResult result, TeamId team, string escape)
        {
            if (result == MatchResult.Draw) return new ClientNotice("Draw", "Both Thrones fell at once", escape);
            return (result == MatchResult.Team1Won) == (team == TeamId.Team1) ? new ClientNotice("Victory", "The enemy's Throne has fallen", escape)
                : new ClientNotice("Defeat", "Your Throne has fallen", escape);
        }

        private static string Trying(ConnectTrouble trouble) => trouble switch
        {
            ConnectTrouble.NoAddress => "The server cannot be found, still trying. Check your network",
            ConnectTrouble.NoSocket => "This computer does not let the game use the network. A firewall may be in the way",
            _ => "No answer from the server yet, still trying. Check your network; it may also not be running",
        };

        /// <summary>It asked for a match it had a place in.</summary>
        private static bool Was(ClientSession session) => session.Token != 0 || session.HasChosen;

        private static string Reason(ClientSession session) => session.Refusal switch
        {
            RefusalReason.Version => "Your game and the server are different versions. " + Newest,
            RefusalReason.Content => "Your game's files are not the server's. " + Newest,
            RefusalReason.NoSuchSeat => "This match has no such seat. Join with another",
            RefusalReason.SeatTaken => "Someone else has this seat. Join with another",
            RefusalReason.MatchOver => Was(session) ? "The match you were in is over" : "The match is over. Join another",
            RefusalReason.Replaced => "You joined again from another window or computer. Play on there",
            RefusalReason.NoSuchRoom => Was(session) ? "The match you were in is over" : "No match has this code. It is mistyped, or the match is over: ask your friend for it again",
            RefusalReason.RoomFull => "Every seat in this match is taken. Open one of your own, or join another",
            RefusalReason.ServerFull => "The server is full. Try again in a few minutes",
            RefusalReason.TooMany => "Too much came from your network at once. Wait a minute and try again",
            RefusalReason.Closing => Was(session) ? "The server is stopping, and your match with it. Try again in a few minutes" : "The server is about to stop. Try again in a few minutes",
            _ => "The server did not understand your game. Try again; if it stays so, get the newest game",
        };
    }
}
