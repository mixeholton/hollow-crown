using System;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What throws motes about, and how many.</summary>
    public sealed partial class MoteScene
    {
        public const int Wax = 0xE8DCC0, Bone = 0xD8CFB8, Rubble = 0xA39A86, Dust = 0x6E685C, Candle = 0xFFB454, Mending = 0xDDE8A8, Smoulder = 0x4A4650, Canvas = 0xD9CDB2, Paint = 0xAE6490;
        /// <summary>Health that comes back in one frame shows from this share of the whole.</summary>
        public const float MendShare = 0.04f;
        /// <summary>A burst has at most so many, however wide.</summary>
        public const int MostInABurst = 64;

        private struct Known
        {
            public UnitId Id;
            public int Health, Level;
            public bool Dead;
            public UnitKind Kind;
            public Vec2 Position;
            public float Radius, Height;
        }

        private struct Flown
        {
            public int Slot;
            public EffectLook Look;
            public Vec2 Position;
            public float Radius;
        }

        private readonly Known[] _known = new Known[Snapshot.MaxUnits];
        private Flown[] _flown = new Flown[Snapshot.MaxProjectiles], _flying = new Flown[Snapshot.MaxProjectiles];
        private int _flownCount;

        // ------------------------------------------------------------ units

        private void Units(UnitScene units, SnapshotInterpolator interpolator, Snapshot from, bool quiet)
        {
            for (int i = 0; i < units.GoneCount; i++)
            {
                ref Known k = ref _known[units.Gone(i).Index];
                if (k.Id != units.Gone(i)) continue;
                if (units.GoneFell(i) && !quiet && IsNear(k.Position))
                {
                    if (k.Kind == UnitKind.Claimant) Tears(in k);
                    else Falls(in k);
                }
                k = default;
            }
            for (int i = 0; i < units.Count; i++)
            {
                ref readonly SceneUnit u = ref units[i];
                ref readonly UnitView v = ref from[interpolator[i].Index];
                ref Known k = ref _known[u.Id.Index];
                Known was = k;
                k = new Known
                {
                    Id = u.Id, Health = v.Health, Level = u.Level, Dead = u.Dead, Kind = u.Kind, Position = u.Position, Radius = u.Radius,
                    Height = units.Looks[u.Archetype].Height,
                };
                if (was.Id != u.Id || quiet || !IsNear(u.Position)) continue;
                if (u.Dead) { if (!was.Dead) Falls(in k); }
                else if (was.Dead || (u.Kind == UnitKind.Claimant && u.Level > was.Level)) Rises(in k);
                else if (v.Health < was.Health) Hurt(in k, (was.Health - v.Health) / Math.Max(1f, v.MaxHealth));
                else if (v.Health - was.Health >= MendShare * v.MaxHealth) Mends(in k);
            }
        }

        private void Hurt(in Known k, float share)
        {
            int most = k.Kind == UnitKind.Claimant ? 14 : k.Kind == UnitKind.Levy ? 4 : 9;
            int count = Math.Min(most, 2 + (int)(share * 40f));
            for (int i = 0; i < count; i++) Chip(in k, 1f);
        }

        /// <summary>A piece knocked off a body: wax of a Levy, bone of a monster, stone of a wall, sparks of a Claimant's armor.</summary>
        private void Chip(in Known k, float force)
        {
            Vec2 way = Way();
            Vec2 at = k.Position + way * (k.Radius * 0.7f);
            float height = Math.Min(k.Height, 2.6f) * Between(0.35f, 0.8f);
            switch (k.Kind)
            {
                case UnitKind.Claimant: Throw(Matter.Iron, EffectLooks.AttackColour, at, height, way, 0.8f * force); break;
                case UnitKind.Structure: Throw(Matter.Stone, Rubble, at, height, way, force); break;
                case UnitKind.Monster: Throw(Matter.Splinter, Bone, at, height, way, force); break;
                default: Throw(Matter.Splinter, Wax, at, height, way, 0.7f * force, 0.8f); break;
            }
        }

        private void Falls(in Known k)
        {
            bool wall = k.Kind == UnitKind.Structure, claimant = k.Kind == UnitKind.Claimant;
            int chips = wall ? 48 : k.Kind == UnitKind.Levy ? 6 : 16;
            for (int i = 0; i < chips; i++) Chip(in k, wall ? 1.5f : 1.1f);
            int clouds = wall ? 14 : claimant ? 6 : k.Kind == UnitKind.Levy ? 1 : 5;
            for (int i = 0; i < clouds; i++) Cloud(wall ? Dust : Smoulder, k.Position + Way() * (k.Radius * Chance()), Between(0.2f, 0.6f * k.Height), wall ? 2.2f : 0.9f, wall ? 1.6f : 1f);
            if (!claimant) return;
            // The candle goes out: what light was in him leaves upwards.
            for (int i = 0; i < 18; i++) Throw(Matter.Light, EffectLooks.AttackColour, k.Position + Way() * (0.5f * Chance()), Between(0.3f, 1.6f), Way(), 0.6f, 1f, 1.4f);
        }

        /// <summary>A likeness that is gone, where a Claimant would lie: it was canvas, and comes apart in scraps of it, from head to foot.</summary>
        private void Tears(in Known k)
        {
            for (int i = 0; i < 34; i++)
            {
                Vec2 way = Way();
                bool flakes = i % 3 == 0;
                Throw(flakes ? Matter.Petal : Matter.Splinter, flakes ? Paint : Canvas, k.Position + way * (k.Radius * Chance()), k.Height * Between(0.1f, 0.95f), way, Between(0.3f, 0.8f), 0.75f, 1.3f);
            }
            for (int i = 0; i < 4; i++) Cloud(Dust, k.Position + Way() * (k.Radius * Chance()), Between(0.3f, 0.7f * k.Height), 0.8f, 0.8f);
        }

        /// <summary>Back from the dead, or a level higher: a ring of light goes up round him.</summary>
        private void Rises(in Known k)
        {
            for (int i = 0; i < 28; i++)
            {
                Vec2 way = Way();
                Add(new SceneMote
                {
                    Shape = MoteShape.Spark, Colour = Candle, Position = k.Position + way * (k.Radius + 0.35f), Height = Between(0f, 0.5f),
                    Climb = Between(1.6f, 4.2f), Drag = 1.2f, Size = Between(0.22f, 0.42f), Life = Between(0.6f, 1.1f),
                });
            }
            Flash(Candle, k.Position, 0.8f, 3f);
        }

        private void Mends(in Known k)
        {
            for (int i = 0; i < 9; i++)
            {
                Vec2 way = Way();
                Throw(Matter.Light, Mending, k.Position + way * k.Radius, Between(0.2f, 1f), way, 0.3f);
            }
        }

        // ------------------------------------------------------------ missiles

        private void Shots(FieldScene field, bool quiet)
        {
            int j = 0;
            for (int i = 0; i < field.ShotCount; i++)
            {
                ref readonly SceneShot s = ref field.Shot(i);
                // Both lists go by slot.
                while (j < _flownCount && _flown[j].Slot < s.Slot) Breaks(in _flown[j++], quiet);
                if (j < _flownCount && _flown[j].Slot == s.Slot) j++; // the server hands its slots out in turn, so it is the same one
                _flying[i] = new Flown { Slot = s.Slot, Look = s.Look, Position = s.Position, Radius = s.Radius };
                if (IsNear(s.Position)) Trail(in s);
            }
            while (j < _flownCount) Breaks(in _flown[j++], quiet);
            (_flown, _flying) = (_flying, _flown);
            _flownCount = field.ShotCount;
        }

        private static bool IsAttack(EffectLook look) => look.Ability.Length == 0;

        private void Trail(in SceneShot s)
        {
            bool attack = IsAttack(s.Look);
            for (int n = Of(attack ? (s.Radius >= FieldScene.StructureMissileRadius ? 45f : 9f) : 80f); n > 0; n--)
            {
                Vec2 behind = s.Way * (-Chance() * 18f * _seconds) + Way() * (s.Radius * Chance());
                Throw(s.Look.Matter, s.Look.Colour, s.Position + behind, BreastHeight + Between(-0.15f, 0.15f), Way(), 0.25f, 0.8f, 0.7f);
            }
        }

        /// <summary>It struck, or came to the end of its way.</summary>
        private void Breaks(in Flown f, bool quiet)
        {
            if (quiet || !IsNear(f.Position)) return;
            bool attack = IsAttack(f.Look), heavy = !attack || f.Radius >= FieldScene.StructureMissileRadius;
            Matter matter = f.Look.Matter;
            for (int n = attack ? heavy ? 10 : 3 : 18; n > 0; n--) Throw(matter, f.Look.Colour, f.Position, BreastHeight, Way(), attack ? 0.7f : 1.1f);
            if (heavy && MatterLook.Of(matter).Shines) Flash(f.Look.Colour, f.Position, BreastHeight, 1.8f);
        }

        // ------------------------------------------------------------ casts and circles

        private void Casts(CastScene casts)
        {
            for (int i = 0; i < casts.Count; i++)
            {
                ref readonly SceneCast c = ref casts[i];
                if (!IsNear(c.Centre)) continue;
                if (c.Age < 0f) Gathers(in c);
                else if (c.Age < _seconds) Bursts(in c); // since the last frame
            }
        }

        /// <summary>While it winds up, light runs in from its edge, or the dark does.</summary>
        private void Gathers(in SceneCast c)
        {
            float rim = Math.Max(c.Radius, 1.1f);
            EffectLook look = _looks[c.Ability];
            bool dark = look.Matter == Matter.Soot; // no light in that
            for (int n = Of(Math.Min(70f, 24f + 8f * c.Radius)); n > 0; n--) Drawn(dark ? MoteShape.Smoke : MoteShape.Spark, look.Colour, c.Centre, rim, dark ? 0.9f : 0.26f);
        }

        /// <summary>Runs from an edge towards the middle and is gone before it gets there.</summary>
        private void Drawn(MoteShape shape, int colour, Vec2 middle, float rim, float size)
        {
            const float seconds = 0.35f;
            Vec2 way = Way();
            Add(new SceneMote
            {
                Shape = shape, Colour = colour, Position = middle + way * rim, Height = Between(0.1f, 0.9f),
                Speed = way * (-0.8f * rim / seconds), Climb = 0.6f, Size = size, Life = seconds,
            });
        }

        private void Bursts(in SceneCast c)
        {
            Matter matter = _looks[c.Ability].Matter;
            ref readonly MatterLook look = ref MatterLook.Of(matter);
            int colour = _looks[c.Ability].Colour;
            bool inwards = look.Speed < 0f;
            for (int n = c.OnBody ? 14 : Math.Min(MostInABurst, 10 + (int)(1.3f * c.Radius * c.Radius)); n > 0; n--)
            {
                Vec2 way = Way();
                float far = c.Radius * (inwards ? Between(0.7f, 1f) : 0.85f * MathF.Sqrt(Chance()));
                Throw(matter, inwards && (n & 1) == 0 ? Smoulder : colour, c.Centre + way * far, c.OnBody ? Between(0.4f, 1.5f) : Between(0.05f, 0.4f), way, inwards ? Math.Max(0.6f, c.Radius / 4f) : 1f);
            }
            // What is put out was light, and it is seen to go in.
            for (int n = inwards ? c.OnBody ? 8 : Math.Min(40, 8 + (int)(4f * c.Radius)) : 0; n > 0; n--) Drawn(MoteShape.Spark, Candle, c.Centre, Math.Max(c.Radius, 1.1f) * Between(0.75f, 1f), 0.3f);
            if (look.Shines) Flash(colour, c.Centre, c.OnBody ? 1f : 0.4f, c.OnBody ? 2f : Math.Min(9f, 2f * c.Radius));
            if (!look.Clouds) return;
            for (int n = c.OnBody ? 3 : Math.Min(16, 4 + (int)(c.Radius * 3f)); n > 0; n--) Cloud(Dust, c.Centre + Way() * (c.Radius * Chance()), 0.3f, 1.3f, 1f);
        }

        /// <summary>A circle that lies on the ground goes on throwing up a little of what it is made of.</summary>
        private void Areas(FieldScene field)
        {
            for (int i = 0; i < field.AreaCount; i++)
            {
                ref readonly SceneArea a = ref field.Area(i);
                if (!IsNear(a.Centre)) continue;
                Matter matter = a.Look.Helps ? Matter.Light : a.Look.Matter;
                bool dark = matter == Matter.Soot;
                for (int n = dark ? Of(6f * a.Radius) : 0; n > 0; n--) Drawn(MoteShape.Spark, Candle, a.Centre, a.Radius * Between(0.8f, 1f), 0.24f);
                for (int n = Of(a.IsLantern ? 12f : Math.Min(60f, 2f * a.Radius * a.Radius) * (0.3f + 0.7f * a.Ripe)); n > 0; n--)
                {
                    Vec2 way = Way();
                    Throw(matter, dark && (n & 1) == 0 ? Smoulder : a.Look.Colour, a.Centre + way * (a.Radius * MathF.Sqrt(Chance())), Between(0.05f, 0.4f), way, 0.4f);
                }
            }
        }

        /// <summary>What the player killed pays: a few candle sparks off it.</summary>
        private void Hits(HitScene hits)
        {
            for (int i = 0; i < hits.PopCount; i++)
            {
                ref readonly ScenePop p = ref hits.Pop(i);
                if (p.Age > 0f || !IsNear(p.Position)) continue; // only as it lands
                if (p.Big) Flash(EffectLooks.AttackColour, p.Position, BreastHeight, 2.2f);
                for (int n = p.Gold > 0 ? 7 : 0; n > 0; n--) Throw(Matter.Ember, Candle, p.Position, 0.8f, Way(), 0.8f, 1.2f);
            }
        }
    }
}
