using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// What the client tells its player over the game: how it stands with the server while there is nothing to play,
    /// and how the match ended, until the page about it comes (<see cref="ReportHud"/>). Nothing while the match runs. The texts are constants: the same notice is the same
    /// strings, and asking each frame allocates nothing.
    /// </summary>
    public readonly struct ClientNotice
    {
        /// <summary>Joined but without a snapshot for this long, the player is told; the transport gives up later.</summary>
        public const double SilentSeconds = 1.5;

        private ClientNotice(string title, string detail)
        {
            Title = title;
            Detail = detail;
        }

        public string Title { get; }
        public string Detail { get; }
        public bool IsNone => Title == null;

        /// <summary>The notice at local time <paramref name="now"/>, the time <see cref="ClientLink.Frame"/> is given.</summary>
        /// <param name="home">There is a page to go back to (<see cref="HomePage"/>), and Escape does.</param>
        public static ClientNotice Of(ClientLink link, double now, bool home = false)
        {
            if (link == null) throw new ArgumentNullException(nameof(link));
            ClientSession session = link.Session;
            // The end stands whatever the connection does: the server closes soon after.
            if (session.IsOver) return link.Report.Shown ? default : Ending(session.Result, session.Team, home);
            switch (session.State)
            {
                case ClientState.Joined:
                    if (session.Latest == null) return new ClientNotice("Waiting for the other players", "The match begins when everyone is in");
                    return link.SilentFor(now) > SilentSeconds ? new ClientNotice("The server is silent", "Waiting for it to answer") : default;
                case ClientState.Choosing:
                    return default; // there is a page for that
                case ClientState.Refused:
                    return new ClientNotice("The server turned you away", Reason(session.Refusal));
                default:
                    if (session.HasJoined) return new ClientNotice("Connection lost", home ? "Coming back to your seat. Escape: back to the start" : "Coming back to your seat");
                    return new ClientNotice("Connecting", session.Unanswered ? "No answer from the server yet, still trying" : home ? "Escape: back to the start" : "");
            }
        }

        internal static ClientNotice Ending(MatchResult result, TeamId team, bool home)
        {
            const string leave = ". Escape: back to the start";
            if (result == MatchResult.Draw) return new ClientNotice("Draw", home ? "Both Thrones fell at once" + leave : "Both Thrones fell at once");
            bool won = (result == MatchResult.Team1Won) == (team == TeamId.Team1);
            return won ? new ClientNotice("Victory", home ? "The enemy's Throne has fallen" + leave : "The enemy's Throne has fallen")
                : new ClientNotice("Defeat", home ? "Your Throne has fallen" + leave : "Your Throne has fallen");
        }

        private static string Reason(RefusalReason reason) => reason switch
        {
            RefusalReason.Version => "Your game and the server are different versions",
            RefusalReason.Content => "Your game's content is not the server's",
            RefusalReason.NoSuchSeat => "The match has no such seat",
            RefusalReason.SeatTaken => "Someone else has this seat",
            RefusalReason.MatchOver => "The match is over",
            RefusalReason.Replaced => "You joined again from somewhere else",
            RefusalReason.NoSuchRoom => "No match has this code: it is mistyped, or the match is over",
            RefusalReason.RoomFull => "Every seat in this match is taken",
            RefusalReason.ServerFull => "The server has no room for another match, try again later",
            _ => "It did not understand your game",
        };
    }
}
