using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>Where a bot belongs: its lane, its fountain and the way to the enemy Throne.</summary>
    public sealed class LaneSeat
    {
        public Lane Lane { get; }
        /// <summary>The Claimant's role (a jungler clears its camps between fights, if its profile jungles).</summary>
        public Claimants.ClaimantRole Role { get; }
        public Vec2 Fountain { get; }
        public float FountainRadius { get; }
        public Vec2 EnemyThrone { get; }
        /// <summary>The base is within this of the fountain, m.</summary>
        public const float BaseReach = 24f;
        /// <summary>The enemy's fountain, which burns; nowhere without one.</summary>
        private readonly TeamSpawn? _burning;
        /// <summary>The Claimant it plays, and who says what to buy for it (<see cref="BotShopping"/>); null: it buys nothing.</summary>
        public string Claimant { get; }
        public BuildAdvisor? Advisor { get; }
        /// <summary>Where it sets a candle or a trap down as it comes by: the middle of every bush.</summary>
        public IReadOnlyList<Vec2> Hideouts { get; }
        private readonly bool _reverse;

        public LaneSeat(TeamId team, Lane lane, TeamSpawn fountain, Vec2 enemyThrone, Claimants.ClaimantRole role = Claimants.ClaimantRole.Mid,
            string claimant = "", BuildAdvisor? advisor = null, IReadOnlyList<Vec2>? hideouts = null, TeamSpawn? burning = null)
        {
            Hideouts = hideouts ?? Array.Empty<Vec2>();
            Claimant = claimant;
            Advisor = advisor;
            Lane = lane;
            Role = role;
            _reverse = team == TeamId.Team2;
            Fountain = fountain.Position;
            FountainRadius = fountain.Radius;
            EnemyThrone = enemyThrone;
            _burning = burning;
        }

        /// <summary>Whether <paramref name="at"/> is in the enemy's fountain, or so near that one who strikes there comes into it.</summary>
        public bool Burns(Vec2 at) => _burning is { } f && Vec2.Distance(at, f.Position) <= f.Radius + 0.5f;

        public bool AtFountain(BotSelf me) => Vec2.DistanceSquared(me.Position, Fountain) <= FountainRadius * FountainRadius;

        /// <summary>
        /// Just behind the allied Levy of its lane that is nearest the enemy Throne; with no Levy out, the lane's
        /// second waypoint from home (by the outer Bulwark).
        /// </summary>
        public Vec2 Rally(TeamPerception seen, BotSelf me) => Rally(seen, me, Lane);

        /// <summary>The same for any <paramref name="lane"/>: just behind its allied Levy nearest the enemy Throne.</summary>
        public Vec2 Rally(TeamPerception seen, BotSelf me, Lane lane)
        {
            int front = -1;
            float frontDistance = float.MaxValue;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (u.Team != me.Team || u.Brain != BrainKind.Levy || u.Lane != lane) continue;
                float d = Vec2.DistanceSquared(u.Position, EnemyThrone);
                if (d < frontDistance)
                {
                    frontDistance = d;
                    front = i;
                }
            }
            if (front < 0) return Outside(lane);
            Vec2 at = seen[front].Position;
            Vec2 back = Fountain - at;
            return back.LengthSquared > 0f ? at + back.Normalized * 2f : at;
        }

        /// <summary>The first bend of <paramref name="lane"/> that is out of its own base.</summary>
        public Vec2 Outside(Lane lane)
        {
            int i = 1;
            while (i < lane.Waypoints.Length - 1 && Vec2.Distance(LanePoint(lane, i), Fountain) < BaseReach) i++;
            return LanePoint(lane, i);
        }

        public Vec2 LanePoint(int index) => LanePoint(Lane, index);

        /// <summary>Waypoint <paramref name="index"/> of <paramref name="lane"/>, counted from its own base.</summary>
        public Vec2 LanePoint(Lane lane, int index)
        {
            Vec2[] points = lane.Waypoints;
            if (index >= points.Length) index = points.Length - 1;
            return _reverse ? points[points.Length - 1 - index] : points[index];
        }
    }
}
