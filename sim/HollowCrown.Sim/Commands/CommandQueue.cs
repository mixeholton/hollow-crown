namespace HollowCrown.Sim.Commands
{
    /// <summary>
    /// Commands waiting for the next tick, in arrival order. Fixed capacity: a flood of commands is dropped
    /// and counted rather than allowed to grow memory or crash the server.
    /// </summary>
    public sealed class CommandQueue
    {
        private readonly Command[] _items;

        public CommandQueue(int capacity)
        {
            _items = new Command[capacity];
        }

        /// <summary>Commands currently waiting.</summary>
        public int Count { get; private set; }

        /// <summary>Commands lost to a full queue since the match started.</summary>
        public long Dropped { get; private set; }

        /// <summary>Commands the command system refused (dead unit, bad data) since the match started.</summary>
        public long Rejected { get; private set; }

        /// <summary>Adds a command for the next tick. Returns false (and counts it) if the queue is full.</summary>
        public bool Enqueue(in Command command)
        {
            if (Count == _items.Length)
            {
                Dropped++;
                return false;
            }
            _items[Count++] = command;
            return true;
        }

        /// <summary>The <paramref name="index"/>-th waiting command, in arrival order (read-only: replays record them).</summary>
        public ref readonly Command this[int index] => ref _items[index];

        /// <summary>Empties the queue. The match empties the world's own queue each step; call this only on a queue you made.</summary>
        public void Clear() => Count = 0;

        internal void CountRejected() => Rejected++;
    }
}
