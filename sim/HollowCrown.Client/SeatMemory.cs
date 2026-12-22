using System;
using System.Globalization;
using System.IO;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Remembers a seat's token in a small file while the match lasts, so a player whose game closed or crashed gets
    /// the seat back by starting it again. One file for each port, team and pick, with the host and the token in it:
    /// two clients on one computer keep theirs apart. A file that cannot be read or written costs only the memory,
    /// never the game.
    /// </summary>
    public sealed class SeatMemory
    {
        private readonly string _folder, _host;

        public SeatMemory(string folder, string host, int port, TeamId team, int pick)
        {
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            File = Path.Combine(folder, string.Format(CultureInfo.InvariantCulture, "seat-{0}-{1}-{2}.txt", port, team, pick));
            Token = Read();
        }

        public string File { get; }

        /// <summary>The token to join with: the one remembered, or 0 for none.</summary>
        public ulong Token { get; private set; }

        /// <summary>
        /// Call each frame: writes the token down when the session has a new one, and forgets it when the session has
        /// (it was another match's) or the match is over. Touches the file only then, and allocates only then.
        /// </summary>
        public void Keep(ClientSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            ulong token = session.IsOver ? 0 : session.Token;
            if (token == Token) return;
            Token = token;
            try
            {
                if (token == 0)
                {
                    System.IO.File.Delete(File);
                    return;
                }
                Directory.CreateDirectory(_folder);
                System.IO.File.WriteAllText(File, _host + "\n" + token.ToString("x16", CultureInfo.InvariantCulture));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Not remembered, then.
            }
        }

        private ulong Read()
        {
            try
            {
                if (!System.IO.File.Exists(File)) return 0;
                string[] lines = System.IO.File.ReadAllText(File).Split('\n');
                return lines.Length == 2 && lines[0] == _host
                    && ulong.TryParse(lines[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong token) ? token : 0;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return 0;
            }
        }
    }
}
