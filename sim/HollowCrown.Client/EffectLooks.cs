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
            MatterLook.Of(ability, out Matter matter);
            Matter = matter;
        }

        /// <summary>The ability's id; "" for an auto-attack.</summary>
        public string Ability { get; }
        /// <summary>0xRRGGBB, its caster's own (docs/THEME.md §4): never blue or red, which say whose side it is on.</summary>
        public int Colour { get; }
        /// <summary>What it throws about.</summary>
        public Matter Matter { get; }
        /// <summary>Metres a second of what it launches, by rank; 0 if it launches nothing.</summary>
        internal RankedValue Speed;
        /// <summary>Full width in metres of what it launches, as it hits.</summary>
        internal RankedValue Width;
        internal RankedValue Duration, Delay;
        /// <summary>The circles it touches where it lands, the widest of which is drawn; none for one that touches only a unit.</summary>
        internal readonly List<RankedValue> Circles = new List<RankedValue>();
        /// <summary>It is cast on a unit, and lands wherever that one goes.</summary>
        public bool OnUnit { get; internal set; }
        /// <summary>It is cast on the caster itself, or away from it.</summary>
        public bool OnSelf { get; internal set; }
        /// <summary>It does its own side good (a grove that heals), not the other harm.</summary>
        public bool Helps { get; internal set; }

        private static int Rank(int rank) => Math.Max(1, rank);
        public float WidthAt(int rank) => Width.At(Rank(rank));
        public float SpeedAt(int rank) => Speed.At(Rank(rank));
        /// <summary>How far from where it lands it touches anyone, in metres; 0 for one that touches only a unit.</summary>
        public float RadiusAt(int rank)
        {
            float widest = 0f;
            for (int i = 0; i < Circles.Count; i++) widest = Math.Max(widest, Circles[i].At(Rank(rank)));
            return widest;
        }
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

        /// <summary>0xRRGGBB for an ability's id; <see cref="NoColour"/> if nobody chose one.</summary>
        public static int ColourOf(string ability) => Colours.TryGetValue(ability, out int colour) ? colour : NoColour;

        private static readonly Dictionary<string, int> Colours = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["brakka.chisel_strike"] = 0xC9B48E,
            ["brakka.mortar_skin"] = 0xB9AE98,
            ["brakka.raise_wall"] = 0xB9AE98,
            ["brakka.collapse"] = 0xC9B48E,
            ["grael.shield_bash"] = 0xD0D2C4,
            ["grael.oath_of_advance"] = 0xE6C878,
            ["grael.oath_of_guard"] = 0xE8E2C8,
            ["grael.last_stand"] = 0xE6C878,
            ["kesh.knife_flurry"] = 0xC4CDB8,
            ["kesh.smoke_step"] = 0x6F6A78,
            ["kesh.turncloak"] = 0x6F6A78,
            ["kesh.betrayal"] = 0x8C6A9C,
            ["mordaunt.cleave"] = 0xD9CFB4,
            ["mordaunt.march_to_the_block"] = 0x9C8468,
            ["mordaunt.execution"] = 0xEFE3BE,
            ["mordaunt.shackle"] = 0xD9CFB4,
            ["quill.glyph_of_fire"] = 0xFFB454,
            ["quill.glyph_of_binding"] = 0xA071C9,
            ["quill.blot"] = 0x4B3A78,
            ["quill.final_edict"] = 0xFFB454,
            ["spell.servants_door"] = 0xA68358,
            ["spell.candle_step"] = 0xFFC98A,
            ["spell.kings_brand"] = 0xE8943C,
            ["spell.mending_prayer"] = 0xF0DCB4,
            ["spell.funeral_bells"] = 0xB0A488,
            ["spell.gaolers_grip"] = 0x7D8A68,
            ["spell.fallen_stones"] = 0xB4A88E,
            ["spell.riders_haste"] = 0xCDB676,
            ["spell.second_skin"] = 0xD2C8B0,
            ["spell.headsmans_due"] = 0xC6C6C0,
            ["device.watch_candle"] = 0xFFB454,
            ["device.rusty_shackle"] = 0x9C6A4A,
            ["vesper.wick_bolt"] = 0xFFA63D,
            ["vesper.lantern"] = 0xFFA63D,
            ["vesper.snuff"] = 0x1C1A26,
            ["vesper.lights_out"] = 0x1C1A26,
            ["ilse.piercing_arrow"] = 0xA9C46A,
            ["ilse.slip_the_line"] = 0xCDBE8A,
            ["ilse.reel_in"] = 0xCDBE8A,
            ["ilse.grand_hunt"] = 0xA9C46A,
            ["rook.bolt"] = 0xC08A50,
            ["rook.caltrops"] = 0x4F9A86,
            ["rook.recoil"] = 0xC08A50,
            ["rook.deploy"] = 0xC08A50,
            ["sorrel.thornwhip"] = 0x7FA05A,
            ["sorrel.seed"] = 0xD8A9B2,
            ["sorrel.bramble"] = 0x8A7A3A,
            ["sorrel.dead_queens_garden"] = 0xD8A9B2,
            ["wren.rebuke"] = 0xEFE6D0,
            ["wren.vow"] = 0xE4D3A0,
            ["wren.sanctuary"] = 0xEFE6D0,
            ["wren.last_rites"] = 0xE4D3A0,
            ["tobias.clapper"] = 0xA8874F,
            ["tobias.bronze_hymn"] = 0xC7A766,
            ["tobias.toll"] = 0xC7A766,
            ["tobias.last_bell"] = 0x8E6E3C,
            ["linnet.stiletto"] = 0xBFC4C9,
            ["linnet.slip_away"] = 0x4A4553,
            ["linnet.pinch_the_wick"] = 0x2B2733,
            ["linnet.word_in_the_dark"] = 0x7C6A8C,
            ["ysolt.falling_star"] = 0xF1E9C6,
            ["ysolt.foretell"] = 0xC9BBE8,
            ["ysolt.solar_wind"] = 0xF1E9C6,
            ["ysolt.conjunction"] = 0xC9BBE8,
            ["gawen.clothyard_shaft"] = 0xB8A06A,
            ["gawen.stave"] = 0x8C7347,
            ["gawen.draw_to_the_ear"] = 0xD8CB96,
            ["gawen.arrow_storm"] = 0xB8A06A,
            ["blaise.proclamation"] = 0xE2B27A,
            ["blaise.standard"] = 0xE7D9B0,
            ["blaise.to_me"] = 0xE7D9B0,
            ["blaise.kings_silence"] = 0xE2B27A,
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
                var look = new EffectLook(id, ColourOf(id));
                AbilityDefinition ability = content.Abilities.Get(id);
                look.OnUnit = ability.Targeting.Type == TargetingType.Unit;
                look.OnSelf = ability.Targeting.Type == TargetingType.Self || ability.Targeting.Type == TargetingType.Direction;
                foreach (IEffect effect in ability.Effects)
                {
                    switch (effect)
                    {
                        case SpawnProjectileEffect e: (look.Speed, look.Width) = (e.Speed, e.Width); break;
                        case SpawnAreaEffect e:
                            (look.Duration, look.Delay, look.Helps) = (e.Duration, e.Delay, e.Affects == Affects.Allies);
                            look.Circles.Add(e.Radius);
                            break;
                        case GlyphEffect e:
                            look.Duration = e.Duration;
                            look.Circles.Add(e.Radius);
                            break;
                        case IAreaEffect e when e.Area.Shape == AreaShape.Circle: look.Circles.Add(new RankedValue(e.Area.Radius)); break;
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
