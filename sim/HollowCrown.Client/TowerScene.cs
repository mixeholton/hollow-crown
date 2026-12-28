using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>How far one Bulwark reaches, for a ring on the ground.</summary>
    public struct TowerReach
    {
        public UnitId Id;
        public TeamId Team;
        public Vec2 Position;
        /// <summary>From its middle: own Claimants whose middle is within it are shot at.</summary>
        public float Reach;
        /// <summary>1 inside, falling to 0 at <see cref="TowerScene.NearMetres"/> outside.</summary>
        public float Shown;
        /// <summary>It shoots at the player's own Claimant.</summary>
        public bool Aims;
    }

    /// <summary>
    /// The reach of the Bulwarks near the player's own Claimant, of both sides, and which of them shoots at it: the
    /// first playtest had five deaths out of nine to Bulwarks and nothing on screen that said so. Only the standing ones
    /// close by, and only while it lives. No allocation after construction.
    /// </summary>
    public sealed class TowerScene
    {
        /// <summary>A ring begins to show this far outside its reach: some two seconds' walk.</summary>
        public const float NearMetres = 6f;

        private readonly ClientMatchView _view;
        private readonly float[] _reach;
        private readonly TowerReach[] _shown;

        public TowerScene(GameContent content, ClientMatchView view, UnitLooks looks)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (looks == null) throw new ArgumentNullException(nameof(looks));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _reach = new float[view.StructureCount];
            _shown = new TowerReach[view.StructureCount];
            for (int i = 0; i < _reach.Length; i++)
                if (content.Structures.TryGet(looks[view.Structure(i).Archetype].Id, out StructureDefinition? d) && d!.Attacks)
                    _reach[i] = d.Radius + d.AttackRange;
        }

        public int Count { get; private set; }
        public ref readonly TowerReach this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _shown[index];
            }
        }

        /// <summary>The place of the one that shoots at the own Claimant, or −1.</summary>
        public int Aiming { get; private set; } = -1;
        /// <summary>Where the own Claimant is drawn, of several bodies the nearest to the last of them, or to the one that shoots; meaningless with nothing shown.</summary>
        public Vec2 Own { get; private set; }

        /// <param name="units">The units of this frame, for where the own Claimant is drawn.</param>
        /// <param name="aimedAtBy"><see cref="OwnHud.AimedAtBy"/>.</param>
        public void Update(UnitScene units, UnitId own, UnitId aimedAtBy)
        {
            if (units == null) throw new ArgumentNullException(nameof(units));
            Count = 0;
            Aiming = -1;
            int me = own.IsNone ? -1 : units.Find(own);
            if (me < 0 || units[me].Dead) return;
            for (int i = 0; i < _reach.Length; i++)
            {
                if (_reach[i] <= 0f || _view.HasFallen(i)) continue;
                ref readonly Net.UnitView s = ref _view.Structure(i);
                int body = Nearest(units, own, s.Position);
                Vec2 at = units[body].Position;
                float reach = _reach[i] + units[body].Radius;
                bool aims = !aimedAtBy.IsNone && s.Id == aimedAtBy;
                float shown = aims ? 1f : Math.Clamp(1f - (Vec2.Distance(at, s.Position) - reach) / NearMetres, 0f, 1f);
                if (shown <= 0f) continue;
                if (aims || Aiming < 0) Own = at;
                if (aims) Aiming = Count;
                _shown[Count++] = new TowerReach { Id = s.Id, Team = s.Team, Position = s.Position, Reach = reach, Shown = shown, Aims = aims };
            }
        }

        private static int Nearest(UnitScene units, UnitId own, Vec2 to)
        {
            int best = -1;
            for (int i = 0; i < units.Count; i++)
                if (units[i].IsOf(own) && (best < 0 || Vec2.DistanceSquared(units[i].Position, to) < Vec2.DistanceSquared(units[best].Position, to))) best = i;
            return best;
        }
    }
}
