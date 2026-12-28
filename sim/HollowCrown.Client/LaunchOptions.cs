using System;
using System.Collections.Generic;
using System.Globalization;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What a game started to try its <see cref="Reports"/> does: goes on after an error and is left, breaks off, or is just left.</summary>
    public enum Mishap
    {
        Error,
        Stop,
        Quit,
    }

    /// <summary>
    /// What the game was started with: the server, the seat and the window. Without any it is the page to start on, on the
    /// whole screen, and the game finds its servers itself (<see cref="Alone"/>): that is how a player starts it. Words it does not know are left alone (Unity has its own), but
    /// one that begins as its own do and is none of them is an error: a slip of the pen should not start another game.
    /// </summary>
    public sealed class LaunchOptions
    {
        public const int DefaultPort = 7770;
        public const string Usage =
            "-hc-join HOST[:PORT]  -hc-seat CLAIMANT|TEAM-PLACE (vesper, 2-3)  -hc-window WIDTHxHEIGHT  -hc-picture FILE  -hc-picture-after SECONDS  -hc-choose CLAIMANT  -hc-lobby HOST[:PORT]  -hc-code NEW|LEARN|CODE  -hc-film FILE  -hc-measure FILE  -hc-settings FOLDER  -hc-reports FOLDER  -hc-fail ERROR|STOP|QUIT";

        private const string Own = "-hc-";

        public string Host { get; private set; } = "127.0.0.1";
        public int Port { get; private set; } = DefaultPort;
        public TeamId Team { get; private set; } = TeamId.Team1;
        /// <summary>The place in the team's line-up, from 0.</summary>
        public int Pick { get; private set; }
        /// <summary>The window's size in pixels, or 0 for the whole screen.</summary>
        public int Width { get; private set; }
        public int Height { get; private set; }
        /// <summary>Where to save one picture of the match, after which the game ends (a check of a build); null to play.</summary>
        public string? Picture { get; private set; }
        /// <summary>How long into the match the picture is taken, in seconds.</summary>
        public int PictureAfter { get; private set; } = 20;

        /// <summary>Where to write what the frames of the match cost (<see cref="FrameCosts"/>), after which the game ends; null to play.</summary>
        public string? Measure { get; private set; }

        /// <summary>Whom the game chooses by itself where there is a page to choose on (a check of a build), as an id; null to let the player.</summary>
        public string? Choose { get; private set; }

        /// <summary>The server is one of private matches: the game starts with the page to open or join one (<see cref="HomePage"/>).</summary>
        public bool Lobby { get; private set; }

        /// <summary>No server was named: friends meet where the <see cref="ServerFile"/> says, and all else is played on the game's own.</summary>
        public bool Alone { get; private set; } = true;

        /// <summary>A recorded match to look at (<see cref="Film"/>), its file; there is no server then. Null to play.</summary>
        public string? Film { get; private set; }

        /// <summary>The match to be in without that page being pressed (a check of a build): its number, 0 for one of its own; null to let the player.</summary>
        public uint? Room { get; private set; }

        /// <summary>That match is the tutorial.</summary>
        public bool Learns { get; private set; }

        /// <summary>The folder with the settings to go by (<see cref="GameSettings"/>) in place of the player's own; null for those.</summary>
        public string? Settings { get; private set; }

        /// <summary>Where what goes wrong is written down (<see cref="Client.Reports"/>); null for the game's own folder, and for nowhere in a check.</summary>
        public string? Reports { get; private set; }

        /// <summary>To try that (a check of a build): two seconds after the start the game makes this mistake and is gone; null to play.</summary>
        public Mishap? Fails { get; private set; }

        /// <summary>A check or a measurement: nobody plays.</summary>
        public bool IsCheck => Picture != null || Measure != null;

        /// <exception cref="ArgumentException">What is wrong, in words for whoever typed it.</exception>
        /// <param name="others">Flags of the game's that something else reads, each with its one value.</param>
        public static LaunchOptions Parse(IReadOnlyList<string> args, params string[] others)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            var o = new LaunchOptions();
            bool seat = false;
            for (int i = 0; i < args.Count; i++)
            {
                string flag = args[i];
                if (!flag.StartsWith(Own, StringComparison.Ordinal)) continue;
                string Value() => ++i < args.Count && !args[i].StartsWith("-", StringComparison.Ordinal) ? args[i] : throw new ArgumentException($"{flag} needs a value");
                switch (flag)
                {
                    case "-hc-join": o.Join(flag, Value()); break;
                    case "-hc-lobby": o.Lobby = o.Join(flag, Value()); break;
                    case "-hc-code": o.Code(Value()); break;
                    case "-hc-seat": o.Seat(Value()); seat = true; break;
                    case "-hc-window": o.Window(Value()); break;
                    case "-hc-choose": o.Choose = "claimant." + Value().ToLowerInvariant(); break;
                    case "-hc-picture": o.Picture = Value(); break;
                    case "-hc-film": o.Film = Value(); break;
                    case "-hc-measure": o.Measure = Value(); break;
                    case "-hc-settings": o.Settings = Value(); break;
                    case "-hc-reports": o.Reports = Value(); break;
                    case "-hc-fail": o.Fails = Mishaps(Value()); break;
                    case "-hc-picture-after": o.PictureAfter = Whole(flag, Value(), 0, 3600); break;
                    default:
                        if (Array.IndexOf(others, flag) < 0) throw new ArgumentException($"unknown option {flag}");
                        Value();
                        break;
                }
            }
            o.Alone &= o.Film == null;
            if (o.Room != null && !o.Lobby && !o.Alone) throw new ArgumentException("-hc-code goes with neither -hc-join nor -hc-film: matches have codes where one starts on the page");
            if (seat && o.Alone) throw new ArgumentException("-hc-seat needs -hc-join or -hc-film: elsewhere the seat is taken in the game");
            if (o.Film != null && (o.Lobby || o.Measure != null || o.Choose != null)) throw new ArgumentException("-hc-film plays a recorded match and nothing else");
            return o;
        }

        private void Code(string value)
        {
            Learns = string.Equals(value, "learn", StringComparison.OrdinalIgnoreCase);
            if (Learns || string.Equals(value, "new", StringComparison.OrdinalIgnoreCase)) Room = 0;
            else Room = RoomCode.TryParse(value, out uint room) ? room : throw new ArgumentException($"-hc-code is 'new', 'learn' or a match's five letters, not '{value}'");
        }

        private static Mishap Mishaps(string value) => value.ToLowerInvariant() switch
        {
            "error" => Mishap.Error,
            "stop" => Mishap.Stop,
            "quit" => Mishap.Quit,
            _ => throw new ArgumentException($"-hc-fail is 'error', 'stop' or 'quit', not '{value}'"),
        };

        private bool Join(string flag, string value)
        {
            (Host, Port) = Address(flag, value);
            Alone = false;
            return true;
        }

        /// <summary>HOST[:PORT]</summary>
        internal static (string Host, int Port) Address(string what, string value)
        {
            int colon = value.LastIndexOf(':');
            string host = colon < 0 ? value : value.Substring(0, colon);
            int port = colon < 0 ? DefaultPort : Whole("the port", value.Substring(colon + 1), 1, 65535);
            return host.Length > 0 ? (host, port) : throw new ArgumentException($"{what} needs a host, not '{value}'");
        }

        /// <summary>By name in the standard line-up of five, where every Claimant has a seat, or by team and place, both from 1.</summary>
        private void Seat(string value)
        {
            string[] parts = value.Split('-');
            if (parts.Length == 2)
            {
                Team = Whole("the team", parts[0], 1, 2) == 1 ? TeamId.Team1 : TeamId.Team2;
                Pick = Whole("the place", parts[1], 1, MatchFactory.MaxTeamSize) - 1;
                return;
            }
            MatchConfig standard = MatchConfig.Standard(MatchFactory.MaxTeamSize);
            string id = "claimant." + value.ToLowerInvariant();
            if (Find(standard.Team1, id, TeamId.Team1) || Find(standard.Team2, id, TeamId.Team2)) return;
            throw new ArgumentException($"no Claimant is called '{value}'; there are {Names(standard)}");
        }

        private bool Find(IReadOnlyList<string> team, string id, TeamId side)
        {
            for (int i = 0; i < team.Count; i++)
            {
                if (team[i] != id) continue;
                (Team, Pick) = (side, i);
                return true;
            }
            return false;
        }

        private static string Names(MatchConfig config)
        {
            var names = new List<string>();
            foreach (string id in config.Team1) names.Add(id.Substring("claimant.".Length));
            foreach (string id in config.Team2) names.Add(id.Substring("claimant.".Length));
            return string.Join(", ", names);
        }

        private void Window(string value)
        {
            string[] parts = value.Split('x');
            if (parts.Length != 2) throw new ArgumentException($"-hc-window is WIDTHxHEIGHT, e.g. 1280x720, not '{value}'");
            Width = Whole("the width", parts[0], 320, 16384);
            Height = Whole("the height", parts[1], 240, 16384);
        }

        private static int Whole(string what, string value, int min, int max)
        {
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < min || n > max)
                throw new ArgumentException($"{what} is a whole number from {min} to {max}, not '{value}'");
            return n;
        }
    }
}
