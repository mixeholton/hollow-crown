using System;
using System.Text;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>What a player is called: up to 16 of the letters of Europe's west and middle, digits and a few signs; nothing that a label could take for a command.</summary>
    public static class PlayerName
    {
        public const int MaxLength = 16;
        /// <summary>The most bytes one takes on the wire, and a little.</summary>
        public const int MaxBytes = 20;
        /// <summary>Who has not said what to call them.</summary>
        public const string Guest = "Guest";
        private const int LetterBits = 9;
        private const char LastLetter = '\u017F';

        /// <summary>Whether a name may have it.</summary>
        public static bool Allows(char c) => c <= LastLetter && (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.' || c == '\'');

        /// <summary>What is left of it as a name: only what one may have, no two spaces together, none at an end, and not too long.</summary>
        public static string Clean(string? text)
        {
            var name = new StringBuilder();
            foreach (char c in text ?? "")
                if (name.Length < MaxLength && Allows(c) && (c != ' ' || name.Length > 0 && name[name.Length - 1] != ' ')) name.Append(c);
            return name.ToString().TrimEnd();
        }

        internal static void Write(BitWriter w, string name)
        {
            w.WriteRanged(name.Length, 0, MaxLength);
            foreach (char c in name) w.WriteBits(c, LetterBits);
        }

        /// <summary>Null for what is no name: the other end sends only clean ones.</summary>
        internal static string? Read(BitReader r)
        {
            Span<char> letters = stackalloc char[MaxLength];
            int length = r.ReadRanged(0, MaxLength);
            if (r.IsBad) return null;
            for (int i = 0; i < length; i++) letters[i] = (char)r.ReadBits(LetterBits);
            string name = letters.Slice(0, length).ToString();
            return !r.IsBad && Clean(name) == name ? name : null;
        }
    }

    /// <summary>
    /// The server's word on who sits where, by name: "" for a bot, and for whoever has none. All of it, reliably, each time a
    /// person takes a seat or a bot takes it over; the match itself knows nothing of it.
    /// </summary>
    public sealed class SeatNames
    {
        public const int MaxBytes = 2 + 2 * MatchFactory.MaxTeamSize * PlayerName.MaxBytes;

        private readonly string[] _names = new string[2 * MatchFactory.MaxTeamSize];

        public SeatNames(int teamSize = 1) => Reset(teamSize);

        public int TeamSize { get; private set; }

        /// <summary>The name of whoever has this seat; "" for one no team of this size has.</summary>
        public string this[TeamId team, int pick]
        {
            get => pick < 0 || pick >= TeamSize ? "" : _names[Index(team, pick)];
            set => _names[pick >= 0 && pick < TeamSize ? Index(team, pick) : throw new ArgumentOutOfRangeException(nameof(pick))] = PlayerName.Clean(value);
        }

        /// <summary>Anybody has a name.</summary>
        public bool Any
        {
            get
            {
                foreach (string name in _names) if (name.Length > 0) return true;
                return false;
            }
        }

        private int Index(TeamId team, int pick) => (team == TeamId.Team1 ? 0 : TeamSize) + pick;

        public void Reset(int teamSize)
        {
            if (teamSize < 1 || teamSize > MatchFactory.MaxTeamSize) throw new ArgumentOutOfRangeException(nameof(teamSize));
            TeamSize = teamSize;
            Array.Fill(_names, "");
        }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.SeatNames, 8);
            w.WriteRanged(TeamSize, 1, MatchFactory.MaxTeamSize);
            for (int i = 0; i < 2 * TeamSize; i++) PlayerName.Write(w, _names[i]);
            return !w.Overflowed;
        }

        /// <summary>False on anything malformed, and then nothing here has changed; never throws.</summary>
        public bool TryRead(BitReader r)
        {
            if (r.ReadBits(8) != (uint)MessageType.SeatNames) return false;
            int size = r.ReadRanged(1, MatchFactory.MaxTeamSize);
            if (r.IsBad) return false;
            var read = new string[2 * size];
            for (int i = 0; i < read.Length; i++)
            {
                if (!(PlayerName.Read(r) is string name)) return false;
                read[i] = name;
            }
            if (!Handshake.Ends(r)) return false;
            Reset(size);
            read.CopyTo(_names, 0);
            return true;
        }
    }
}
