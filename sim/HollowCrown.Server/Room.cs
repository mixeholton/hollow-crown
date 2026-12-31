using System;
using System.Threading.Tasks;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Server
{
    /// <summary>One private match of a <see cref="Lobby"/>, from its players' choosing to its end.</summary>
    public sealed class Room
    {
        private readonly GameContent _content;
        private readonly IServerTransport _transport;
        private readonly LobbyOptions _options;
        private readonly Action<string> _log;
        private readonly ChoosingServer _choosing;
        private Task<MatchServer>? _making;
        private double _empty, _over, _age;

        internal Room(GameContent content, IServerTransport transport, LobbyOptions options, uint code, BotTier bots, bool practice, ulong seed, Action<string> log)
        {
            _content = content;
            _transport = transport;
            _options = options;
            _log = log;
            Code = code;
            Bots = bots;
            IsPractice = practice;
            _choosing = new ChoosingServer(content, transport, new ChoosingOptions { TeamSize = practice ? PracticeGround.TeamSize : options.TeamSize, Seed = seed, Room = code, Bots = practice ? null : bots });
        }

        public uint Code { get; }
        /// <summary>Who plays the seats nobody holds, as the opener asked.</summary>
        public BotTier Bots { get; }
        /// <summary>Nobody does: it is for practice, with dummies in them.</summary>
        public bool IsPractice { get; }
        /// <summary>The address it was opened from (<see cref="IServerTransport.AddressOf"/>), if that is known.</summary>
        internal string? Opener { get; set; }
        /// <summary>Everybody has chosen: the match is there or being made.</summary>
        internal bool IsBegun => _making != null;
        /// <summary>The match, once everybody has chosen.</summary>
        public MatchServer? Match { get; private set; }
        public int Players => Match?.Players ?? _choosing.Players;

        internal IServerEvents Events => Match ?? (IServerEvents)_choosing;

        /// <summary>
        /// Gives whoever comes new a seat that is free: while they choose the <see cref="ChoosingServer"/> does, in a match
        /// it is a bot's. False when there is none. Whoever has a token has a seat, and gets that one whatever they ask for:
        /// a game started again knows only the token. One that is no seat's goes on, for the match to refuse.
        /// </summary>
        internal bool Seat(Hello hello)
        {
            if (Match == null || Match.IsOver) return true;
            if (hello.Token == 0) return OpenSeats.Find(hello, Match.TeamSize, Match.IsOpen);
            OpenSeats.Find(hello, Match.TeamSize, (team, pick) => Match.IsHeldBy(hello.Token, team, pick));
            return true;
        }

        internal void Enter(int peer, Hello hello)
        {
            var bytes = new byte[Hello.MaxBytes];
            var writer = new BitWriter(bytes);
            hello.Write(writer);
            Events.OnConnected(peer);
            Events.OnReceived(peer, bytes, writer.ByteCount);
        }

        /// <summary>False once nobody needs it any more.</summary>
        internal bool Tick(double seconds)
        {
            if (Match == null) Gather();
            else if (!Match.IsOver) Play(Match);
            else if ((_over += seconds) >= _options.LingerSeconds) return false;
            _empty = Players > 0 ? 0 : _empty + seconds;
            _age += seconds;
            return _empty < _options.EmptySeconds && _age < (Match == null ? _options.GatherSeconds : _options.PlaySeconds);
        }

        private void Gather()
        {
            if (_making == null && _choosing.IsDone)
            {
                MatchConfig config = _choosing.Config();
                ServerOptions options = _options.Match(Bots);
                options.Practice |= IsPractice;
                _making = Task.Run(() => new MatchServer(_content, config, _transport, options));
            }
            if (_making == null || !_making.IsCompleted) return;
            Match = _making.GetAwaiter().GetResult();
            _age = 0;
            _choosing.HandOver(Match);
            _log($"begun with {Players} in");
        }

        private void Play(MatchServer match)
        {
            if (!match.Tick()) _log($"{match.World.Result} at tick {match.World.Tick}");
        }
    }
}
