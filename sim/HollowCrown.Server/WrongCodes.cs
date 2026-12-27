using System.Collections.Generic;

namespace HollowCrown.Server
{
    /// <summary>
    /// The codes each address had wrong in its last minute. There are 3.2 million of them, so whoever may try only ten a
    /// minute does not find a stranger's match by trying.
    /// </summary>
    internal sealed class WrongCodes
    {
        private const double Seconds = 60;
        private readonly Dictionary<string, (int Count, double Since)> _of = new Dictionary<string, (int, double)>();
        private readonly List<string> _over = new List<string>();
        private readonly int _most;
        private double _now;

        /// <param name="most">In one minute; 0: as many as they like.</param>
        public WrongCodes(int most) => _most = most;

        /// <summary>Whether it had too many wrong and must wait: then not even a right one is told from a wrong one.</summary>
        public bool Waits(string? address) => _most > 0 && address != null && _of.TryGetValue(address, out var wrong) && wrong.Count >= _most;

        public void Add(string? address)
        {
            if (_most <= 0 || address == null) return;
            _of[address] = _of.TryGetValue(address, out var wrong) ? (wrong.Count + 1, wrong.Since) : (1, _now);
        }

        public void Tick(double seconds)
        {
            _now += seconds;
            if (_of.Count == 0) return;
            _over.Clear();
            foreach (KeyValuePair<string, (int Count, double Since)> wrong in _of) if (_now - wrong.Value.Since >= Seconds) _over.Add(wrong.Key);
            foreach (string address in _over) _of.Remove(address);
        }
    }
}
