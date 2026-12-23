using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One number over what the player hit.</summary>
    public struct ScenePop
    {
        /// <summary>Of the unit hit: where it is drawn, and once it is gone, where it last was.</summary>
        public Vec2 Position;
        public float Radius;
        public UnitId Target;
        public int Amount;
        /// <summary>What killing it paid; 0 for no kill, or none paid.</summary>
        public int Gold;
        public bool Killed;
        /// <summary>At least <see cref="HitScene.BigShare"/> of a Claimant's health at once, or its death.</summary>
        public bool Big;
        /// <summary>Seconds since it landed, up to <see cref="HitScene.PopSeconds"/>; exactly 0 in the frame it lands.</summary>
        public float Age;
    }

    /// <summary>
    /// What shows that a hit landed (docs/BLUEPRINT.md §8): every unit that loses health flashes, whoever hit it; what
    /// the player's own Claimant hit gets a number, a kill its gold; and a big hit of its own on a Claimant shakes the
    /// camera a little. All of it at the moment drawn, so a number comes as the arrow is seen to arrive. Its clock is
    /// the interpolator's, in ticks, so nothing goes on while the match stands still. No allocation after construction.
    /// </summary>
    public sealed class HitScene
    {
        public const float FlashSeconds = 0.15f;
        public const float PopSeconds = 0.8f;
        public const float ShakeSeconds = 0.2f;
        /// <summary>A hit for this share of a Claimant's whole health is big.</summary>
        public const float BigShare = 0.15f;
        public const int MaxPops = 32;

        private struct Seen
        {
            public UnitId Id;
            public int Health;
            public double HurtAt;
            public Vec2 Position;
            public float Radius;
            public UnitKind Kind;
            public int MaxHealth;
        }

        private readonly Seen[] _seen = new Seen[Snapshot.MaxUnits];
        private readonly ScenePop[] _pops = new ScenePop[MaxPops];
        private readonly double[] _landedAt = new double[MaxPops];
        private double _shakeAt = double.NegativeInfinity;
        private double _now;
        private bool _started;

        public int PopCount { get; private set; }
        public ref readonly ScenePop Pop(int index)
        {
            if ((uint)index >= (uint)PopCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _pops[index];
        }

        /// <summary>1 as a big hit lands, falling to 0.</summary>
        public float Shake { get; private set; }

        /// <summary>1 as a unit is hurt, falling to 0; 0 for one not drawn.</summary>
        public float Flash(UnitId id)
        {
            if (id.IsNone || (uint)id.Index >= (uint)_seen.Length || _seen[id.Index].Id != id) return 0f;
            return Left(_seen[id.Index].HurtAt, FlashSeconds);
        }

        /// <summary>A new session: what was shown before is not of this one.</summary>
        public void Reset()
        {
            Array.Clear(_seen, 0, _seen.Length);
            PopCount = 0;
            Shake = 0f;
            _shakeAt = double.NegativeInfinity;
            _started = false;
        }

        /// <param name="interpolator">The moment drawn.</param>
        /// <param name="units">The units of the same frame.</param>
        /// <param name="newest">The newest snapshot, for what was hit; null before there is one.</param>
        /// <param name="own">The player's Claimant.</param>
        public void Update(SnapshotInterpolator interpolator, UnitScene units, Snapshot? newest, UnitId own)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            if (units == null) throw new ArgumentNullException(nameof(units));
            Snapshot? from = interpolator.From;
            if (from == null || newest == null) return; // nothing drawn: hold
            double before = _now;
            _now = interpolator.RenderTick;
            if (_started && _now < before) Reset(); // another match, or the clock set back
            // One come out of the fog was hurt while nobody looked.
            for (int i = 0; i < units.AppearedCount; i++) _seen[units.Appeared(i).Index] = default;
            for (int i = 0; i < units.Count; i++) See(in units[i], in from[interpolator[i].Index]);

            for (int i = 0; _started && i < newest.StrikeCount; i++)
            {
                ref readonly StrikeView s = ref newest.Strike(i);
                if (s.Source == own && s.Tick > before && s.Tick <= _now) Land(in s);
            }
            _started = true;

            int kept = 0;
            for (int i = 0; i < PopCount; i++)
            {
                float age = Seconds(_now - _landedAt[i]);
                if (age >= PopSeconds) continue;
                ScenePop p = _pops[i];
                // In the frame it lands exactly 0, though the hit's tick is a little before the moment drawn.
                p.Age = _landedAt[i] > before ? 0f : age;
                ref readonly Seen at = ref _seen[p.Target.Index];
                if (at.Id == p.Target) p.Position = at.Position;
                _landedAt[kept] = _landedAt[i];
                _pops[kept++] = p;
            }
            PopCount = kept;
            Shake = Left(_shakeAt, ShakeSeconds);
        }

        private void See(in SceneUnit u, in UnitView v)
        {
            ref Seen s = ref _seen[u.Id.Index];
            if (s.Id != u.Id) s = new Seen { Id = u.Id, HurtAt = double.NegativeInfinity, Health = v.Health };
            if (v.Health < s.Health) s.HurtAt = _now;
            s.Health = v.Health;
            s.MaxHealth = v.MaxHealth;
            s.Position = u.Position;
            s.Radius = u.Radius;
            s.Kind = u.Kind;
        }

        private void Land(in StrikeView s)
        {
            ref readonly Seen at = ref _seen[s.Target.Index];
            if (at.Id != s.Target) return; // never drawn, so there is nowhere to show it
            if (PopCount == MaxPops)
            {
                Array.Copy(_pops, 1, _pops, 0, MaxPops - 1);
                Array.Copy(_landedAt, 1, _landedAt, 0, MaxPops - 1);
                PopCount--;
            }
            bool big = at.Kind == UnitKind.Claimant && (s.Killed || s.Amount >= BigShare * at.MaxHealth);
            _landedAt[PopCount] = s.Tick;
            _pops[PopCount++] = new ScenePop
            {
                Position = at.Position, Radius = at.Radius, Target = s.Target, Amount = s.Amount, Gold = s.Gold, Killed = s.Killed, Big = big,
            };
            if (big) _shakeAt = _now;
        }

        private float Left(double since, float seconds) => Math.Max(0f, 1f - Seconds(_now - since) / seconds);

        private static float Seconds(double ticks) => (float)(ticks * SimInfo.SecondsPerTick);
    }
}
