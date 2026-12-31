using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Server
{
    /// <summary>How a match gathers before it is made.</summary>
    public sealed class ChoosingOptions
    {
        public int TeamSize { get; set; } = MatchFactory.MaxTeamSize;
        public ulong Seed { get; set; } = 1;
        /// <summary>Nothing is made and no clock runs until this many hold seats: at least 1.</summary>
        public int WaitForPlayers { get; set; } = 1;
        /// <summary>How long they have once all are there; 0: as long as they like.</summary>
        public int Seconds { get; set; }
        /// <summary>The private match this is, a <see cref="RoomCode"/>: whoever comes gets any free seat, theirs first. 0: none, and a seat is asked for by its place.</summary>
        public uint Room { get; set; }
        /// <summary>Told to those who choose; the bots themselves are the match's (<see cref="ServerOptions.Bots"/>).</summary>
        public BotTier? Bots { get; set; }
    }

    /// <summary>
    /// Before the match: whoever connects says the same hello as to a <see cref="MatchServer"/>, gets the seat it asks
    /// for (or may change to a free one), and chooses a Claimant for it; everybody sees everybody's choice, and nobody can choose who is chosen
    /// already. Once all who hold a seat are ready, or the time is up, <see cref="Config"/> is the match, and
    /// <see cref="HandOver"/> says every hello again to its server, which welcomes each to the same seat. Bots get the
    /// seats nobody holds. Single-threaded, as the match server.
    /// </summary>
    public sealed class ChoosingServer : IServerEvents
    {
        private sealed class Peer
        {
            public int Id;
            /// <summary>What it said to get its seat, and the seat it has; null until then.</summary>
            public Hello? Hello;
        }

        private readonly GameContent _content;
        private readonly ChoosingOptions _options;
        private readonly IServerTransport _transport;
        private readonly WireContent _wire;
        private readonly List<Peer> _peers = new List<Peer>();
        private readonly Choosing _state = new Choosing();
        private readonly byte[] _buffer = new byte[Math.Max(SeatNames.MaxBytes, Math.Max(Choosing.MaxBytes, Hello.MaxBytes))];
        private readonly BitWriter _writer;
        private readonly BitReader _reader = new BitReader(Array.Empty<byte>(), 0);
        private readonly SeatNames _names;
        private readonly SeatWish _wish = new SeatWish();
        private readonly Choice _choice = new Choice();
        private double _left;

        public ChoosingServer(GameContent content, IServerTransport transport, ChoosingOptions options)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            MatchConfig.Standard(options.TeamSize); // throws for a size there is no line-up of
            if (options.WaitForPlayers < 1 || options.WaitForPlayers > 2 * options.TeamSize) throw new ArgumentOutOfRangeException(nameof(options), "WaitForPlayers");
            if (options.Seconds < 0 || options.Seconds > Choosing.MostSeconds) throw new ArgumentOutOfRangeException(nameof(options), "Seconds");
            _wire = new WireContent(content);
            _writer = new BitWriter(_buffer);
            _state.Reset(options.TeamSize);
            _names = new SeatNames(options.TeamSize);
            _state.Room = options.Room;
            _state.Bots = options.Bots;
            _left = options.Seconds;
        }

        /// <summary>How many hold a seat now.</summary>
        public int Players { get; private set; }
        /// <summary>Everybody in is ready, or the time is up: make the match and hand over.</summary>
        public bool IsDone { get; private set; }
        /// <summary>Messages that were malformed or made no sense where they came.</summary>
        public int Refused { get; private set; }

        /// <summary>The match as chosen, the seats left open filled from the whole roster by the seed.</summary>
        public MatchConfig Config() => Lineup.Fill(_content, _options.Seed, Chosen(TeamId.Team1), Chosen(TeamId.Team2));

        private string?[] Chosen(TeamId team)
        {
            var ids = new string?[_options.TeamSize];
            for (int i = 0; i < ids.Length; i++)
                if (_state[team, i].Claimant != 0) ids[i] = _wire.Archetype(_state[team, i].Claimant);
            return ids;
        }

        /// <summary>Every connection as it stands goes to <paramref name="match"/>; the transport must serve it from now on.</summary>
        public void HandOver(IServerEvents match)
        {
            foreach (Peer p in _peers)
            {
                match.OnConnected(p.Id);
                if (p.Hello == null) continue;
                _writer.Reset();
                p.Hello.Write(_writer);
                match.OnReceived(p.Id, _buffer, _writer.ByteCount);
            }
            _peers.Clear();
        }

        /// <summary>Time passes; the clock runs only while enough are there, and starts anew when somebody leaves.</summary>
        public void Step(double seconds)
        {
            if (IsDone || _options.Seconds == 0) return;
            if (Players < _options.WaitForPlayers)
            {
                _left = _options.Seconds;
                Tell(-1);
                return;
            }
            _left -= seconds;
            Tell(Math.Max(0, (int)Math.Ceiling(_left)));
            if (_left <= 0) IsDone = true;
        }

        private void Tell(int seconds)
        {
            if (_state.Seconds == seconds) return;
            _state.Seconds = seconds;
            TellAll();
        }

        public void OnConnected(int peer)
        {
            if (Find(peer) == null) _peers.Add(new Peer { Id = peer });
        }

        /// <summary>Whoever leaves gives up seat and choice: nothing is played yet that they could come back to.</summary>
        public void OnDisconnected(int peer)
        {
            Peer? p = Find(peer);
            if (p == null) return;
            _peers.Remove(p);
            if (p.Hello == null) return;
            _state[p.Hello.Team, p.Hello.Pick] = default;
            _names[p.Hello.Team, p.Hello.Pick] = "";
            Players--;
            Settle();
        }

        public void OnReceived(int peer, byte[] data, int count)
        {
            Peer? p = Find(peer);
            if (p == null || data == null || count < 1 || count > data.Length)
            {
                Refused++;
                return;
            }
            var type = (MessageType)data[0];
            if (p.Hello == null && type == MessageType.Hello) Greet(p, data, count);
            else if (p.Hello != null && !IsDone && type == MessageType.Choice) Take(p, p.Hello, data, count);
            else if (p.Hello != null && !IsDone && type == MessageType.SeatWish) Move(p.Hello, data, count);
            else Refused++;
        }

        private void Greet(Peer p, byte[] data, int count)
        {
            _reader.Reset(data, count);
            var hello = new Hello();
            RefusalReason reason = hello.TryRead(_reader) ? hello.Flaw(_wire.Fingerprint) : RefusalReason.Malformed;
            if (reason == RefusalReason.None)
            {
                if (hello.Pick >= _options.TeamSize) reason = RefusalReason.NoSuchSeat;
                // A token is of another match: the client that hears this forgets it and asks again.
                else if (hello.Token != 0 || _options.Room == 0 && !IsFree(hello.Team, hello.Pick)) reason = RefusalReason.SeatTaken;
                else if (!OpenSeats.Find(hello, _options.TeamSize, IsFree)) reason = RefusalReason.RoomFull;
            }
            if (reason != RefusalReason.None)
            {
                Refused++;
                _writer.Reset();
                new Refusal { Reason = reason }.Write(_writer);
                _transport.Disconnect(p.Id, _buffer, _writer.ByteCount);
                _peers.Remove(p);
                return;
            }
            p.Hello = hello;
            _state[hello.Team, hello.Pick] = new ChoosingSeat { Held = true };
            _names[hello.Team, hello.Pick] = hello.Name;
            Players++;
            Settle();
        }

        /// <summary>A choice that cannot be is answered with how things stand, as one that can.</summary>
        private void Take(Peer p, Hello hello, byte[] data, int count)
        {
            _reader.Reset(data, count);
            if (!_choice.TryRead(_reader, _wire) || !IsClaimant(_choice.Claimant))
            {
                Refused++;
                return;
            }
            if (!IsTaken(_choice.Claimant, p))
                _state[hello.Team, hello.Pick] = new ChoosingSeat { Held = true, Claimant = _choice.Claimant, Ready = _choice.Ready };
            Settle();
        }

        private bool IsFree(TeamId team, int pick) => !_state[team, pick].Held;

        /// <summary>To a free seat with whom one has chosen; as before if it is not free.</summary>
        private void Move(Hello hello, byte[] data, int count)
        {
            _reader.Reset(data, count);
            if (!_wish.TryRead(_reader) || _wish.Pick >= _options.TeamSize)
            {
                Refused++;
                return;
            }
            if (IsFree(_wish.Team, _wish.Pick))
            {
                _state[_wish.Team, _wish.Pick] = _state[hello.Team, hello.Pick];
                _state[hello.Team, hello.Pick] = default;
                _names[hello.Team, hello.Pick] = "";
                (hello.Team, hello.Pick) = (_wish.Team, _wish.Pick);
                _names[hello.Team, hello.Pick] = hello.Name;
            }
            Settle();
        }

        private bool IsClaimant(int archetype)
        {
            string id = _wire.Archetype(archetype);
            for (int i = 0; i < _content.Claimants.Count; i++) if (_content.Claimants[i].Id == id) return true;
            return false;
        }

        private bool IsTaken(int claimant, Peer by)
        {
            foreach (Peer p in _peers)
                if (p != by && p.Hello != null && _state[p.Hello.Team, p.Hello.Pick].Claimant == claimant) return true;
            return false;
        }

        /// <summary>After any change: everybody hears of it, and it may have been the last.</summary>
        private void Settle()
        {
            if (IsDone) return;
            TellNames(); // first: with the rest comes the page that shows them
            TellAll();
            if (Players < _options.WaitForPlayers) return;
            foreach (Peer p in _peers) if (p.Hello != null && !_state[p.Hello.Team, p.Hello.Pick].Ready) return;
            IsDone = true;
        }

        private void TellNames()
        {
            _writer.Reset();
            _names.Write(_writer);
            foreach (Peer p in _peers)
                if (p.Hello != null) _transport.Send(p.Id, _buffer, _writer.ByteCount, reliable: true);
        }

        private void TellAll()
        {
            foreach (Peer p in _peers)
            {
                if (p.Hello == null) continue;
                (_state.Team, _state.Pick) = (p.Hello.Team, p.Hello.Pick);
                _writer.Reset();
                _state.Write(_writer);
                _transport.Send(p.Id, _buffer, _writer.ByteCount, reliable: true);
            }
        }

        private Peer? Find(int peer)
        {
            foreach (Peer p in _peers) if (p.Id == peer) return p;
            return null;
        }
    }
}
