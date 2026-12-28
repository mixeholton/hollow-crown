using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Whom of a Claimant with several bodies (<see cref="Bodies"/>) the clicks are for. At first all of them; one key goes from
    /// body to body, another goes back to all. Abilities are not asked: each is done by the body it belongs to, whoever is led.
    /// </summary>
    public sealed partial class PlayerControls
    {
        private float _share = 1f;

        /// <summary>1 for nearly everybody.</summary>
        public int BodyCount { get; private set; } = 1;

        /// <summary>0 all of them, 1 the first, 2 the second, 3 the third, as <see cref="Sim.Commands.Command.Body"/> has it.</summary>
        public int Led { get; private set; }

        /// <summary>Whether an order now is for this body (0 the first); never for whoever has only one.</summary>
        public bool Leads(int body) => BodyCount > 1 && body < BodyCount && (Led == 0 || Led == body + 1);

        /// <summary>From all to the second alone, for the first is where the eye is; then on, from body to body.</summary>
        public void LeadOther()
        {
            if (BodyCount > 1) Led = Led == 0 ? 2 : Led % BodyCount + 1;
        }

        public void LeadAll() => Led = 0;

        /// <summary>Whom the camera keeps to: the body led, the first when it is all or that one is not to be seen.</summary>
        public UnitId Followed(UnitScene scene)
        {
            int at = Led > 1 ? OtherBodies.Find(scene, Me, Led - 1) : -1;
            return at >= 0 ? scene[at].Id : Me;
        }

        private void Count(ClaimantDefinition? who)
        {
            BodyCount = who?.Bodies == null ? 1 : who.Bodies.Others.Length + 1;
            _share = who?.Bodies?.Share ?? 1f;
            if (BodyCount == 1) Led = 0;
        }

        /// <summary>The place in the scene of the body that casts this, from which its reach is measured; −1 if it is not there.</summary>
        private int Caster(UnitScene scene, AbilityDefinition? ability) => ability == null || ability.Body == 0 ? scene.Find(Me) : OtherBodies.Find(scene, Me, ability.Body);
    }
}
