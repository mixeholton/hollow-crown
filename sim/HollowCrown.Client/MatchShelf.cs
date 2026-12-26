using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>A match on the shelf: what can be said of it without playing it.</summary>
    public sealed class ShelvedMatch
    {
        internal ShelvedMatch(string file, DateTime when, TeamId team, int pick, Replay head) =>
            (File, When, Team, Pick, Head) = (file, when, team, pick, head);

        public string File { get; }
        /// <summary>When it ended, by the clock of this computer.</summary>
        public DateTime When { get; }
        /// <summary>The player's own seat.</summary>
        public TeamId Team { get; }
        public int Pick { get; }
        /// <summary>The replay without its commands: line-ups, length and result.</summary>
        public Replay Head { get; }
        /// <summary>The content id of whom the player played.</summary>
        public string Claimant => (Team == TeamId.Team1 ? Head.Team1 : Head.Team2)[Pick];
        public bool Won => Head.Result == (Team == TeamId.Team1 ? MatchResult.Team1Won : MatchResult.Team2Won);
        public bool IsDraw => Head.Result == MatchResult.Draw;
        public int Seconds => (int)(Head.EndTick / SimInfo.TicksPerSecond);
    }

    /// <summary>
    /// The matches this player has played, as files in a folder: each is kept as the server sends it at the end
    /// (<see cref="ClientSession.Recording"/>), named after when that was and the player's seat. None is ever deleted: a
    /// hundred take some 9 MB. What cannot be written or read is not there, and costs the game nothing.
    /// </summary>
    public sealed class MatchShelf
    {
        public const string Ending = ".hcr";
        /// <summary>What its folder is called in the game's own.</summary>
        public const string Name = "matches";
        private const string Stamp = "yyyy-MM-dd_HHmmss";

        private readonly string _folder;
        private ClientSession? _kept;

        /// <summary>The last match could not be written down: the disk is full, or the folder not the game's to write in.</summary>
        public bool Failed { get; private set; }

        public MatchShelf(string folder) => _folder = folder ?? throw new ArgumentNullException(nameof(folder));

        /// <summary>Call each frame: writes the session's recording down once it is there, and says the file then; else null.</summary>
        public string? Keep(ClientSession session, DateTime when)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (session.Recording == null || session == _kept) return null;
            _kept = session;
            Failed = false;
            string file = Path.Combine(_folder, FormattableString.Invariant($"{when.ToString(Stamp, CultureInfo.InvariantCulture)}_{(int)session.Team}-{session.Pick + 1}{Ending}"));
            try
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllBytes(file, session.Recording);
                return file;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Failed = true;
                return null;
            }
        }

        /// <summary>The newest <paramref name="most"/> matches, the newest first.</summary>
        public List<ShelvedMatch> Look(int most)
        {
            var all = new List<ShelvedMatch>();
            try
            {
                if (!Directory.Exists(_folder)) return all;
                string[] files = Directory.GetFiles(_folder, "*" + Ending);
                Array.Sort(files, StringComparer.Ordinal); // by their names: by when they were played
                for (int i = files.Length - 1; i >= 0 && all.Count < most; i--)
                    if (Read(files[i]) is ShelvedMatch match) all.Add(match);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // As many as there are.
            }
            return all;
        }

        private static ShelvedMatch? Read(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.Length != Stamp.Length + 4 || name[Stamp.Length] != '_' || name[Stamp.Length + 2] != '-') return null;
            if (!DateTime.TryParseExact(name.Substring(0, Stamp.Length), Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime when)) return null;
            int team = name[Stamp.Length + 1] - '0', pick = name[Stamp.Length + 3] - '1';
            if (team != 1 && team != 2) return null;
            try
            {
                using FileStream stream = File.OpenRead(file);
                Replay head = Replay.ReadHead(stream);
                return pick < 0 || pick >= head.Team1.Length || head.Team2.Length != head.Team1.Length ? null : new ShelvedMatch(file, when, (TeamId)team, pick, head);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>The whole of it, to play; throws <see cref="InvalidDataException"/> when the file is not what it was.</summary>
        public static Replay Open(string file)
        {
            try
            {
                using FileStream stream = File.OpenRead(file);
                return Replay.Read(stream);
            }
            catch (InvalidDataException e)
            {
                throw new InvalidDataException("It is damaged, or from another version of the game", e);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new InvalidDataException("It cannot be read", e);
            }
        }
    }
}
