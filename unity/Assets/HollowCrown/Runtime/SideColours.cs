using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Units;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The colours that say whose something is, over the units, in words and in the world: the own bar green, the own side blue,
    /// the other red and monsters amber; or, as the player may have it (<see cref="Setting.Colours"/>), cream, blue, orange
    /// and grey, any two of which are far apart with every kind of colour blindness. With the most common kind the green
    /// and the red are nearly one colour. One choice for the whole game: what is painted already has to be made anew.
    /// </summary>
    public static class SideColours
    {
        private static readonly Color32[] Usual = { Of(92, 200, 92), Of(104, 188, 255), Of(214, 62, 54), Of(226, 158, 62) }, Clear = { Of(250, 246, 225), Of(64, 140, 255), Of(230, 80, 0), Of(150, 140, 120) };
        private static readonly Color UsualFoe = new Color(0.90f, 0.33f, 0.28f), FriendWords = new Color(0.36f, 0.58f, 0.95f);
        private static readonly Dictionary<Material, Material> Copies = new Dictionary<Material, Material>();

        public static bool AreClear { get; private set; }

        public static void Use(bool clear) => AreClear = clear;

        public static Color32 Own => Bar(BarSide.Own, AreClear);
        public static Color32 Ally => Bar(BarSide.Ally, AreClear);
        public static Color32 Enemy => Bar(BarSide.Enemy, AreClear);
        public static Color32 Neutral => Bar(BarSide.Neutral, AreClear);
        /// <summary>For words and edges on the pages.</summary>
        public static Color Friend => FriendWords;
        public static Color Foe => AreClear ? (Color)Clear[2] : UsualFoe;

        public static Color32 Bar(BarSide side, bool clear) => (clear ? Clear : Usual)[side switch { BarSide.Own => 0, BarSide.Ally => 1, BarSide.Enemy => 2, _ => 3 }];

        /// <summary>The scene's materials as a player of this team sees them, in the colours chosen.</summary>
        public static GreyboxMaterials Seen(GreyboxMaterials plain, TeamId team)
        {
            if (!AreClear) return plain.SeenBy(team);
            GreyboxMaterials clear = plain.SeenBy(TeamId.Team1); // a copy: blue is Team 1's in it, and red the other's
            clear.Team2 = Copy(plain.Team2, Enemy);
            clear.Neutral = Copy(plain.Neutral, Neutral);
            return clear.SeenBy(team);
        }

        /// <summary>Made once and kept as long as the game runs: what is painted with one may outlast a match.</summary>
        private static Material? Copy(Material? of, Color32 colour)
        {
            if (of == null) return null;
            if (Copies.TryGetValue(of, out Material? made) && made != null) return made;
            return Copies[of] = new Material(of) { name = of.name + " (clear)", color = colour, hideFlags = HideFlags.HideAndDontSave };
        }

        private static Color32 Of(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}
