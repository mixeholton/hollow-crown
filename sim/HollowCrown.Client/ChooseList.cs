using System;
using System.Collections.Generic;
using System.Text;
using HollowCrown.Sim.Claimants;

namespace HollowCrown.Client
{
    /// <summary>How tall somebody is, in three words for a player who looks for one (<see cref="ClaimantDefinition.Size"/>).</summary>
    public enum ChooseSize : byte { Small, Average, Large }

    /// <summary>What the page is put in order by; all but the name make groups, each under its own head.</summary>
    public enum ChooseSort : byte { Role, Name, Race, Size, Difficulty }

    /// <summary>What a Claimant can be asked for by.</summary>
    public enum ChooseTrait : byte { Role, Difficulty, Size, Race }

    /// <summary>Something to ask for: "Easy". Of one trait any that is on will do; every trait with one on has to be met.</summary>
    public sealed class ChooseFilter
    {
        internal ChooseFilter(ChooseTrait trait, int value, string name) => (Trait, Value, Name) = (trait, value, name);

        public ChooseTrait Trait { get; }
        internal int Value { get; }
        public string Name { get; }
        public bool On { get; internal set; }
    }

    /// <summary>Those who stand together, by their places in <see cref="ChooseList"/>.</summary>
    public readonly struct ChooseGroup
    {
        internal ChooseGroup(string head, string words, int start, int count) => (Head, Words, Start, Count) = (head, words, start, count);

        /// <summary>"Support", and what one who plays it does; both empty when the page is sorted by name.</summary>
        public string Head { get; }
        public string Words { get; }
        public int Start { get; }
        public int Count { get; }
    }

    /// <summary>
    /// Whom the page to choose on shows, and in what order: sorted, narrowed by what is asked for, and searched by typing.
    /// It says places; who somebody is, is <see cref="ChoosePage"/>'s number for them, which never changes.
    /// </summary>
    public sealed class ChooseList
    {
        public const int Sorts = (int)ChooseSort.Difficulty + 1;
        /// <summary>Longer than any name.</summary>
        public const int LongestSearch = 24;

        private readonly ChooseEntry[] _entries;
        private readonly List<ChooseFilter> _filters = new List<ChooseFilter>();
        private readonly List<int> _shown = new List<int>();
        private readonly List<ChooseGroup> _groups = new List<ChooseGroup>();
        private readonly Comparison<int> _order;

        internal ChooseList(ChooseEntry[] entries)
        {
            _entries = entries;
            _order = Compare;
            foreach (ClaimantRole role in Enum.GetValues(typeof(ClaimantRole))) Offer(ChooseTrait.Role, (int)role, HudText.Role(role));
            foreach (ClaimantDifficulty difficulty in Enum.GetValues(typeof(ClaimantDifficulty))) Offer(ChooseTrait.Difficulty, (int)difficulty, difficulty.ToString());
            foreach (ChooseSize size in Enum.GetValues(typeof(ChooseSize))) Offer(ChooseTrait.Size, (int)size, size.ToString());
            foreach (ClaimantRace race in Enum.GetValues(typeof(ClaimantRace))) Offer(ChooseTrait.Race, (int)race, race.ToString());
            Refresh();
        }

        /// <summary>How many are shown, and who stands at a place among them.</summary>
        public int Count => _shown.Count;
        public int this[int place] => _shown[place];
        public IReadOnlyList<ChooseGroup> Groups => _groups;
        public IReadOnlyList<ChooseFilter> Filters => _filters;
        public ChooseSort Sort { get; private set; }
        /// <summary>What was typed.</summary>
        public string Search { get; private set; } = "";
        /// <summary>Something is asked for: some may be missing.</summary>
        public bool IsNarrowed { get; private set; }
        /// <summary>"12 of 50", or that nobody is like that.</summary>
        public string Says { get; private set; } = "";
        /// <summary>Counts what changed, for whoever draws it.</summary>
        public int Version { get; private set; }

        public bool Has(int entry) => _shown.Contains(entry);

        public void Order(ChooseSort sort)
        {
            if (sort == Sort) return;
            Sort = sort;
            Refresh();
        }

        /// <summary>Asks for this, or no longer.</summary>
        public void Toggle(int filter)
        {
            _filters[filter].On = !_filters[filter].On;
            Refresh();
        }

        /// <summary>One more letter to search by; whatever else a keyboard sends is let go.</summary>
        public void Type(char letter)
        {
            bool gap = letter == ' ' && Search.Length > 0 && Search[Search.Length - 1] != ' ';
            if (Search.Length >= LongestSearch || !gap && !char.IsLetter(letter)) return;
            Search += char.ToLowerInvariant(letter);
            Refresh();
        }

        public void Erase()
        {
            if (Search.Length == 0) return;
            Search = Search.Substring(0, Search.Length - 1);
            Refresh();
        }

        /// <summary>Everybody again; the order stays.</summary>
        public void Clear()
        {
            if (!IsNarrowed) return;
            Search = "";
            foreach (ChooseFilter filter in _filters) filter.On = false;
            Refresh();
        }

        /// <summary>Only what somebody is can be asked for.</summary>
        private void Offer(ChooseTrait trait, int value, string name)
        {
            if (Array.Exists(_entries, e => Is(e, trait, value))) _filters.Add(new ChooseFilter(trait, value, name));
        }

        private static bool Is(ChooseEntry e, ChooseTrait trait, int value) => trait switch
        {
            ChooseTrait.Role => (int)e.Definition.Role == value,
            ChooseTrait.Difficulty => (int)e.Definition.Difficulty == value,
            ChooseTrait.Size => (int)e.Size == value,
            _ => Array.IndexOf(e.Definition.Races, (ClaimantRace)value) >= 0,
        };

        private void Refresh()
        {
            string[] words = Search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            IsNarrowed = Search.Length > 0 || _filters.Exists(f => f.On);
            _shown.Clear();
            for (int i = 0; i < _entries.Length; i++) if (Asked(_entries[i]) && Searched(_entries[i], words)) _shown.Add(i);
            _shown.Sort(_order);
            _groups.Clear();
            for (int start = 0, end; start < _shown.Count; start = end)
            {
                int key = Key(_entries[_shown[start]]);
                for (end = start + 1; end < _shown.Count && Key(_entries[_shown[end]]) == key; end++) { }
                (string head, string about) = Head(key);
                _groups.Add(new ChooseGroup(head, about, start, end - start));
            }
            Says = _shown.Count == 0 ? "Nobody is like that" : _shown.Count == _entries.Length ? _entries.Length + " Claimants" : $"{_shown.Count} of {_entries.Length}";
            Version++;
        }

        private bool Asked(ChooseEntry e)
        {
            for (int i = 0; i < _filters.Count;)
            {
                ChooseTrait trait = _filters[i].Trait;
                bool asked = false, met = false;
                for (; i < _filters.Count && _filters[i].Trait == trait; i++)
                {
                    if (!_filters[i].On) continue;
                    asked = true;
                    met |= Is(e, trait, _filters[i].Value);
                }
                if (asked && !met) return false;
            }
            return true;
        }

        /// <summary>Every word typed begins a word that is said of them.</summary>
        private static bool Searched(ChooseEntry e, string[] words)
        {
            foreach (string word in words) if (e.Words.IndexOf(" " + word, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        private int Compare(int a, int b)
        {
            ChooseEntry x = _entries[a], y = _entries[b];
            int by = Key(x).CompareTo(Key(y));
            if (by == 0 && Sort == ChooseSort.Size) by = x.Definition.Size.CompareTo(y.Definition.Size);
            if (by == 0) by = string.CompareOrdinal(x.Name, y.Name);
            return by != 0 ? by : a.CompareTo(b);
        }

        /// <summary>Which group they stand in.</summary>
        private int Key(ChooseEntry e) => Sort switch
        {
            ChooseSort.Role => (int)e.Definition.Role,
            ChooseSort.Race => (int)e.Definition.Races[0],
            ChooseSort.Size => (int)e.Size,
            ChooseSort.Difficulty => (int)e.Definition.Difficulty,
            _ => 0,
        };

        private (string, string) Head(int key) => Sort switch
        {
            ChooseSort.Role => (HudText.Role((ClaimantRole)key), HudText.Duty((ClaimantRole)key)),
            ChooseSort.Race => (((ClaimantRace)key).ToString(), ChooseText.Of((ClaimantRace)key)),
            ChooseSort.Size => (((ChooseSize)key).ToString(), ChooseText.Of((ChooseSize)key)),
            ChooseSort.Difficulty => (((ClaimantDifficulty)key).ToString(), ChooseText.Of((ClaimantDifficulty)key)),
            _ => ("", ""),
        };
    }

    /// <summary>What the page says of a race, a size and a difficulty.</summary>
    public static class ChooseText
    {
        public static string Of(ClaimantRace race) => race switch
        {
            ClaimantRace.Human => "The king's own people, those who are left.",
            ClaimantRace.Dwarf => "Short and stubborn. What they made still works.",
            ClaimantRace.Giant => "Of the blood that carried the palace's stones up the hill.",
            ClaimantRace.Beastfolk => "Out of the margins of old books, where they did what people do.",
            ClaimantRace.Goblin => "From under the stairs. They keep whatever everybody else has lost.",
            _ => "Somebody's hands put them together. Then they got up.",
        };

        public static string Of(ChooseSize size) => size switch
        {
            ChooseSize.Small => "Easily overlooked, and harder to click on.",
            ChooseSize.Average => "As most people are.",
            _ => "Seen from afar, and easier to hit.",
        };

        public static string Of(ClaimantDifficulty difficulty) => difficulty switch
        {
            ClaimantDifficulty.Easy => "Good to begin with: they do what they say.",
            ClaimantDifficulty.Medium => "One thing to keep an eye on all the time.",
            _ => "Much to keep in mind, and little use without it.",
        };

        /// <summary>In one line: "Half giant, half human. Large. Easy to play."</summary>
        public static string About(ClaimantDefinition who, ChooseSize size)
        {
            var text = new StringBuilder();
            if (who.Races.Length > 1) text.Append("Half ").Append(who.Races[0].ToString().ToLowerInvariant()).Append(", half ").Append(who.Races[1].ToString().ToLowerInvariant());
            else text.Append(who.Races[0]);
            if (size != ChooseSize.Average) text.Append(". ").Append(size);
            return text.Append(who.Difficulty switch
            {
                ClaimantDifficulty.Easy => ". Easy to play.",
                ClaimantDifficulty.Medium => ". Takes some practice.",
                _ => ". Hard to play.",
            }).ToString();
        }

        /// <summary>All that is said of somebody, as a search finds it: every word small, with a gap before it.</summary>
        internal static string Searchable(params string[] said)
        {
            var text = new StringBuilder(" ");
            foreach (string part in said)
            {
                foreach (char c in part)
                {
                    if (char.IsLetter(c)) text.Append(char.ToLowerInvariant(c));
                    else if (c != '\'' && text[text.Length - 1] != ' ') text.Append(' ');
                }
                if (text[text.Length - 1] != ' ') text.Append(' ');
            }
            return text.ToString();
        }
    }
}
