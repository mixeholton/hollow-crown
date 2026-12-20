namespace HollowCrown.Server
{
    /// <summary>
    /// What the server needs from the network: send bytes to a connection, reliably or not, and drop one. Peers are
    /// the transport's own connection numbers. The transport calls back into <see cref="MatchServer"/> with
    /// <see cref="MatchServer.OnConnected"/>, <see cref="MatchServer.OnReceived"/> and
    /// <see cref="MatchServer.OnDisconnected"/>, on the same thread that calls <see cref="MatchServer.Tick"/>.
    /// </summary>
    public interface IServerTransport
    {
        /// <summary>
        /// The largest message the unreliable channel carries to <paramref name="peer"/> in one datagram (links
        /// differ: the transport finds each one's MTU); anything bigger goes reliable.
        /// </summary>
        int MaxUnreliableBytes(int peer);

        /// <summary>Sends the first <paramref name="count"/> bytes; the transport copies them before returning.</summary>
        void Send(int peer, byte[] data, int count, bool reliable);

        /// <summary>Drops the connection, sending <paramref name="data"/> (a refusal) as its last message if given.</summary>
        void Disconnect(int peer, byte[]? data, int count);
    }
}
