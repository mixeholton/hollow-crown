using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Server
{
    /// <summary>What a <see cref="Lobby"/> allows, and how it makes its matches.</summary>
    public sealed class LobbyOptions
    {
        /// <summary>Rooms at once, gathering or playing: a match takes some 35 MB.</summary>
        public int MaxRooms { get; set; } = 20;
        public int TeamSize { get; set; } = MatchFactory.MaxTeamSize;
        /// <summary>How a match is served whose opener asked for these bots.</summary>
        public Func<BotTier, ServerOptions> Match { get; set; } = tier => new ServerOptions
        {
            Bots = (unit, seat, phase) => new UtilityBot(unit, seat, phase, BotProfile.For(tier)),
        };
        /// <summary>Rooms at once that people of one address opened; 0: as many as they like.</summary>
        public int RoomsPerAddress { get; set; } = 4;
        /// <summary>Wrong codes in a minute from one address, before it must wait; 0: as many as they like.</summary>
        public int WrongCodes { get; set; } = 10;
        /// <summary>A room that has not begun after so long is closed: somebody left the game open.</summary>
        public double GatherSeconds { get; set; } = 30 * 60;
        /// <summary>And one that still goes on after so long, as practice would for ever.</summary>
        public double PlaySeconds { get; set; } = 3 * 60 * 60;
        /// <summary>A room nobody has been in for this long is closed.</summary>
        public double EmptySeconds { get; set; } = 180;
        /// <summary>So long after the end the players may stay connected: the last snapshots must reach them.</summary>
        public double LingerSeconds { get; set; } = 10;
        /// <summary>Whoever connects and does not say hello for this long is dropped.</summary>
        public double SilentSeconds { get; set; } = 10;
        /// <summary>A line for each thing that happens to a room.</summary>
        public Action<string>? Log { get; set; }
        /// <summary>Told of a room that failed, once it is closed.</summary>
        public Action<Room, Exception>? Failed { get; set; }
    }

    /// <summary>
    /// Many private matches on one port. A <see cref="Hello"/> without a room opens one, and its players hear its
    /// <see cref="RoomCode"/> while they choose; a hello with a room's number joins it, on any free seat. A match begun can
    /// still be joined, in the place of a bot, and whoever held a seat comes back to it with its token. Rooms know nothing
    /// of each other: one that fails is closed and the others go on. Single-threaded, but for making the matches, which
    /// takes longer than a tick and would hold up everybody else's.
    /// </summary>
    public sealed class Lobby : IServerEvents
    {
        /// <summary>Seconds between two calls of <see cref="Tick"/>.</summary>
        public const double Beat = 1.0 / ServerHost.TicksPerSecond;

        private sealed class Guest
        {
            public int Id;
            public Room? Room;
            public double Silent;
        }

        private readonly GameContent _content;
        private readonly LobbyOptions _options;
        private readonly IServerTransport _transport;
        private readonly WireContent _wire;
        private readonly List<Guest> _guests = new List<Guest>();
        private readonly List<Room> _rooms = new List<Room>();
        private readonly byte[] _buffer = new byte[Refusal.MaxBytes];
        private readonly BitWriter _writer;
        private readonly BitReader _reader = new BitReader(Array.Empty<byte>(), 0);
        private readonly Hello _hello = new Hello();
        private readonly WrongCodes _wrong;

        public Lobby(GameContent content, IServerTransport transport, LobbyOptions? options = null)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _options = options ?? new LobbyOptions();
            if (_options.MaxRooms < 1) throw new ArgumentOutOfRangeException(nameof(options), "MaxRooms");
            _wrong = new WrongCodes(_options.WrongCodes);
            _wire = new WireContent(content);
            _writer = new BitWriter(_buffer);
        }

        public IReadOnlyList<Room> Rooms => _rooms;
        /// <summary>Messages from nobody known, and hellos turned away here.</summary>
        public int Refused { get; private set; }
        /// <summary>It opens no more rooms: see <see cref="Retire"/>.</summary>
        public bool IsRetiring { get; private set; }

        public Room? Find(uint code)
        {
            foreach (Room room in _rooms) if (room.Code == code) return room;
            return null;
        }

        /// <summary>
        /// The server is to stop: from now on no room is opened, those still choosing and those for practice are closed,
        /// and the matches are played to their end. Friends and whoever lost the connection still come into them.
        /// </summary>
        public void Retire()
        {
            if (IsRetiring) return;
            IsRetiring = true;
            for (int i = _rooms.Count - 1; i >= 0; i--)
                if (_rooms[i].IsPractice || !_rooms[i].IsBegun) Close(_rooms[i], "closed, for the server is to stop", RefusalReason.Closing);
            _options.Log?.Invoke($"to stop, after {_rooms.Count} more to be played out");
        }

        /// <summary>The server stops now: everybody is told.</summary>
        public void End()
        {
            Retire();
            for (int i = _rooms.Count - 1; i >= 0; i--) Close(_rooms[i], "broken off, for the server stops", RefusalReason.Closing);
        }

        /// <summary>One tick of every match, and a moment for every room that gathers.</summary>
        public void Tick()
        {
            _wrong.Tick(Beat);
            for (int i = _rooms.Count - 1; i >= 0; i--)
            {
                Room room = _rooms[i];
                try
                {
                    if (!room.Tick(Beat)) Close(room, "closed");
                }
                catch (Exception e)
                {
                    Fail(room, e);
                }
            }
            for (int i = _guests.Count - 1; i >= 0; i--)
            {
                Guest guest = _guests[i];
                if (guest.Room != null || (guest.Silent += Beat) < _options.SilentSeconds) continue;
                _guests.RemoveAt(i);
                _transport.Disconnect(guest.Id, null, 0);
            }
        }

        private void Fail(Room room, Exception e)
        {
            Close(room, "failed: " + e);
            _options.Failed?.Invoke(room, e);
        }

        private void Close(Room room, string why, RefusalReason reason = RefusalReason.None)
        {
            _rooms.Remove(room);
            Log(room.Code, why);
            for (int i = _guests.Count - 1; i >= 0; i--)
            {
                Guest guest = _guests[i];
                if (guest.Room == room) Dismiss(guest, reason);
            }
        }

        private void Dismiss(Guest guest, RefusalReason reason)
        {
            _guests.Remove(guest);
            _writer.Reset();
            if (reason != RefusalReason.None) new Refusal { Reason = reason }.Write(_writer);
            _transport.Disconnect(guest.Id, reason == RefusalReason.None ? null : _buffer, _writer.ByteCount);
        }

        private void Log(uint code, string what) => _options.Log?.Invoke($"room {RoomCode.ToText(code)}: {what}");

        // ---------------- Transport events ----------------

        public void OnConnected(int peer)
        {
            if (Find(peer) == null) _guests.Add(new Guest { Id = peer });
        }

        public void OnDisconnected(int peer)
        {
            Guest? guest = Find(peer);
            if (guest == null) return;
            _guests.Remove(guest);
            guest.Room?.Events.OnDisconnected(peer);
        }

        public void OnReceived(int peer, byte[] data, int count)
        {
            Guest? guest = Find(peer);
            if (guest?.Room is Room room)
            {
                try
                {
                    room.Events.OnReceived(peer, data, count);
                }
                catch (Exception e)
                {
                    Fail(room, e);
                }
            }
            else if (guest == null || data == null || count < 1 || count > data.Length) Refused++;
            else Greet(guest, data, count);
        }

        private void Greet(Guest guest, byte[] data, int count)
        {
            _reader.Reset(data, count);
            RefusalReason reason = _hello.TryRead(_reader) ? _hello.Flaw(_wire.Fingerprint) : RefusalReason.Malformed;
            Room? room = null;
            if (reason == RefusalReason.None) room = _hello.Room != 0 ? Join(guest, out reason) : Open(guest, out reason);
            if (room == null)
            {
                Refused++;
                Dismiss(guest, reason);
                return;
            }
            guest.Room = room;
            room.Enter(guest.Id, _hello);
        }

        private Room? Join(Guest guest, out RefusalReason reason)
        {
            string? address = _transport.AddressOf(guest.Id);
            reason = RefusalReason.TooMany;
            if (_wrong.Waits(address)) return null;
            Room? room = Find(_hello.Room);
            if (room == null) _wrong.Add(address);
            reason = room == null ? RefusalReason.NoSuchRoom : room.Seat(_hello) ? RefusalReason.None : RefusalReason.RoomFull;
            return reason == RefusalReason.None ? room : null;
        }

        private Room? Open(Guest guest, out RefusalReason reason)
        {
            string? address = _transport.AddressOf(guest.Id);
            // A token is of a match, and a match has a number: the client that hears this forgets the token and asks again.
            reason = _hello.Token != 0 ? RefusalReason.SeatTaken : IsRetiring ? RefusalReason.Closing : _rooms.Count >= _options.MaxRooms ? RefusalReason.ServerFull
                : HasOpenedTooMany(address) ? RefusalReason.TooMany : RefusalReason.None;
            if (reason != RefusalReason.None) return null;
            uint code;
            do code = 1 + (uint)RandomNumberGenerator.GetInt32((int)RoomCode.Last);
            while (Find(code) != null);
            var room = new Room(_content, _transport, _options, code, _hello.Bots, _hello.Practice, (ulong)RandomNumberGenerator.GetInt32(int.MaxValue), what => Log(code, what)) { Opener = address };
            _rooms.Add(room);
            Log(code, _hello.Practice ? "opened for practice" : $"opened, {_hello.Bots} bots");
            return room;
        }

        private bool HasOpenedTooMany(string? address)
        {
            if (_options.RoomsPerAddress <= 0 || address == null) return false;
            int open = 0;
            foreach (Room room in _rooms) if (room.Opener == address) open++;
            return open >= _options.RoomsPerAddress;
        }

        private Guest? Find(int peer)
        {
            foreach (Guest guest in _guests) if (guest.Id == peer) return guest;
            return null;
        }
    }
}
