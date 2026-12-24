using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Spells;

namespace HollowCrown.Client
{
    /// <summary>
    /// The shelf of spells in the shop: the player's role, what it has in its two places, what suits its role, and which
    /// place the next spell goes to. Part of <see cref="OwnHud"/>. No Unity, no allocation per update.
    /// </summary>
    public sealed class OwnSpells
    {
        private readonly SpellCatalogue _spells;
        private readonly int[] _held = new int[SpellCatalogue.Places];
        private ClaimantRole _role;
        private bool _known;

        internal OwnSpells(SpellCatalogue spells)
        {
            _spells = spells;
            Clear();
        }

        public int Count => _spells.Count;
        public AbilityDefinition this[int spell] => _spells[spell];

        /// <summary>Which spell is in this place; −1 for none.</summary>
        public int Held(int place) => _held[place];

        /// <summary>The place the next spell goes to: the one the player picked, or else the first that is empty.</summary>
        public int Place { get; private set; }

        /// <summary>The places hold different spells than before, or another one is picked.</summary>
        public int Version { get; private set; }

        /// <summary>The place a spell is in; −1 for none.</summary>
        public int PlaceOf(int spell) => System.Array.IndexOf(_held, spell);

        /// <summary>The role the player plays; null while it is not known.</summary>
        public ClaimantRole? Role => _known ? _role : (ClaimantRole?)null;

        /// <summary>
        /// Whether another role may be taken: only where the shop is open, and not with a piece of the hunt in hand, which
        /// is made for the hunter alone and is sold first.
        /// </summary>
        public bool MayServe { get; private set; }

        /// <summary>It is one of the two that suit the player's role.</summary>
        public bool IsAdvised(int spell)
        {
            for (int p = 0; _known && p < _held.Length; p++) if (_spells.Advised(_role, p) == spell) return true;
            return false;
        }

        /// <summary>The next spell goes here.</summary>
        public void Pick(int place)
        {
            if (place < 0 || place >= _held.Length || place == Place) return;
            Place = place;
            Version++;
        }

        internal void Clear()
        {
            System.Array.Fill(_held, -1);
            _known = MayServe = false;
            Place = 0;
            Version++;
        }

        internal void Update(ClaimantDefinition? me, ClaimantPrivate own, OwnShop shop)
        {
            bool known = me != null, may = known && shop.IsOpen && !shop.HoldsHunt;
            bool other = known != _known || own.Calling != _role || may != MayServe, filled = false;
            _known = known;
            _role = own.Calling;
            MayServe = may;
            for (int p = 0; p < _held.Length; p++)
            {
                int now = own.Spells[p] - 1;
                if (now == _held[p]) continue;
                filled |= p == Place && _held[p] < 0;
                _held[p] = now;
                other = true;
            }
            if (other) Version++;
            if (filled && System.Array.IndexOf(_held, -1) is int empty && empty >= 0) Pick(empty);
        }
    }
}
