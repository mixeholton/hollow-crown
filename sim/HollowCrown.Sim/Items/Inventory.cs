using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// A Claimant's six Regalia slots, and the draught it is under. Each piece's stats are modifiers under that slot's
    /// own source.
    /// </summary>
    public sealed class Inventory
    {
        public const int Slots = 6;

        private readonly RegaliaDefinition?[] _items = new RegaliaDefinition?[Slots];
        private readonly ModifierSource[] _sources = new ModifierSource[Slots];
        private readonly int[] _grown = new int[Slots];
        private readonly long[] _heldSince = new long[Slots];

        public RegaliaDefinition? this[int slot] => _items[slot];
        internal System.ReadOnlySpan<RegaliaDefinition?> AsSpan() => _items;
        public ModifierSource SourceAt(int slot) => _sources[slot];
        /// <summary>How often the piece in this slot has grown.</summary>
        public int Grown(int slot) => _grown[slot];
        /// <summary>The tick the piece in this slot was bought.</summary>
        public long HeldSince(int slot) => _heldSince[slot];
        internal void SetGrown(int slot, int grown) => _grown[slot] = grown;

        /// <summary>What was bought and sold and can still be undone; null before the first trade.</summary>
        public Trades? Trades { get; private set; }
        internal Trades KeepTrades() => Trades ??= new Trades();

        /// <summary>The draught that works on it; null for none.</summary>
        public RegaliaDefinition? Draught { get; private set; }
        public ModifierSource DraughtSource { get; private set; }
        /// <summary>The tick it ends.</summary>
        public long DraughtUntil { get; private set; }
        public long DraughtTicks(long tick) => Draught == null ? 0 : System.Math.Max(0, DraughtUntil - tick);

        internal void Drink(RegaliaDefinition? draught, ModifierSource source, long until)
        {
            Draught = draught;
            DraughtSource = source;
            DraughtUntil = until;
        }

        /// <summary>From this tick on it may rally again (<see cref="Healing"/>); until that one it still does.</summary>
        public long RallyReadyAt { get; private set; }
        public long RallyUntil => RallyReadyAt - Healing.RallyEveryTicks + Healing.RallyTicks;
        /// <summary>The share of max health this rally gives in all.</summary>
        public float RallyShare { get; private set; }

        internal void Rally(float share, long tick) =>
            (RallyShare, RallyReadyAt) = (share, tick + Healing.RallyEveryTicks);

        private readonly long[] _bitesFrom = new long[Slots];
        /// <summary>From this tick on the piece in this slot may bite again (<see cref="Biting"/>).</summary>
        public long BitesFrom(int slot) => _bitesFrom[slot];
        /// <summary>Whether it bites now; if so not again for so long, but for what else is struck in this tick.</summary>
        internal bool Bite(int slot, long every, long tick)
        {
            if (tick < _bitesFrom[slot] && _bitesFrom[slot] - every != tick) return false;
            _bitesFrom[slot] = tick + every;
            return true;
        }

        /// <summary>From this tick on what grows with duels may grow again (<see cref="RegaliaGrowth"/>).</summary>
        public long DuelReadyAt { get; internal set; }
        /// <summary>It holds a piece that grows with duels.</summary>
        internal bool Duels
        {
            get
            {
                for (int i = 0; i < Slots; i++) if (_items[i] is { Grows: GrowsWith.Duels }) return true;
                return false;
            }
        }

        public static bool IsValidSlot(int slot) => slot >= 0 && slot < Slots;

        public int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Slots; i++) if (_items[i] != null) n++;
                return n;
            }
        }

        /// <summary>True if any slot holds <paramref name="regalia"/>.</summary>
        public bool Holds(RegaliaDefinition regalia)
        {
            for (int i = 0; i < Slots; i++) if (_items[i] == regalia) return true;
            return false;
        }

        internal void Put(int slot, RegaliaDefinition regalia, ModifierSource source, long tick)
        {
            _items[slot] = regalia;
            _sources[slot] = source;
            _grown[slot] = 0;
            _heldSince[slot] = tick;
            _bitesFrom[slot] = 0;
        }

        internal void Take(int slot)
        {
            _items[slot] = null;
            _sources[slot] = default;
            _grown[slot] = 0;
            _heldSince[slot] = 0;
            _bitesFrom[slot] = 0;
        }

        internal void Clear()
        {
            for (int i = 0; i < Slots; i++) Take(i);
            Drink(null, default, 0);
            (RallyShare, RallyReadyAt) = (0f, 0);
            DuelReadyAt = 0;
            Trades?.Forget();
        }
    }
}
