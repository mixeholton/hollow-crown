using System;
using System.Globalization;
using System.Text;

namespace HollowCrown.Client
{
    /// <summary>What was measured against what it may be (docs/BLUEPRINT.md §4): a line for each, and whether all held.</summary>
    public sealed class Budgets
    {
        private readonly StringBuilder _lines = new StringBuilder();

        public int Count { get; private set; }
        public int Over { get; private set; }
        /// <summary>All held, and there was something to hold.</summary>
        public bool Held => Count > 0 && Over == 0;

        /// <param name="most">Still held at exactly this. A value that is no number is over.</param>
        public void Add(string name, double value, double most, string unit)
        {
            bool held = value <= most;
            Count++;
            if (!held) Over++;
            _lines.AppendFormat(CultureInfo.InvariantCulture, "  {0}  {1}: {2:0.##} of {3:0.##} {4}\n", held ? "held" : "OVER", name, value, most, unit);
        }

        /// <summary>The lines, and the last one by itself: <c>BUDGETS: PASS</c> or <c>BUDGETS: FAIL</c>.</summary>
        public string Report() => _lines + (Held ? "BUDGETS: PASS\n" : "BUDGETS: FAIL\n");
    }
}
