using System.Collections.Generic;

namespace HollowCrown.Client
{
    /// <summary>What a Claimant can by nature (<see cref="TraitText"/>), where no ability of its own already shows it.</summary>
    public static partial class PictureBook
    {
        internal static readonly Dictionary<string, (int Colour, string Page)> Traits = new Dictionary<string, (int, string)>
        {
            // Mordaunt keeps a tally
            ["trait.sentence"] = (0xD9CFB4, "own @scroll 50 52 96 0|deep5 M35 32 L35 60|deep5 M45 32 L45 60|deep5 M55 32 L55 60|deep5 M65 32 L65 60|fire5 M28 58 L72 36"),
            // Ilse: three threads to one ring
            ["trait.threads"] = (0xCDBE8A, "own5 M6 12 Q44 14 74 60|own5 M6 50 Q40 42 74 64|own5 M6 88 Q44 88 74 70|pale6 O 82 65 12|pale O 6 12 6|pale O 6 50 6|pale O 6 88 6"),
            // Tobias
            ["trait.bell"] = (0xC7A766, "own @bell 50 50 86 0|dark4 M56 14 L50 32 L60 44 L52 62|pale4 M10 24 Q2 42 8 60|pale4 M90 24 Q98 42 92 60"),
            // Gawen: the way is measured
            ["trait.long_shot"] = (0xB8A06A, "pale @arrow 50 34 88 90|own5 M8 74 L92 74|own5 M8 64 L8 84|own5 M36 66 L36 82|own5 M64 66 L64 82|fire7 M92 60 L92 88"),
            // Lenore: blood taken, and given back
            ["trait.blood"] = (0x8C3F58, "own @drop 34 42 76 0|deep @drop 34 50 38 0|pale6 M46 90 Q80 92 82 56|pale M68 58 L82 32 L96 58 Z"),
            // Bram: a hide stretched to dry
            ["trait.hide"] = (0xA67B4E, "own M20 8 L40 18 L60 18 L80 8 L92 24 L78 40 L80 64 L94 84 L78 96 L58 84 L42 84 L22 96 L6 84 L20 64 L22 40 L8 24 Z|deep M36 34 L64 34 L62 68 L38 68 Z|pale4 M34 27 L66 27|pale4 M36 76 L64 76"),
            // Hob: two plates, one with a crack
            ["trait.plates"] = (0xC98F6A, "own O 36 38 31|deep4 O 36 38 19|pale O 62 62 34|deep4 O 62 62 21|dark4 M62 28 L56 44 L68 56"),
            // Rafe
            ["trait.edge"] = (0xB4B6B0, "deep M6 86 L94 86 L94 96 L6 96 Z|own @knife 48 48 98 60|fire @star 88 18 28 0|fire3 M66 12 L74 4"),
            // Osric: five blows and it glows
            ["trait.heat"] = (0xE8923C, "own M4 60 L96 60 L90 86 L10 86 Z|fire @flame 50 32 60 0|fire @flame 20 44 28 0|fire @flame 80 44 28 0|dark5 M19 73 L23 73|dark5 M34 73 L38 73|dark5 M48 73 L52 73|dark5 M62 73 L66 73|dark5 M77 73 L81 73"),
            // Cuthbert: it drips out
            ["trait.cask"] = (0xA27C50, "own M22 6 L78 6 Q92 34 78 62 L22 62 Q8 34 22 6 Z|deep5 M16 22 L84 22|deep5 M16 46 L84 46|dark3 M40 8 L40 60|dark3 M60 8 L60 60|pale @drop 28 82 24 0|pale @drop 50 88 18 0|pale @drop 72 80 24 0"),
            // Tamsin: from one to the next
            ["trait.nails"] = (0xB88A5A, "own7 M12 92 L32 50|own8 M4 86 L20 96|pale4 M36 40 Q54 2 74 34|own7 M74 36 L80 56|own M72 62 L90 56 L90 86 Z|fire @burst 34 42 30 0"),
            // Ambrose: it grows
            ["trait.loan"] = (0xC09A62, "own M6 82 L30 82 L30 94 L6 94 Z|own M38 68 L62 68 L62 94 L38 94 Z|own M70 42 L94 42 L94 94 L70 94 Z|dark3 M38 81 L62 81|dark3 M70 55 L94 55|dark3 M70 68 L94 68|dark3 M70 81 L94 81|pale5 M10 64 Q42 50 58 22|pale M46 18 L68 4 L68 30 Z"),
            // Hugh
            ["trait.roll"] = (0xA88A5E, "own9 O 62 48 34|own5 M62 16 L62 80|own5 M30 48 L94 48|deep O 62 48 9|pale4 M0 30 L22 30|pale4 M-2 48 L18 48|pale4 M0 66 L22 66|fire4 M6 94 L94 94"),
            // Ingram: his lamp on its post, and the hours he has stood by it
            ["trait.post"] = (0x9C8E6E, "deep M44 30 L56 30 L56 96 L44 96 Z|own M28 12 L72 12 L66 44 L34 44 Z|fire @flame 50 28 24 0|deep M20 90 L80 90 L80 98 L20 98 Z|pale5 M12 58 L30 58|pale5 M12 70 L30 70|pale5 M12 82 L30 82|pale5 M70 58 L88 58|pale5 M70 70 L88 70"),
            // Tibb: from door to door
            ["trait.round"] = (0xB09468, "pale M4 58 L36 58 L36 82 L4 82 Z|deep3 M4 58 L20 72 L36 58|own4 M38 60 Q48 22 66 36|own M76 30 L96 30 L96 62 L76 62 Z|deep M70 32 L86 14 L98 32 Z|pale M58 24 L74 38 L56 42 Z|dark M82 44 L90 44 L90 62 L82 62 Z"),
            // Alard: high water and low
            ["trait.tide"] = (0x90A69E, "own5 M4 34 Q16 20 28 34 Q40 48 52 34 Q64 20 76 34 Q86 46 96 34|deep5 M4 70 Q16 56 28 70 Q40 84 52 70 Q64 56 76 70 Q86 82 96 70|pale6 M50 14 L50 2|pale M38 16 L50 0 L62 16 Z|pale M38 86 L50 100 L62 86 Z"),
            // Osmund: into the back
            ["trait.backs"] = (0xA6805A, "own @cloak 40 52 96 0|deep3 M40 22 L40 84|fire @burst 52 48 34 0|pale @knife 76 32 66 235"),
            // Sidony: who is she, and who is paint?
            ["trait.likenesses"] = (0xB296A6, "own O 28 26 13|own M6 90 Q6 44 28 44 Q50 44 50 90 Z|own O 72 26 13|own M50 90 Q50 44 72 44 Q94 44 94 90 Z|pale6 M42 12 Q50 0 58 12 Q60 22 50 28|pale O 50 40 4"),
            // Florian: the key in his back turns, and it ticks
            ["trait.beat"] = (0xE0C68A, "deep M28 96 L38 14 L62 14 L72 96 Z|own M34 82 L66 82 L69 94 L31 94 Z|pale5 M50 82 L76 10|fire O 68 32 7|own4 M8 34 Q0 50 8 66|own4 M92 34 Q100 50 92 66"),
            // The Duke: one coat, three pairs of eyes
            ["trait.gang"] = (0x98946A, "own @cloak 50 54 98 0|dark M34 18 L66 18 L66 30 L34 30 Z|dark M34 44 L66 44 L66 56 L34 56 Z|dark M34 70 L66 70 L66 82 L34 82 Z|fire O 43 24 3|fire O 57 24 3|fire O 43 50 3|fire O 57 50 3|fire O 43 76 3|fire O 57 76 3"),
            // Mags: what she says it says
            ["trait.magpie"] = (0xA2AEBA, "deep M22 40 Q34 22 52 32 Q72 44 70 66 L94 92 L62 84 Q30 84 26 58 Z|pale M40 54 Q56 50 62 72 Q46 78 36 66 Z|own M24 40 L2 46 L24 52 Z|dark O 36 40 3|pale4 M8 24 Q14 12 28 10|pale4 M-2 14 Q8 -4 28 -2"),
            // Fitch: rockets on their sticks, and the last is another colour
            ["trait.loading"] = (0xDC9058, "deep4 M16 66 L16 98|own M7 26 L16 4 L25 26 L25 68 L7 68 Z|deep4 M50 66 L50 98|own M41 26 L50 4 L59 26 L59 68 L41 68 Z|deep4 M84 66 L84 98|fire M75 26 L84 4 L93 26 L93 68 L75 68 Z|deep4 M7 40 L25 40|deep4 M41 40 L59 40|deep4 M75 40 L93 40"),
            // Capel: bundles tied to his back
            ["trait.burden"] = (0xBCA684, "own O 30 40 21|own O 66 34 24|deep O 50 66 27|pale4 M14 34 Q30 46 48 32|pale4 M46 26 Q66 44 88 28|pale4 M24 66 Q50 78 76 64|pale4 M50 40 L50 92|deep4 M8 98 L92 98"),
            // The Sawyers: a tall one and a short one, and one saw
            ["trait.bodies"] = (0xB9A27A, "own O 20 20 12|own M6 78 Q4 34 20 34 Q36 34 34 78 Z|deep O 82 42 10|deep M70 84 Q68 54 82 54 Q96 54 94 84 Z|pale M14 58 L88 64 L88 72 L82 80 L76 71 L69 79 L62 70 L55 78 L48 69 L41 77 L34 68 L27 76 L20 67 L14 70 Z"),
            // Ursel: two that make a third
            ["trait.pairs"] = (0xD0A45C, "own O 26 28 20|deep O 74 28 20|pale5 M34 50 L44 64|pale5 M66 50 L56 64|own O 50 82 17|fire @flame 50 80 22 0"),
        };
    }
}
