using HollowCrown.Net;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What the panel shows of one more body with a health of its own.</summary>
    public struct HudBody
    {
        public int Health, MaxHealth, Shield;
        public readonly float HealthShare => OwnHud.Share(Health, MaxHealth);
    }

    /// <summary>The further bodies of a Claimant whose bodies have each their own health (<see cref="Sim.Claimants.Bodies.Apart"/>).</summary>
    public sealed partial class OwnHud
    {
        private readonly HudBody[] _bodies = new HudBody[Unit.MaxBodies];

        /// <summary>How many healths there are to show: 1 for nearly everybody, and for bodies that have one together.</summary>
        public int Healths { get; private set; } = 1;

        /// <summary>The health of this body; 0 is the first, which <see cref="Health"/> says too.</summary>
        public ref readonly HudBody Body(int body) => ref _bodies[body];

        private readonly bool[] _there = new bool[Unit.MaxBodies];

        /// <summary>Whether this body (0 the first) is there to be led: a likeness only while it lasts.</summary>
        public bool IsThere(int body) => _there[body];

        private bool HasLikeness => Claimant?.Bodies?.Likeness != null && (_there[1] || _there[2]);

        private void TakeBodies(Snapshot snapshot, in UnitView first)
        {
            Healths = Claimant?.Bodies is { Apart: true, Likeness: null } bodies ? bodies.Others.Length + 1 : 1;
            _there[0] = true;
            for (int b = 1; b < _there.Length; b++) _there[b] = Claimant?.Bodies != null && OtherBodies.Find(snapshot, _wire, in first, b) >= 0;
            _bodies[0] = Of(in first);
            for (int b = 1; b < Healths; b++)
            {
                int at = OtherBodies.Find(snapshot, _wire, in first, b);
                if (at >= 0) _bodies[b] = Of(in snapshot[at]);
            }
        }

        private static HudBody Of(in UnitView v) => new HudBody { Health = v.Health, MaxHealth = v.MaxHealth, Shield = v.Shield };
    }
}
