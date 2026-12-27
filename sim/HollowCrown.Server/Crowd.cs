using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;

namespace HollowCrown.Server
{
    /// <summary>
    /// Who is connected from where, so that one household cannot take a public server for itself: so many connections from one
    /// address, and so many datagrams from one connection. A game sends 30 a second; one that hung for a while
    /// sends what it held back all at once, and that is allowed.
    /// </summary>
    public sealed class Crowd
    {
        /// <summary>Datagrams a second that a connection may go on sending.</summary>
        public const int PerSecond = 100;
        /// <summary>And how far it may be over that before it is dropped.</summary>
        public const int Over = 500;

        private sealed class Guest
        {
            public string? Address;
            public long Heard;
            public long Over;
        }

        private readonly Dictionary<int, Guest> _guests = new Dictionary<int, Guest>();
        private readonly int _perAddress;
        private readonly Func<IPAddress, string?> _addressOf;
        private readonly Func<long> _seconds;
        private long _checked;

        /// <param name="perAddress">Connections from one address at once; 0: as many as it likes.</param>
        /// <param name="addressOf">Whom an address stands for (<see cref="NetAddress.Of"/>); null for nobody to be counted.</param>
        /// <param name="seconds">The time, in whole seconds.</param>
        public Crowd(int perAddress, Func<IPAddress, string?>? addressOf = null, Func<long>? seconds = null)
        {
            if (perAddress < 0) throw new ArgumentOutOfRangeException(nameof(perAddress));
            _perAddress = perAddress;
            _addressOf = addressOf ?? NetAddress.Of;
            _seconds = seconds ?? (() => Stopwatch.GetTimestamp() / Stopwatch.Frequency);
            _checked = _seconds();
        }

        /// <summary>Connections turned away for their address, or dropped for what they sent.</summary>
        public int TurnedAway { get; private set; }

        public bool HasRoomFor(IPAddress address)
        {
            string? from = _addressOf(address);
            if (_perAddress == 0 || from == null) return true;
            int here = 0;
            foreach (Guest guest in _guests.Values) if (guest.Address == from) here++;
            if (here < _perAddress) return true;
            TurnedAway++;
            return false;
        }

        public void Enter(int peer, IPAddress address) => _guests[peer] = new Guest { Address = _addressOf(address) };

        public void Leave(int peer) => _guests.Remove(peer);

        public string? AddressOf(int peer) => _guests.TryGetValue(peer, out Guest? guest) ? guest.Address : null;

        /// <summary>True once a second: then ask <see cref="IsFlood"/> of every connection.</summary>
        public bool IsDue()
        {
            long now = _seconds();
            if (now == _checked) return false;
            _checked = now;
            return true;
        }

        /// <param name="heard">Datagrams from it so far.</param>
        public bool IsFlood(int peer, long heard)
        {
            if (!_guests.TryGetValue(peer, out Guest? guest)) return false;
            guest.Over = Math.Max(0, guest.Over + heard - guest.Heard - PerSecond);
            guest.Heard = heard;
            if (guest.Over <= Over) return false;
            TurnedAway++;
            return true;
        }
    }
}
