using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Client
{
    /// <summary>How what one ability launches or leaves on the ground is drawn: its colour, and the sim's own numbers for it.</summary>
    public sealed class EffectLook
    {
        internal EffectLook(string ability, int colour)
        {
            Ability = ability;
            Colour = colour;
        }

        /// <summary>The ability's id; "" for an auto-attack.</summary>
        public string Ability { get; }
        /// <summary>0xRRGGBB, its caster's own (docs/THEME.md §4): never blue or red, which say whose side it is on.</summary>
        public int Colour { get; }
        /// <summary>Metres a second of what it launches, by rank; 0 if it launches nothing.</summary>
        internal RankedValue Speed;
        /// <summary>Full width in metres of what it launches, as it hits.</summary>
        internal RankedValue Width;
        internal RankedValue Duration, Delay;
        /// <summary>It does its own side good (a grove that heals), not the other harm.</summary>
        public bool Helps { get; internal set; }

        private static int Rank(int rank) => Math.Max(1, rank);
        public float WidthAt(int rank) => Width.At(Rank(rank));
        public float SpeedAt(int rank) => Speed.At(Rank(rank));
        /// <summary>Seconds its area lies there, and of those the ones before it first does anything.</summary>
        public float DurationAt(int rank) => Duration.At(Rank(rank));
        public float DelayAt(int rank) => Delay.At(Rank(rank));
    }

    /// <summary>The look of every ability the wire numbers (<see cref="WireContent.Ability"/>), read once from content.</summary>
    public sealed class EffectLooks
    {
        /// <summary>An auto-attack's: candle white.</summary>
        public const int AttackColour = 0xFFF1D0;
        /// <summary>For an ability nobody chose a colour for; a test keeps the content free of it.</summary>
        public const int NoColour = 0xB0A898;

        private static readonly Dictionary<string, int> Colours = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["mordaunt.shackle"] = 0xD9CFB4,
            ["quill.glyph_of_fire"] = 0xFFB454,
            ["quill.glyph_of_binding"] = 0xA071C9,
            ["quill.blot"] = 0x4B3A78,
            ["vesper.wick_bolt"] = 0xFFA63D,
            ["vesper.lantern"] = 0xFFA63D,
            ["vesper.snuff"] = 0x1C1A26,
            ["vesper.lights_out"] = 0x1C1A26,
            ["ilse.piercing_arrow"] = 0xA9C46A,
            ["rook.bolt"] = 0xC08A50,
            ["rook.caltrops"] = 0x4F9A86,
            ["sorrel.thornwhip"] = 0x7FA05A,
            ["sorrel.seed"] = 0xD8A9B2,
            ["sorrel.bramble"] = 0x8A7A3A,
            ["sorrel.dead_queens_garden"] = 0xD8A9B2,
        };

        private readonly EffectLook[] _looks;

        public EffectLooks(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _looks = new EffectLook[wire.AbilityCount];
            _looks[0] = new EffectLook("", AttackColour);
            for (int i = 1; i < _looks.Length; i++)
            {
                string id = wire.Ability(i);
                var look = new EffectLook(id, Colours.TryGetValue(id, out int colour) ? colour : NoColour);
                foreach (IEffect effect in content.Abilities.Get(id).Effects)
                {
                    switch (effect)
                    {
                        case SpawnProjectileEffect e: (look.Speed, look.Width) = (e.Speed, e.Width); break;
                        case SpawnAreaEffect e: (look.Duration, look.Delay, look.Helps) = (e.Duration, e.Delay, e.Affects == Affects.Allies); break;
                        case GlyphEffect e: look.Duration = e.Duration; break;
                    }
                }
                _looks[i] = look;
            }
            Lantern = _looks[wire.AbilityIndex("vesper.lantern")];
        }

        /// <summary>A lantern's: the wire has no ability for it, but only one hangs any.</summary>
        public EffectLook Lantern { get; }
        public int Count => _looks.Length;

        /// <summary>The look of a wire ability number; an auto-attack's for one out of range.</summary>
        public EffectLook this[int ability] => _looks[(uint)ability < (uint)_looks.Length ? ability : 0];
    }
}
