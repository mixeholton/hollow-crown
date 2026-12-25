using System;
using System.Collections.Generic;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Setup
{
    /// <summary>Makes two whole teams of what the players chose.</summary>
    public static class Lineup
    {
        private const ulong Stream = 0x11e09;

        /// <summary>The roles a team wants filled, the one it can do without last (docs/BLUEPRINT.md §6.1: without a Mid the hunter takes the middle lane).</summary>
        private static readonly ClaimantRole[] Wanted = { ClaimantRole.Mid, ClaimantRole.Carry, ClaimantRole.Solo, ClaimantRole.Support, ClaimantRole.Jungle };

        /// <summary>
        /// The match with everybody the players chose in the seat they chose in, whatever their role, and in every seat
        /// left empty (null) somebody of the whole roster, drawn by the seed: of the seat's own role if the team has nobody
        /// of it yet, else of one it lacks. Nobody is in a match twice.
        /// </summary>
        /// <exception cref="ArgumentException">Teams of unlike or impossible size, a name nobody has, or one chosen twice.</exception>
        public static MatchConfig Fill(GameContent content, ulong seed, IReadOnlyList<string?> team1, IReadOnlyList<string?> team2)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (team1.Count != team2.Count) throw new ArgumentException("both teams have the same number of seats");
            ClaimantRole[] seats = Roles(content, team1.Count);
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (IReadOnlyList<string?> team in new[] { team1, team2 })
                foreach (string? id in team)
                {
                    if (id == null) continue;
                    content.Claimants.Get(id); // throws for a name nobody has
                    if (!taken.Add(id)) throw new ArgumentException($"{id} is chosen twice");
                }
            var random = new Pcg32(seed, Stream);
            return new MatchConfig { Seed = seed, Team1 = Filled(content, random, seats, team1, taken), Team2 = Filled(content, random, seats, team2, taken) };
        }

        private static ClaimantRole[] Roles(GameContent content, int size)
        {
            IReadOnlyList<string> standard = MatchConfig.Standard(size).Team1;
            var roles = new ClaimantRole[size];
            for (int i = 0; i < size; i++) roles[i] = content.Claimants.Get(standard[i]).Role;
            return roles;
        }

        private static string[] Filled(GameContent content, Pcg32 random, ClaimantRole[] seats, IReadOnlyList<string?> chosen, HashSet<string> taken)
        {
            var team = new string?[seats.Length];
            var have = new HashSet<ClaimantRole>();
            for (int i = 0; i < team.Length; i++)
                if ((team[i] = chosen[i]) is string id) have.Add(content.Claimants.Get(id).Role);
            for (int i = 0; i < team.Length; i++)
                if (team[i] == null && have.Add(seats[i])) team[i] = Draw(content, random, seats[i], taken);
            foreach (ClaimantRole role in Wanted)
            {
                int open = Array.IndexOf(team, null);
                if (open < 0) break;
                if (Array.IndexOf(seats, role) >= 0 && have.Add(role)) team[open] = Draw(content, random, role, taken);
            }
            return team!;
        }

        private static string Draw(GameContent content, Pcg32 random, ClaimantRole role, HashSet<string> taken)
        {
            var free = new List<string>();
            for (int i = 0; i < content.Claimants.Count; i++)
                if (content.Claimants[i].Role == role && !taken.Contains(content.Claimants[i].Id)) free.Add(content.Claimants[i].Id);
            if (free.Count == 0) throw new ArgumentException($"nobody is left for a {role}");
            string id = free[random.NextInt(free.Count)];
            taken.Add(id);
            return id;
        }
    }
}
