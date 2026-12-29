using System;

namespace HollowCrown.Client
{
    /// <summary>How one mote is painted.</summary>
    public enum MoteShape : byte
    {
        /// <summary>A point of light, drawn out along its flight. It shines, also in the dark.</summary>
        Spark,
        /// <summary>A hard chip that tumbles.</summary>
        Shard,
        /// <summary>Soft, and larger as it thins.</summary>
        Smoke,
        /// <summary>Thin and light: a petal, a scrap of paper. It turns over as it falls.</summary>
        Flake,
    }

    /// <summary>What an ability throws about: its caster's trade, never a general magic (docs/THEME.md §3).</summary>
    public enum Matter : byte
    {
        /// <summary>Of candles and glyphs: rises and glows.</summary>
        Ember,
        /// <summary>Of a flame put out: drawn in, where all else flies out.</summary>
        Soot,
        /// <summary>Of masonry: heavy, with dust.</summary>
        Stone,
        /// <summary>Of blade on iron: quick, falls, gone at once.</summary>
        Iron,
        Ink,
        Splinter,
        /// <summary>Of roses and proclamations: sinks slowly.</summary>
        Petal,
        /// <summary>Of bells, vows and stars: hangs in the air.</summary>
        Light,
    }

    /// <summary>How the motes of one matter look and fly.</summary>
    public readonly struct MatterLook
    {
        public readonly MoteShape Shape;
        /// <summary>Metres across, seconds, metres a second out from the middle and up.</summary>
        public readonly float Size, Life, Speed, Climb;
        /// <summary>Metres a second it is pulled down each second (below 0 it rises), and the share of its speed it loses in one.</summary>
        public readonly float Fall, Drag;
        /// <summary>It comes with a flash of light, or with a cloud.</summary>
        public readonly bool Shines, Clouds;

        private MatterLook(MoteShape shape, float size, float life, float speed, float climb, float fall, float drag, bool shines = false, bool clouds = false) =>
            (Shape, Size, Life, Speed, Climb, Fall, Drag, Shines, Clouds) = (shape, size, life, speed, climb, fall, drag, shines, clouds);

        private static readonly MatterLook[] All =
        {
            new MatterLook(MoteShape.Spark, 0.3f, 0.75f, 3.2f, 1.8f, -1.2f, 3f, shines: true),
            new MatterLook(MoteShape.Smoke, 1.2f, 0.8f, -3.6f, 0.4f, -0.3f, 1.5f),
            new MatterLook(MoteShape.Shard, 0.36f, 0.8f, 3.6f, 4.2f, 14f, 0.6f, clouds: true),
            new MatterLook(MoteShape.Spark, 0.19f, 0.35f, 7f, 2.5f, 12f, 1.5f, shines: true),
            new MatterLook(MoteShape.Shard, 0.3f, 0.6f, 3f, 3f, 12f, 1f),
            new MatterLook(MoteShape.Shard, 0.28f, 0.6f, 4.2f, 3.2f, 11f, 1f),
            new MatterLook(MoteShape.Flake, 0.34f, 1.3f, 2.6f, 2.2f, 2.2f, 2.5f),
            new MatterLook(MoteShape.Spark, 0.32f, 0.95f, 1.8f, 1.2f, -0.4f, 2f, shines: true),
        };

        public static ref readonly MatterLook Of(Matter matter) => ref All[(int)matter];

        /// <summary>What an ability by this id throws about, by whose it is; false if nobody has chosen.</summary>
        public static bool Of(string ability, out Matter matter)
        {
            if (ability == null) throw new ArgumentNullException(nameof(ability));
            Matter? found = ability switch
            {
                "" => Matter.Light, // a basic attack
                "vesper.wick_bolt" => Matter.Ember,
                "vesper.lantern" => Matter.Ember,
                "quill.glyph_of_fire" => Matter.Ember,
                "quill.final_edict" => Matter.Ember,
                "device.watch_candle" => Matter.Ember,
                "spell.candle_step" => Matter.Ember,
                "spell.kings_brand" => Matter.Ember,
                "spell.servants_door" => Matter.Splinter,
                "spell.fallen_stones" => Matter.Stone,
                "spell.riders_haste" => Matter.Petal,
                "spell.gaolers_grip" => Matter.Iron,
                "spell.headsmans_due" => Matter.Iron,
                "tobias.clapper" => Matter.Iron,
                "bram.tenterhooks" => Matter.Iron,
                "aldous.fire_pot" => Matter.Ember,
                "lenore.lancet" => Matter.Iron,
                "perrin.burning_glass" => Matter.Ember,
                "wat.millstone" => Matter.Stone,
                "corvin.chimney_fire" => Matter.Ember,
                "edith.pin" => Matter.Iron,
                "hob.kiln" => Matter.Ember,
                "rafe.sparks" => Matter.Ember,
                "osric.the_forge" => Matter.Ember,
                "beatrice.hot_coals" => Matter.Ember,
                "rafe.the_great_wheel" => Matter.Ember,
                "emeric.rod" => Matter.Iron,
                "gerta.break_the_mould" => Matter.Ember,
                "gerta.copper" => Matter.Ember,
                "duke.loose_buttons" => Matter.Iron,
                "mags.lime_twig" => Matter.Splinter,
                "kesh.knife_flurry" => Matter.Iron,
                _ => ability.Substring(0, Math.Max(0, ability.IndexOf('.'))) switch
                {
                    "vesper" => Matter.Soot,
                    "brakka" => Matter.Stone,
                    "grael" => Matter.Iron,
                    "kesh" => Matter.Soot,
                    "mordaunt" => Matter.Iron,
                    "quill" => Matter.Ink,
                    "ilse" => Matter.Splinter,
                    "rook" => Matter.Splinter,
                    "sorrel" => Matter.Petal,
                    "wren" => Matter.Light,
                    "tobias" => Matter.Light,
                    "linnet" => Matter.Soot,
                    "ysolt" => Matter.Light,
                    "gawen" => Matter.Splinter,
                    "blaise" => Matter.Petal,
                    "bram" => Matter.Splinter,
                    "maud" => Matter.Soot,
                    "aldous" => Matter.Ink,
                    "lenore" => Matter.Ink,
                    "perrin" => Matter.Light,
                    "wat" => Matter.Petal,
                    "corvin" => Matter.Soot,
                    "lambert" => Matter.Iron,
                    "piers" => Matter.Splinter,
                    "edith" => Matter.Petal,
                    "hob" => Matter.Stone,
                    "rolf" => Matter.Iron,
                    "emeric" => Matter.Light,
                    "rafe" => Matter.Iron,
                    "joan" => Matter.Petal,
                    "osric" => Matter.Iron,
                    "wilmot" => Matter.Stone,
                    "isolde" => Matter.Splinter,
                    "fulk" => Matter.Splinter,
                    "agnes" => Matter.Petal,
                    "cuthbert" => Matter.Splinter,
                    "dunstan" => Matter.Stone,
                    "cecily" => Matter.Light,
                    "tamsin" => Matter.Iron,
                    "beatrice" => Matter.Petal,
                    "godwin" => Matter.Iron,
                    "hedda" => Matter.Petal,
                    "griselda" => Matter.Splinter,
                    "ambrose" => Matter.Iron,
                    "gisela" => Matter.Light,
                    "hugh" => Matter.Splinter,
                    "nell" => Matter.Iron,
                    "pell" => Matter.Petal,
                    "osmund" => Matter.Splinter,
                    "mabel" => Matter.Light,
                    "ursel" => Matter.Light,
                    "odo" => Matter.Splinter,
                    "ingram" => Matter.Splinter,
                    "tibb" => Matter.Petal,
                    "gerta" => Matter.Iron,
                    "alard" => Matter.Light,
                    "barnaby" => Matter.Light,
                    "sidony" => Matter.Petal,
                    "florian" => Matter.Light,
                    "duke" => Matter.Petal,
                    "mags" => Matter.Petal,
                    "fitch" => Matter.Ember,
                    "capel" => Matter.Splinter,
                    "device" => Matter.Iron,
                    "spell" => Matter.Light,
                    _ => null,
                },
            };
            matter = found ?? Matter.Light;
            return found != null;
        }
    }
}
