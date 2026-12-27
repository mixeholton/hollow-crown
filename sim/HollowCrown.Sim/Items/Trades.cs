using System;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// What a Claimant has bought and sold since it came to the shop, the newest last, so that a wrong click can be
    /// undone (docs/BLUEPRINT.md §13): before each trade the six slots are noted as they stand, and undoing puts them
    /// back so, grown as far as they had. Forgotten as soon as anything has come of it: a cast, a blow given or taken,
    /// something used up where it was bought, another role, or a step out of the shop. Beyond <see cref="Most"/> the oldest is forgotten.
    /// </summary>
    public sealed class Trades
    {
        public const int Most = 8;

        private struct Noted
        {
            public RegaliaDefinition? Piece;
            public ModifierSource Source;
            public int Grown;
            public long Since;
        }

        private readonly Noted[] _slots = new Noted[Most * Inventory.Slots];
        private readonly RegaliaDefinition?[] _pieces = new RegaliaDefinition?[Most];
        private readonly bool[] _sales = new bool[Most];
        private readonly int[] _paid = new int[Most];

        public int Count { get; private set; }
        /// <summary>The piece the last trade was about; null when there is nothing to undo.</summary>
        public RegaliaDefinition? Last => Count == 0 ? null : _pieces[Count - 1];
        /// <summary>The last trade was a sale.</summary>
        public bool WasSale => Count > 0 && _sales[Count - 1];
        /// <summary>What the last trade cost; less than nothing for a sale.</summary>
        public int Paid => Count == 0 ? 0 : _paid[Count - 1];

        /// <summary>Everything in it for the state hash, one number after another.</summary>
        internal void Tell(Action<long> write)
        {
            write(Count);
            for (int t = 0; t < Count; t++)
            {
                write(_pieces[t]!.Index);
                write(_sales[t] ? 1 : 0);
                write(_paid[t]);
                for (int s = 0; s < Inventory.Slots; s++)
                {
                    ref Noted n = ref _slots[t * Inventory.Slots + s];
                    write(n.Piece?.Index ?? -1);
                    write(n.Source.Value);
                    write(n.Grown);
                    write(n.Since);
                }
            }
        }

        internal void Forget() => Count = 0;

        /// <summary>Notes the slots as they stand, before a trade about <paramref name="piece"/>.</summary>
        internal void Begin(Inventory held, RegaliaDefinition piece, bool sale)
        {
            if (Count == Most)
            {
                Count--;
                Array.Copy(_slots, Inventory.Slots, _slots, 0, Count * Inventory.Slots);
                Array.Copy(_pieces, 1, _pieces, 0, Count);
                Array.Copy(_sales, 1, _sales, 0, Count);
                Array.Copy(_paid, 1, _paid, 0, Count);
            }
            for (int s = 0; s < Inventory.Slots; s++)
                _slots[Count * Inventory.Slots + s] = new Noted { Piece = held[s], Source = held.SourceAt(s), Grown = held.Grown(s), Since = held.HeldSince(s) };
            _pieces[Count] = piece;
            _sales[Count] = sale;
            _paid[Count++] = 0;
        }

        /// <summary>What the trade begun last came to.</summary>
        internal void Settle(int paid) => _paid[Count - 1] = paid;

        /// <summary>Puts the slots back as they were before the last trade, and the gold; false if there is none, or the gold is no longer there.</summary>
        internal bool Undo(Unit unit)
        {
            if (Count == 0 || unit.Gold + Paid < 0) return false;
            unit.Gold += Paid;
            Count--;
            Inventory held = unit.Regalia;
            for (int s = 0; s < Inventory.Slots; s++)
            {
                ref Noted was = ref _slots[Count * Inventory.Slots + s];
                if (held.SourceAt(s).Value == was.Source.Value) continue; // untouched by the trade: it may have grown since
                if (held[s] != null)
                {
                    unit.Stats.RemoveSource(held.SourceAt(s));
                    held.Take(s);
                }
                if (was.Piece == null) continue;
                held.Put(s, was.Piece, was.Source, was.Since);
                held.SetGrown(s, was.Grown);
                RegaliaGrowth.Wear(unit, was.Piece, was.Source, was.Grown);
            }
            unit.ClampHealth();
            return true;
        }
    }
}
