using System;
using System.IO;
using System.Threading;

namespace HollowCrown.Client
{
    /// <summary>
    /// Reads a folder's files once from end to end on a thread of its own and keeps nothing: the system has them in its
    /// memory afterwards, and whoever needs a piece later does not wait for the disk. After an install the first match
    /// waited so for each Claimant's model, in the frame in which it was made (docs/PERFORMANCE.md). A file that cannot
    /// be read is left out: the game itself will say what it lacks.
    /// </summary>
    public sealed class ReadAhead
    {
        private const int Piece = 1 << 20;

        private readonly string _folder;
        private readonly Thread _thread;
        private long _bytes;
        private int _files;

        private ReadAhead(string folder)
        {
            _folder = folder;
            _thread = new Thread(Read) { IsBackground = true, Name = "read ahead" }; // the game may end before it does
        }

        /// <summary>Begins with the files that lie in <paramref name="folder"/> itself, and returns at once.</summary>
        public static ReadAhead Begin(string folder)
        {
            var ahead = new ReadAhead(folder ?? throw new ArgumentNullException(nameof(folder)));
            ahead._thread.Start();
            return ahead;
        }

        public long Bytes => Interlocked.Read(ref _bytes);
        public int Files => Volatile.Read(ref _files);
        public bool Done => !_thread.IsAlive;

        /// <summary>Waits for it; false when it took longer.</summary>
        public bool Wait(int milliseconds) => _thread.Join(milliseconds);

        private void Read()
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(_folder);
            }
            catch (Exception e) when (IsNoFile(e))
            {
                return;
            }
            var piece = new byte[Piece];
            foreach (string file in files)
            {
                try
                {
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
                    for (int read; (read = stream.Read(piece, 0, piece.Length)) > 0;) Interlocked.Add(ref _bytes, read);
                    Interlocked.Increment(ref _files);
                }
                catch (Exception e) when (IsNoFile(e))
                {
                }
            }
        }

        private static bool IsNoFile(Exception e) => e is IOException || e is UnauthorizedAccessException;
    }
}
