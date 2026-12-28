using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What the view shows of an order before it is given: whom a click would hit, and the aim.</summary>
    public sealed partial class PlayerControls
    {
        /// <summary>Whom a click would hit now, to mark before it is made, by its place in the scene; −1 for nobody.</summary>
        public int Meant(UnitScene scene, bool onGround, Vec2 ground, Vec2 lean, Func<StatId, float>? mine = null)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            int me = scene.Find(Me);
            if (!onGround || me < 0 || scene[me].Dead) return -1;
            AbilityDefinition? ability = Ability(Aiming);
            if (ability == null)
            {
                int foe = Pointing.At(scene, ground, lean, Team, TargetFilter.Enemy, Me);
                if (foe >= 0) return foe;
                int own = Deniable(scene, ground, lean);
                return own >= 0 && (AimingAttackMove || Dies(scene, own, mine)) ? own : -1;
            }
            return ability.Targeting.Type == TargetingType.Unit ? Pointing.At(scene, ground, lean, Team, ability.Targeting.Filter, Me) : -1;
        }

        /// <summary>
        /// What to draw for the aim, if there is one, with things where they are drawn now: the pointer over
        /// <paramref name="ground"/>, and the own panel for the ability's rank and whether it could go off. An
        /// attack-move being aimed shows only where it would go. Nothing without a pointer on the ground, for the fallen
        /// or for a Claimant not in the scene.
        /// </summary>
        public AimPicture Aim(UnitScene scene, OwnHud hud, bool onGround, Vec2 ground, Vec2 lean = default)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            int mine = Caster(scene, Ability(Aiming));
            if (mine < 0 || scene[mine].Dead || !onGround || !ground.IsFinite) return default;
            Vec2 self = scene[mine].Position;
            if (AimingAttackMove) return new AimPicture { State = AimState.Ready, From = self, Centre = ground, Radius = AttackMoveSpot };
            AbilityDefinition? ability = Ability(Aiming);
            if (ability == null) return default;

            AimPicture picture;
            if (ability.Targeting.Type == TargetingType.Unit)
            {
                int at = Pointing.At(scene, ground, lean, Team, ability.Targeting.Filter, Me);
                bool fits = at >= 0;
                picture = AimPicture.On(ability.Targeting.Range, self, fits ? scene[at].Position : ground, fits ? scene[at].Radius : 0f);
            }
            else picture = AimPicture.At(ability, hud.Ability(Aiming).Rank, self, scene[mine].Radius, ground);
            if (hud.Ability(Aiming).State != AbilityState.Ready) picture.State = AimState.NotNow;
            return picture;
        }

        /// <summary>The own Levy under the pointer that may be denied (<see cref="Denying"/>), by its place in the scene; −1 for none.</summary>
        private int Deniable(UnitScene scene, Vec2 ground, Vec2 lean)
        {
            int at = Pointing.At(scene, ground, lean, Team, TargetFilter.Ally, Me);
            return at >= 0 && scene[at].Kind == UnitKind.Levy && scene[at].Health <= Denying.Below ? at : -1;
        }

        private bool Dies(UnitScene scene, int at, Func<StatId, float>? mine) =>
            mine != null && LastHit.Kills(in scene[at], in scene.Looks[scene[at].Archetype], mine, _share);
    }
}
