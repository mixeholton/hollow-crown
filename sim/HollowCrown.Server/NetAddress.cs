using System;
using System.Net;
using System.Net.Sockets;

namespace HollowCrown.Server
{
    /// <summary>
    /// Whom an address stands for, to count what one household asks of a public server. With IPv4 that is the address, which
    /// a whole home shares; with IPv6 the first half of it, for a home has all of the second to itself.
    /// </summary>
    public static class NetAddress
    {
        /// <summary>Null for this computer itself, which is nobody to be counted.</summary>
        public static string? Of(IPAddress address)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            if (IPAddress.IsLoopback(address)) return null;
            if (address.AddressFamily != AddressFamily.InterNetworkV6) return address.ToString();
            byte[] bytes = address.GetAddressBytes();
            Array.Clear(bytes, 8, 8);
            return new IPAddress(bytes) + "/64";
        }
    }
}
