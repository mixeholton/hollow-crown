using System;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Client
{
    /// <summary>
    /// The shop's search (the owner's wish of 2026-12-30): a piece is found by its name, by what it is for, and by what it
    /// gives and does, in the words of its own lines and in those that players of other games would type.
    /// </summary>
    public sealed class ShopSearch
    {
        private readonly string[] _said;

        public ShopSearch(OwnShop shop)
        {
            if (shop == null) throw new ArgumentNullException(nameof(shop));
            _said = new string[shop.Count];
            for (int i = 0; i < _said.Length; i++) _said[i] = Said(shop[i].Definition);
            Count = _said.Length;
        }

        public SearchLine Line { get; } = new SearchLine();
        /// <summary>The next letter typed is meant for it.</summary>
        public bool IsOpen { get; private set; }
        /// <summary>How many pieces are found; all while nothing is typed.</summary>
        public int Count { get; private set; }
        /// <summary>Counts what changed, for whoever draws it.</summary>
        public int Version { get; private set; }

        public bool Shows(int piece) => Line.Finds(_said[piece]);

        /// <summary>"3 of 67 pieces"; "" while nothing is typed.</summary>
        public string Says => Line.Text.Length == 0 ? "" : Count == 0 ? "No piece is like that" : $"{Count} of {_said.Length} pieces";

        /// <summary>A press on the bar: it hears what is typed, and begins anew.</summary>
        public void Open()
        {
            IsOpen = true;
            Line.Clear();
            Refresh();
        }

        /// <summary>It hears no more; what was typed stands, unless it is to go.</summary>
        public void Close(bool clear)
        {
            IsOpen = false;
            if (clear) Line.Clear();
            Refresh();
        }

        public void Type(char letter)
        {
            if (IsOpen && Line.Type(letter)) Refresh();
        }

        public void Erase()
        {
            if (IsOpen && Line.Erase()) Refresh();
        }

        private void Refresh()
        {
            Count = 0;
            for (int i = 0; i < _said.Length; i++) if (Shows(i)) Count++;
            Version++;
        }

        private static string Said(RegaliaDefinition piece)
        {
            string uses = ShopText.Uses(piece);
            return ChooseText.Searchable(HudText.Name(piece.Id), uses, uses.Replace(" ", "").Replace("-", "").Replace(",", " "), piece.Kind.ToString(),
                HudText.Stats(piece), HudText.Growth(piece), Also(piece));
        }

        /// <summary>What else a player may call it.</summary>
        private static string Also(RegaliaDefinition piece)
        {
            string also = (RegaliaUses.Of(piece) & RegaliaUse.LifeSteal) != 0 ? "vampirism healthsteal healthstealing lifestealing " : "";
            foreach (StatId stat in piece.FlatStats) also += Also(stat);
            foreach (StatId stat in piece.PercentStats) also += Also(stat);
            return also;
        }

        private static string Also(StatId stat) => stat switch
        {
            StatId.AttackDamage => "ad ",
            StatId.AbilityPower => "ap magic ",
            StatId.AbilityHaste => "cooldown cdr ",
            StatId.Resist => "magic mr ",
            StatId.MaxHealth => "hp ",
            StatId.HealthRegen => "regen ",
            StatId.ResourceRegen => "regen ",
            StatId.MoveSpeed => "movement ",
            _ => "",
        };
    }
}
