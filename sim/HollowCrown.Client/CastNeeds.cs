using System;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Whether what an ability needs is there (<see cref="INeedEffect"/>), as a snapshot shows it, so that the panel can say
    /// what is missing: the server drops such a cast. A side has one of each Claimant, so any grave of it is Wilmot's.
    /// </summary>
    public sealed class CastNeeds
    {
        private readonly int _grave;

        public CastNeeds(WireContent wire) => _grave = (wire ?? throw new ArgumentNullException(nameof(wire))).ArchetypeIndex(SummonKinds.Grave);

        /// <summary>It would come up out of a grave, and there is none in its reach.</summary>
        public bool LacksGrave(Snapshot snapshot, in UnitView me, AbilityDefinition ability, int rank)
        {
            if (!(ability.Need is RiseEffect rise)) return false;
            float range = rise.Range.At(Math.Max(1, rank));
            for (int i = 0; i < snapshot.Count; i++)
            {
                ref readonly UnitView u = ref snapshot[i];
                if (u.Archetype == _grave && u.Team == me.Team && !u.IsDead && Vec2.Distance(u.Position, me.Position) <= range) return false;
            }
            return true;
        }

        /// <summary>It binds two together, and there is nobody near its caster but itself.</summary>
        public static bool LacksCompany(Snapshot snapshot, in UnitView me, AbilityDefinition ability, int rank)
        {
            if (!(ability.Need is VowEffect vow)) return false;
            float range = vow.BindRange.At(Math.Max(1, rank));
            for (int i = 0; i < snapshot.Count; i++)
            {
                ref readonly UnitView u = ref snapshot[i];
                if (u.Id == me.Id || u.Team != me.Team || u.Role != UnitRole.Claimant || u.IsDead || u.Hidden) continue;
                if (Vec2.Distance(u.Position, me.Position) <= range + BodyRadius) return false;
            }
            return true;
        }

        /// <summary>The least of a Claimant's body: that much of it counts as nearer.</summary>
        private const float BodyRadius = 0.45f;
    }
}
