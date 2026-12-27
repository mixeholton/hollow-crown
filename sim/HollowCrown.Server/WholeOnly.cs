using System;
using System.Net;
using LiteNetLib.Layers;

namespace HollowCrown.Server
{
    /// <summary>
    /// Lets no pieces of messages in. The library puts big messages together, and keeps room for all of one from its first
    /// piece on, for as long as the connection lasts: a few such pieces a second would fill the server's memory. Nothing
    /// a game says to the server is bigger than one datagram; what the server says may be.
    /// </summary>
    public sealed class WholeOnly : PacketLayerBase
    {
        /// <summary>In a packet's first byte, by the library: its kind in the lower five bits, and at the top whether it is a piece.</summary>
        private const byte Kind = 0x1F, Piece = 0x80, Merged = 13;

        public WholeOnly() : base(0) { }

        public override void ProcessInboundPacket(ref IPEndPoint endPoint, ref byte[] data, ref int length)
        {
            if (!IsWhole(new ReadOnlySpan<byte>(data, 0, length))) length = 0;
        }

        public override void ProcessOutBoundPacket(ref IPEndPoint endPoint, ref byte[] data, ref int offset, ref int length) { }

        /// <summary>A merged datagram holds others, each after its length in two bytes; none of those is merged itself.</summary>
        public static bool IsWhole(ReadOnlySpan<byte> datagram)
        {
            if (datagram.Length == 0 || (datagram[0] & Piece) != 0) return false;
            if ((datagram[0] & Kind) != Merged) return true;
            for (int at = 1; at + 2 < datagram.Length;)
            {
                int size = datagram[at] | datagram[at + 1] << 8;
                byte first = datagram[at + 2];
                if ((first & Piece) != 0 || (first & Kind) == Merged) return false;
                at += 2 + size;
            }
            return true;
        }
    }
}
