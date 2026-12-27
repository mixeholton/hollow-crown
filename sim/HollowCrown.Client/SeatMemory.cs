using System;
using System.Globalization;
using System.IO;
using HollowCrown.Net;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Remembers a seat's token in a small file while the match lasts, so a player whose game closed or crashed gets
    /// the seat back by starting it again. One file for each port, team and pick, with the host and the token in it:
    /// two clients on one computer keep theirs apart. With a server of private matches one file for them all, with the
    /// match's number too: it is what the player last had a seat in. A file that cannot be read or written costs only
    /// the memory, never the game.
    /// </summary>
    public sealed class SeatMemory
    {
        private readonly string _folder, _host;
        private readonly bool _lobby;
        /// <summary>The session has had the seat remembered here, or has one: what it forgets is forgotten here too.</summary>
        private bool _follows;

        public SeatMemory(string folder, string host, int port, TeamId team, int pick)
            : this(folder, host, string.Format(CultureInfo.InvariantCulture, "seat-{0}-{1}-{2}.txt", port, team, pick), false) { }

        private SeatMemory(string folder, string host, string file, bool lobby)
        {
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _lobby = lobby;
            _follows = !lobby; // the file is this seat's alone
            File = Path.Combine(folder, file);
            Read();
        }

        /// <summary>The seat in the private match last played on this server.</summary>
        public static SeatMemory OfLobby(string folder, string host, int port) =>
            new SeatMemory(folder, host, string.Format(CultureInfo.InvariantCulture, "match-{0}.txt", port), true);

        public string File { get; }

        /// <summary>The token to join with: the one remembered, or 0 for none.</summary>
        public ulong Token { get; private set; }

        /// <summary>The private match it is a seat in; 0 for none, and with a server of one match.</summary>
        public uint Room { get; private set; }

        /// <summary>
        /// Call each frame: writes the token down when the session has a new one, and forgets it when the session has
        /// (it was another match's) or the match is over or gone. A session that tries for another match leaves it be
        /// until it is in. Touches the file only then, and allocates only then.
        /// </summary>
        public void Keep(ClientSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            _follows |= session.HasJoined || session.Token == Token;
            bool gone = session.IsOver || session.State == ClientState.Refused && (session.Refusal == RefusalReason.NoSuchRoom || session.Refusal == RefusalReason.MatchOver || session.Refusal == RefusalReason.Closing);
            ulong token = gone ? 0 : session.Token;
            if (token == Token || !_follows) return;
            Token = token;
            Room = token == 0 ? 0 : session.Room;
            try
            {
                if (token == 0)
                {
                    System.IO.File.Delete(File);
                    return;
                }
                Directory.CreateDirectory(_folder);
                System.IO.File.WriteAllText(File, _host + "\n" + token.ToString("x16", CultureInfo.InvariantCulture) + (_lobby ? "\n" + RoomCode.ToText(Room) : ""));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Not remembered, then.
            }
        }

        private void Read()
        {
            try
            {
                if (!System.IO.File.Exists(File)) return;
                string[] lines = System.IO.File.ReadAllText(File).Split('\n');
                uint room = 0;
                if (lines.Length != (_lobby ? 3 : 2) || lines[0] != _host || _lobby && !RoomCode.TryParse(lines[2], out room)) return;
                if (ulong.TryParse(lines[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong token) && token != 0) (Token, Room) = (token, room);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // As if there were none.
            }
        }
    }
}
