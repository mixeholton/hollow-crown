using System;
using System.Collections.Generic;
using System.Text;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One of those to choose from.</summary>
    public sealed class ChooseEntry
    {
        internal ChooseEntry(ClaimantDefinition definition, int archetype)
        {
            Definition = definition;
            Archetype = archetype;
            Name = HudText.ShortName(definition.Name);
            int comma = definition.Name.IndexOf(',');
            Title = comma < 0 ? "" : definition.Name.Substring(comma + 1).Trim();
            var text = new StringBuilder();
            foreach (ClaimantStrength strength in definition.Strengths) text.Append(text.Length > 0 ? ", " : "").Append(strength);
            Strengths = text.ToString();
            Size = definition.Size <= SmallUpTo ? ChooseSize.Small : definition.Size >= LargeFrom ? ChooseSize.Large : ChooseSize.Average;
            About = ChooseText.About(definition, Size);
            Words = ChooseText.Searchable(Name, Title, Strengths, string.Join(" ", definition.Races), Size.ToString(), definition.Difficulty.ToString(), HudText.Role(definition.Role), definition.Role.ToString());
        }

        private const float SmallUpTo = 0.9f, LargeFrom = 1.1f;

        public ClaimantDefinition Definition { get; }
        /// <summary>Its number on the wire.</summary>
        public int Archetype { get; }
        /// <summary>"Nell", and her <see cref="Title"/> "the Poacher".</summary>
        public string Name { get; }
        public string Title { get; }
        /// <summary>What they are good at, the main thing first: "Assassin, Trapper".</summary>
        public string Strengths { get; }
        public ChooseSize Size { get; }
        /// <summary>Race, size and how hard they are to play: "Half giant, half human. Large. Easy to play."</summary>
        public string About { get; }
        /// <summary>What a search looks in.</summary>
        internal string Words { get; }
    }

    /// <summary>Who has chosen a Claimant.</summary>
    public enum Chooser : byte { Nobody, Own, Ally, Enemy }

    /// <summary>A seat in a private match that gathers.</summary>
    public struct ChooseSeat
    {
        /// <summary>Nobody: a bot will have it, or whoever moves there.</summary>
        public Chooser Who;
        /// <summary>The one chosen there, as the page counts them, or −1.</summary>
        public int Entry;
        public bool Ready;
        /// <summary>What whoever sits there is called; "" for a bot.</summary>
        public string Player;
    }

    /// <summary>
    /// The page to choose a Claimant on, before it is drawn: all of them by role and name, the one looked at, who has
    /// chosen whom, and what the great button does. The server decides (<see cref="ClientSession.Choosing"/>); looking at
    /// somebody free asks for them at once, so that friends see whom one leans to, and the button is the last word.
    /// </summary>
    public sealed class ChoosePage
    {
        private readonly ChooseEntry[] _entries;
        private readonly Chooser[] _by;
        private readonly ChooseSeat[] _seats = new ChooseSeat[2 * MatchFactory.MaxTeamSize];
        private int _seen = -1, _size;

        public ChoosePage(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            var entries = new List<ChooseEntry>();
            for (int i = 0; i < content.Claimants.Count; i++) entries.Add(new ChooseEntry(content.Claimants[i], wire.ArchetypeIndex(content.Claimants[i].Id)));
            entries.Sort((a, b) => a.Definition.Role != b.Definition.Role ? a.Definition.Role.CompareTo(b.Definition.Role) : string.CompareOrdinal(a.Name, b.Name));
            _entries = entries.ToArray();
            _by = new Chooser[_entries.Length];
            List = new ChooseList(_entries);
        }

        public int Count => _entries.Length;
        public ChooseEntry this[int index] => _entries[index];
        /// <summary>Who of them is shown, and in what order.</summary>
        public ChooseList List { get; }
        /// <summary>Whom the player looks at.</summary>
        public int Looked { get; private set; }
        public Chooser By(int index) => _by[index];
        /// <summary>The player has said the last word (and may take it back while others still choose).</summary>
        public bool Ready { get; private set; }
        /// <summary>Whom the server has down for the player, or −1.</summary>
        public int Chosen { get; private set; } = -1;
        /// <summary>What friends join this match by, or nothing where there is no such thing: then the seats are nobody's to change either.</summary>
        public string Code { get; private set; } = "";
        /// <summary>The code lets a friend in; not on the game's own server, which nobody else can reach.</summary>
        public bool Invites { get; set; } = true;
        /// <summary>The seats of both sides, the player's own side first.</summary>
        public int Seats => 2 * _size;
        public ref readonly ChooseSeat Seat(int index) => ref _seats[index];
        /// <summary>Counts what changed, for whoever draws it.</summary>
        public int Version { get; private set; }

        /// <summary>The great button's words, and under it what everybody waits for.</summary>
        public string Button { get; private set; } = "";
        public string Note { get; private set; } = "";
        /// <summary>"Hard bots take the other seats."; "" where none do.</summary>
        public string Bots { get; private set; } = "";
        public bool MayPress => Ready || _by[Looked] != Chooser.Ally && _by[Looked] != Chooser.Enemy;

        /// <summary>Takes in what the server said since; cheap when it said nothing.</summary>
        public void Update(ClientSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (session.State != ClientState.Choosing || session.ChoosingVersion == _seen) return;
            bool first = _seen < 0;
            _seen = session.ChoosingVersion;
            Choosing choosing = session.Choosing;
            Array.Clear(_by, 0, _by.Length);
            (Chosen, Ready) = (-1, false);
            Code = choosing.Room == 0 ? "" : RoomCode.ToText(choosing.Room);
            _size = choosing.TeamSize;
            int others = 0, free = 0;
            for (int t = 0; t < 2; t++)
                for (int pick = 0; pick < choosing.TeamSize; pick++)
                {
                    TeamId team = t == 0 ? TeamId.Team1 : TeamId.Team2;
                    ChoosingSeat seat = choosing[team, pick];
                    bool own = team == session.Team && pick == session.Pick;
                    if (seat.Held && !own && !seat.Ready) others++;
                    if (!seat.Held) free++;
                    int index = seat.Claimant == 0 ? -1 : Array.FindIndex(_entries, e => e.Archetype == seat.Claimant);
                    Chooser who = own ? Chooser.Own : team == session.Team ? Chooser.Ally : Chooser.Enemy;
                    _seats[(team == session.Team ? 0 : _size) + pick] = new ChooseSeat { Who = seat.Held ? who : Chooser.Nobody, Entry = index, Ready = seat.Ready, Player = session.Names[team, pick] };
                    if (index < 0) continue;
                    _by[index] = who;
                    if (own) (Chosen, Ready) = (index, seat.Ready);
                }
            if (Ready || first && Chosen >= 0) Looked = Chosen;
            Note = Waiting(others, choosing.Seconds);
            Bots = free > 0 && choosing.Bots is BotTier tier ? $"{tier} bots take the other {(free == 1 ? "seat" : "seats")}." : "";
            Say();
        }

        private string Waiting(int others, int seconds)
        {
            string clock = seconds < 0 ? "" : seconds == 1 ? "1 second left" : seconds + " seconds left";
            string who = others > 0 ? (others == 1 ? "One other is" : others + " others are") + " still choosing" : Ready ? "Waiting for the others to come in" : "";
            return clock.Length == 0 ? who : who.Length == 0 ? clock : who + ", " + clock;
        }

        private void Say()
        {
            string name = _entries[Looked].Name;
            Button = Ready ? "Choose again" : _by[Looked] == Chooser.Ally ? "A friend has chosen " + name : _by[Looked] == Chooser.Enemy ? "The enemy has chosen " + name : "Play as " + name;
            Version++;
        }

        /// <summary>Looks at one of them, and leans to them if they are free. Not while the last word stands.</summary>
        public void Look(int index, ClientSession session)
        {
            if ((uint)index >= (uint)_entries.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (Ready || index == Looked && Chosen == index) return;
            Looked = index;
            if (_by[index] == Chooser.Nobody) session.Choose(_entries[index].Archetype, false);
            Say();
        }

        /// <summary>Looks at the first of those shown: whoever the player has just typed the name of.</summary>
        public void LookFirst(ClientSession session)
        {
            if (List.Count > 0) Look(List[0], session);
        }

        /// <summary>Looks at somebody free, by a number the caller draws: one of those shown, so that one can be surprised with an easy healer.</summary>
        public void Surprise(uint random, ClientSession session)
        {
            int free = 0;
            for (int i = 0; i < List.Count; i++) if (_by[List[i]] == Chooser.Nobody) free++;
            if (free == 0 || Ready) return;
            int nth = (int)(random % (uint)free);
            for (int i = 0; i < List.Count; i++)
                if (_by[List[i]] == Chooser.Nobody && nth-- == 0)
                {
                    Look(List[i], session);
                    return;
                }
        }

        /// <summary>Moves to a seat nobody sits in, on either side; the server has the last word.</summary>
        public bool Sit(int seat, ClientSession session)
        {
            if ((uint)seat >= (uint)Seats) throw new ArgumentOutOfRangeException(nameof(seat));
            if (Code.Length == 0 || _seats[seat].Who != Chooser.Nobody) return false;
            TeamId other = session.Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
            return session.Move(seat < _size ? session.Team : other, seat % _size);
        }

        /// <summary>The great button: the last word, or taking it back.</summary>
        public bool Press(ClientSession session) => MayPress && session.Choose(_entries[Ready ? Chosen : Looked].Archetype, !Ready);
    }
}
