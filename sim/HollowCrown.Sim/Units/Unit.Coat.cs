using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>The Duke's passive: a blow is worth so much more for each other body of his at the same enemy, from another side. The default is none.</summary>
    public readonly struct Ganging
    {
        public readonly float Each, Within;

        public Ganging(float each, float within) => (Each, Within) = (each, within);

        public bool IsAny => Each > 0f;
    }

    /// <summary>
    /// The Duke's coat: while it is on, his other bodies are in it and nowhere else (<see cref="IsAway"/>), and the first strikes
    /// with the whole of the attack damage.
    /// </summary>
    public sealed partial class Unit
    {
        /// <summary>From two sides: at least so far apart, as the cosine of 70 degrees.</summary>
        private const float OtherSide = 0.342f;

        public Ganging Gang { get; internal set; }

        /// <summary>The tick on which the coat bursts open; 0 while it is off.</summary>
        public long CoatUntil { get; private set; }
        /// <summary>For how long it was put on. Only told, so not hashed.</summary>
        public long CoatLasts { get; private set; }

        /// <summary>Where Mags's magpie sits; false when it is on her shoulder, or she is somebody else.</summary>
        public bool TryMagpie(out Vec2 at)
        {
            bool sits = _pool.TryGet(Echo.Bird, out Unit? bird) && !bird.IsDead;
            at = sits ? bird!.Position : default;
            return sits;
        }

        /// <summary>How many of its other bodies stand at this one too, each on another side than it.</summary>
        internal int Others(Unit target)
        {
            int count = 0;
            Vec2 mine = (Position - target.Position).Normalized;
            for (int b = 0; b < MaxBodies; b++)
            {
                if (!(BodyAt(b) is Unit body) || body == this || body.IsDead || body.EdgeDistanceTo(target) > _whole.Gang.Within) continue;
                Vec2 its = (body.Position - target.Position).Normalized;
                if (mine.X * its.X + mine.Y * its.Y <= OtherSide) count++;
            }
            return count;
        }

        internal void PutOnCoat(long now, long lasts)
        {
            (CoatUntil, CoatLasts) = (now + lasts, lasts);
            for (int b = 1; b < MaxBodies; b++)
            {
                if (!(BodyAt(b) is Unit body) || body._isAway) continue;
                body._isAway = true;
                body.DeathProcessed = false; // the death system clears up after it
            }
        }

        /// <summary>They tumble out, to either side of the first.</summary>
        internal void TakeOffCoat()
        {
            LoseCoat();
            for (int b = 1; b < BodyCount; b++) BodySystem.Bring(BodyAt(b)!);
        }

        /// <summary>The coat is gone, and the others are bodies again, wherever they were.</summary>
        private void LoseCoat()
        {
            if (CoatUntil == 0) return;
            CoatUntil = 0;
            for (int b = 1; b < MaxBodies; b++)
                if (BodyAt(b) is Unit body) (body._isAway, body.DeathProcessed) = (false, false);
        }
    }
}
