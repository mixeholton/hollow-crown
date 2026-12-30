using System.Collections.Generic;

namespace HollowCrown.Client
{
    /// <summary>The shapes the pictures share, and the colours of the Regalia.</summary>
    public static partial class PictureBook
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
            ["rat"] = "M-26 16 Q-24 -14 6 -12 Q14 -24 22 -10 Q40 -4 48 10 Q40 18 26 16 Z M-24 12 Q-44 14 -50 -6 Q-36 6 -24 4 Z M-12 14 L-4 14 L-4 24 L-14 24 Z M16 14 L24 14 L24 24 L14 24 Z",
            ["foot"] = "M-14 -40 Q0 -56 14 -40 Q22 -16 11 6 L-9 6 Q-22 -16 -14 -40 Z M-9 14 L11 14 Q15 38 1 42 Q-13 38 -9 14 Z",
            ["boot"] = "M-24 -48 L12 -48 L12 10 Q36 14 44 30 L44 44 L-24 44 Z",
            ["eye"] = "M-50 0 Q0 -46 50 0 Q0 46 -50 0 Z",
            ["cloak"] = "M0 -50 Q18 -48 20 -30 L42 40 Q24 34 14 46 L0 38 L-14 46 Q-24 34 -42 40 L-20 -30 Q-18 -48 0 -50 Z",
            ["hammer"] = "M-34 -44 L34 -44 L34 -14 L-34 -14 Z M-6 -14 L6 -14 L6 50 L-6 50 Z",
            ["brick"] = "M-24 -12 L24 -12 L24 12 L-24 12 Z",
            ["bee"] = "M0 -14 Q18 -8 16 18 Q10 42 0 50 Q-10 42 -16 18 Q-18 -8 0 -14 Z O 0 -26 11 M-6 -6 Q-46 -46 -50 -10 Q-48 12 -8 6 Z M6 -6 Q46 -46 50 -10 Q48 12 8 6 Z",
            ["hawk"] = "M0 -36 Q8 -36 9 -24 L10 -14 Q32 -34 50 -26 Q48 -8 36 4 L30 -2 L26 9 L19 2 L10 12 L13 42 L4 36 L0 46 L-4 36 L-13 42 L-10 12 L-19 2 L-26 9 L-30 -2 L-36 4 Q-48 -8 -50 -26 Q-32 -34 -10 -14 L-9 -24 Q-8 -36 0 -36 Z",
            ["bow"] = "M-8 -50 Q44 -28 44 0 Q44 28 -8 50 L-4 42 Q32 24 32 0 Q32 -24 -4 -42 Z",
        };

        /// <summary>The colours of the Regalia; an ability has its own from <see cref="EffectLooks"/>.</summary>
        internal static readonly Dictionary<string, int> Metals = new Dictionary<string, int>
        {
            [RecapHud.Attack] = 0xB3A48A,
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
            ["regalia.surgeons_needle"] = 0x9FA3A0,
            ["regalia.guttering_candle"] = 0xC7B48C,
            ["regalia.last_ember"] = 0x8A7466,
            ["regalia.travellers_cloak"] = 0x7F8C5E,
            ["regalia.banked_hearth"] = 0x9A8578,
        };
    }
}
