using System;
using System.IO;

namespace HollowCrown.Client
{
    /// <summary>
    /// Where one running game remembers its seats (<see cref="SeatMemory"/>). Two copies on one computer must not share it:
    /// the second would come with the first one's token and push it out of its seat. The first has the folder itself, the
    /// next a folder in it, and so on; each is held by an open file, which the system lets go of however the game ends, so
    /// that the game started again finds its own.
    /// </summary>
    public sealed class SeatFolder : IDisposable
    {
        /// <summary>Copies that are told apart; one more shares the last one's.</summary>
        public const int Copies = 10;

        private FileStream? _held;

        private SeatFolder(string folder, FileStream? held) => (Folder, _held) = (folder, held);

        public string Folder { get; }

        /// <summary>The first folder no running game has. Where nothing can be written, the folder itself: nothing is remembered there anyway.</summary>
        public static SeatFolder Take(string folder)
        {
            if (string.IsNullOrEmpty(folder)) throw new ArgumentException("a folder, please", nameof(folder));
            string own = folder;
            for (int copy = 1; copy <= Copies; copy++)
            {
                own = copy == 1 ? folder : Path.Combine(folder, "copy-" + (char)('0' + copy / 10) + (char)('0' + copy % 10));
                try
                {
                    Directory.CreateDirectory(own);
                    return new SeatFolder(own, new FileStream(Path.Combine(own, "in-use"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
                }
                catch (IOException)
                {
                    // Another game has it.
                }
                catch (UnauthorizedAccessException)
                {
                    return new SeatFolder(folder, null);
                }
            }
            return new SeatFolder(own, null);
        }

        public void Dispose()
        {
            _held?.Dispose();
            _held = null;
        }
    }
}
