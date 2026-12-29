using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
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
        private readonly bool[] _there = { true, true, true };

        /// <summary>1 for nearly everybody.</summary>
        public int BodyCount { get; private set; } = 1;

        /// <summary>0 all of them, 1 the first, 2 the second, 3 the third, as <see cref="Sim.Commands.Command.Body"/> has it.</summary>
        public int Led { get; private set; }

        /// <summary>Whether an order now is for this body (0 the first); never for whoever has only one.</summary>
        public bool Leads(int body) => IsSplit && body < BodyCount && _there[body] && (Led == 0 || Led == body + 1);

        /// <summary>Whether there is more than one to lead: with likenesses, only while one of them is there.</summary>
        public bool IsSplit
        {
            get
            {
                for (int b = 1; b < BodyCount; b++) if (_there[b]) return true;
                return false;
            }
        }

        /// <summary>From all to the second alone, for the first is where the eye is; then on, from body to body, past those that are not there.</summary>
        public void LeadOther()
        {
            if (!IsSplit) return;
            int next = Led == 0 ? 1 : Led;
            do next = next % BodyCount + 1; while (!_there[next - 1]);
            Led = next;
        }

        /// <summary>Which are there; a likeness that is gone while it was led leaves the clicks to all.</summary>
        private void Look(UnitScene scene)
        {
            for (int b = 1; b < _there.Length; b++) _there[b] = !_comeAndGo || OtherBodies.Find(scene, Me, b) >= 0;
            if (Led > 1 && !_there[Led - 1]) Led = 0;
        }

        private bool _comeAndGo;

        public void LeadAll() => Led = 0;

        /// <summary>
        /// What the camera keeps to: the body led; when it is all, the middle between those furthest apart, so that all are to be
        /// seen. Null while the first is not drawn.
        /// </summary>
        public Vec2? Followed(UnitScene scene)
        {
            int first = scene.Find(Me);
            if (first < 0) return null;
            Vec2 low = scene[first].Position, high = low;
            for (int b = 1; b < BodyCount; b++)
            {
                int at = OtherBodies.Find(scene, Me, b);
                if (at < 0) continue;
                Vec2 place = scene[at].Position;
                if (Led == b + 1) return place;
                if (Led == 0) (low, high) = (new Vec2(Math.Min(low.X, place.X), Math.Min(low.Y, place.Y)), new Vec2(Math.Max(high.X, place.X), Math.Max(high.Y, place.Y)));
            }
            return (low + high) * 0.5f;
        }

        private void Count(ClaimantDefinition? who)
        {
            BodyCount = who?.Bodies == null ? 1 : who.Bodies.Others.Length + 1;
            _comeAndGo = who?.Bodies?.Likeness != null;
            _share = who?.Bodies?.Share ?? 1f;
            if (BodyCount == 1) Led = 0;
        }

        /// <summary>The place in the scene of the body that casts this, from which its reach is measured; −1 if it is not there.</summary>
        private int Caster(UnitScene scene, AbilityDefinition? ability) => ability == null || ability.Body == 0 ? scene.Find(Me) : OtherBodies.Find(scene, Me, ability.Body);
    }
}
