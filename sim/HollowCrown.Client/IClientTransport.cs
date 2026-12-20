namespace HollowCrown.Client
{
    /// <summary>
    /// What a <see cref="ClientSession"/> needs from the network: send bytes to the server, reliably or not. The
    /// transport calls back with <see cref="ClientSession.OnConnected"/>, <see cref="ClientSession.OnReceived"/> and
    /// <see cref="ClientSession.OnDisconnected"/>, on the thread that runs the session.
    /// </summary>
    public interface IClientTransport
    {
        /// <summary>Sends the first <paramref name="count"/> bytes; the transport copies them before returning.</summary>
        void Send(byte[] data, int count, bool reliable);
    }
}
