using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Claimants
{
    /// <summary>Puts a Claimant into a match: level 1, full health and resource, its kit in slots 0 to 3, one skill point, a seat in the score.</summary>
    public static class ClaimantSetup
    {
        /// <summary>Spawns <paramref name="definition"/> for <paramref name="team"/> at <paramref name="at"/>, which is also where it respawns.</summary>
        public static Unit Spawn(World world, ClaimantDefinition definition, TeamId team, Vec2 at)
        {
            Unit u = world.Units.Spawn(team, at, definition.Radius);
            u.Role = UnitRole.Claimant;
            u.Archetype = definition.Id;
            u.Calling = definition.Role;
            for (int i = 0; i < definition.Stats.Length; i++)
                u.Stats.SetBase(definition.Stats[i], definition.Base[i], definition.PerLevel[i]);
            u.AutoAttack.ProjectileSpeed = definition.ProjectileSpeed;
            u.AutoAttack.WindupFraction = AutoAttack.ClaimantWindupFraction;
            u.SightRange = definition.Sight;
            u.SentenceRatio = definition.SentenceRatio;
            u.TetherLimit = definition.TetherLimit;
            u.TetherTicks = SimInfo.SecondsToTicks(definition.TetherSeconds);
            u.Peal.Ratio = definition.PealRatio;
            u.Peal.Cap = definition.PealCap;
            u.LongShot = definition.LongShot;
            u.Hide = definition.Hide;
            u.Leech = definition.Leech;
            u.Blows.Rota = definition.Blows;
            u.Plates.Most = definition.Plates;
            u.Plates.Every = SimInfo.SecondsToTicks(definition.PlateSeconds);
            u.Plates.Refill();
            u.Blade.Edge = definition.Edge;
            u.Heat.Rule = definition.Heat;
            u.Burial.Rule = definition.Burial;
            u.Talons = definition.Talons;
            u.Cask.Share = definition.CaskShare;
            u.Cask.LastsTicks = SimInfo.SecondsToTicks(definition.CaskSeconds);
            u.Spring.Share = definition.SpringShare;
            u.Spring.Reach = definition.SpringReach;
            u.Bread = definition.Bread;
            u.Pelts.Rule = definition.Pelts;
            u.Usury = definition.Usury;
            u.Roll.Rule = definition.Roll;
            u.Post.Rule = definition.Post;
            u.Round.Sooner = definition.RoundTicks;
            u.Tide.Rule = definition.Tide;
            u.Load.Carry(definition.Loading);
            u.Beat.Rule = definition.Measure;
            u.Echo.Rule = definition.Echo;
            u.Burden.Rule = definition.Burden;
            u.Gang = definition.Gang;
            u.Snares = definition.Snares;
            u.Backs = definition.Backs;
            for (int s = 0; s < definition.Abilities.Length; s++) u.Abilities.Assign(s, definition.Abilities[s]);
            for (int p = 0; p < definition.Pairs.Length; p++) u.Abilities.Assign(AbilitySlots.FirstPair + p, definition.Pairs[p]);
            u.SkillPoints = 1;
            u.RespawnPoint = at;
            u.RestoreFullHealth();
            u.RestoreFullResource();
            world.Score.Seat(u);
            if (definition.Bodies != null) AddBodies(world, definition, definition.Bodies, u);
            return u;
        }

        private static void AddBodies(World world, ClaimantDefinition definition, Bodies bodies, Unit first)
        {
            first.ShareBlows(bodies.Share, bodies.Reach);
            if (bodies.Apart) first.OwnHealth(bodies.Health);
            for (int b = 0; b < bodies.Others.Length; b++)
            {
                Unit other = world.Units.Spawn(first.Team, first.Position, bodies.Others[b].Radius);
                other.Join(first);
                other.Role = UnitRole.Claimant;
                other.Archetype = bodies.Others[b].Id;
                other.AutoAttack.ProjectileSpeed = definition.ProjectileSpeed;
                other.AutoAttack.WindupFraction = AutoAttack.ClaimantWindupFraction;
                other.SightRange = definition.Sight;
                other.ShareBlows(bodies.Likeness?.Blows ?? bodies.Share, 0f);
                if (bodies.Apart) other.OwnHealth(bodies.Others[b].Health);
                BodySystem.Bring(other);
                if (bodies.Likeness != null) other.BeLikeness(bodies.Likeness.Hurts);
            }
            first.RestoreFullHealth();
        }
    }
}
