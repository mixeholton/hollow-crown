using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;

namespace HollowCrown.Client
{
    /// <summary>What would become of the click that casts.</summary>
    public enum AimState : byte
    {
        /// <summary>Nothing is being aimed.</summary>
        None,
        /// <summary>It goes off, there.</summary>
        Ready,
        /// <summary>Too far: the Claimant walks into reach first.</summary>
        TooFar,
        /// <summary>Not now: not learned, cooling down, no resource, or silenced.</summary>
        NotNow,
        /// <summary>Nothing under the cursor that it may be cast on.</summary>
        NoTarget,
    }

    /// <summary>
    /// What an aimed ability would touch, to draw on the ground before it is cast: how far it reaches, and a circle, a
    /// bar or both where it lands. Read from the ability's own effects at its rank, the same numbers the server hits
    /// with, so the picture cannot say one thing and the rules do another: a body is hit if any part of it is inside.
    /// Metres, in the sim's plane. Of a dash, where it ends on open ground: walls stop it sooner.
    /// </summary>
    public struct AimPicture
    {
        public AimState State;
        /// <summary>The caster's place, and how far from it the ability reaches; 0 for one that goes any way it is aimed.</summary>
        public Vec2 From;
        public float Reach;
        /// <summary>A circle; of radius 0 when there is none.</summary>
        public Vec2 Centre;
        public float Radius;
        /// <summary>A bar from one point to another; of width 0 when there is none.</summary>
        public Vec2 BarFrom, BarTo;
        public float BarWidth;
        /// <summary>The bar's ends are round, half its width further out: a missile's way, or a body's.</summary>
        public bool BarRound;

        /// <summary>An ability aimed at a spot on the ground or a way to go.</summary>
        /// <param name="rank">From 1; an ability not learned yet is drawn as at its first.</param>
        /// <param name="body">The caster's radius, for a dash.</param>
        public static AimPicture At(AbilityDefinition ability, int rank, Vec2 self, float body, Vec2 ground)
        {
            if (ability == null) throw new ArgumentNullException(nameof(ability));
            rank = Math.Max(1, rank);
            Targeting targeting = ability.Targeting;
            Vec2 way = ground - self;
            float far = way.Length;
            var p = new AimPicture { State = AimState.Ready, From = self, Centre = ground };
            if (targeting.Type == TargetingType.Point)
            {
                p.Reach = targeting.Range < HudText.AcrossTheMap ? targeting.Range : 0f;
                if (far > targeting.Range + CastRules.RangeTolerance) p.State = AimState.TooFar;
            }
            if (far <= 0f) return p; // on the very spot: which way it goes is the server's to say
            way *= 1f / far;
            for (int i = 0; i < ability.Effects.Count; i++)
            {
                switch (ability.Effects[i])
                {
                    case IAreaEffect e when e.Area.Shape == AreaShape.Circle: p.Circle(e.Area.Radius); break;
                    case IAreaEffect e when e.Area.Shape == AreaShape.Line: p.Bar(self, self + way * e.Area.Length, e.Area.Width, false); break;
                    case SpawnAreaEffect e when e.UnderCaster: break; // under his own feet: nothing to aim
                    case SpawnAreaEffect e: p.Circle(e.Radius.At(rank)); break;
                    case GlyphEffect e: p.Circle(e.Radius.At(rank)); break;
                    case SummonEffect e when SummonKinds.Stands(e.Kind) && e.Kind != SummonKind.Doll && e.Count.At(rank) <= 1f: p.Circle(SummonKinds.Radius(e.Kind)); break; // a ring of them comes with what strikes in it
                    case RevealEffect e: p.Circle(e.Radius.At(rank)); break;
                    case SpawnProjectileEffect e: // a fan: as wide as it is at its end
                        p.Bar(self, self + way * e.Range.At(rank), e.Width.At(rank) + (e.Count - 1) * e.Fan * e.Range.At(rank), true);
                        break;
                    case RaiseWallEffect e:
                        Vec2 half = new Vec2(-way.Y, way.X) * (e.Length.At(rank) * 0.5f);
                        p.Bar(ground - half, ground + half, e.Thickness.At(rank), false);
                        break;
                    case StepEffect e: // no bar: nothing is run through, it is only where it ends
                        p.Reach = e.Distance.At(rank);
                        p.Centre = far <= p.Reach ? ground : self + way * p.Reach;
                        p.Circle(body);
                        break;
                    case FerryEffect e: // what it strikes on its way is wider than the boat
                        if (!(p.BarWidth > 0f)) p.Bar(self, self + way * e.Distance.At(rank), 2f * body, true);
                        break;
                    case DashEffect e:
                        // Beyond its reach the Claimant walks there first: then it starts from the edge of it.
                        Vec2 start = p.State == AimState.TooFar ? ground - way * targeting.Range : self;
                        float distance = e.Distance.At(rank);
                        if (e.Mode == DashMode.UpToPoint) distance = Math.Min(distance, Vec2.Distance(start, ground));
                        p.Bar(start, start + way * distance, 2f * body, true);
                        break;
                }
            }
            return p;
        }

        /// <summary>An ability aimed at a unit: its reach, and a ring round the one under the cursor if it may be cast on it.</summary>
        /// <param name="radius">The unit's, or 0 for no unit.</param>
        public static AimPicture On(float range, Vec2 self, Vec2 target, float radius)
        {
            var p = new AimPicture { State = AimState.NoTarget, From = self, Reach = range, Centre = target, Radius = radius };
            if (radius > 0f) p.State = Vec2.Distance(self, target) - radius > range + CastRules.RangeTolerance ? AimState.TooFar : AimState.Ready;
            return p;
        }

        private void Circle(float radius) => Radius = Math.Max(Radius, radius);

        private void Bar(Vec2 from, Vec2 to, float width, bool round) => (BarFrom, BarTo, BarWidth, BarRound) = (from, to, width, round);
    }
}
