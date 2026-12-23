using System;
using System.Collections.Generic;
using HollowCrown.Sim.Items;

namespace HollowCrown.Client
{
    /// <summary>One piece in a buying tree.</summary>
    public struct TreeNode
    {
        public RegaliaDefinition Piece;
        /// <summary>The place in the tree of what it goes into; −1 for the piece itself.</summary>
        public int Parent;
        /// <summary>0 for the piece itself, 1 for its parts, 2 for theirs.</summary>
        public int Row;
        /// <summary>Its middle, counted in pieces of the lowest row from the left.</summary>
        public float Column;
        /// <summary>Held already, and not counted for another piece of the tree.</summary>
        public bool Held;
        /// <summary>What it goes into is held: nothing left to do.</summary>
        public bool Done;
        /// <summary>The gold still to pay for it, with all it is made of; 0 once held.</summary>
        public int Left;
    }

    /// <summary>
    /// What an expensive piece is made of, down to the parts one can buy first, with what is held ticked off by the
    /// shop's own rule (<see cref="Shop.PriceFor(ReadOnlySpan{RegaliaDefinition}, RegaliaDefinition, out int)"/>).
    /// </summary>
    public static class RegaliaTree
    {
        /// <summary>The most pieces side by side, and rows, a tree of the content may have (ContentTests).</summary>
        public const int MostColumns = 5, MostRows = 3;

        /// <summary>Writes the tree of <paramref name="piece"/> into <paramref name="nodes"/>: each piece before its parts.</summary>
        /// <returns>How many columns it takes.</returns>
        public static int Write(RegaliaDefinition piece, ReadOnlySpan<RegaliaDefinition?> held, List<TreeNode> nodes)
        {
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            if (nodes == null) throw new ArgumentNullException(nameof(nodes));
            nodes.Clear();
            int taken = 0, columns = 0;
            Add(piece, -1, 0, false, held, nodes, ref taken, ref columns);
            return columns;
        }

        private static int Add(RegaliaDefinition piece, int parent, int row, bool done, ReadOnlySpan<RegaliaDefinition?> held, List<TreeNode> nodes, ref int taken, ref int columns)
        {
            int at = nodes.Count;
            var node = new TreeNode { Piece = piece, Parent = parent, Row = row, Done = done };
            node.Held = parent >= 0 && !done && Take(piece, held, ref taken);
            nodes.Add(node);
            int from = columns, left = piece.Cost;
            float first = 0f, last = 0f;
            for (int c = 0; c < piece.Components.Length; c++)
            {
                int part = Add(piece.Components[c], at, row + 1, done || node.Held, held, nodes, ref taken, ref columns);
                left -= piece.Components[c].Cost - nodes[part].Left;
                last = nodes[part].Column;
                if (c == 0) first = last;
            }
            if (piece.Components.Length == 0) columns++;
            node.Column = piece.Components.Length == 0 ? from : (first + last) / 2f;
            node.Left = node.Held || done ? 0 : left;
            nodes[at] = node;
            return at;
        }

        private static bool Take(RegaliaDefinition piece, ReadOnlySpan<RegaliaDefinition?> held, ref int taken)
        {
            for (int s = 0; s < held.Length; s++)
            {
                if ((taken & (1 << s)) != 0 || held[s] != piece) continue;
                taken |= 1 << s;
                return true;
            }
            return false;
        }
    }
}
