namespace HollowCrown.Server
{
    /// <summary>What the network tells whoever serves its connections: the choosing first, then the match.</summary>
    public interface IServerEvents
    {
        void OnConnected(int peer);
        void OnDisconnected(int peer);
        /// <summary>The bytes are the transport's: read before returning, or copied.</summary>
        void OnReceived(int peer, byte[] data, int count);
    }

    /// <summary>
    /// What the server needs from the network: send bytes to a connection, reliably or not, and drop one. Peers are
    /// the transport's own connection numbers. The transport calls back into <see cref="IServerEvents"/>, on the same
    /// thread that calls <see cref="MatchServer.Tick"/>.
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

        /// <summary>Whose connection it is, as <see cref="NetAddress"/> says it; null for nobody to be counted.</summary>
        string? AddressOf(int peer) => null;

        /// <summary>Drops the connection, sending <paramref name="data"/> (a refusal) as its last message if given.</summary>
        void Disconnect(int peer, byte[]? data, int count);
    }
}
