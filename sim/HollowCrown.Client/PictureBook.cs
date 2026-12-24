using System.Collections.Generic;

namespace HollowCrown.Client
{
    /// <summary>
    /// What is drawn for every ability and piece of Regalia (docs/THEME.md §3): flat shapes on a square of 100 by 100, a
    /// tool or a thing that does what the ability does. Layers are parted by '|', the first lies lowest: a tone, then a
    /// path in absolute "M L Q C Z" and "O x y radius" for a circle, or "@shape x y size turn" for one of
    /// <see cref="Shapes"/>, laid with its middle at x, y, a size of 100 as it is written, turned clockwise in degrees.
    /// A number after the tone is the width of a line; without it the shape is filled. <see cref="Picture"/> reads it.
    /// </summary>
    public static class PictureBook
    {
        /// <summary>The same in the shop and on the button that sets it down.</summary>
        private const string
            WatchCandle = "deep M20 84 L80 84 L70 95 L30 95 Z|own M37 50 L63 50 L65 84 L35 84 Z|deep M37 50 Q42 68 47 50 Z|fire @flame 50 30 36 0|pale4 M16 46 Q16 18 38 7|pale4 M84 46 Q84 18 62 7",
            RustyShackle = "own9 M28 62 Q14 24 50 14 Q86 24 72 62|deep M24 56 L76 56 L80 72 L20 72 Z|pale @thorn 34 50 24 0|pale @thorn 50 48 28 0|pale @thorn 66 50 24 0|deep5 O 50 82 8|own5 O 64 89 7|deep5 O 79 90 6";

        /// <summary>Written round their middle, 100 across.</summary>
        internal static readonly Dictionary<string, string> Shapes = new Dictionary<string, string>
        {
            ["sword"] = "M0 -50 L7 -39 L7 16 L-7 16 L-7 -39 Z M-20 16 L20 16 L20 23 L-20 23 Z M-4 23 L4 23 L4 42 L-4 42 Z O 0 45 6",
            ["broad"] = "M-13 -48 L13 -48 L13 18 L-13 18 Z M-26 18 L26 18 L26 25 L-26 25 Z M-4 25 L4 25 L4 48 L-4 48 Z",
            ["knife"] = "M0 -50 Q11 -28 8 10 L-6 10 L-6 -30 Z M-13 10 L13 10 L13 17 L-13 17 Z M-5 17 L5 17 L6 44 L-6 44 Z",
            ["needle"] = "M0 -50 L5 12 L-5 12 Z M-15 12 L15 12 L15 17 L-15 17 Z M-4 17 L4 17 L4 38 L-4 38 Z O 0 42 7",
            ["arrow"] = "M0 -50 L11 -28 L3 -32 L3 26 L12 38 L12 50 L3 42 L-3 42 L-12 50 L-12 38 L-3 26 L-3 -32 L-11 -28 Z",
            ["shield"] = "M-36 -42 Q0 -52 36 -42 L36 2 Q34 32 0 50 Q-34 32 -36 2 Z",
            ["bell"] = "M0 -46 Q9 -46 9 -38 Q28 -32 29 -4 Q30 18 43 30 L43 36 L-43 36 L-43 30 Q-30 18 -29 -4 Q-28 -32 -9 -38 Q-9 -46 0 -46 Z O 0 41 9",
            ["flame"] = "M2 -50 Q32 -16 28 14 Q24 44 0 46 Q-26 44 -28 16 Q-28 -2 -14 -16 Q-12 -4 -4 -2 Q6 -20 2 -50 Z",
            ["star"] = "M0 -50 L11 -13 L50 0 L11 13 L0 50 L-11 13 L-50 0 L-11 -13 Z",
            ["burst"] = "M0 -50 L9 -20 L32 -38 L22 -10 L50 0 L22 10 L32 38 L9 20 L0 50 L-9 20 L-32 38 L-22 10 L-50 0 L-22 -10 L-32 -38 L-9 -20 Z",
            ["scroll"] = "M-30 -44 L30 -44 Q40 -44 40 -34 Q40 -26 32 -26 L28 -26 L28 30 Q28 44 14 44 L-34 44 Q-24 42 -24 32 L-24 -30 Q-24 -36 -30 -36 Q-38 -36 -38 -41 Q-36 -44 -30 -44 Z",
            ["chevron"] = "M-40 22 L0 -20 L40 22 L40 42 L0 2 L-40 42 Z",
            ["candle"] = "M-15 -8 L15 -8 L15 48 L-15 48 Z M-1.5 -18 L1.5 -18 L1.5 -8 L-1.5 -8 Z",
            ["crown"] = "M-44 34 L-44 -20 L-22 6 L0 -34 L22 6 L44 -20 L44 34 Z",
            ["drop"] = "M0 -50 Q30 0 30 18 Q28 48 0 50 Q-28 48 -30 18 Q-30 0 0 -50 Z",
            ["smoke"] = "O -20 10 20 O 14 14 24 O 2 -12 20 O 32 -4 12",
            ["leaf"] = "M0 -50 Q34 -14 0 50 Q-34 -14 0 -50 Z",
            ["thorn"] = "M-12 14 L0 -30 L12 14 Z",
            ["foot"] = "M-14 -40 Q0 -56 14 -40 Q22 -16 11 6 L-9 6 Q-22 -16 -14 -40 Z M-9 14 L11 14 Q15 38 1 42 Q-13 38 -9 14 Z",
            ["boot"] = "M-24 -48 L12 -48 L12 10 Q36 14 44 30 L44 44 L-24 44 Z",
            ["eye"] = "M-50 0 Q0 -46 50 0 Q0 46 -50 0 Z",
            ["cloak"] = "M0 -50 Q18 -48 20 -30 L42 40 Q24 34 14 46 L0 38 L-14 46 Q-24 34 -42 40 L-20 -30 Q-18 -48 0 -50 Z",
            ["hammer"] = "M-34 -44 L34 -44 L34 -14 L-34 -14 Z M-6 -14 L6 -14 L6 50 L-6 50 Z",
            ["brick"] = "M-24 -12 L24 -12 L24 12 L-24 12 Z",
            ["bow"] = "M-8 -50 Q44 -28 44 0 Q44 28 -8 50 L-4 42 Q32 24 32 0 Q32 -24 -4 -42 Z",
        };

        /// <summary>The colours of the Regalia; an ability has its own from <see cref="EffectLooks"/>.</summary>
        internal static readonly Dictionary<string, int> Metals = new Dictionary<string, int>
        {
            ["regalia.iron_band"] = 0x8E939C,
            ["regalia.quick_gauntlet"] = 0xA98B5E,
            ["regalia.ember_shard"] = 0xC98A52,
            ["regalia.ward_plate"] = 0xA6A28E,
            ["regalia.hollow_veil"] = 0x8D7FA8,
            ["regalia.ruby_heart"] = 0xA8487F,
            ["regalia.pilgrim_boots"] = 0x94714C,
            ["regalia.kingsbane"] = 0x8C8F99,
            ["regalia.ashen_scepter"] = 0xA59C93,
            ["regalia.gaolers_mantle"] = 0x6F7A5C,
            ["regalia.wraith_cowl"] = 0x8A8F9E,
            ["regalia.courier_greaves"] = 0x5C9C92,
            ["regalia.tallow_candle"] = 0xC9BE9A,
            ["regalia.votive_wick"] = 0xB79A6B,
            ["regalia.hourglass"] = 0xB0A07A,
            ["regalia.mended_band"] = 0xA3795C,
            ["regalia.regicide"] = 0x9AA0AA,
            ["regalia.notched_axe"] = 0x9A8C7C,
            ["regalia.broken_oath"] = 0x8F97A0,
            ["regalia.twin_stilettos"] = 0xA9A6B4,
            ["regalia.pyre_scepter"] = 0xB58A6A,
            ["regalia.lasting_taper"] = 0xD0C7AE,
            ["regalia.vigil_censer"] = 0xA8905A,
            ["regalia.black_ledger"] = 0x7D7468,
            ["regalia.dungeon_plate"] = 0x808A74,
            ["regalia.royal_shroud"] = 0x9385A6,
            ["regalia.hollow_heart"] = 0xA15A74,
            ["regalia.abbey_chalice"] = 0xB5A269,
            ["regalia.mourning_rosary"] = 0x8E8272,
            ["regalia.choir_bell"] = 0xB08F55,
            ["regalia.skinning_knife"] = 0xA39A88,
            ["regalia.boar_spear"] = 0x9B8468,
            ["regalia.moor_lantern"] = 0xA8B08A,
            ["regalia.wolf_mantle"] = 0x7F776E,
            ["regalia.iron_sabatons"] = 0x868C93,
            ["regalia.vigil_boots"] = 0xA08A5C,
            ["regalia.gate_breaker"] = 0xA9763F,
            ["regalia.silver_snuffer"] = 0xB9BDC6,
            ["regalia.shrouded_boots"] = 0x77678C,
            ["regalia.wrath_cordial"] = 0xB5764A,
            ["regalia.candle_cordial"] = 0xC2AE7C,
            ["regalia.gaolers_stout"] = 0x7E8A6C,
            ["regalia.watch_candle"] = 0xD0B98A,
            ["regalia.rusty_shackle"] = 0x9C6A4A,
        };

        internal static readonly Dictionary<string, string> Pages = new Dictionary<string, string>
        {
            // Brakka, the Royal Mason
            ["brakka.chisel_strike"] = "deep M8 82 L92 82 L92 94 L8 94 Z|pale M40 10 L60 10 L58 44 L64 50 L56 78 L44 78 L36 50 L42 44 Z|own M36 50 L64 50 L56 78 L44 78 Z|fire5 M26 76 L12 62|fire5 M74 76 L88 62|fire5 M22 88 L6 84|fire5 M78 88 L94 84",
            ["brakka.mortar_skin"] = "own @shield 50 50 92 0|deep4 M18 32 L82 32|deep4 M18 52 L82 52|deep4 M26 72 L74 72|deep4 M40 10 L40 32|deep4 M64 32 L64 52|deep4 M34 32 L34 52|deep4 M50 52 L50 72|deep4 M62 72 L62 86|pale4 M20 14 Q50 6 80 14",
            ["brakka.raise_wall"] = "own @brick 27 86 90 0|pale @brick 74 86 90 0|pale @brick 14 62 50 0|own @brick 51 62 90 0|pale @brick 88 62 50 0|fire @chevron 50 26 52 0|deep3 M4 74 L96 74",
            ["brakka.collapse"] = "own @brick 24 84 84 -8|deep @brick 70 86 84 6|pale @brick 46 62 84 22|own @brick 78 50 76 -34|pale @brick 24 40 70 38|own @brick 58 22 66 -18|fire4 M10 12 L18 22|fire4 M88 14 L82 26",
            // Sir Grael, the Oathbound
            ["grael.shield_bash"] = "fire @burst 72 40 62 10|own @shield 40 54 80 -14|deep @shield 40 54 54 -14|pale5 M30 30 L46 76",
            ["grael.oath_of_advance"] = "pale @scroll 50 52 86 0|deep4 M38 34 L62 34|deep4 M38 44 L58 44|own @chevron 50 66 40 0|fire @chevron 50 82 40 0",
            ["grael.oath_of_guard"] = "pale @scroll 50 52 86 0|deep4 M38 34 L62 34|deep4 M38 44 L58 44|own @shield 52 68 40 0|deep @shield 52 68 20 0",
            ["grael.last_stand"] = "fire4 M50 26 L50 4|fire4 M26 32 L12 14|fire4 M74 32 L88 14|fire4 M14 52 L2 46|fire4 M86 52 L98 46|own @shield 50 60 78 0|deep3 M22 58 L78 58|pale @sword 50 58 60 180",
            // Kesh, the Turncloak
            ["kesh.knife_flurry"] = "own @knife 26 56 78 -38|own @knife 74 56 78 38|pale @knife 50 46 88 0",
            ["kesh.smoke_step"] = "deep @smoke 34 66 92 0|own @smoke 50 52 74 0|pale @foot 70 40 66 24|pale4 M8 22 L34 22|pale4 M4 36 L26 36",
            ["kesh.turncloak"] = "own @cloak 50 50 96 0|deep M50 2 Q67 4 69 21 L90 88 Q73 83 63 94 L50 87 Z|pale4 M50 14 L50 86|pale @drop 30 58 14 0|pale @drop 36 38 10 0|own @drop 70 62 14 0|own @drop 64 40 10 0",
            ["kesh.betrayal"] = "deep M50 94 Q4 60 6 34 Q10 8 32 10 Q46 12 50 28 Q54 12 68 10 Q90 8 94 34 Q96 60 50 94 Z|pale @knife 58 42 96 214|fire5 M36 74 L28 84|fire5 M46 80 L44 92",
            // Mordaunt, the Headsman
            ["mordaunt.cleave"] = "own8 M10 70 Q24 14 88 16|deep4 M22 82 Q38 34 94 30|pale @broad 56 58 78 44",
            ["mordaunt.shackle"] = "pale9 O 50 60 25|own M20 54 L38 54 L38 72 L20 72 Z|own M62 54 L80 54 L80 72 L62 72 Z|own6 O 50 26 9|own6 O 50 9 8|deep4 M29 58 L29 68|deep4 M71 58 L71 68",
            ["mordaunt.march_to_the_block"] = "deep M52 6 L94 6 L94 30 L82 30 L82 24 Q73 34 64 24 L64 30 L52 30 Z|pale @foot 30 78 38 14|own @foot 54 66 38 14|pale @foot 40 46 34 14|own @foot 62 40 30 14",
            ["mordaunt.execution"] = "deep M12 74 L36 74 Q50 88 64 74 L88 74 L88 96 L12 96 Z|pale M34 4 L66 4 L66 58 L34 58 Z|own M34 50 L66 50 L66 62 L34 62 Z|fire4 M22 10 L22 48|fire4 M78 10 L78 48",
            // Quill, the Court Scribe
            ["quill.glyph_of_fire"] = "own6 O 50 50 42|pale3 O 50 50 34|fire @flame 50 50 54 0|own @star 50 8 14 0|own @star 50 92 14 0|own @star 8 50 14 0|own @star 92 50 14 0",
            ["quill.glyph_of_binding"] = "own6 O 50 50 42|pale3 O 50 50 34|pale7 O 38 50 14|own7 O 62 50 14|own @star 50 8 14 0|own @star 50 92 14 0|own @star 8 50 14 0|own @star 92 50 14 0",
            ["quill.blot"] = "own M50 12 Q64 26 80 22 Q92 34 80 46 Q96 62 82 74 Q66 72 62 86 Q48 98 40 82 Q22 90 16 74 Q26 60 10 48 Q10 30 28 32 Q38 28 50 12 Z|deep O 52 54 18|pale O 38 40 6|own O 88 90 6|own O 12 14 5|own O 88 10 4",
            ["quill.final_edict"] = "pale @scroll 48 46 92 0|deep4 M34 26 L62 26|deep4 M34 38 L62 38|deep4 M34 50 L54 50|own O 64 74 18|own @burst 64 74 44 0|fire @crown 64 73 16 0",
            // Lady Vesper, the Lamplighter
            ["vesper.wick_bolt"] = "own M94 8 Q64 10 44 34 L6 94 L58 56 Q86 38 94 8 Z|fire @flame 66 34 58 40|pale @flame 66 38 28 40",
            ["vesper.lantern"] = "deep M30 34 L70 34 L76 84 L24 84 Z|fire @flame 50 60 46 0|own M22 82 L78 82 L78 92 L22 92 Z|own M32 26 L68 26 L74 36 L26 36 Z|own5 M42 26 Q50 2 58 26|own4 M30 36 L25 82|own4 M70 36 L75 82|own4 M50 36 L50 40",
            ["vesper.snuff"] = "pale @candle 50 68 64 0|own M50 14 L74 54 L26 54 Z|own5 M50 18 Q56 6 80 8|deep4 M38 48 L62 48|pale3 M20 44 Q12 30 22 20 Q30 10 20 2",
            ["vesper.lights_out"] = "fire O 50 50 44|dark O 54 50 41|own4 O 50 50 46|pale3 M36 50 L72 50|pale3 M54 32 L54 68",
            // Ilse, the Huntmistress
            ["ilse.piercing_arrow"] = "deep M46 6 L60 6 L56 36 L64 46 L54 62 L62 94 L46 94 Z|pale @arrow 52 50 96 90|own5 M30 22 L40 32|own5 M30 78 L40 68",
            ["ilse.slip_the_line"] = "own4 M8 8 Q30 60 60 40 Q88 20 78 54 Q70 80 44 70|own4 M36 62 L44 70 L36 80|pale @foot 72 78 40 60|pale4 M6 90 L34 90|pale4 M10 78 L26 78",
            ["ilse.reel_in"] = "own8 O 42 56 30|pale4 O 42 56 20|pale4 O 42 56 11|deep O 42 56 5|own7 M42 56 L66 80|own O 70 84 7|pale3 M62 34 L94 6|pale M94 2 L98 20 L82 10 Z",
            ["ilse.grand_hunt"] = "pale M36 46 L64 46 L60 74 L54 92 L46 92 L40 74 Z|dark O 43 60 5|dark O 57 60 5|own6 M40 46 Q22 42 18 8|own6 M60 46 Q78 42 82 8|own5 M27 36 Q12 36 6 20|own5 M73 36 Q88 36 94 20|own4 M21 22 L32 10|own4 M79 22 L68 10",
            // Rook, the Siege Engineer
            ["rook.bolt"] = "own M46 26 L54 26 L54 84 L46 84 Z|pale M50 2 L68 34 L50 26 L32 34 Z|deep M34 72 L46 62 L46 90 L34 98 Z|deep M66 72 L54 62 L54 90 L66 98 Z|own4 M20 20 L20 46|own4 M80 20 L80 46",
            ["rook.caltrops"] = "pale6 M30 14 L30 36 L12 52|pale6 M30 36 L48 50|own6 M70 34 L70 56 L52 72|own6 M70 56 L88 70|pale6 M32 60 L32 80 L16 94|pale6 M32 80 L50 92",
            ["rook.recoil"] = "own M42 40 L96 40 L96 56 L42 56 Z|pale6 M70 16 Q86 48 70 80|deep3 M70 16 L48 48 L70 80|fire @chevron 28 48 46 270|fire @chevron 12 48 34 270",
            ["rook.deploy"] = "own7 M50 52 L22 94|own7 M50 52 L78 94|deep6 M50 52 L50 92|pale7 M10 44 Q50 10 90 44|deep3 M10 44 L50 60 L90 44|own M45 14 L55 14 L55 62 L45 62 Z|pale M50 0 L60 18 L40 18 Z",
            // Sorrel, the Dead Queen's Gardener
            ["sorrel.thornwhip"] = "own8 M12 92 Q6 54 40 58 Q78 62 72 36 Q66 12 92 8|own @thorn 22 58 28 -40|own @thorn 50 52 28 10|own @thorn 78 50 28 70|own @thorn 66 24 28 -60|pale @leaf 26 78 30 60",
            ["sorrel.seed"] = "deep M6 74 L94 74 L94 94 L6 94 Z|pale @drop 50 80 34 0|own6 M50 68 Q46 48 52 34|own @leaf 36 34 44 -52|own @leaf 68 30 48 50",
            ["sorrel.bramble"] = "own7 M4 86 Q20 18 54 30 Q86 42 96 92|deep7 M4 40 Q44 50 50 66 Q58 90 92 60|own @thorn 26 38 28 -30|own @thorn 56 26 28 12|own @thorn 84 52 28 50|deep @thorn 32 44 26 10|deep @thorn 72 78 26 0|pale @leaf 66 50 24 120",
            ["sorrel.dead_queens_garden"] = "deep @leaf 22 62 48 -64|deep @leaf 78 62 48 64|own O 50 32 21|own O 31 47 21|own O 69 47 21|own O 39 67 21|own O 61 67 21|pale O 50 50 19|own4 M50 40 Q62 42 60 52 Q56 62 46 58 Q40 52 46 48",
            // Mother Wren, the Abbess
            ["wren.rebuke"] = "own M32 96 L30 66 L14 48 Q12 38 22 40 L32 50 L30 18 Q36 8 41 18 L43 42 L45 10 Q51 2 56 10 L56 42 L60 16 Q67 8 71 18 L68 46 L74 30 Q82 26 83 36 L76 68 L70 96 Z|pale4 O 52 64 9|fire4 M8 22 L18 28|fire4 M12 6 L22 16|fire4 M92 14 L84 22",
            ["wren.vow"] = "own9 O 36 56 24|pale9 O 64 56 24|own9 M52 38 Q62 48 60 58|fire @flame 50 16 26 0",
            ["wren.sanctuary"] = "own M12 96 L12 46 Q14 8 50 2 Q86 8 88 46 L88 96 Z|dark M24 96 L24 48 Q26 20 50 14 Q74 20 76 48 L76 96 Z|pale @candle 50 74 46 0|fire @flame 50 52 28 0",
            ["wren.last_rites"] = "own @candle 22 70 56 0|own @candle 78 70 56 0|pale @candle 50 62 72 0|fire @flame 50 34 30 0|fire @flame 22 48 24 0|fire @flame 78 48 24 0",
            // Tobias, the Bellringer
            ["tobias.clapper"] = "own @hammer 46 48 92 -38|fire5 M82 30 L96 22|fire5 M80 46 L96 48|fire5 M70 16 L76 2",
            ["tobias.bronze_hymn"] = "deep @shield 50 52 98 0|pale4 M16 16 Q50 4 84 16|own @bell 50 50 56 0|pale4 M20 30 Q14 48 22 66|pale4 M80 30 Q86 48 78 66",
            ["tobias.toll"] = "own @bell 50 50 62 0|fire5 M16 28 Q4 50 16 72|fire5 M84 28 Q96 50 84 72|pale4 M26 34 Q18 50 24 62|pale4 M74 34 Q82 50 76 62",
            ["tobias.last_bell"] = "own @bell 50 50 98 0|dark M60 14 L54 36 L64 50 L56 68 L70 88 L62 88 L48 68 L55 50 L46 36 Z|fire3 M58 20 L52 36 L61 50 L53 68 L62 84",
            // Linnet, the Whisperer
            ["linnet.stiletto"] = "deep O 50 50 42|own @needle 50 48 100 32|pale3 M66 16 L40 58|fire @drop 20 82 18 0",
            ["linnet.slip_away"] = "own @cloak 64 50 88 14|deep @cloak 56 54 60 14|pale4 M4 30 L34 30|pale4 M2 48 L26 48|pale4 M4 66 L30 66|pale4 M8 84 L22 84",
            ["linnet.pinch_the_wick"] = "own7 M6 44 Q50 84 94 44|own6 M20 62 L12 76|own6 M50 68 L50 86|own6 M80 62 L88 76|pale3 M50 48 Q40 36 50 26 Q60 16 50 4",
            ["linnet.word_in_the_dark"] = "pale M58 4 Q10 14 14 54 Q20 94 66 94 Q36 78 36 48 Q36 20 58 4 Z|own @needle 66 50 78 0|own @star 88 18 14 0|own @star 90 80 10 0",
            // Ysolt, the Stargazer
            ["ysolt.falling_star"] = "own M4 6 L52 42 L42 56 Z|deep M30 2 L60 40 L52 46 Z|own @star 64 66 66 20|pale @star 64 66 34 20",
            ["ysolt.foretell"] = "own @eye 50 54 96 0|dark O 50 54 20|pale @star 50 54 34 0|own4 M50 22 L50 8|own4 M26 28 L18 16|own4 M74 28 L82 16",
            ["ysolt.solar_wind"] = "own @burst 50 50 98 0|dark O 50 50 21|pale5 O 50 50 17|own O 50 50 8",
            ["ysolt.conjunction"] = "own O 22 78 17|pale O 50 50 19|own O 78 22 17|deep O 26 74 10|dark O 54 46 11|deep O 82 18 10|pale3 M4 96 L10 90|pale3 M90 10 L96 4|fire @star 84 80 20 0|fire @star 18 24 20 0",
            // Gawen, the Longbowman
            ["gawen.clothyard_shaft"] = "own @arrow 54 46 118 45|pale3 M6 60 L26 80|pale3 M4 76 L16 88",
            ["gawen.stave"] = "own8 M16 90 L88 14|pale4 M10 46 Q14 14 50 10|pale4 M90 54 Q86 86 50 90|pale M40 2 L56 10 L42 20 Z|pale M60 98 L44 90 L58 80 Z",
            ["gawen.draw_to_the_ear"] = "own @bow 58 50 100 0|deep3 M50 4 L16 50 L50 96|pale @arrow 52 50 78 90",
            ["gawen.arrow_storm"] = "own @arrow 24 34 56 160|pale @arrow 54 28 54 160|own @arrow 82 40 56 160|pale @arrow 42 66 50 160|own @arrow 70 74 46 160|deep4 M8 94 L92 94",
            // Blaise, the Herald
            ["blaise.proclamation"] = "own M4 76 L10 84 L60 50 L82 62 Q84 34 70 12 L54 42 Z|pale O 9 79 6|deep M22 74 L50 55 L56 90 L42 82 L32 94 Z|fire5 M84 8 Q98 30 94 56",
            ["blaise.standard"] = "pale M20 6 L27 6 L27 98 L20 98 Z|own M27 10 L92 10 L78 32 L92 56 L27 56 Z|pale @crown 50 33 30 0|pale O 23 6 6",
            ["blaise.to_me"] = "pale O 50 40 11|own M32 72 Q34 54 50 54 Q66 54 68 72 Z|fire @chevron 50 88 34 0|fire @chevron 16 48 34 90|fire @chevron 84 48 34 270|fire @chevron 50 12 34 180",
            ["blaise.kings_silence"] = "own @crown 50 46 88 0|own M12 82 L88 82 L88 94 L12 94 Z|dark16 M14 88 L86 10|pale7 M14 88 L86 10",
            // Regalia: one thing each
            ["regalia.iron_band"] = "own M10 38 Q50 58 90 38 L90 62 Q50 84 10 62 Z|deep M10 38 Q50 18 90 38 Q50 58 10 38 Z|pale O 30 60 4|pale O 50 64 4|pale O 70 60 4",
            ["regalia.quick_gauntlet"] = "own M28 96 L28 60 L18 44 Q18 34 28 38 L34 46 L34 18 L46 14 L48 40 L50 10 L62 10 L62 40 L66 16 L77 20 L74 60 L74 96 Z|deep4 M28 74 L74 74|deep4 M28 84 L74 84|pale4 M4 20 L22 20|pale4 M2 60 L14 60",
            ["regalia.ember_shard"] = "own M50 2 L74 34 L62 96 L38 96 L26 34 Z|deep M50 2 L74 34 L62 96 L52 42 Z|fire @flame 48 58 40 0",
            ["regalia.ward_plate"] = "own M20 10 L36 6 Q50 22 64 6 L80 10 L92 34 L78 42 L78 84 Q50 98 22 84 L22 42 L8 34 Z|deep4 M50 20 L50 90|deep4 M24 50 Q50 62 76 50|pale4 M24 68 Q50 80 76 68",
            ["regalia.hollow_veil"] = "deep M12 98 Q8 4 50 4 Q92 4 88 98 L72 88 L60 98 L50 88 L40 98 L28 88 Z|own O 50 44 27|dark O 40 42 6|dark O 60 42 6|pale3 M20 70 Q50 84 80 70",
            ["regalia.ruby_heart"] = "own M50 94 L8 44 L20 16 L40 14 L50 28 L60 14 L80 16 L92 44 Z|pale M20 16 L40 14 L50 28 L36 44 L8 44 Z|deep M50 94 L36 44 L64 44 Z",
            ["regalia.skinning_knife"] = "own M58 4 Q86 30 74 60 L52 66 Z|pale4 M60 14 Q78 34 69 56|deep M50 64 L70 60 L74 68 L52 74 Z|dark M54 74 L68 71 L58 98 Q48 100 44 94 Z",
            ["regalia.boar_spear"] = "deep7 M12 98 L64 34|own M92 2 L84 40 L56 14 Z|pale4 M88 8 L70 28|own6 M48 32 L68 52|dark4 M54 40 L46 60|dark4 M60 46 L58 66|fire O 47 63 4",
            ["regalia.moor_lantern"] = "deep4 M34 22 Q50 -6 66 22|own M28 22 L72 22 L66 34 L34 34 Z|own4 M34 34 L30 80|own4 M66 34 L70 80|own4 M50 34 L50 80|fire @flame 50 60 34 0|own M24 80 L76 80 L82 94 L18 94 Z|pale3 M6 60 Q14 52 20 60|pale3 M80 52 Q88 44 94 52",
            ["regalia.wolf_mantle"] = "own M50 20 Q92 26 96 96 L78 84 L66 98 L50 84 L34 98 L22 84 L4 96 Q8 26 50 20 Z|deep M30 4 L42 18 L58 18 L70 4 L72 34 L50 58 L28 34 Z|dark O 42 30 3|dark O 58 30 3|pale3 M44 44 L50 50 L56 44",
            ["regalia.pilgrim_boots"] = "own @boot 44 50 92 0|deep M22 82 L85 82 L85 94 L22 94 Z|pale4 M36 24 L54 24|pale4 M36 38 L54 38|pale4 M36 52 L54 52",
            ["regalia.kingsbane"] = "own @broad 50 50 100 0|dark @crown 50 24 18 0|pale4 M50 40 L50 64|fire O 50 71 4",
            ["regalia.ashen_scepter"] = "own M46 40 L54 40 L54 98 L46 98 Z|pale6 O 50 26 19|fire @flame 50 25 28 0|own M36 46 L64 46 L60 54 L40 54 Z",
            ["regalia.gaolers_mantle"] = "own M50 8 Q90 14 96 78 Q74 66 66 80 Q50 70 34 80 Q26 66 4 78 Q10 14 50 8 Z|pale5 O 50 46 12|pale M47 58 L53 58 L53 96 L47 96 Z|pale M53 78 L66 78 L66 84 L53 84 Z|pale M53 88 L63 88 L63 94 L53 94 Z",
            ["regalia.wraith_cowl"] = "own M50 2 Q88 14 86 58 L94 96 L6 96 L14 58 Q12 14 50 2 Z|dark M50 20 Q72 28 70 60 Q64 82 50 84 Q36 82 30 60 Q28 28 50 20 Z|pale O 41 52 5|pale O 59 52 5",
            ["regalia.courier_greaves"] = "own @boot 56 54 84 0|deep M36 84 L93 84 L93 95 L36 95 Z|pale M40 34 Q14 34 2 10 Q26 12 40 20 Z|pale M40 50 Q20 52 8 34 Q28 36 40 38 Z|pale M40 64 Q26 66 16 54 Q30 54 40 54 Z",
            ["regalia.tallow_candle"] = "own @candle 50 58 78 0|pale M39 52 L47 52 L47 95 L39 95 Z|deep M61 52 Q68 60 63 74 L61 74 Z|own M28 88 L72 88 L78 97 L22 97 Z|fire @flame 50 24 40 0",
            ["regalia.votive_wick"] = "own M22 46 L78 46 L70 94 L30 94 Z|deep M22 46 L78 46 L76 56 L24 56 Z|pale4 M34 64 L38 86|dark M48 34 L52 34 L52 48 L48 48 Z|fire @flame 50 20 34 0|fire3 M14 30 L22 34|fire3 M86 30 L78 34",
            ["regalia.hourglass"] = "own M20 4 L80 4 L80 15 L20 15 Z|own M20 85 L80 85 L80 96 L20 96 Z|pale M28 15 L72 15 Q70 40 54 50 Q70 60 72 85 L28 85 Q30 60 46 50 Q30 40 28 15 Z|deep M36 28 L64 28 Q60 42 50 48 Q40 42 36 28 Z|deep M34 85 Q38 68 50 64 Q62 68 66 85 Z|deep3 M50 48 L50 66",
            ["regalia.mended_band"] = "own9 O 50 50 38|dark M44 4 L56 4 L52 24 L46 24 Z|pale4 M36 8 L64 20|pale4 M36 20 L64 8|deep3 O 50 50 30|fire O 50 88 5",
            ["regalia.regicide"] = "own @broad 34 50 96 -28|own @broad 66 50 96 28|pale @crown 50 30 34 0|dark O 50 66 7",
            ["regalia.notched_axe"] = "deep M46 6 L54 6 L54 98 L46 98 Z|own M54 12 Q92 10 94 46 Q80 38 54 46 Z|own M46 12 Q8 10 6 46 Q20 38 46 46 Z|dark M84 20 L94 22 L86 28 Z|dark M91 34 L98 38 L89 40 Z|pale4 M48 60 L56 64|pale4 M48 68 L56 72|pale4 M48 76 L56 80",
            ["regalia.broken_oath"] = "own M42 50 L58 50 L58 72 L42 72 Z|own M26 70 L74 70 L74 78 L26 78 Z|deep M46 78 L54 78 L54 98 L46 98 Z|own M42 50 L48 40 L52 48 L58 38 L58 52 L42 52 Z|pale M46 4 L62 10 L68 34 L60 28 L54 36 L50 26 Z|pale3 M22 24 L34 34|pale3 M16 44 L30 46",
            ["regalia.twin_stilettos"] = "own @needle 34 50 98 18|own @needle 66 50 98 -18|pale3 M8 22 L18 32|pale3 M92 22 L82 32|pale3 M4 40 L14 46|pale3 M96 40 L86 46",
            ["regalia.pyre_scepter"] = "own M46 48 L54 48 L54 99 L46 99 Z|deep M26 40 L74 40 L62 60 L38 60 Z|fire @flame 50 24 52 0|fire @flame 28 32 26 -16|fire @flame 72 32 26 16|pale4 M30 45 L70 45",
            ["regalia.lasting_taper"] = "own M42 34 L58 34 L58 82 L42 82 Z|deep M30 80 L70 80 L64 90 L78 97 L22 97 L36 90 Z|pale3 M42 46 L58 46|pale3 M42 58 L58 58|pale3 M42 70 L58 70|fire @flame 50 18 32 0|fire3 O 50 20 20",
            ["regalia.vigil_censer"] = "pale3 M50 2 L24 44|pale3 M50 2 L76 44|pale3 M50 2 L50 36|own M20 50 Q22 88 50 90 Q78 88 80 50 Z|deep M24 48 Q50 26 76 48 Z|dark O 36 64 5|dark O 50 68 5|dark O 64 64 5|own M38 90 L62 90 L66 97 L34 97 Z|fire O 50 68 3",
            ["regalia.black_ledger"] = "own M16 8 L80 8 L80 92 L16 92 Z|deep M16 8 L28 8 L28 92 L16 92 Z|pale M80 12 L88 16 L88 96 L24 96 L20 92 L80 92 Z|pale3 M38 26 L70 26|pale3 M38 38 L70 38|pale3 M38 50 L70 50|pale3 M38 62 L58 62|fire M64 58 L70 58 L70 78 L67 74 L64 78 Z",
            ["regalia.dungeon_plate"] = "own M20 6 L38 12 L62 12 L80 6 L94 36 L80 46 L76 94 L24 94 L20 46 L6 36 Z|dark4 M36 30 L36 86|dark4 M50 30 L50 86|dark4 M64 30 L64 86|pale4 M28 44 L72 44|pale4 M28 68 L72 68|fire O 50 56 4",
            ["regalia.royal_shroud"] = "own @cloak 50 54 100 0|deep M50 20 L58 92 L42 92 Z|pale @crown 50 14 30 0|pale3 M24 72 Q50 84 76 72|dark O 43 36 3|dark O 57 36 3",
            ["regalia.hollow_heart"] = "own M50 96 L8 46 L18 16 L38 12 L50 28 L62 12 L82 16 L92 46 Z|dark M50 78 L26 46 L32 32 L50 44 L68 32 L74 46 Z|fire @flame 50 56 22 0|pale3 M14 44 L22 20 L36 18",
            ["regalia.abbey_chalice"] = "own M20 10 L80 10 Q80 54 54 58 L54 82 L46 82 L46 58 Q20 54 20 10 Z|deep M26 10 L74 10 L73 20 L27 20 Z|own M28 82 L72 82 L78 94 L22 94 Z|pale O 50 36 7|pale4 M30 26 Q32 44 42 50",
            ["regalia.mourning_rosary"] = "own5 O 50 38 30|pale O 50 8 6|pale O 24 23 6|pale O 76 23 6|pale O 22 50 6|pale O 78 50 6|pale O 36 66 6|pale O 64 66 6|own M46 68 L54 68 L54 78 L64 78 L64 85 L54 85 L54 99 L46 99 L46 85 L36 85 L36 78 L46 78 Z",
            ["regalia.choir_bell"] = "own @bell 50 46 84 0|pale4 M26 66 L74 66|deep M44 2 L56 2 L56 12 L44 12 Z|fire3 M6 30 Q0 46 6 62|fire3 M94 30 Q100 46 94 62|fire3 M14 36 Q10 46 14 56|fire3 M86 36 Q90 46 86 56",
            ["regalia.iron_sabatons"] = "own @boot 48 50 96 0|deep M22 84 L92 84 L92 96 L22 96 Z|dark4 M26 26 L60 26|dark4 M26 42 L60 42|dark4 M28 58 L66 58|pale O 36 34 3|pale O 36 50 3|pale4 M70 66 L86 78",
            ["regalia.vigil_boots"] = "own @boot 40 52 92 0|deep M16 84 L80 84 L80 95 L16 95 Z|pale4 M20 20 L52 20|fire @flame 78 36 40 0|fire3 M62 18 L68 24|fire3 M94 18 L88 24",
            ["regalia.gate_breaker"] = "dark M8 14 L64 14 L64 96 L8 96 Z|deep4 M27 14 L27 96 M46 14 L46 96|deep6 M8 34 L64 34 M8 76 L64 76|own7 M30 56 L92 56|own M22 44 L40 44 L40 68 L22 68 L12 56 Z|pale4 M70 26 L82 14 M74 38 L92 32 M70 84 L82 96",
            ["regalia.silver_snuffer"] = "own7 M50 30 Q78 22 90 4|own M30 18 L54 30 L46 62 L6 42 Z|deep M8 36 L49 57 L46 64 L4 44 Z|pale4 M32 26 L24 40|deep M22 78 L42 78 L42 98 L22 98 Z|dark4 M32 78 L32 70",
            ["regalia.shrouded_boots"] = "own @boot 48 50 96 0|deep M22 84 L92 84 L92 96 L22 96 Z|pale @cloak 42 34 54 0|dark O 42 24 6",
            ["regalia.wrath_cordial"] = "own M42 12 L58 12 L58 32 Q84 44 84 68 Q84 96 50 96 Q16 96 16 68 Q16 44 42 32 Z|deep M38 4 L62 4 L62 16 L38 16 Z|dark O 50 66 22|pale @knife 50 66 36 28|pale4 M26 62 Q26 50 36 44",
            ["regalia.candle_cordial"] = "own M40 14 L60 14 L60 40 L84 88 Q86 96 76 96 L24 96 Q14 96 16 88 L40 40 Z|deep M36 5 L64 5 L64 18 L36 18 Z|dark M41 54 L59 54 L74 86 L26 86 Z|fire @flame 50 70 28 0|pale4 M44 24 L44 38",
            ["regalia.gaolers_stout"] = "own7 M68 42 Q94 40 92 62 Q90 84 68 80|own M16 30 L70 30 L74 96 L12 96 Z|deep M15 50 L71 50 L72 58 L14 58 Z|deep M13 80 L73 80 L74 88 L12 88 Z|pale O 24 26 10 O 40 20 12 O 58 25 11|pale4 M26 64 L26 74",
            ["regalia.watch_candle"] = WatchCandle,
            ["regalia.rusty_shackle"] = RustyShackle,
            ["device.watch_candle"] = WatchCandle,
            // The spells of one's choice
            ["spell.servants_door"] = "deep M20 95 L20 36 Q22 6 50 6 Q78 6 80 36 L80 95 Z|dark M28 95 L28 38 Q30 14 50 14 Q70 14 72 38 L72 95 Z|fire @flame 50 60 34 0|own M28 95 L28 38 Q29 26 36 20 L46 34 L46 95 Z|pale O 41 62 3|own5 M10 95 L90 95",
            ["spell.candle_step"] = "pale3 M8 88 Q26 60 44 74|own @foot 32 66 40 40|own @foot 60 38 40 40|fire @flame 82 18 28 0|pale3 M40 92 Q58 78 70 60|pale3 M14 70 L22 58",
            ["spell.kings_brand"] = "deep7 M50 60 L50 98|own O 50 38 32|dark O 50 38 25|fire @crown 50 38 40 0|fire4 M12 60 L4 70|fire4 M88 60 L96 70|fire4 M20 8 L14 0|fire4 M80 8 L86 0",
            ["spell.mending_prayer"] = "own M46 92 L22 92 L20 62 Q34 44 44 14 Q50 10 50 20 L49 92 Z|own M54 92 L78 92 L80 62 Q66 44 56 14 Q50 10 50 20 L51 92 Z|deep M18 84 L48 84 L48 98 L18 98 Z|deep M52 84 L82 84 L82 98 L52 98 Z|pale3 M26 26 L16 14|pale3 M74 26 L84 14|pale3 M18 44 L6 38|pale3 M82 44 L94 38",
            ["spell.funeral_bells"] = "deep @bell 28 40 50 -18|deep @bell 72 40 50 18|own @bell 50 58 74 0|pale4 M12 80 Q4 68 8 56|pale4 M88 80 Q96 68 92 56|dark M36 62 L64 62 L65 67 L35 67 Z",
            ["spell.gaolers_grip"] = "deep M34 98 L34 68 L68 68 L68 98 Z|own M26 72 L26 34 Q26 26 33 26 Q38 26 38 34 L38 24 Q39 16 45 16 Q51 16 51 24 L51 22 Q52 15 58 15 Q64 16 64 24 L64 32 Q65 26 70 26 Q76 27 76 34 L76 60 Q74 72 66 76 L36 76 Z|dark M38 34 L38 52 L41 52 L41 34 Z|dark M51 26 L51 50 L54 50 L54 26 Z|dark M64 34 L64 52 L67 52 L67 34 Z|pale5 M28 84 L74 84|pale5 O 84 84 8",
            ["spell.fallen_stones"] = "own M6 92 L10 60 L38 56 L42 92 Z|deep M36 92 L40 48 L70 52 L68 92 Z|own M64 92 L68 62 L92 64 L95 92 Z|own M28 54 L34 28 L62 30 L62 50 Z|pale4 M22 8 L26 26|pale4 M50 4 L50 20|pale4 M78 14 L74 38",
            ["spell.riders_haste"] = "own M66 6 L82 6 Q90 40 80 66 Q66 92 40 84 Q24 78 26 58 L40 56 Q40 70 52 70 Q64 66 67 46 Q70 26 66 6 Z|dark O 75 20 3|dark O 76 38 3|dark O 69 58 3|dark O 54 77 3|pale4 M6 30 L44 30|pale4 M2 44 L36 44|pale4 M10 94 L34 94",
            ["spell.second_skin"] = "deep @cloak 50 52 96 0|own @cloak 50 54 76 0|pale @shield 50 60 40 0|deep3 M50 44 L50 78|deep3 M36 56 L64 56",
            ["spell.headsmans_due"] = "deep M46 4 L56 4 L56 98 L46 98 Z|own M54 12 Q84 4 94 26 Q98 46 88 64 Q76 48 54 50 Z|pale M94 26 Q98 46 88 64 Q90 44 86 24 Z|own M46 20 L28 26 L28 38 L46 42 Z|fire3 M66 74 L76 84|fire3 M72 66 L86 72",
            ["device.rusty_shackle"] = RustyShackle,
        };
    }
}
