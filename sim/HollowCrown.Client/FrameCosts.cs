using System;
using System.Globalization;
using System.Text;

namespace HollowCrown.Client
{
    /// <summary>What a frame's time goes to, in the order it is spent.</summary>
    public enum FramePart
    {
        /// <summary>What the player pressed, and what it means.</summary>
        Input,
        /// <summary>What arrived, the prediction, and what is to be drawn worked out from it.</summary>
        Match,
        Units, World, Motes, Panel, Sound,
        /// <summary>The engine's own part of drawing, on the main thread.</summary>
        Draw,
        /// <summary>Waiting until it has been drawn: the engine's other thread and the graphics card.</summary>
        Graphics,
        /// <summary>Everything else until the next frame begins: the panel's drawing, animation, the engine.</summary>
        Rest,
    }

    /// <summary>
    /// What each frame costs, part by part, over as many frames as there is room for (docs/BLUEPRINT.md §4). The caller
    /// says when a frame begins and when a part of it is over; a part may come several times in one frame. The clock is
    /// the caller's, in ticks of any length. No allocation after construction but for the report.
    /// </summary>
    public sealed class FrameCosts
    {
        public static readonly int Parts = Enum.GetValues(typeof(FramePart)).Length;

        private readonly Func<long> _clock;
        private readonly double _milliseconds;
        private readonly float[][] _spent = new float[Parts][];
        private readonly float[] _whole;
        private readonly long[] _now = new long[Parts];
        private readonly Func<long>? _memory;
        private readonly long[] _taken = new long[Parts];
        private long _begun = -1, _last, _held;

        /// <param name="capacity">Frames there is room for; later ones are not counted.</param>
        /// <param name="ticksPerSecond">Of the clock.</param>
        /// <param name="memory">Bytes of managed memory in use, to say which part takes how much; null not to ask.</param>
        public FrameCosts(int capacity, Func<long> clock, long ticksPerSecond, Func<long>? memory = null)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (ticksPerSecond < 1) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _milliseconds = 1000.0 / ticksPerSecond;
            _memory = memory;
            _whole = new float[capacity];
            for (int i = 0; i < Parts; i++) _spent[i] = new float[capacity];
        }

        /// <summary>Whole frames counted.</summary>
        public int Count { get; private set; }
        public bool IsFull => Count == _whole.Length;
        /// <summary>The last whole frame's milliseconds; 0 before there is one.</summary>
        public float Last => Count > 0 ? _whole[Count - 1] : 0f;

        /// <summary>A frame begins, and with it the one before is over: what is left of that one is <see cref="FramePart.Rest"/>.</summary>
        public void Begin()
        {
            Take(FramePart.Rest);
            long now = _clock();
            if (_begun >= 0 && !IsFull)
            {
                _now[(int)FramePart.Rest] += now - _last;
                for (int i = 0; i < Parts; i++) _spent[i][Count] = (float)(_now[i] * _milliseconds);
                _whole[Count] = (float)((now - _begun) * _milliseconds);
                Count++;
            }
            Array.Clear(_now, 0, Parts);
            _begun = _last = now;
        }

        /// <summary>The time since the last word was <paramref name="part"/>'s.</summary>
        public void Lap(FramePart part)
        {
            Take(part);
            long now = _clock();
            _now[(int)part] += now - _last;
            _last = now;
        }

        /// <summary>What was taken since the last word is this part's; what a collection gave back is nobody's.</summary>
        private void Take(FramePart part)
        {
            if (_memory == null) return;
            long held = _memory();
            if (_begun >= 0 && held > _held && !IsFull) _taken[(int)part] += held - _held;
            _held = held;
        }

        /// <summary>Bytes of managed memory this part takes in a frame, on average.</summary>
        public double Bytes(FramePart part) => Count > 0 ? _taken[(int)part] / (double)Count : 0;

        /// <summary>The milliseconds that this share of the frames (0 to 1) stays within; 0 before there are any.</summary>
        public float Whole(double share) => Within(_whole, share);
        public float Part(FramePart part, double share) => Within(_spent[(int)part], share);

        /// <summary>The same of several parts together, added up frame by frame.</summary>
        public float Together(double share, params FramePart[] parts)
        {
            var sums = new float[Count];
            foreach (FramePart part in parts)
                for (int i = 0; i < Count; i++) sums[i] += _spent[(int)part][i];
            return Within(sums, share);
        }

        /// <summary>How many of the frames took longer than this.</summary>
        public int Over(float milliseconds)
        {
            int over = 0;
            for (int i = 0; i < Count; i++) if (_whole[i] > milliseconds) over++;
            return over;
        }

        /// <summary>
        /// The slowest frames that took longer than this, worst first: how many seconds after the first frame each began, how
        /// long it took and which part took most of it.
        /// </summary>
        public string Slowest(float milliseconds, int most)
        {
            var text = new StringBuilder();
            var order = new int[Count];
            for (int i = 0; i < Count; i++) order[i] = i;
            Array.Sort(order, (a, b) => _whole[b] != _whole[a] ? _whole[b].CompareTo(_whole[a]) : a.CompareTo(b));
            for (int n = 0; n < Math.Min(most, Count) && _whole[order[n]] > milliseconds; n++)
            {
                int frame = order[n], worst = 0;
                double at = 0;
                for (int i = 0; i < frame; i++) at += _whole[i];
                for (int i = 1; i < Parts; i++) if (_spent[i][frame] > _spent[worst][frame]) worst = i;
                text.AppendFormat(CultureInfo.InvariantCulture, "  after {0:0.00} s: {1:0.0} ms, of it {2} {3:0.0}\n", at / 1000, _whole[frame], ((FramePart)worst).ToString().ToLowerInvariant(), _spent[worst][frame]);
            }
            return text.ToString();
        }

        private float Within(float[] all, double share)
        {
            if (Count == 0) return 0f;
            var sorted = new float[Count];
            Array.Copy(all, sorted, Count);
            Array.Sort(sorted);
            return sorted[Math.Clamp((int)Math.Ceiling(share * Count) - 1, 0, Count - 1)];
        }

        /// <summary>A line for the whole and one for each part: the middle frame, and what 95 and 99 of 100 stay within.</summary>
        public string Report()
        {
            var text = new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture, "{0} frames; ms        p50     p95     p99     max   bytes\n", Count);
            double all = 0;
            for (int i = 0; i < Parts; i++) all += Bytes((FramePart)i);
            Line(text, "whole", _whole, all);
            for (int i = 0; i < Parts; i++) Line(text, ((FramePart)i).ToString().ToLowerInvariant(), _spent[i], Bytes((FramePart)i));
            return text.ToString();
        }

        private void Line(StringBuilder text, string name, float[] all, double bytes) => text.AppendFormat(CultureInfo.InvariantCulture,
            "  {0,-12}  {1,7:0.000} {2,7:0.000} {3,7:0.000} {4,7:0.000} {5,7:0}\n", name, Within(all, 0.5), Within(all, 0.95), Within(all, 0.99), Within(all, 1), bytes);
    }
}
