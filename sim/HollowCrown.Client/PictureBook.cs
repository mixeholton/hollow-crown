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
    public static partial class PictureBook
    {
        internal static readonly Dictionary<string, string> Pages = new Dictionary<string, string>
        {
            // What is no ability: an attack, in the death recap
            [RecapHud.Attack] = "deep @burst 50 50 104 0|own @sword 50 50 100 45|pale4 M22 14 L40 32|pale4 M70 86 L88 68",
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
            // Bram, the Tanner
            ["bram.fleshing_beam"] = "deep M6 88 Q50 40 94 88 L94 98 Q50 52 6 98 Z|own M4 30 Q50 58 96 30 L92 46 Q50 74 8 46 Z|pale4 M10 45 Q50 72 90 45|deep M0 22 L12 26 L10 44 L0 40 Z|deep M100 22 L88 26 L90 44 L100 40 Z",
            ["bram.salt_cure"] = "own M50 4 L64 16 L88 10 L80 34 L96 52 L78 66 L84 94 L60 84 L50 98 L40 84 L16 94 L22 66 L4 52 L20 34 L12 10 L36 16 Z|deep3 M50 18 L50 84|pale O 34 38 5|pale O 62 32 4|pale O 66 56 5|pale O 38 62 4|pale O 52 48 4",
            ["bram.tenterhooks"] = "deep M4 78 L96 78 L96 92 L4 92 Z|own6 M16 78 L16 40 Q16 20 32 22|own6 M44 78 L44 32 Q44 10 62 12|own6 M72 78 L72 40 Q72 20 90 22|pale M36 14 L40 30 L26 26 Z|pale M66 4 L70 20 L56 16 Z|pale M94 14 L98 30 L84 26 Z",
            ["bram.strip_the_bark"] = "deep M34 2 L66 2 L70 98 L30 98 Z|own M34 2 L50 2 L48 40 Q40 66 10 78 Q28 50 32 30 Z|own M66 2 L58 2 L60 34 Q66 58 92 66 Q76 44 70 26 Z|pale4 M52 12 L52 90|pale3 M42 74 L42 94|pale3 M62 66 L62 92",
            // Maud, the Ratcatcher
            ["maud.sack_of_rats"] = "own M30 26 Q4 60 16 92 L70 92 Q80 58 56 26 Z|deep5 M26 26 L60 26|deep M30 24 L24 6 L42 14 L58 4 L56 24 Z|pale @rat 72 78 54 0|pale @rat 40 66 40 0",
            ["maud.tainted_knife"] = "own @knife 42 46 96 36|pale @drop 74 60 24 0|own @drop 84 84 18 0|own @drop 58 86 16 0",
            ["maud.scurry"] = "own @rat 58 52 84 0|pale4 M2 34 L26 34|pale4 M0 78 L30 78|pale4 M4 90 L20 90",
            ["maud.the_reckoning"] = "pale M6 6 L62 6 L62 40 L6 40 Z|deep3 M14 16 L54 16|deep3 M14 24 L54 24|deep3 M14 32 L38 32|own @rat 34 60 54 0|own @rat 72 70 54 0|deep @rat 38 86 54 0",
            // Aldous, the Alchemist
            ["aldous.vitriol"] = "deep M36 6 L64 6 L64 14 L58 14 L58 34 L88 80 Q92 94 78 94 L22 94 Q8 94 12 80 L42 34 L42 14 L36 14 Z|own M32 56 L68 56 L82 80 Q86 88 76 88 L24 88 Q14 88 18 80 Z|pale O 42 72 6|pale O 60 66 4|pale O 58 80 5",
            ["aldous.fire_pot"] = "own O 50 64 32|deep M38 26 L62 26 L64 38 L36 38 Z|deep4 M22 58 Q50 72 78 58|fire @flame 50 16 32 0|fire4 M12 24 L24 32|fire4 M88 24 L76 32",
            ["aldous.fumes"] = "deep M24 74 L76 74 L70 96 L30 96 Z|own @smoke 44 44 76 0|pale @smoke 60 26 50 180|own4 M18 70 L82 70",
            ["aldous.aqua_regia"] = "own M4 72 Q26 58 50 72 Q74 86 96 72 L96 96 L4 96 Z|deep @crown 50 50 72 -12|own M20 60 L30 40 L36 62 Z|own M64 62 L72 34 L80 58 Z|pale O 26 22 6|pale O 48 12 5|pale O 74 18 7",
            // Lenore, the Bloodletter
            ["lenore.lancet"] = "deep M20 64 L36 80 L18 98 L2 82 Z|own M28 58 L42 72 L96 4 Z|pale3 M36 64 L90 12|deep @drop 76 70 28 0|deep @drop 58 88 18 0",
            ["lenore.open_vein"] = "pale M2 36 Q40 24 98 38 L98 66 Q40 56 2 66 Z|own6 M10 50 Q34 38 50 50 Q68 60 92 48|deep6 M50 38 L50 62|own @drop 50 84 30 0",
            ["lenore.cupping_glass"] = "own M22 78 Q10 8 50 8 Q90 8 78 78 Z|deep M28 78 Q26 52 50 50 Q74 52 72 78 Z|deep M12 78 L88 78 L88 90 L12 90 Z|pale5 M32 60 Q26 28 44 18|fire @flame 50 34 22 0",
            ["lenore.bleed_white"] = "own @drop 50 32 58 0|own @drop 18 40 28 0|own @drop 82 40 28 0|pale M4 74 L96 74 Q90 98 50 98 Q10 98 4 74 Z|deep4 M10 74 L90 74",
            // Perrin, the Glazier
            ["perrin.shaft_of_light"] = "own M4 88 L52 32 L62 42 L12 96 Z|own M58 34 L92 72 L84 80 L52 42 Z|pale4 M46 14 L76 44|fire @star 58 30 34 0",
            ["perrin.looking_glass"] = "deep M50 2 Q82 4 82 42 Q82 78 50 80 Q18 78 18 42 Q18 4 50 2 Z|own M50 10 Q72 12 72 42 Q72 70 50 72 Q28 70 28 42 Q28 12 50 10 Z|deep M44 78 L56 78 L60 92 L74 98 L26 98 L40 92 Z|pale4 M38 48 L58 22|pale4 M46 56 L62 34",
            ["perrin.dazzle"] = "own @burst 50 50 100 0|deep @eye 50 50 66 0|dark O 50 50 11|pale6 M22 76 L78 24",
            ["perrin.burning_glass"] = "own8 O 38 34 28|pale O 38 34 20|own8 M58 54 L84 82|deep4 M28 26 Q34 20 42 20|fire3 M30 54 L22 78|fire3 M44 56 L26 78|fire @flame 22 84 28 0",
            // Wat, the Miller
            ["wat.millstone"] = "own O 54 50 42|deep O 54 50 11|deep4 M54 14 L54 34|deep4 M54 66 L54 86|deep4 M18 50 L38 50|deep4 M70 50 L90 50|deep4 M29 25 L43 39|deep4 M65 61 L79 75|pale4 M2 26 L12 32|pale4 M0 80 L14 74",
            ["wat.sackcloth"] = "own M22 26 Q8 60 18 94 L82 94 Q92 60 78 26 Z|deep M22 24 L14 6 L38 14 L50 4 L62 14 L86 6 L78 24 Z|deep6 M22 27 L78 27|pale4 M36 50 L64 78|pale4 M64 50 L36 78",
            ["wat.grind"] = "deep M8 66 Q50 54 92 66 L92 86 Q50 98 8 86 Z|own M14 44 Q50 32 86 44 L86 62 Q50 74 14 62 Z|pale6 M72 40 L82 8|pale O 82 8 7|pale4 M26 56 Q50 64 74 56",
            ["wat.the_mill_turns"] = "own M46 44 L30 2 L48 2 L54 44 Z|own M56 46 L98 30 L98 48 L56 54 Z|own M54 56 L70 98 L52 98 L46 56 Z|own M44 54 L2 70 L2 52 L44 46 Z|deep O 50 50 10|pale3 M39 4 L49 42|pale3 M96 39 L58 50",
            ["wat.third_blow"] = "own @hammer 56 48 84 32|pale @star 24 22 30 0|pale4 M8 60 L20 62|pale4 M12 78 L24 74",
            // Corvin, the Chimney Sweep
            ["corvin.flue_brush"] = "deep6 M96 96 L46 46|own @burst 34 34 72 20|deep O 34 34 9",
            ["corvin.soot"] = "own @smoke 44 40 88 0|own @smoke 60 66 80 180|pale @eye 48 52 40 0|own O 48 52 7",
            ["corvin.up_the_flue"] = "deep M20 96 L20 30 L12 30 L12 18 L88 18 L88 30 L80 30 L80 96 Z|dark M34 96 L34 40 L66 40 L66 96 Z|pale @boot 52 74 36 0|pale @smoke 50 12 50 0|pale4 M40 50 L50 40 L60 50",
            ["corvin.chimney_fire"] = "deep M20 98 L20 58 L12 58 L12 46 L88 46 L88 58 L80 58 L80 98 Z|fire @flame 50 26 58 0|fire @flame 28 34 30 -14|fire @flame 72 34 30 14|dark M36 98 L36 70 L64 70 L64 98 Z",
            // Lambert, the Clockmaker
            ["lambert.pendulum"] = "deep5 M50 4 L76 70|own O 78 76 18|pale O 78 76 8|deep4 M50 4 L24 70|own5 O 22 76 14|deep M38 0 L62 0 L62 8 L38 8 Z",
            ["lambert.mark_the_hour"] = "own O 50 50 44|deep O 50 50 36|pale4 M50 20 L50 26|pale4 M50 74 L50 80|pale4 M20 50 L26 50|pale4 M74 50 L80 50|pale6 M50 50 L50 28|pale6 M50 50 L66 60|own O 50 50 6",
            ["lambert.wind_the_spring"] = "own6 M50 50 Q58 40 64 52 Q66 70 46 70 Q26 66 30 44 Q38 22 62 26 Q86 34 82 62 Q76 90 44 90|deep M70 4 L90 4 L90 18 L84 18 L84 34 L76 34 L76 18 L70 18 Z",
            ["lambert.the_clock_stops"] = "own O 50 50 46|pale O 50 50 38|deep6 M50 50 L50 20|deep6 M50 50 L50 34|dark5 M30 4 L44 34 L34 48 L52 66 L42 96|deep O 50 50 6",
            // Piers, the Fletcher
            ["piers.fan_of_five"] = "own @arrow 24 62 60 -50|own @arrow 33 46 74 -26|pale @arrow 50 42 80 0|own @arrow 67 46 74 26|own @arrow 76 62 60 50",
            ["piers.fletch"] = "own M50 4 Q78 26 66 68 L50 82 Z|pale M50 4 Q22 26 34 68 L50 82 Z|deep4 M50 2 L50 98|deep3 M50 40 L64 30|deep3 M50 56 L66 46|deep3 M50 40 L36 30|deep3 M50 56 L34 46",
            ["piers.side_step"] = "own @boot 58 50 80 0|pale4 M2 30 L26 30|pale4 M0 52 L22 52|pale4 M6 74 L24 74",
            ["piers.three_on_a_string"] = "own @bow 62 50 92 0|deep3 M55 6 L55 94|pale @arrow 44 32 80 90|pale @arrow 44 50 80 90|pale @arrow 44 68 80 90",
            ["piers.bodkin"] = "own M50 0 L60 46 L50 62 L40 46 Z|deep M44 60 L56 60 L56 98 L44 98 Z|pale3 M50 8 L50 54",
            ["piers.broadhead"] = "own M50 0 L86 66 L56 52 L56 60 L44 60 L44 52 L14 66 Z|deep M44 60 L56 60 L56 98 L44 98 Z|pale3 M50 10 L50 50|own @drop 84 84 22 0",
            ["piers.blunt"] = "own M26 8 L74 8 L78 36 L60 48 L40 48 L22 36 Z|deep M44 48 L56 48 L56 98 L44 98 Z|pale4 M30 18 L70 18",
            // Edith, the Draper
            ["edith.pin"] = "own M8 96 L70 26 L76 32 Z|pale O 78 24 14|deep4 M10 44 Q34 36 44 56 Q52 76 76 68|pale O 74 20 5",
            ["edith.curtain"] = "deep M2 6 L98 6 L98 14 L2 14 Z|own M8 14 L30 14 Q24 54 32 94 L8 94 Z|own M34 14 L66 14 Q60 54 68 94 L32 94 Q40 54 34 14 Z|own M70 14 L92 14 L92 94 L68 94 Q76 54 70 14 Z|deep3 M20 20 L18 92|deep3 M50 20 L50 92|deep3 M82 20 L82 92",
            ["edith.bolster"] = "own M8 40 Q50 22 92 40 Q100 56 92 74 Q50 90 8 74 Q0 56 8 40 Z|deep4 M22 38 Q16 56 22 76|deep4 M78 38 Q84 56 78 76|pale O 6 57 6|pale O 94 57 6|pale4 M38 46 L62 46",
            ["edith.drop_cloth"] = "own M50 10 Q88 22 98 94 L80 82 L64 96 L50 82 L36 96 L20 82 L2 94 Q12 22 50 10 Z|pale O 50 10 6|deep3 M50 18 L50 78|deep3 M40 20 Q28 50 26 78|deep3 M60 20 Q72 50 74 78",
            // Hob, the Potter
            ["hob.thrown_pot"] = "deep M36 34 L70 28 L72 38 L38 44 Z|own M40 42 L70 36 Q98 56 84 82 Q70 100 48 90 Q26 74 40 42 Z|pale4 M46 60 Q62 68 86 56|fire4 M2 40 L26 48|fire4 M4 66 L28 68|fire4 M14 92 L34 84",
            ["hob.kiln"] = "own M8 96 L8 52 Q12 10 50 10 Q88 10 92 52 L92 96 Z|deep M40 0 L60 0 L60 14 L40 14 Z|dark M26 96 L26 62 Q28 38 50 38 Q72 38 74 62 L74 96 Z|fire @flame 50 72 50 0|deep4 M12 44 L28 50|deep4 M88 44 L72 50",
            ["hob.potters_wheel"] = "deep M6 64 Q50 48 94 64 L94 76 Q50 92 6 76 Z|deep M44 80 L56 80 L60 98 L40 98 Z|own M34 62 Q18 36 38 20 L36 8 L64 8 L62 20 Q82 36 66 62 Q50 68 34 62 Z|pale4 M30 38 Q50 46 70 38|pale4 M6 40 Q2 26 12 14|pale4 M94 40 Q98 26 88 14",
            ["hob.shatter"] = "fire @burst 50 50 62 0|own M2 16 L30 4 L40 30 L18 42 Z|own M64 4 L96 18 L80 40 L60 30 Z|own M4 62 L30 58 L38 82 L14 96 Z|own M66 62 L98 60 L88 92 L62 84 Z|pale4 M8 20 L28 12|pale4 M70 12 L88 20|pale4 M12 68 L26 66",
            // Rolf, the Butcher
            ["rolf.cleaver"] = "deep M60 58 L72 50 L98 88 L86 98 Z|pale M4 26 L56 2 L78 48 L26 74 Q12 50 4 26 Z|own M4 26 Q12 50 26 74 L34 70 Q20 46 12 22 Z|dark O 58 18 5|own @drop 22 88 20 0|own @drop 44 84 14 0",
            ["rolf.leather_apron"] = "deep5 M32 12 Q50 -8 68 12|own M32 10 L68 10 L72 40 L92 46 L86 96 L14 96 L8 46 L28 40 Z|deep4 M10 48 L0 54|deep4 M90 48 L100 54|deep M32 62 L68 62 L66 82 L34 82 Z|pale3 M34 18 L66 18|deep @drop 24 74 12 0|deep @drop 78 84 10 0",
            ["rolf.after_them"] = "own @boot 60 46 84 0|deep4 M44 70 L98 76|own @drop 22 88 18 90|own @drop 6 62 14 90|own @drop 30 60 12 90|pale4 M0 24 L26 24|pale4 M4 40 L30 40",
            ["rolf.on_the_hook"] = "deep M4 0 L96 0 L96 12 L4 12 Z|pale8 M50 12 L50 40 Q84 48 76 74 Q66 96 42 90 Q26 84 26 66|pale M26 46 L36 70 L16 70 Z|deep5 O 50 22 7|own @drop 26 90 18 0|own @drop 84 92 12 0",
            // Emeric, the Steeplejack
            ["emeric.rod"] = "deep M20 86 L80 86 L86 98 L14 98 Z|own M46 22 L54 22 L56 88 L44 88 Z|own M50 0 L58 24 L42 24 Z|own4 M50 40 L24 22|own4 M50 40 L76 22|own O 24 20 6|own O 76 20 6|deep4 M38 60 L62 60|deep4 M36 74 L64 74",
            ["emeric.lightning"] = "deep5 M12 98 L12 24|deep5 M88 98 L88 24|deep O 12 20 9|deep O 88 20 9|own M12 14 L42 34 L36 44 L62 40 L56 54 L90 14 L70 72 L62 60 L44 78 L46 58 L22 62 Z|pale3 M16 22 L44 42 L42 52 L66 48 L66 56 L86 26",
            ["emeric.flash"] = "own @burst 50 50 104 11|pale @star 50 50 74 0|deep O 50 50 15|pale O 50 50 8",
            ["emeric.thunderhead"] = "own O 26 34 22|own O 54 24 24|own O 78 38 19|own M8 36 L94 40 Q92 56 78 56 L22 56 Q8 54 8 36 Z|deep5 M14 48 L88 48|fire M52 50 L70 50 L58 70 L72 70 L40 100 L50 78 L36 78 Z|pale4 M22 62 L16 82|pale4 M84 62 L78 82",
            // Rafe, the Knife-grinder
            ["rafe.thrown_blade"] = "own @knife 60 40 96 52|pale3 M50 40 L86 14|deep3 M4 60 L28 48|deep3 M0 78 L26 70|deep3 M10 94 L36 84",
            ["rafe.whetstone"] = "deep M4 68 L70 50 L96 64 L30 84 Z|own M4 68 L30 84 L30 98 L4 82 Z|own M30 84 L96 64 L96 78 L30 98 Z|pale @knife 52 34 92 66|fire4 M12 40 L4 28|fire4 M22 32 L20 16",
            ["rafe.sparks"] = "deep O 18 80 23|deep5 M30 62 L94 88|own M34 58 L96 4 L66 48 Z|fire M38 62 L100 34 L62 62 Z|own M40 66 L100 64 L62 74 Z|fire O 58 18 5|fire O 86 50 4|own O 74 82 5|pale O 38 36 4",
            ["rafe.the_great_wheel"] = "own O 46 48 44|deep O 46 48 36|own O 46 48 30|deep5 M46 18 L46 78|deep5 M16 48 L76 48|deep O 46 48 9|deep4 M20 98 L46 54|deep4 M72 98 L46 54|fire @star 90 20 24 0|fire @star 94 48 16 0|fire3 M78 14 L96 2",
            // Joan, the Laundress
            ["joan.slops"] = "deep4 M52 6 Q86 -6 98 26|deep M36 14 L92 34 L66 70 L30 52 Z|own M36 14 Q28 30 30 52 Q44 56 40 70 L34 84 L58 74 L52 88 L80 86 Q72 98 46 98 Q18 98 4 84 L22 86 L10 70 L26 74 Q14 34 36 14 Z|pale O 30 66 5|pale O 38 88 4|own O 88 74 6|own O 8 56 5|own O 72 80 4",
            ["joan.wash"] = "deep M10 48 L90 48 L82 96 L18 96 Z|deep4 M4 50 L96 50|own O 26 40 16|own O 50 32 20|own O 76 40 15|pale O 44 24 6|pale O 22 34 4|pale O 74 34 4|own O 84 14 8|own O 14 12 6|pale4 M28 62 L72 62|pale4 M26 78 L74 78",
            ["joan.starch"] = "own M30 8 L42 14 Q50 22 58 14 L70 8 L98 30 L84 48 L74 40 L74 96 L26 96 L26 40 L16 48 L2 30 Z|deep3 M50 22 L50 94|deep3 M38 44 L38 94|deep3 M62 44 L62 94|pale4 M12 30 L24 22|pale4 M88 30 L76 22",
            ["joan.great_wash_day"] = "deep4 M2 14 Q50 30 98 14|own M8 18 L34 22 L32 72 L10 68 Z|own M40 23 L62 23 L64 82 L38 82 Z|own M68 22 L92 18 L90 66 L70 72 Z|deep M14 12 L20 12 L20 26 L14 26 Z|deep M48 16 L54 16 L54 30 L48 30 Z|deep M80 12 L86 12 L86 26 L80 26 Z|pale O 20 86 6|pale O 78 88 8|pale O 58 94 5",
            // Osric, the Smith
            ["osric.hammer"] = "own @hammer 58 46 84 -38|deep M4 78 L52 78 L46 88 L10 88 Z|fire @burst 26 66 46 0|fire4 M4 52 L14 58|fire4 M52 62 L62 58|fire4 M12 40 L20 50",
            ["osric.bellows"] = "deep M34 20 L88 8 Q98 30 90 50 L34 62 Z|own M30 14 L84 -2 Q98 0 96 12 L40 34 Z|own M30 68 L84 84 Q98 82 96 70 L40 48 Z|own M34 26 L34 56 L6 46 L6 36 Z|dark4 M58 26 L58 56|dark4 M74 20 L74 62|pale3 M2 30 L-4 26|pale3 M2 52 L-4 56|deep5 M84 84 L98 96",
            ["osric.leather_and_iron"] = "deep @shield 50 52 98 0|own @shield 50 50 78 0|dark5 M22 28 L78 72|dark5 M78 28 L22 72|pale O 50 50 9|pale O 50 22 4|pale O 50 78 4|pale O 28 50 4|pale O 72 50 4",
            ["osric.the_forge"] = "fire @flame 50 28 62 0|deep M2 50 L78 50 Q98 50 100 42 L100 56 Q88 68 66 68 L64 80 L76 96 L24 96 L36 80 L34 68 Q12 66 2 50 Z|own M22 46 L82 46 L82 54 L22 54 Z|fire4 M8 36 L16 26|fire4 M92 32 L84 22",
            // Wilmot, the Gravedigger
            ["wilmot.spade"] = "deep7 M88 10 L48 52|deep6 M78 0 L98 20|own M34 40 L62 68 Q50 96 6 96 Q4 52 34 40 Z|pale4 M36 52 L18 82|dark3 M44 58 L58 72",
            ["wilmot.dig"] = "own M2 62 L98 62 L98 96 L2 96 Z|dark M24 62 L76 62 L70 90 L30 90 Z|deep M70 62 Q78 34 92 40 L98 62 Z|deep5 M36 58 L52 14|deep5 M44 10 L60 16|own M28 42 L46 48 Q44 62 32 72 Q24 58 28 42 Z|pale O 82 48 3|pale O 88 56 3",
            ["wilmot.up_again"] = "own M40 74 L38 44 L30 30 Q28 24 34 24 L42 34 L40 10 Q42 4 47 10 L50 30 L52 4 Q56 -2 60 4 L59 30 L64 10 Q69 6 71 12 L66 40 Q66 56 62 74 Z|deep M0 78 Q24 62 50 72 Q78 62 100 78 L100 96 L0 96 Z|dark M28 80 Q50 68 74 80 Q50 90 28 80 Z|pale4 M16 60 L22 50|pale4 M84 60 L78 50",
            ["wilmot.open_ground"] = "own O 50 50 48|dark M40 6 L60 6 L62 38 L38 38 Z|dark M10 62 L24 48 L44 68 L28 84 Z|dark M90 62 L76 48 L56 68 L72 84 Z|deep4 M50 40 L50 60|deep4 M50 60 L36 66|deep4 M50 60 L64 66|pale3 M40 6 L60 6|pale3 M10 62 L24 48|pale3 M90 62 L76 48",
            ["wilmot.grave"] = "own M22 78 L22 34 Q24 4 50 4 Q76 4 78 34 L78 78 Z|deep M4 78 Q50 62 96 78 L96 94 Q50 100 4 94 Z|dark5 M50 20 L50 56|dark5 M36 32 L64 32|pale3 M30 34 Q32 14 48 12",
            ["wilmot.fallen_in"] = "deep M2 54 L98 54 L98 96 L2 96 Z|dark M18 54 L82 54 L74 92 L26 92 Z|own @boot 50 34 62 24|pale4 M18 40 L10 30|pale4 M82 38 L90 28|pale4 M50 74 L50 86",
            // Isolde, the Weaver
            ["isolde.shuttle"] = "own M4 84 Q14 38 52 20 Q76 8 98 6 Q94 32 80 52 Q58 86 4 84 Z|dark M32 66 Q36 46 54 36 L70 32 Q64 48 52 58 Q42 66 32 66 Z|pale4 M36 60 L64 36|pale4 M42 64 L68 40|pale3 M4 84 Q-2 96 12 98 Q30 98 40 92",
            ["isolde.thread"] = "deep M4 20 L34 20 L34 30 L4 30 Z|deep M4 70 L34 70 L34 80 L4 80 Z|own M10 30 L28 30 L28 70 L10 70 Z|deep M66 20 L96 20 L96 30 L66 30 Z|deep M66 70 L96 70 L96 80 L66 80 Z|own M72 30 L90 30 L90 70 L72 70 Z|pale4 M28 42 Q50 66 72 42|dark3 M10 40 L28 44|dark3 M10 52 L28 56|dark3 M72 44 L90 40|dark3 M72 56 L90 52",
            ["isolde.draw_tight"] = "own @chevron 24 50 60 90|own @chevron 76 50 60 -90|deep O 50 50 13|pale4 M2 50 L98 50|pale4 M42 40 Q58 50 42 60|pale4 M58 40 Q42 50 58 60",
            ["isolde.the_loom"] = "pale3 M28 14 L28 88|pale3 M39 14 L39 88|pale3 M50 14 L50 88|pale3 M61 14 L61 88|pale3 M72 14 L72 88|own M24 56 L76 56 L76 86 L24 86 Z|deep M8 2 L18 2 L18 98 L8 98 Z|deep M82 2 L92 2 L92 98 L82 98 Z|deep M2 8 L98 8 L98 18 L2 18 Z|deep M2 84 L98 84 L98 92 L2 92 Z|dark3 M24 66 L76 66|dark3 M24 76 L76 76",
            // Fulk, the Falconer
            ["fulk.loose"] = "own @hawk 50 46 100 16|dark O 57 18 3|deep4 M46 66 L36 92|pale4 M4 74 Q12 84 24 86|pale4 M84 78 Q80 86 72 90",
            ["fulk.aloft"] = "own @hawk 50 26 84 0|pale @eye 50 74 88 0|dark O 50 74 15|deep3 M10 48 L18 56|deep3 M90 48 L82 56",
            ["fulk.lure"] = "deep4 M92 4 Q40 0 32 46|own @leaf 22 64 60 28|own @leaf 48 68 56 -18|dark O 34 46 7|pale3 M14 84 L30 52|pale3 M54 88 L42 54|pale4 M70 40 Q86 54 78 74|pale4 M84 32 Q104 54 92 82",
            ["fulk.the_stoop"] = "own M66 98 Q48 92 42 66 L12 14 Q32 18 46 34 L44 6 Q60 16 64 38 L88 30 Q82 58 72 72 Q74 88 66 98 Z|dark O 62 82 4|deep4 M50 40 L58 64|pale4 M24 2 L30 12|pale4 M64 2 L66 16|pale4 M94 14 L88 24|pale4 M2 24 L10 32",
            ["fulk.talons"] = "deep M30 -2 L70 -2 L66 26 L34 26 Z|own M34 20 L46 22 Q40 60 14 84 Q14 50 34 20 Z|own M44 22 L56 22 Q62 66 50 100 Q38 66 44 22 Z|own M54 22 L66 20 Q86 50 86 84 Q60 60 54 22 Z|pale3 M34 32 Q24 52 20 70|pale3 M50 34 L50 78|pale3 M66 32 Q76 52 80 70",
            // Agnes, the Beekeeper
            ["agnes.jar"] = "deep M28 8 L72 8 L72 20 L28 20 Z|own M30 20 L70 20 Q86 32 86 48 L82 94 L18 94 L14 48 Q14 32 30 20 Z|dark @bee 38 52 30 -20|dark @bee 62 70 30 30|dark @bee 60 40 22 10|pale4 M22 44 L26 82",
            ["agnes.guards"] = "deep @shield 50 52 88 0|own @bee 50 54 60 0|dark4 M41 56 L59 56|dark4 M42 66 L58 66|own @bee 10 20 26 -40|own @bee 90 20 26 40|own @bee 8 78 22 -100|own @bee 92 78 22 100",
            ["agnes.honey"] = "deep7 M94 6 L60 40|own O 42 56 27|dark4 M30 32 L66 68|dark4 M20 42 L56 78|dark4 M40 26 L72 56|own @drop 20 88 26 0|own @drop 44 96 14 0|pale O 34 46 5",
            ["agnes.the_whole_hive"] = "own M50 2 Q82 8 88 50 Q92 78 92 92 L8 92 Q8 78 12 50 Q18 8 50 2 Z|deep4 M24 26 Q50 36 76 26|deep4 M14 46 Q50 58 86 46|deep4 M10 68 Q50 80 90 68|dark M40 92 L40 80 Q50 68 60 80 L60 92 Z|pale @bee 8 20 24 -40|pale @bee 94 18 24 40|pale @bee 72 58 20 20",
            // Cuthbert, the Cooper
            ["cuthbert.barrel"] = "own M28 4 L72 4 Q94 50 72 96 L28 96 Q6 50 28 4 Z|dark3 M42 4 Q34 50 42 96|dark3 M58 4 Q66 50 58 96|deep M20 20 L80 20 L84 32 L16 32 Z|deep M16 68 L84 68 L80 80 L20 80 Z|pale4 M26 40 Q22 50 26 60|pale3 M2 30 Q-2 50 2 70|pale3 M98 30 Q102 50 98 70",
            ["cuthbert.stave_in"] = "own M20 24 L38 16 L42 92 L30 98 Q14 62 20 24 Z|own M80 24 L62 16 L58 92 L70 98 Q86 62 80 24 Z|own M4 40 L14 34 L20 88 L12 94 Z|own M96 40 L86 34 L80 88 L88 94 Z|pale @burst 50 44 62 0|deep5 M50 26 L50 -2|deep6 M36 0 L64 0|pale @drop 50 86 20 0",
            ["cuthbert.hoops"] = "own8 O 50 50 44|deep8 O 50 50 29|own7 O 50 50 14|pale3 M18 26 Q26 14 38 10|pale3 M30 34 Q34 28 40 26|dark O 50 94 3|dark O 50 79 3|dark O 6 50 3|dark O 94 50 3",
            ["cuthbert.the_great_tun"] = "own O 50 48 46|dark3 M28 10 L28 86|dark3 M42 4 L42 92|dark3 M58 4 L58 92|dark3 M72 10 L72 86|deep8 O 50 48 42|deep M4 88 L30 82 L34 98 L4 98 Z|deep M96 88 L70 82 L66 98 L96 98 Z|pale M44 60 L56 60 L56 68 L62 68 L62 78 L56 78 L56 74 L44 74 Z|pale4 M40 56 L60 56|fire @drop 59 88 14 0",
            // Dunstan, the Ploughman
            ["dunstan.furrow"] = "own M0 34 L100 34 L100 98 L0 98 Z|dark M44 34 L56 34 L72 98 L28 98 Z|deep M28 34 L44 34 L28 98 L2 98 Z|deep M72 34 L56 34 L72 98 L98 98 Z|pale3 M44 36 L30 94|pale3 M56 36 L70 94|deep4 M50 34 L50 6|deep4 M50 12 L34 2|deep4 M50 12 L66 2",
            ["dunstan.harrow"] = "deep M4 20 L96 20 L96 32 L4 32 Z|deep M4 50 L96 50 L96 62 L4 62 Z|deep M22 8 L34 8 L34 72 L22 72 Z|deep M66 8 L78 8 L78 72 L66 72 Z|own M8 62 L20 62 L14 98 Z|own M32 62 L44 62 L38 98 Z|own M56 62 L68 62 L62 98 Z|own M80 62 L92 62 L86 98 Z|pale O 28 26 4|pale O 72 26 4|pale O 28 56 4|pale O 72 56 4",
            ["dunstan.put_to_the_plough"] = "deep7 M2 12 Q30 20 48 54|deep7 M10 -2 Q42 10 60 48|deep7 M38 52 L98 40|own M34 50 L66 46 L82 86 Q56 92 34 74 Z|pale4 M44 60 L70 80|deep O 88 60 13|dark O 88 60 5|dark M0 88 L100 84 L100 98 L0 98 Z",
            ["dunstan.break_the_field"] = "own M4 26 L96 26 L104 98 L-4 98 Z|dark M20 26 L28 26 L22 98 L4 98 Z|dark M46 26 L54 26 L60 98 L40 98 Z|dark M72 26 L80 26 L96 98 L78 98 Z|pale3 M30 28 L26 96|pale3 M56 28 L63 96|fire O 50 14 10|fire4 M34 14 L24 14|fire4 M66 14 L76 14|fire4 M50 0 L50 -5",
            // Cecily, the Organist
            ["cecily.deep_pipe"] = "own M30 0 L70 0 L70 62 L58 98 L42 98 L30 62 Z|dark M36 62 L64 62 L60 74 L40 74 Z|pale4 M38 6 L38 54|deep3 M30 14 L70 14|pale4 M18 22 Q4 38 18 54|pale4 M82 22 Q96 38 82 54|pale3 M8 12 Q-10 38 8 64|pale3 M92 12 Q110 38 92 64",
            ["cecily.middle_voice"] = "own M16 14 L38 14 L38 66 L31 90 L23 90 L16 66 Z|own M62 14 L84 14 L84 66 L77 90 L69 90 L62 66 Z|dark M20 62 L34 62 L32 70 L22 70 Z|dark M66 62 L80 62 L78 70 L68 70 Z|pale4 M0 98 Q25 86 50 98 Q75 110 100 98|pale4 M22 20 L22 54|pale4 M68 20 L68 54|pale4 M44 34 Q50 24 56 34|pale4 M44 48 Q50 38 56 48|deep4 M8 4 L92 4",
            ["cecily.high_reed"] = "own M40 20 L60 20 L56 66 L56 96 L44 96 L44 66 Z|dark3 M50 26 L50 62|pale @star 50 8 26 0|pale4 M26 16 Q14 34 26 52|pale4 M74 16 Q86 34 74 52|pale3 M12 6 Q-6 34 12 62|pale3 M88 6 Q106 34 88 62|deep M36 66 L64 66 L64 76 L36 76 Z",
            ["cecily.full_organ"] = "deep M2 66 L98 66 L98 98 L2 98 Z|own M4 34 L16 34 L16 70 L4 70 Z|own M20 20 L32 20 L32 70 L20 70 Z|own M36 4 L48 4 L48 70 L36 70 Z|own M52 4 L64 4 L64 70 L52 70 Z|own M68 20 L80 20 L80 70 L68 70 Z|own M84 34 L96 34 L96 70 L84 70 Z|dark M7 56 L13 56 L13 62 L7 62 Z M23 54 L29 54 L29 60 L23 60 Z M39 52 L45 52 L45 58 L39 58 Z M55 52 L61 52 L61 58 L55 58 Z M71 54 L77 54 L77 60 L71 60 Z M87 56 L93 56 L93 62 L87 62 Z|pale M14 78 L86 78 L86 90 L14 90 Z|dark3 M28 78 L28 90|dark3 M42 78 L42 90|dark3 M56 78 L56 90|dark3 M70 78 L70 90",
            // Tamsin, the Tinker
            ["tamsin.punch"] = "own M58 4 L86 26 L46 62 L30 82 L22 76 L34 52 Z|deep M52 -2 L64 -4 L94 20 L92 32 L84 30 L56 8 Z|pale4 M58 16 L38 54|dark O 20 82 10|pale4 M8 70 L4 65|pale4 M33 90 L40 94|pale4 M14 94 L12 98",
            ["tamsin.clatter"] = "own O 38 54 34|deep7 O 38 54 28|deep8 M66 72 L96 96|own @hammer 74 26 56 40|pale4 M22 44 Q26 36 34 34|fire4 M46 14 L42 2|fire4 M30 14 L22 4|fire4 M94 54 L102 58",
            ["tamsin.pack_up"] = "own M20 26 Q50 10 80 26 L88 92 L12 92 Z|deep M18 26 L82 26 L86 54 Q50 68 14 54 Z|dark M44 52 L56 52 L56 68 L44 68 Z|deep5 M32 20 Q34 2 50 2 Q66 2 68 20|pale4 M22 70 L22 84|own5 M90 40 L102 22|own5 M8 40 L-2 24",
            ["tamsin.a_whole_box"] = "deep M6 50 L94 50 L88 98 L12 98 Z|own M2 44 L98 44 L98 56 L2 56 Z|pale5 M24 44 L18 12|pale6 M10 14 L26 9|pale5 M42 44 L42 2|pale6 M33 2 L51 2|pale5 M60 44 L66 8|pale6 M58 6 L75 9|pale5 M78 44 L88 18|pale6 M80 14 L96 21|dark3 M20 76 L80 76",
            // Beatrice, the Baker
            ["beatrice.loaf"] = "own M4 66 Q2 26 50 24 Q98 26 96 66 Q96 84 50 84 Q4 84 4 66 Z|deep5 M26 36 L36 58|deep5 M46 32 L54 56|deep5 M66 34 L74 56|pale4 M14 52 Q18 40 28 34|pale3 M30 16 Q24 8 32 0|pale3 M50 14 Q44 6 52 -2|pale3 M70 16 Q64 8 72 0",
            ["beatrice.hot_coals"] = "deep7 M98 8 L62 44|deep M12 38 L66 38 L58 66 L22 66 Z|fire O 26 36 11|fire O 42 30 12|fire O 56 36 9|own O 30 80 10|own O 52 88 9|own O 12 92 7|dark O 28 78 4|fire4 M30 14 L26 4|fire4 M48 12 L52 0",
            ["beatrice.flour"] = "own O 26 34 24|own O 56 26 26|own O 80 44 18|own O 48 50 20|deep M34 60 L72 52 L84 98 L30 98 Z|deep6 M30 60 L76 50|pale4 M44 72 L48 90|own O 8 62 5|own O 94 74 4|own O 14 80 4",
            ["beatrice.the_long_table"] = "own M-2 52 L102 52 L102 64 L-2 64 Z|deep M8 64 L20 64 L16 98 L6 98 Z|deep M80 64 L92 64 L94 98 L84 98 Z|pale M4 52 Q4 34 20 34 Q36 34 36 52 Z|pale M34 52 Q34 28 50 28 Q66 28 66 52 Z|pale M64 52 Q64 34 80 34 Q96 34 96 52 Z|dark3 M46 34 L50 44|dark3 M16 40 L20 48|dark3 M78 40 L82 48|fire @flame 50 10 26 0",
            ["beatrice.bread"] = "deep M10 38 Q0 8 34 8 L66 8 Q100 8 90 38 L90 96 L10 96 Z|own M18 38 Q12 16 36 16 L64 16 Q88 16 82 38 L82 88 L18 88 Z|deep O 36 38 4|deep O 60 32 3|deep O 66 58 5|deep O 40 66 4|deep O 52 50 3|pale4 M26 32 Q26 24 34 23",
            // Godwin, the Turnkey
            ["godwin.ring_of_keys"] = "own8 O 50 30 24|deep O 50 6 6|own M24 44 L34 40 L46 84 L36 88 Z|own M34 78 L18 84 L16 74 L30 68 Z|own M54 50 L66 48 L72 96 L60 98 Z|own M68 90 L84 88 L82 76 L68 78 Z|own M78 34 L88 28 L104 62 L94 66 Z|pale4 M32 20 Q40 10 52 10|pale4 M60 54 L64 86",
            ["godwin.shackle"] = "own9 O 26 30 20|own8 M44 44 Q58 40 60 52 Q60 64 46 62 Q36 56 44 44|own8 M60 58 Q76 54 78 66 Q78 78 64 76 Q54 70 60 58|own8 M78 74 Q94 72 94 84 Q92 96 80 92 Q72 84 78 74|deep M12 44 L26 50 L22 60 L8 54 Z|pale4 M14 22 Q20 14 32 14|pale3 M64 58 L74 60",
            ["godwin.iron_door"] = "own M18 98 L18 34 Q18 2 50 2 Q82 2 82 34 L82 98 Z|dark M34 28 L66 28 L66 46 L34 46 Z|own5 M42 28 L42 46|own5 M50 28 L50 46|own5 M58 28 L58 46|deep6 M18 58 L82 58|deep6 M18 84 L82 84|dark O 70 70 5|pale O 26 58 3|pale O 74 58 3|pale O 26 84 3|pale O 74 84 3|pale4 M26 30 Q28 12 44 8",
            ["godwin.nobody_leaves"] = "own7 O 50 50 46|dark O 50 50 34|own M42 34 Q42 24 50 24 Q58 24 58 34 Q58 40 54 43 L60 70 L40 70 L46 43 Q42 40 42 34 Z|deep7 M50 4 L50 16|deep7 M50 84 L50 96|deep7 M4 50 L16 50|deep7 M84 50 L96 50|pale4 M18 24 Q28 12 42 8",
            // Hedda, the Furrier
            ["hedda.skinning_knife"] = "own M6 44 Q34 6 84 10 Q96 34 60 56 Q34 66 6 44 Z|deep M52 54 L66 48 L94 88 L80 98 Z|pale4 M18 40 Q40 18 78 18|dark3 M70 70 L82 62|dark3 M78 82 L90 74|fire @drop 22 78 22 0",
            ["hedda.put_it_on"] = "own M50 6 L70 14 L96 6 L88 40 L78 40 L82 82 L64 76 L50 98 L36 76 L18 82 L22 40 L12 40 L4 6 L30 14 Z|deep M36 20 Q50 34 64 20 L60 60 L50 72 L40 60 Z|pale4 M14 14 L22 34|pale4 M86 14 L78 34|dark O 50 14 5",
            ["hedda.down_the_run"] = "own M50 42 Q72 40 74 62 Q74 84 50 84 Q26 84 26 62 Q28 40 50 42 Z|own O 20 34 11|own O 40 18 11|own O 62 18 11|own O 82 34 11|deep4 M-4 62 L14 62|deep4 M-4 78 L18 78|deep4 M86 62 L104 62|deep4 M82 78 L104 78|pale3 M36 58 Q42 50 52 50",
            ["hedda.the_whole_hunt"] = "deep M20 30 L4 4 L36 18 L64 18 L96 4 L80 30 L84 60 L50 98 L16 60 Z|own M26 34 L16 14 L38 26 L62 26 L84 14 L74 34 L76 56 L50 88 L24 56 Z|fire O 38 46 5|fire O 62 46 5|dark M42 66 L58 66 L50 76 Z|pale M34 72 L38 88 L42 78 Z|pale M66 72 L62 88 L58 78 Z",
            ["hedda.homespun"] = "own M10 10 L90 10 L90 90 L10 90 Z|deep4 M10 26 L90 26|deep4 M10 50 L90 50|deep4 M10 74 L90 74|deep4 M26 10 L26 90|deep4 M50 10 L50 90|deep4 M74 10 L74 90|pale3 M10 98 L14 90|pale3 M50 98 L54 90|pale3 M82 98 L86 90",
            ["hedda.wolfskin"] = "own M22 40 L12 2 L36 20 L64 20 L88 2 L78 40 L72 64 L58 92 L42 92 L28 64 Z|deep M20 18 L28 24 L26 36 Z|deep M80 18 L72 24 L74 36 Z|fire O 38 48 5|fire O 62 48 5|dark M42 78 L58 78 L50 90 Z|pale4 M50 28 L50 62",
            ["hedda.stoneskin"] = "own M30 6 L70 4 L94 34 L86 78 L54 98 L16 82 L6 38 Z|deep M30 6 L46 34 L22 52 L6 38 Z|deep M70 4 L62 36 L78 54 L94 34 Z|dark3 M46 34 L62 36 L78 54 L54 98|dark3 M22 52 L46 66 L62 36|pale4 M34 12 L64 10",
            ["hedda.feathers"] = "own M12 96 Q4 40 40 2 Q56 46 24 96 Z|own M44 98 Q48 44 86 14 Q90 62 56 98 Z|dark3 M18 94 Q22 48 38 12|dark3 M50 96 Q60 54 82 24|deep3 M22 60 L36 48|deep3 M20 74 L34 62|deep3 M62 70 L78 60|deep3 M60 82 L74 74|pale3 M14 60 Q18 34 32 18",
            ["hedda.boarhide"] = "own M14 28 L24 6 L38 20 L62 20 L76 6 L86 28 L88 62 Q74 96 50 96 Q26 96 12 62 Z|deep M34 60 Q50 50 66 60 L64 82 Q50 90 36 82 Z|dark O 44 70 4|dark O 56 70 4|fire O 32 42 4|fire O 68 42 4|pale M24 66 Q10 60 14 40 Q22 52 32 60 Z|pale M76 66 Q90 60 86 40 Q78 52 68 60 Z",
            // Griselda, the Dollmaker
            ["griselda.long_needle"] = "own M98 0 L104 6 L22 84 L4 98 L18 78 Z|dark M84 14 L90 20 L80 30 L74 24 Z|deep4 M82 22 Q50 -4 34 24 Q22 50 48 50 Q74 52 70 76 Q66 96 44 92|pale4 M66 40 L28 76",
            ["griselda.likeness"] = "own O 50 24 20|own M34 42 L66 42 L74 92 L26 92 Z|own M34 46 L8 62 L14 72 L36 60 Z|own M66 46 L92 62 L86 72 L64 60 Z|dark O 42 22 4|deep4 M54 18 L62 26|deep4 M62 18 L54 26|dark3 M42 34 L58 34|deep3 M50 46 L50 88|pale4 M44 56 L56 56|pale4 M44 70 L56 70",
            ["griselda.pins"] = "deep M12 98 Q8 60 50 58 Q92 60 88 98 Z|own4 M24 72 L14 22|own O 14 16 9|own4 M40 66 L38 14|own O 38 6 9|own4 M58 66 L64 16|own O 64 8 9|own4 M76 72 L88 26|own O 90 20 9|pale O 11 13 3|pale O 35 3 3|pale O 61 5 3|pale O 87 17 3",
            ["griselda.pull_the_strings"] = "deep M4 8 L96 8 L96 18 L4 18 Z|deep M44 -2 L56 -2 L56 28 L44 28 Z|pale3 M12 18 L26 62|pale3 M88 18 L74 62|pale3 M50 28 L50 44|own O 50 52 12|own M40 64 L60 64 L66 92 L34 92 Z|own6 M40 68 L26 60|own6 M60 68 L74 60|own6 M42 92 L38 102|own6 M58 92 L62 102|dark O 46 51 2|dark O 54 51 2",
            // Ambrose, the Moneylender
            ["ambrose.call_it_in"] = "deep M8 14 L50 22 L92 14 L92 86 L50 94 L8 86 Z|own M14 8 Q34 6 50 18 L50 88 Q34 76 14 78 Z|own M86 8 Q66 6 50 18 L50 88 Q66 76 86 78 Z|dark3 M50 18 L50 88|deep3 M22 26 L42 30|deep3 M22 40 L42 44|deep3 M22 54 L42 58|deep3 M58 30 L78 26|deep3 M58 44 L78 40|fire6 M58 66 L78 58",
            ["ambrose.handful_of_coin"] = "own O 26 26 18|own O 66 18 16|own O 84 54 15|own O 46 56 20|own O 18 72 14|deep3 O 26 26 11|deep3 O 66 18 9|deep3 O 84 54 8|deep3 O 46 56 12|deep3 O 18 72 7|pale3 M16 18 Q20 12 28 12|pale3 M34 48 Q38 40 48 40|deep4 M60 96 L74 80|deep4 M80 100 L92 84",
            ["ambrose.out_of_the_back"] = "deep M8 4 L56 4 L56 98 L8 98 Z|dark M16 12 L48 12 L48 98 L16 98 Z|own M48 12 L82 0 L82 104 L48 98 Z|pale O 74 54 4|own O 30 40 7|own M20 50 L42 50 L38 74 L44 96 L34 96 L30 80 L24 96 L16 96 L24 72 Z|pale4 M88 40 L104 40|pale4 M88 60 L104 60",
            ["ambrose.foreclosure"] = "own M12 4 L74 4 L88 18 L88 96 L12 96 Z|deep M74 4 L74 18 L88 18 Z|deep4 M24 28 L72 28|deep4 M24 42 L76 42|deep4 M24 56 L60 56|fire O 66 76 14|dark @star 66 76 16 0|pale3 M18 10 L18 88|deep6 M30 70 L42 88|deep6 M42 70 L30 88",
            // Gisela, the Alewife
            ["gisela.small_ale"] = "own M14 26 L68 26 L64 96 L18 96 Z|own7 M68 40 Q94 38 90 62 Q88 80 66 78|pale O 22 22 12|pale O 40 16 13|pale O 58 22 12|deep5 M28 44 L30 86|deep5 M42 44 L42 86|deep5 M56 44 L54 86",
            ["gisela.strong_ale"] = "own M30 30 L70 30 L84 60 L78 98 L22 98 L16 60 Z|deep M38 8 L62 8 L64 30 L36 30 Z|dark M40 0 L60 0 L60 10 L40 10 Z|dark5 M34 56 L46 70|dark5 M46 56 L34 70|dark5 M54 56 L66 70|dark5 M66 56 L54 70|pale4 M26 58 L30 86|dark4 M36 84 Q50 76 64 84",
            ["gisela.froth"] = "own O 28 50 22|own O 56 34 24|own O 78 58 19|own O 52 64 22|deep M12 66 L88 66 L84 98 L16 98 Z|pale O 22 42 6|pale O 50 24 7|pale O 74 50 5|own O 16 16 6|own O 88 20 7|own O 34 8 5|pale4 M24 76 L26 92",
            ["gisela.on_the_house"] = "own M8 40 L40 32 L48 84 L18 92 Z|own M92 40 L60 32 L52 84 L82 92 Z|own6 M10 52 Q-6 56 0 72 Q4 82 16 80|own6 M90 52 Q106 56 100 72 Q96 82 84 80|pale O 16 34 9|pale O 32 28 9|pale O 68 28 9|pale O 84 34 9|fire @burst 50 14 34 0",
            ["gisela.leans_left"] = "own M4 40 L36 10 L36 30 Q92 30 92 92 L72 92 Q72 52 36 52 L36 70 Z|pale4 M14 40 L30 25|pale4 M42 37 Q78 38 84 74",
            ["gisela.leans_right"] = "own M96 40 L64 10 L64 30 Q8 30 8 92 L28 92 Q28 52 64 52 L64 70 Z|pale4 M86 40 L70 25|pale4 M58 37 Q22 38 16 74",
            // Ingram, the Night Watchman
            ["ingram.long_staff"] = "own7 M10 90 L84 16|deep @burst 84 16 40 0|pale6 M20 80 L30 70|pale4 M50 84 Q82 76 88 46",
            ["ingram.man_catcher"] = "deep7 M50 98 L50 58|own7 M50 58 Q14 50 22 16|own7 M50 58 Q86 50 78 16|own M22 16 L36 24 L24 32 Z|own M78 16 L64 24 L76 32 Z|pale @cloak 50 30 40 0|fire @chevron 50 82 30 180",
            ["ingram.stand_fast"] = "own @boot 32 56 66 0|own @boot 70 56 66 0|deep M4 86 L96 86 L96 96 L4 96 Z|pale5 M10 20 L42 20|pale5 M58 20 L90 20|fire4 M4 76 L4 40|fire4 M96 76 L96 40",
            ["ingram.nobody_passes"] = "deep M8 20 L22 20 L22 96 L8 96 Z|deep M78 20 L92 20 L92 96 L78 96 Z|own M2 44 L98 44 L98 58 L2 58 Z|own M2 70 L98 70 L98 84 L2 84 Z|fire @flame 50 22 44 0|pale4 M22 51 L78 51",
            // Tibb, the Letter Carrier
            ["tibb.satchel"] = "own6 M20 44 Q34 0 82 6|own M12 42 L74 42 L80 92 L8 92 Z|deep M12 42 L74 42 L70 66 L16 66 Z|pale O 43 66 6|pale4 M86 30 Q98 52 88 76",
            ["tibb.bad_news"] = "pale M8 24 L92 24 L92 80 L8 80 Z|dark5 M8 24 L92 24 L92 80 L8 80 L8 24|deep4 M10 26 L50 56 L90 26|own O 50 58 12|dark @drop 50 58 14 0",
            ["tibb.short_cut"] = "deep @leaf 20 66 60 -20|deep @leaf 50 70 60 0|deep @leaf 80 66 60 20|own4 M4 60 Q50 -20 92 48|own M96 58 L78 46 L96 36 Z|pale @foot 40 22 26 70",
            ["tibb.the_last_post"] = "own M8 44 L56 36 Q74 32 92 12 L92 78 Q74 58 56 54 L8 48 Z|deep5 O 40 62 15|pale4 M84 24 L84 66|fire4 M96 30 L100 24|fire4 M96 60 L100 66|fire3 M14 26 L30 22|fire3 M14 72 L24 80",
            // Gerta, the Founder
            ["gerta.copper"] = "own @drop 40 60 76 -30|pale @drop 40 64 34 -30|fire @drop 76 24 34 -30|fire O 84 58 5|fire O 60 88 4",
            ["gerta.tin"] = "own M8 66 L26 42 L74 42 L92 66 L82 84 L18 84 Z|pale M26 42 L74 42 L82 54 L18 54 Z|deep4 M30 30 L22 14|deep4 M50 28 L50 8|deep4 M70 30 L78 14",
            ["gerta.lead"] = "deep5 M50 2 L50 24|own M36 24 L64 24 L82 90 L18 90 Z|deep M22 74 L78 74 L82 90 L18 90 Z|pale4 M42 34 L34 66|deep5 O 50 14 8",
            ["gerta.bronze"] = "own @bell 42 46 82 -16|deep @bell 42 52 40 -16|pale5 M80 24 Q92 44 84 70|pale4 M92 14 Q104 44 96 80|fire @star 24 18 24 0",
            ["gerta.pot_metal"] = "own M44 86 L56 86 L62 60 L38 60 Z|deep M8 38 L24 30 L30 48 Z|own M28 16 L42 10 L44 34 Z|pale M50 4 L62 8 L54 30 Z|own M70 12 L84 20 L66 38 Z|deep M92 38 L90 54 L72 48 Z|fire @burst 50 56 34 0",
            ["gerta.pewter"] = "own O 50 50 44|deep4 O 50 50 32|pale @shield 50 52 40 0|pale4 M20 30 Q30 14 48 12",
            ["gerta.break_the_mould"] = "deep M6 40 L40 34 L44 92 L10 94 Z|deep M94 40 L60 34 L56 92 L90 94 Z|fire M42 30 L58 30 L62 96 L38 96 Z|fire @flame 50 22 50 0|own4 M14 50 L36 46|own4 M86 50 L64 46",
            // Alard, the Fisherman
            ["alard.cast_net"] = "own4 M50 6 Q10 40 8 88|own4 M50 6 L36 92|own4 M50 6 L64 92|own4 M50 6 Q90 40 92 88|pale4 M26 34 Q50 46 74 34|pale4 M14 60 Q50 76 86 60|deep O 8 90 7|deep O 36 94 7|deep O 64 94 7|deep O 92 90 7",
            ["alard.turn_of_the_tide"] = "own7 M8 60 Q22 42 36 60 Q50 78 64 60 Q78 42 92 60|deep6 M8 82 Q22 64 36 82 Q50 100 64 82 Q78 64 92 82|pale6 M26 36 Q50 -2 74 30|pale M84 18 L78 44 L60 28 Z",
            ["alard.wade"] = "deep5 M34 2 L38 46 L30 78|deep5 M66 2 L62 40 L70 70|own5 M2 74 Q14 64 26 74 Q38 84 50 74 Q62 64 74 74 Q86 84 98 74|pale4 M18 88 L42 88|pale4 M58 90 L84 90|deep6 M30 78 L14 82|deep6 M70 70 L86 74",
            ["alard.spring_tide"] = "own M4 92 Q0 20 58 8 Q92 6 94 36 Q80 20 62 32 Q44 48 66 92 Z|deep M16 92 Q16 44 48 30 Q36 60 48 92 Z|pale O 78 52 6|pale O 90 58 4|pale O 72 70 4|pale5 M8 96 L92 96",
            // Barnaby, the Ferryman
            ["barnaby.bow_wave"] = "deep M26 6 L74 6 Q74 40 50 60 Q26 40 26 6 Z|own6 M50 64 Q22 66 6 40|own6 M50 64 Q78 66 94 40|pale5 M50 80 Q24 84 8 64|pale5 M50 80 Q76 84 92 64|own4 M50 94 Q34 96 24 88|own4 M50 94 Q66 96 76 88",
            ["barnaby.ferry_over"] = "own M4 56 L96 56 Q88 82 70 84 L30 84 Q12 82 4 56 Z|deep M14 62 L86 62 L82 70 L18 70 Z|pale O 36 30 9|pale M24 54 Q26 40 36 40 Q46 40 48 54 Z|own O 62 34 7|own M52 54 Q54 42 62 42 Q70 42 72 54 Z|deep5 M84 4 L78 96|pale4 M4 94 L62 94",
            ["barnaby.oilskin"] = "own @cloak 50 54 96 0|deep4 M50 26 L50 88|pale @drop 20 24 16 0|pale @drop 80 20 16 0|pale @drop 88 52 14 0|pale @drop 10 54 14 0|deep O 58 48 3|deep O 58 64 3",
            ["barnaby.everyone_aboard"] = "own M2 58 L98 58 Q90 86 72 88 L28 88 Q10 86 2 58 Z|deep M12 64 L88 64 L84 72 L16 72 Z|pale O 20 40 7|pale O 40 34 8|pale O 60 34 8|pale O 80 40 7|deep5 M50 56 L50 4|fire M50 4 L78 14 L50 24 Z|own4 M10 98 L90 98",
            // Hugh, the Wheelwright
            ["hugh.spoke"] = "own9 O 40 58 36|own6 M40 58 L40 26|own6 M40 58 L12 74|own6 M40 58 L68 74|deep O 40 58 10|pale4 M12 44 Q20 28 36 24|own M60 30 L92 -2 L102 8 L70 40 Z|deep5 M62 6 L72 14|deep5 M84 36 L94 44",
            ["hugh.grease"] = "own M14 40 L78 40 L72 96 L20 96 Z|deep M14 40 Q46 28 78 40 Q46 54 14 40 Z|deep5 M16 62 L76 62|deep5 M18 82 L74 82|pale M40 38 Q36 8 62 4 Q84 2 90 22 Q94 40 84 44 Q80 30 66 28 Q54 28 54 40 Z|dark3 M66 6 L98 -4",
            ["hugh.iron_tyre"] = "own10 O 50 50 42|dark4 O 50 50 34|deep5 O 50 50 26|pale4 M16 34 Q26 14 46 9|pale O 50 8 3|pale O 92 50 3|pale O 50 92 3|pale O 8 50 3|deep O 50 50 9",
            ["hugh.the_great_wheel"] = "own9 O 54 46 40|own6 M54 8 L54 84|own6 M16 46 L92 46|own5 M28 20 L80 72|own5 M80 20 L28 72|deep O 54 46 12|dark O 54 46 5|deep4 M-4 98 L104 98|deep4 M-4 70 L10 70|deep4 M-4 84 L22 84|pale4 M22 30 Q32 12 50 8",
            // Nell, the Poacher
            ["nell.billhook"] = "own M34 2 L70 2 Q98 10 92 40 Q82 28 66 34 L66 54 L34 54 Z|deep M42 54 L58 54 L62 100 L38 100 Z|pale4 M40 10 L40 46|dark3 M42 66 L60 66|dark3 M41 82 L61 82",
            ["nell.snare"] = "own5 O 56 38 30|own5 M56 68 Q48 80 28 76|deep M10 60 L22 56 L32 98 L20 102 Z|dark4 M18 70 L32 74|pale4 M34 22 Q44 10 60 10|own3 M50 66 L62 72|deep4 M0 92 Q10 82 20 92|deep4 M60 96 Q72 84 84 96|deep4 M80 88 Q90 78 100 88",
            ["nell.through_the_hedge"] = "deep O 18 40 22|deep O 50 26 26|deep O 82 42 22|deep O 20 74 22|deep O 82 76 22|dark M34 98 Q30 46 50 40 Q70 46 66 98 Z|own @foot 44 82 30 10|own @foot 58 60 26 10|pale @leaf 14 26 16 30|pale @leaf 60 14 16 -40|pale @leaf 88 60 16 20",
            ["nell.wire_everywhere"] = "own4 O 50 20 16|own4 O 80 42 16|own4 O 69 80 16|own4 O 31 80 16|own4 O 20 42 16|deep4 M50 36 L50 50|deep4 M66 46 L50 50|deep4 M60 68 L50 50|deep4 M40 68 L50 50|deep4 M34 46 L50 50|pale3 M40 10 Q46 4 54 5|dark O 50 50 6",
            ["nell.caught"] = "own @boot 46 40 78 0|dark5 M20 62 Q46 72 74 60|own4 M20 68 Q46 80 74 66|own4 M74 64 L98 92|pale4 M30 16 L30 44|deep O 98 94 6",
            // Pell, the Jester
            ["pell.juggling_pin"] = "own M42 4 Q50 -4 58 4 L58 26 Q74 44 70 72 Q66 96 50 98 Q34 96 30 72 Q26 44 42 26 Z|deep5 M42 22 L58 22|deep7 M31 60 L69 60|pale4 M42 40 Q36 52 38 64|deep4 M10 20 Q2 50 12 78|deep4 M90 20 Q98 50 88 78",
            ["pell.change_places"] = "own O 22 26 16|own M4 80 Q4 46 22 46 Q40 46 40 80 Z|deep O 78 26 16|deep M60 80 Q60 46 78 46 Q96 46 96 80 Z|pale5 M30 6 Q50 -6 70 6|pale M66 -2 L80 10 L64 14 Z|pale5 M70 94 Q50 106 30 94|pale M34 88 L20 90 L34 102 Z",
            ["pell.jack_in_the_box"] = "own M12 58 L88 58 L88 100 L12 100 Z|deep M12 58 L4 40 L40 48 L50 58 Z|dark5 M50 58 L38 50 L62 44 L38 38 L58 32|pale O 50 20 14|own M36 14 Q24 -4 10 8 Q26 8 34 22 Z|own M64 14 Q76 -4 90 8 Q74 8 66 22 Z|own M42 8 Q50 -8 58 8 Z|dark O 45 18 2|dark O 55 18 2|deep6 M12 78 L88 78",
            ["pell.everybody_change"] = "own M50 14 L62 40 L38 40 Z|own M86 74 L58 74 L70 50 Z|own M14 74 L42 74 L30 50 Z|pale5 M60 8 Q92 18 92 52|pale M84 46 L100 46 L92 62 Z|pale5 M78 90 Q50 106 22 90|pale M30 82 L14 82 L20 98 Z|pale5 M8 52 Q8 18 38 8|pale M32 0 L48 6 L36 18 Z|deep O 50 56 8",
            // Osmund, the Drover
            ["osmund.crack"] = "deep M6 98 L-2 88 L30 56 L40 66 Z|own6 M36 60 Q60 34 40 22 Q18 12 30 0 Q58 -4 76 26 Q82 40 96 44|fire @burst 94 44 22 0|dark3 M8 82 L18 92|dark3 M18 72 L28 82|pale3 M42 50 Q52 38 46 30",
            ["osmund.goad"] = "deep M4 98 L-2 90 L70 18 L78 26 Z|own M66 18 L98 -4 L84 32 Z|own M62 30 Q60 48 76 48 L78 40 Q70 40 72 30 Z|dark3 M14 70 L28 84|dark3 M34 50 L48 64|pale3 M80 12 L90 6|fire4 M92 40 L104 46|fire4 M58 -2 L52 -6",
            ["osmund.head_them_off"] = "own @boot 34 40 60 0|own @boot 70 58 60 0|deep4 M-4 70 L18 70|deep4 M-4 86 L36 86|pale4 M22 18 L22 44|pale4 M58 36 L58 62|deep5 M8 100 L98 100",
            ["osmund.stampede"] = "own M18 26 Q50 14 78 28 L96 24 L102 44 L86 52 Q84 66 70 68 L22 66 Q8 48 18 26 Z|deep M22 64 L34 64 L26 94 L16 94 Z|deep M44 66 L54 66 L62 94 L52 94 Z|deep M68 64 L78 60 L92 88 L82 92 Z|pale4 M92 26 Q104 10 90 2|pale4 M84 28 Q82 10 70 8|dark O 92 38 3|deep4 M-4 40 L8 40|deep4 M-4 56 L10 56|deep4 M-4 98 L104 98",
            // Mabel, the Chandler
            ["mabel.hot_wax"] = "deep M58 2 L98 14 L90 44 L50 32 Z|own M50 32 Q28 30 22 54 Q18 74 32 74 Q42 74 44 58 Q50 48 70 38 Z|own @drop 26 92 20 0|own @drop 50 84 24 0|own @drop 74 72 18 0|fire O 32 62 6|pale4 M64 10 L90 18",
            ["mabel.taper"] = "own M40 38 L60 38 L60 90 L40 90 Z|deep M18 88 L82 88 L74 100 L26 100 Z|own M40 46 Q32 48 34 62 Q38 66 40 58 Z|fire @flame 50 16 38 0|pale3 M46 46 L46 82|deep4 M80 88 Q96 82 90 70 Q82 66 78 76",
            ["mabel.snuffer"] = "own M50 6 L74 60 L26 60 Z|deep M24 58 L76 58 L78 68 L22 68 Z|deep5 M50 8 Q70 -4 98 8|pale M42 78 L58 78 L58 102 L42 102 Z|dark3 M50 76 Q42 72 50 68|pale4 M46 22 L36 48|deep3 M8 40 Q0 28 10 18|deep3 M16 52 Q6 46 10 34",
            ["mabel.every_candle"] = "deep M8 84 L92 84 L84 98 L16 98 Z|own M12 50 L26 50 L26 84 L12 84 Z|own M43 36 L57 36 L57 84 L43 84 Z|own M74 50 L88 50 L88 84 L74 84 Z|own M28 62 L40 62 L40 84 L28 84 Z|own M60 62 L72 62 L72 84 L60 84 Z|fire @flame 19 36 26 0|fire @flame 50 18 34 0|fire @flame 81 36 26 0|fire @flame 34 52 18 0|fire @flame 66 52 18 0",
            // Ursel, the Cook: fire, fat and salt, and what two of them make
            ["ursel.flare_up"] = "deep M12 74 L88 74 L80 96 L20 96 Z|dark4 M6 74 L94 74|fire @flame 50 38 76 0|fire @flame 22 54 38 -10|fire @flame 78 54 38 10|pale @flame 50 48 36 0",
            ["ursel.spilt_dripping"] = "deep M42 0 L92 4 Q96 30 74 38 L46 30 Z|deep5 M90 12 L104 18|own M46 28 Q36 32 38 52 Q38 60 44 60 Q50 60 50 50 L60 34 Z|own M6 82 Q8 66 30 70 Q44 58 60 68 Q88 62 94 80 Q92 96 62 94 Q38 102 20 94 Q6 94 6 82 Z|pale4 M22 80 Q32 74 44 78|pale4 M62 78 L76 78",
            ["ursel.packed_in_salt"] = "own M10 88 Q50 34 90 88 Z|deep M30 14 L70 14 L64 46 L36 46 Z|deep5 M26 12 L74 12|pale O 40 54 4|pale O 52 58 4|pale O 62 53 4|dark @shield 50 76 34 0|pale O 16 76 4|pale O 84 74 4|deep4 M2 94 L98 94",
            ["ursel.fat_in_the_fire"] = "own M4 84 Q6 68 30 72 Q44 62 60 70 Q90 64 96 82 Q92 98 62 96 Q36 102 18 96 Q4 96 4 84 Z|fire @flame 26 50 46 -6|fire @flame 72 48 46 6|fire @flame 50 40 66 0|pale @drop 50 46 26 0",
            ["ursel.spitting_pan"] = "own M6 52 L74 52 Q72 82 40 82 Q8 82 6 52 Z|deep7 M72 58 L102 46|fire @flame 40 92 26 0|pale4 M20 42 L10 22|pale4 M34 38 L30 12|pale4 M48 38 L54 12|pale4 M60 42 L74 24|pale O 8 14 4|pale O 29 3 4|pale O 56 3 4|pale O 79 16 4",
            ["ursel.broth"] = "own M8 50 L92 50 Q90 90 50 92 Q10 90 8 50 Z|deep6 M4 50 L96 50|deep M32 90 L68 90 L72 100 L28 100 Z|pale5 M30 38 Q22 26 32 16 Q38 8 32 0|pale5 M52 38 Q44 26 54 16 Q60 8 54 0|pale5 M74 38 Q66 26 76 16 Q82 8 76 0|pale4 M20 62 Q24 78 38 82",
            ["ursel.everything_on_the_stove"] = "deep M4 56 L96 56 L96 100 L4 100 Z|dark M22 68 L78 68 L78 92 L22 92 Z|fire @flame 50 80 26 0|own M6 30 L36 30 L34 54 L8 54 Z|own M40 20 L64 20 L62 54 L42 54 Z|own M68 32 L96 32 L94 54 L70 54 Z|fire @flame 21 19 24 0|fire @flame 52 10 22 0|fire @flame 82 21 24 0|deep5 M2 30 L40 30|deep5 M66 32 L100 32",
            // Sidony, the Court Painter: a frame, and who steps out of it
            ["sidony.self_portrait"] = "deep M6 4 L62 4 L62 84 L6 84 Z|dark M14 12 L54 12 L54 76 L14 76 Z|pale O 34 30 9|pale M18 76 Q18 44 34 44 Q50 44 50 76 Z|own O 74 34 12|own M52 98 Q52 50 74 50 Q96 50 96 98 Z|fire4 M84 14 L92 4",
            ["sidony.spatter"] = "deep7 M4 96 L40 60|own M36 52 L48 64 L58 54 Q62 44 54 42 Q46 38 36 52 Z|pale O 68 30 15|pale O 88 48 8|pale O 86 14 6|own O 62 8 5|own O 94 30 4|pale O 50 24 5|fire3 M70 58 L82 70",
            ["sidony.the_other_one"] = "own O 28 24 14|own M6 88 Q6 42 28 42 Q50 42 50 88 Z|dark O 72 24 14|dark M50 88 Q50 42 72 42 Q94 42 94 88 Z|pale4 O 72 24 14|pale4 M50 88 Q50 42 72 42 Q94 42 94 88|fire4 M50 2 L50 98",
            ["sidony.full_gallery"] = "deep M2 24 L30 24 L30 78 L2 78 Z|deep M70 24 L98 24 L98 78 L70 78 Z|own M32 6 L68 6 L68 92 L32 92 Z|dark M39 14 L61 14 L61 84 L39 84 Z|pale O 50 34 8|pale M40 84 Q40 48 50 48 Q60 48 60 84 Z|pale O 16 40 6|pale M8 78 Q8 52 16 52 Q24 52 24 78 Z|pale O 84 40 6|pale M76 78 Q76 52 84 52 Q92 52 92 78 Z",
            // Florian, the Dancing Master: a figure off a music box
            ["florian.glissade"] = "pale @boot 70 46 62 14|own5 M2 88 Q38 92 60 70|own5 M2 72 Q28 76 46 60|deep5 M8 56 L32 50|fire4 M84 82 L98 92|fire4 M92 70 L104 74",
            ["florian.pirouette"] = "own M50 4 L56 34 Q92 48 96 68 Q74 84 50 84 Q26 84 4 68 Q8 48 44 34 Z|deep4 M50 36 L28 78|deep4 M50 36 L50 84|deep4 M50 36 L72 78|pale5 M84 92 Q50 104 16 92|pale M20 82 L6 92 L22 100 Z",
            ["florian.deep_bow"] = "own M86 96 L70 96 L70 60 Q70 40 50 42 L30 50 L24 34 Q60 14 80 36 Q88 46 86 96 Z|pale O 20 54 12|deep M2 74 L38 66 L40 74 L30 78 L30 90 L14 94 L12 82 L4 84 Z|deep5 M70 70 L46 96|fire3 M8 20 L20 28",
            ["florian.the_last_waltz"] = "deep M12 62 L88 62 L94 96 L6 96 Z|own6 M94 78 L104 78 L104 60|pale O 42 14 9|own M42 24 L68 60 L20 60 Z|pale O 62 18 8|deep M62 28 L82 60 L50 60 Z|fire O 24 78 4|fire O 42 82 4|fire O 60 76 4|fire O 78 82 4|fire4 M8 40 Q0 28 10 16|fire4 M90 40 Q100 28 90 16",
            ["florian.in_step"] = "pale @foot 34 62 56 -8|pale @foot 68 40 56 10|deep4 M10 96 L90 96|fire4 M50 6 L50 20",
            ["florian.flourish"] = "deep @burst 50 50 100 0|own M50 12 L58 38 L84 40 L64 56 L72 82 L50 68 L28 82 L36 56 L16 40 L42 38 Z|pale @foot 50 52 40 0",
            // The Duke of Nowhere: three goblins in one coat
            ["duke.ankle_biters"] = "deep @boot 54 40 84 0|own M4 60 Q24 50 44 60 L40 72 L34 62 L29 74 L23 62 L17 74 L12 63 Z|own M4 98 L12 86 L18 98 L24 86 L30 98 L36 86 L44 98 Q24 108 4 98 Z|pale M58 72 L64 60 L70 72 L76 60 L82 72 L88 60 L94 72 Q76 80 58 72 Z|fire4 M30 40 L20 30|fire4 M80 48 L92 40",
            ["duke.between_your_legs"] = "deep M20 0 L46 0 L40 96 L18 96 Z|deep M80 0 L54 0 L60 96 L82 96 Z|pale6 M50 100 L50 40|pale M36 48 L50 24 L64 48 Z|own4 M10 86 Q-4 50 8 26|own4 M90 86 Q104 50 92 26",
            ["duke.loose_buttons"] = "own O 28 34 22|dark O 22 30 4|dark O 34 30 4|dark O 22 41 4|dark O 34 41 4|pale O 72 58 20|dark O 66 54 4|dark O 78 54 4|dark O 66 65 4|dark O 78 65 4|own O 32 82 14|dark O 28 82 3|dark O 36 82 3|pale4 M56 16 L70 10|pale4 M60 28 L78 26",
            ["duke.the_whole_duke"] = "own @cloak 50 60 100 0|deep M34 2 L66 2 L64 18 L36 18 Z|deep5 M24 20 L76 20|pale O 50 28 9|dark M42 44 L58 44 L58 54 L42 54 Z|fire O 46 49 2|fire O 54 49 2|dark M42 68 L58 68 L58 78 L42 78 Z|fire O 46 73 2|fire O 54 73 2",
            // Mags, the Bird-catcher
            ["mags.lime_twig"] = "deep7 M6 94 L90 14|deep5 M38 64 L30 38|deep5 M58 44 L86 50|own @drop 28 82 24 0|own @drop 56 62 26 0|own @drop 82 40 22 0|pale @leaf 88 12 26 40",
            ["mags.rattle"] = "deep M44 56 L56 56 L60 100 L40 100 Z|own M22 10 L78 10 L78 52 L22 52 Z|deep4 M22 24 L78 24|deep4 M22 38 L78 38|pale5 O 50 52 8|fire5 M10 14 Q0 30 10 48|fire5 M90 14 Q100 30 90 48",
            ["mags.off_you_go"] = "deep @hawk 50 42 92 14|pale M44 30 L58 32 L54 56 L46 56 Z|deep M48 62 L56 62 L62 100 L44 100 Z|own4 M4 66 Q12 78 26 82|own4 M96 60 Q88 76 78 82",
            ["mags.every_cage_open"] = "own4 M10 96 L10 50 Q10 24 34 24 Q58 24 58 50 L58 96 Z|own4 M22 96 L22 30|own4 M46 96 L46 30|own4 M10 72 L58 72|deep5 M58 50 L78 62 L78 98|pale @hawk 76 20 40 30|pale @hawk 88 46 26 50|pale @hawk 52 8 26 0",
            // Fitch, the Firework-maker
            ["fitch.squib"] = "own M58 20 L80 42 L44 78 L22 56 Z|deep M58 20 L88 12 L80 42 Z|deep4 M46 34 L68 56|fire @burst 22 80 44 0|pale3 M8 58 L18 64|pale3 M42 92 L36 82",
            ["fitch.fresh_fuses"] = "own M14 40 L32 40 L32 94 L14 94 Z|own M40 40 L58 40 L58 94 L40 94 Z|own M66 40 L84 40 L84 94 L66 94 Z|deep5 M12 66 L86 66|pale4 M23 40 Q18 22 30 14|pale4 M49 40 Q44 22 56 14|pale4 M75 40 Q70 22 82 14|fire @star 32 10 20 0|fire @star 58 10 20 0|fire @star 84 10 20 0",
            ["fitch.jumping_jack"] = "own9 M10 80 L34 62 L22 44 L48 34 L42 14 L70 10|deep5 M4 96 L40 96|fire @burst 74 18 38 0|pale @boot 74 62 46 -16|pale4 M50 84 L66 92",
            ["fitch.grand_finale"] = "deep M38 78 L62 78 L66 100 L34 100 Z|pale4 M50 78 L50 52|pale4 M44 78 L24 58|pale4 M56 78 L76 58|fire @burst 50 28 66 0|own @burst 18 46 40 20|own @burst 82 46 40 -20",
            ["fitch.starburst"] = "own @burst 50 50 104 0|fire @burst 50 50 66 22|pale O 50 50 10",
            // Capel, the Scapegoat
            ["capel.butt"] = "own M38 52 Q50 44 62 52 L60 84 Q50 100 40 84 Z|deep8 M40 52 Q12 48 14 22 Q18 6 32 12|deep8 M60 52 Q88 48 86 22 Q82 6 68 12|dark O 44 66 3|dark O 56 66 3|fire @burst 50 24 34 0",
            ["capel.lay_it_on_me"] = "deep M24 34 L76 34 Q90 64 80 92 L20 92 Q10 64 24 34 Z|own5 M30 34 Q50 48 70 34|own5 M18 60 L82 60|pale5 M50 28 L50 8|pale M36 14 L50 -4 L64 14 Z|fire @drop 50 76 22 0",
            ["capel.thorn_patch"] = "deep7 M4 92 Q24 40 50 74 Q76 104 96 50|deep7 M8 54 Q34 14 60 44 Q80 64 92 26|own @thorn 22 60 30 -30|own @thorn 46 28 30 0|own @thorn 74 44 30 30|own @thorn 48 66 28 16|own @thorn 78 84 28 60|pale @leaf 32 86 24 70",
            ["capel.into_the_wilderness"] = "deep M0 96 L26 52 L44 76 L66 34 L100 96 Z|own O 72 20 13|pale4 M46 96 Q40 84 52 78 Q62 72 52 62|own M20 92 L22 78 L36 76 L42 68 L44 78 L40 92 L36 92 L36 84 L26 84 L24 92 Z|fire3 M72 0 L72 4|fire3 M90 8 L87 11|fire3 M54 8 L57 11",
            // Odo and Fen, the Sawyers: one long saw
            ["odo.crosscut"] = "deep O 21 66 26|deep3 O 21 66 15|pale M10 34 L92 14 L95 28 L84 40 L80 32 L70 44 L66 36 L56 48 L52 40 L42 51 L38 43 L28 55 L24 47 L13 48 Z|own M88 4 L98 2 L102 26 L92 28 Z|own M2 28 L12 26 L16 50 L6 52 Z|fire4 M46 66 L58 84|fire4 M62 60 L78 76|fire4 M34 74 L38 94",
            ["odo.wedge"] = "own O 50 72 30|deep3 O 50 72 20|deep3 O 50 72 9|pale M34 6 L66 6 L52 70 L48 70 Z|deep M30 2 L70 2 L70 14 L30 14 Z|dark3 M50 68 L42 84 L50 96|fire4 M18 44 L8 34|fire4 M82 44 L92 34",
            ["odo.change_ends"] = "own O 18 58 12|own M4 98 Q4 72 18 72 Q32 72 32 98 Z|deep O 82 66 9|deep M71 98 Q71 77 82 77 Q93 77 93 98 Z|pale5 M22 38 Q50 6 74 34|pale M66 36 L84 24 L82 44 Z|fire5 M72 52 Q50 36 34 52|fire M40 42 L26 58 L44 60 Z",
            ["odo.timber"] = "deep M4 100 L6 80 L26 80 L30 100 Z|own M10 78 L88 34 L98 52 L22 92 Z|deep O 93 43 11|deep3 O 93 43 5|pale @leaf 40 34 34 -30|pale @leaf 58 24 34 -10|pale @leaf 24 46 30 -50|fire4 M44 92 L52 100|fire4 M62 82 L74 94|fire4 M80 70 L94 80",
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
            ["regalia.surgeons_needle"] = "pale M46 34 L54 34 L54 88 L50 100 L46 88 Z|pale5 O 50 22 11|own5 M50 22 Q86 6 88 34 Q90 58 56 52 Q14 44 14 66 Q14 88 50 78 Q84 70 90 92|fire O 90 93 4",
            ["regalia.guttering_candle"] = "own M34 54 Q38 46 50 50 Q62 46 66 54 L68 86 L32 86 Z|deep M34 60 Q24 66 28 86 L40 86 Q42 70 34 60 Z|own M20 84 L80 84 L86 96 L14 96 Z|dark M48 38 L52 38 L52 52 L48 52 Z|fire @flame 56 22 44 26|pale4 M20 18 Q30 24 22 34|pale4 M10 28 Q20 34 12 44",
            ["regalia.last_ember"] = "own M50 4 L88 16 L84 62 Q72 88 50 98 Q28 88 16 62 L12 16 Z|dark M50 18 L74 26 L72 58 Q64 76 50 84 Q36 76 28 58 L26 26 Z|fire @flame 50 54 48 0|pale4 M22 24 L46 15",
            ["regalia.travellers_cloak"] = "own @cloak 46 54 96 0|deep M46 16 L56 94 L34 94 Z|pale O 46 22 6|own6 M88 6 L88 98|deep5 M78 14 Q88 -2 98 14|fire O 88 24 5",
            ["regalia.banked_hearth"] = "own M6 14 L94 14 L94 26 L86 26 L86 94 L14 94 L14 26 L6 26 Z|dark M26 38 Q50 26 74 38 L74 94 L26 94 Z|deep M26 94 Q28 74 50 72 Q72 74 74 94 Z|fire O 40 84 5|fire O 52 79 6|fire O 62 86 4|fire @flame 50 58 26 0|pale4 M20 34 L20 86|pale4 M80 34 L80 86",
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
