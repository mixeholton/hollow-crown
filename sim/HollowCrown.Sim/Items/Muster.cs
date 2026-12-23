using System;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// Who plays and what is known of them without seeing them, as on a scoreboard: the Claimant picked, kills, deaths
    /// and assists, and the Regalia it was last seen with. Copied, never referenced. Fixed arrays: filling it allocates nothing.
    /// </summary>
    public sealed class Muster
    {
        private readonly UnitId[] _units = new UnitId[MatchScore.MaxSeats];
        private readonly TeamId[] _teams = new TeamId[MatchScore.MaxSeats];
        private readonly string[] _claimants = new string[MatchScore.MaxSeats];
        private readonly int[] _kills = new int[MatchScore.MaxSeats], _deaths = new int[MatchScore.MaxSeats], _assists = new int[MatchScore.MaxSeats];
        private readonly RegaliaDefinition?[] _regalia = new RegaliaDefinition?[MatchScore.MaxSeats * Inventory.Slots];

        public int Count { get; private set; }
        public UnitId Unit(int seat) => _units[seat];
        public TeamId Team(int seat) => _teams[seat];
        /// <summary>The Claimant's id; "" if its unit is gone.</summary>
        public string Claimant(int seat) => _claimants[seat];
        public int Kills(int seat) => _kills[seat];
        public int Deaths(int seat) => _deaths[seat];
        public int Assists(int seat) => _assists[seat];
        public RegaliaDefinition? Regalia(int seat, int slot) => _regalia[seat * Inventory.Slots + slot];

        /// <summary>The seat of this unit; −1 if it has none.</summary>
        public int SeatOf(UnitId unit)
        {
            for (int s = 0; s < Count; s++) if (_units[s] == unit) return s;
            return -1;
        }

        public void Clear() => Count = 0;

        /// <summary>The next seat; its Regalia follows with <see cref="Hold"/>.</summary>
        public int Add(UnitId unit, TeamId team, string claimant, int kills, int deaths, int assists)
        {
            int s = Count++;
            _units[s] = unit;
            _teams[s] = team;
            _claimants[s] = claimant;
            _kills[s] = kills;
            _deaths[s] = deaths;
            _assists[s] = assists;
            Array.Clear(_regalia, s * Inventory.Slots, Inventory.Slots);
            return s;
        }

        public void Hold(int seat, int slot, RegaliaDefinition? piece) => _regalia[seat * Inventory.Slots + slot] = piece;

        /// <summary>As the server knows it: every Claimant's Regalia as the other side last saw it.</summary>
        public void Update(World world)
        {
            Clear();
            MatchScore score = world.Score;
            for (int i = 0; i < score.SeatCount; i++)
            {
                string claimant = world.Units.TryGet(score.UnitAt(i), out Unit? unit) ? unit!.Archetype : "";
                int seat = Add(score.UnitAt(i), score.TeamAt(i), claimant, score.Kills(i), score.Deaths(i), score.Assists(i));
                for (int s = 0; s < Inventory.Slots; s++) Hold(seat, s, score.Shown(i, s));
            }
        }
    }
}
