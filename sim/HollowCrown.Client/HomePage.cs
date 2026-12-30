using System;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;

namespace HollowCrown.Client
{
    /// <summary>What a player asks a server of private matches for.</summary>
    public readonly struct MatchWish
    {
        public MatchWish(uint room, ulong token, BotTier bots, bool practice = false, bool lessons = false)
        {
            Room = room;
            Token = token;
            Bots = bots;
            Practice = practice;
            Lessons = lessons;
        }

        /// <summary>The match to join, a <see cref="RoomCode"/>; 0 opens one.</summary>
        public uint Room { get; }
        /// <summary>The token of the seat to come back to, or 0.</summary>
        public ulong Token { get; }
        /// <summary>Who plays the seats left over in a match this opens.</summary>
        public BotTier Bots { get; }
        /// <summary>The match this opens is for practice.</summary>
        public bool Practice { get; }
        /// <summary>With the <see cref="Client.Lessons"/>; the server is not told.</summary>
        public bool Lessons { get; }
    }

    /// <summary>
    /// The page the game starts with where private matches are played, before it is drawn: open one, against bots or with
    /// friends; join a friend's by its code; or come back to the one the game was closed in (<see cref="SeatMemory"/>).
    /// While the server is asked nothing can be pressed, and what it had against it stands there afterwards.
    /// </summary>
    public sealed class HomePage
    {
        private SeatMemory _memory;

        /// <param name="friends">Whether there is a server to meet friends on; without one the game plays alone, on its own.</param>
        /// <param name="name">What the player has said to call them.</param>
        public HomePage(SeatMemory memory, bool friends = true, string name = "")
        {
            Name = PlayerName.Clean(name);
            _memory = memory ?? throw new ArgumentNullException(nameof(memory));
            HasFriends = friends;
        }

        /// <summary>There is a server where a code leads into a friend's match.</summary>
        public bool HasFriends { get; }

        /// <summary>The letters typed so far, as large ones.</summary>
        public string Code { get; private set; } = "";
        public BotTier Bots { get; private set; } = BotTier.Medium;
        /// <summary>What the player is told, or nothing.</summary>
        public string Message { get; private set; } = "";
        /// <summary>The game went wrong before, and the player has not looked at the report of it (<see cref="Reports"/>).</summary>
        public bool HasReport { get; private set; }
        /// <summary>The server has been asked, and the page waits for it.</summary>
        public bool Waits { get; private set; }
        /// <summary>The code of the match the player still has a seat in, or nothing.</summary>
        public string Left => _memory.Token != 0 ? RoomCode.ToText(_memory.Room) : "";
        public bool MayJoin => !Waits && Code.Length == RoomCode.Length;
        public bool MayReturn => !Waits && _memory.Token != 0;
        /// <summary>Counts what changed, for whoever draws it.</summary>
        public int Version { get; private set; }

        /// <summary>What the others call the player; "" until it is said.</summary>
        public string Name { get; private set; }
        /// <summary>What is typed is the name, not a code.</summary>
        public bool IsNaming { get; private set; }

        /// <summary>From here on the name is typed, until <see cref="Named"/>.</summary>
        public void Rename()
        {
            if (Waits || IsNaming) return;
            IsNaming = true;
            Version++;
        }

        /// <summary>That is the name.</summary>
        public void Named()
        {
            if (!IsNaming) return;
            (IsNaming, Name) = (false, PlayerName.Clean(Name));
            Version++;
        }

        /// <summary>A letter typed; one that no code has, or no name, does nothing.</summary>
        public void Type(char letter)
        {
            if (IsNaming)
            {
                if (Name.Length == PlayerName.MaxLength || !PlayerName.Allows(letter)) return;
                Name += letter;
                Version++;
                return;
            }
            if (!HasFriends || Waits || Code.Length == RoomCode.Length || !RoomCode.IsLetter(letter)) return;
            Code += char.ToUpperInvariant(letter);
            Say("");
        }

        public void Erase()
        {
            if (IsNaming)
            {
                if (Name.Length == 0) return;
                Name = Name.Substring(0, Name.Length - 1);
                Version++;
                return;
            }
            if (Waits || Code.Length == 0) return;
            Code = Code.Substring(0, Code.Length - 1);
            Say("");
        }

        /// <summary>A code as a friend sent it, in place of what was typed; anything else is no code and changes nothing. Or a name, while that is typed.</summary>
        public void Paste(string? text)
        {
            if (IsNaming)
            {
                if (PlayerName.Clean(text).Length > 0) Name = PlayerName.Clean(text);
                Version++;
                return;
            }
            if (!HasFriends || Waits || !RoomCode.TryParse(text?.Trim(), out uint code)) return;
            Code = RoomCode.ToText(code);
            Say("");
        }

        public void Ask(BotTier bots)
        {
            if (Waits || Bots == bots) return;
            Bots = bots;
            Version++;
        }

        /// <summary>A match of the player's own; null when it is no time to ask.</summary>
        public MatchWish? Open() => Waits ? (MatchWish?)null : Go(0, "Opening a match");

        /// <summary>One to try a Claimant in, against dummies.</summary>
        public MatchWish? Practise() => Waits ? (MatchWish?)null : Go(0, "Opening a practice match", practice: true);

        /// <summary>The tutorial: a match for practice, with lessons in it.</summary>
        public MatchWish? Learn() => Waits ? (MatchWish?)null : Go(0, "Opening the tutorial", practice: true, lessons: true);

        /// <summary>The match whose code is typed: into the seat the player has there, if any, else any free one.</summary>
        public MatchWish? Join() => MayJoin && RoomCode.TryParse(Code, out uint room) ? Go(room, "Joining " + Code) : (MatchWish?)null;

        /// <summary>The match the game was closed in.</summary>
        public MatchWish? Return() => MayReturn ? Go(_memory.Room, "Coming back to " + Left) : (MatchWish?)null;

        private MatchWish Go(uint room, string message, bool practice = false, bool lessons = false)
        {
            Named();
            Waits = true;
            Say(message);
            return new MatchWish(room, room != 0 && room == _memory.Room ? _memory.Token : 0, Bots, practice, lessons);
        }

        /// <summary>There is a report to look at.</summary>
        public void Report()
        {
            HasReport = true;
            Say("The game went wrong last time. A report of it is on your computer; nothing was sent. Please pass it on to whoever gave you the game");
        }

        /// <summary>The player looks at it: true when there was one to show.</summary>
        public bool TakeReport()
        {
            if (!HasReport || Waits) return false;
            HasReport = false;
            Say("");
            return true;
        }

        /// <summary>What there is to say while it waits.</summary>
        public void Tell(string message)
        {
            if (Message != message) Say(message);
        }

        /// <summary>Back on the page, from a match or because the server would not have the player.</summary>
        /// <param name="memory">Read anew: the match may have left a seat to come back to.</param>
        public void Back(SeatMemory memory, string message)
        {
            _memory = memory ?? throw new ArgumentNullException(nameof(memory));
            Waits = false;
            Say(message);
        }

        private void Say(string message)
        {
            Message = message;
            Version++;
        }
    }
}
