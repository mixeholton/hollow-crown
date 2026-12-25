using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Client
{
    /// <summary>One match as the list has it.</summary>
    public readonly struct MatchRow
    {
        internal MatchRow(ShelvedMatch match, string result, string who, string length, string when, bool plays) =>
            (Match, Result, Who, Length, When, Plays) = (match, result, who, length, when, plays);

        public ShelvedMatch Match { get; }
        public string Result { get; }
        /// <summary>Whom the player played.</summary>
        public string Who { get; }
        public string Length { get; }
        public string When { get; }
        /// <summary>It was played with the game as it is now, so it can be looked at.</summary>
        public bool Plays { get; }
    }

    /// <summary>The list of the matches one has played (<see cref="MatchShelf"/>), before it is drawn: the newest first, some at a time.</summary>
    public sealed class MatchesPage
    {
        public const int Rows = 8;
        /// <summary>No more than these are looked through.</summary>
        public const int Most = 200;

        private readonly MatchShelf _shelf;
        private readonly GameContent _content;
        private readonly List<MatchRow> _all = new List<MatchRow>();

        public MatchesPage(MatchShelf shelf, GameContent content)
        {
            _shelf = shelf ?? throw new ArgumentNullException(nameof(shelf));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            Refresh();
        }

        public int Count => _all.Count;
        /// <summary>The first one shown.</summary>
        public int First { get; private set; }
        public int Shown => Math.Min(Rows, Count - First);
        public MatchRow this[int row] => _all[First + row];
        public bool MayOlder => First + Rows < Count;
        public bool MayNewer => First > 0;
        /// <summary>How many there are and how they went.</summary>
        public string Summary { get; private set; } = "";
        /// <summary>Why one could not be opened, or nothing.</summary>
        public string Message { get; private set; } = "";
        /// <summary>Counts what changed, for whoever draws it.</summary>
        public int Version { get; private set; }

        /// <summary>Looks what there is now.</summary>
        public void Refresh()
        {
            _all.Clear();
            int won = 0, lost = 0;
            foreach (ShelvedMatch match in _shelf.Look(Most))
            {
                if (match.Won) won++;
                else if (!match.IsDraw) lost++;
                _all.Add(new MatchRow(match, match.Won ? "Victory" : match.IsDraw ? "Draw" : "Defeat", NameOf(_content, match.Claimant), HudText.Clock(match.Seconds),
                    match.When.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture), match.Head.ContentFingerprint == _content.Fingerprint));
            }
            First = 0;
            Message = "";
            Summary = Count == 0 ? "None yet: every match you play to its end is kept here"
                : FormattableString.Invariant($"{Count} {(Count == 1 ? "match" : "matches")}, {won} won, {lost} lost");
            Version++;
        }

        public void Older() => Turn(MayOlder, Rows);

        public void Newer() => Turn(MayNewer, -Rows);

        private void Turn(bool may, int by)
        {
            if (!may) return;
            First += by;
            Version++;
        }

        /// <summary>The match in this row to look at, from the player's own seat, its tape running; null when it cannot be, and then <see cref="Message"/> says why.</summary>
        public Film? Open(int row)
        {
            if (row < 0 || row >= Shown) return null;
            ShelvedMatch match = this[row].Match;
            return Open(match.File, match.Team, match.Pick);
        }

        /// <summary>The same for a file from anywhere.</summary>
        public Film? Open(string file, Sim.Units.TeamId team, int pick)
        {
            try
            {
                var tape = new Tape(_content, MatchShelf.Open(file));
                tape.Start();
                Message = "";
                Version++;
                return new Film(tape, team, pick);
            }
            catch (InvalidDataException e)
            {
                Message = "This match cannot be shown. " + e.Message;
                Version++;
                return null;
            }
        }

        /// <summary>A Claimant's name; one that is no longer in the game by its id.</summary>
        internal static string NameOf(GameContent content, string id)
        {
            for (int i = 0; i < content.Claimants.Count; i++)
                if (content.Claimants[i].Id == id) return HudText.ShortName(content.Claimants[i].Name);
            return id;
        }
    }
}
