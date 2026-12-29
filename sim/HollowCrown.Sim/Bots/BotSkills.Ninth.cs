using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>How the bots play Ingram, Tibb, Alard and Barnaby.</summary>
    public static partial class BotSkills
    {
        /// <summary>So much further than a target the flood must reach before Alard would rather be quick.</summary>
        private const float ReachToSpare = 1.5f;

        /// <summary>Alard turns his tide to the flood for one he does not reach, and to the ebb for one who is near; true of whatever turns nothing.</summary>
        private static bool SuitsTheTide(BotSelf me, AbilityDefinition def, in Sighting target)
        {
            if (def.Effects.Count == 0 || !(def.Effects[0] is TurnTideEffect)) return true;
            float gap = Vec2.Distance(me.Position, target.Position) - target.Radius;
            return me.IsFlood ? gap < me.Reach - ReachToSpare : gap > me.Reach;
        }

        private static FerryEffect? Ferry(AbilityDefinition def)
        {
            for (int i = 0; i < def.Effects.Count; i++) if (def.Effects[i] is FerryEffect ferry) return ferry;
            return null;
        }

        /// <summary>
        /// Barnaby puts out towards an enemy only with company: with everybody, or with a friend who does not reach that enemy
        /// from where he is. True of whatever ferries nobody.
        /// </summary>
        private static bool HasFare(BotContext context, BotSelf me, AbilityDefinition def, int rank, in Sighting target, ref Vec2 aim)
        {
            FerryEffect? ferry = Ferry(def);
            if (ferry == null) return true;
            int friend = NearestAlliedClaimant(context.Perception, me, ferry.Within);
            if (friend < 0) return false;
            if (ferry.Most > 1) return true;
            Sighting fare = context.Perception[friend];
            if (Vec2.Distance(fare.Position, target.Position) - target.Radius <= fare.AttackRange) return false;
            Vec2 way = target.Position - me.Position;
            if (way.Length > ferry.Distance.At(rank)) aim = me.Position + way.Normalized * ferry.Distance.At(rank); // part of the way is some use too
            return true;
        }

        /// <summary>With less of its health than this, himself struck just now or a friend beside him, Barnaby crosses to safety, if an enemy is so near.</summary>
        private const float CrossesBelow = 0.4f, TooNear = 4f;

        /// <summary>Barnaby takes whoever is in trouble away from the enemy, himself too. True if he did.</summary>
        public static bool TryCrossAway(BotContext context, BotSelf me)
        {
            if (me.Casting) return false;
            for (int slot = 0; slot < AbilitySlots.Ultimate; slot++)
            {
                if (!me.IsAble(slot, context.Tick) || !(Ferry(me.Abilities[slot].Definition!) is { } ferry)) continue;
                int foe = NearestEnemyClaimant(context.Perception, me.Team, me.Position, TooNear);
                if (foe < 0) return false;
                int friend = NearestAlliedClaimant(context.Perception, me, ferry.Within);
                bool trouble = (HealthShare(me) < CrossesBelow && WasStruck(me, context.Tick)) || (friend >= 0 && HealthShare(context.Perception[friend]) < CrossesBelow);
                if (!trouble) return false;
                Vec2 away = me.Position - context.Perception[foe].Position;
                if (!(away.LengthSquared > 0f)) return false;
                context.Commands.Enqueue(Command.Cast(me.Id, slot, me.Position + away.Normalized * ferry.Distance.At(me.Abilities[slot].Rank), UnitId.None));
                return true;
            }
            return false;
        }

        /// <summary>
        /// Tibb goes from door to door: when he has just been to <paramref name="target"/>, a Levy or a beast, and reaches
        /// another of its side as it stands, he strikes that one. A Claimant he stays with.
        /// </summary>
        private static Sighting NextDoor(BotContext context, BotSelf me, in Sighting target)
        {
            if (me.Visited != target.Id || target.Role == UnitRole.Claimant) return target;
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < context.Perception.Count; i++)
            {
                Sighting u = context.Perception[i];
                if (u.Id == target.Id || !u.Visible || u.IsInvulnerable || u.Team != target.Team || u.Role != target.Role) continue;
                float gap = Vec2.Distance(me.Position, u.Position) - u.Radius;
                if (gap > me.Reach || u.Health >= least) continue;
                (best, least) = (i, u.Health);
            }
            return best < 0 ? target : context.Perception[best];
        }
    }
}
