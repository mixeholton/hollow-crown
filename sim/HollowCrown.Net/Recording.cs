using System;
using System.IO;
using HollowCrown.Sim.Replays;

namespace HollowCrown.Net
{
    /// <summary>
    /// Server to client, reliable, once the match is over and never before (it tells where everybody was): the match's
    /// replay file, for the player to keep. A byte for the kind of message, then the file as it is (some 90 KB for a 5v5).
    /// </summary>
    public static class Recording
    {
        /// <summary>No match's file comes near it; a longer message is no recording.</summary>
        public const int MaxBytes = 1 << 20;

        /// <summary>The message, or null for a file too long to send.</summary>
        public static byte[]? Pack(Replay replay)
        {
            if (replay == null) throw new ArgumentNullException(nameof(replay));
            using var stream = new MemoryStream();
            stream.WriteByte((byte)MessageType.Recording);
            replay.Write(stream);
            return stream.Length > MaxBytes ? null : stream.ToArray();
        }

        /// <summary>The file in a message; null when there is none. What is in it is for <see cref="Replay.Read"/> to judge.</summary>
        public static byte[]? Unpack(byte[] data, int count)
        {
            if (data == null || count < 2 || count > data.Length || count > MaxBytes || data[0] != (byte)MessageType.Recording) return null;
            var file = new byte[count - 1];
            Buffer.BlockCopy(data, 1, file, 0, file.Length);
            return file;
        }
    }
}
