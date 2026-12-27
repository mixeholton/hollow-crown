using System;
using System.Collections.Generic;
using System.Globalization;
using HollowCrown.Sim.Core;

namespace HollowCrown.Client
{
    /// <summary>What a layer of a <see cref="Picture"/> is coloured with.</summary>
    public enum PictureTone : byte
    {
        /// <summary>The colour of the ability or the piece itself.</summary>
        Own,
        /// <summary>That, much lighter.</summary>
        Pale,
        /// <summary>That, in shadow.</summary>
        Deep,
        /// <summary>The night of the Hollows: a hole.</summary>
        Dark,
        /// <summary>Candlelight.</summary>
        Fire,
    }

    /// <summary>One step of a line: M to A; L to A; Q by A to B; C by A and B to D; O a circle round A; Z back to the start.</summary>
    public readonly struct PictureStep
    {
        public readonly char Op;
        public readonly Vec2 A, B, D;
        public readonly float Radius;

        internal PictureStep(char op, Vec2 a = default, Vec2 b = default, Vec2 d = default, float radius = 0f)
        {
            Op = op;
            A = a;
            B = b;
            D = d;
            Radius = radius;
        }
    }

    public sealed class PictureLayer
    {
        internal PictureLayer(PictureTone tone, float width, PictureStep[] steps)
        {
            Tone = tone;
            Width = width;
            Steps = steps;
        }

        public PictureTone Tone { get; }
        /// <summary>Of the line, round at its ends; 0 for a filled shape.</summary>
        public float Width { get; }
        public IReadOnlyList<PictureStep> Steps { get; }
    }

    /// <summary>
    /// A picture of an ability or a piece of Regalia, read from the <see cref="PictureBook"/>: layers of flat colour on a
    /// square of <see cref="Size"/>, y downwards, the lowest first. Read once, when first asked for.
    /// </summary>
    public sealed class Picture
    {
        public const float Size = 100f;

        private static readonly Dictionary<string, Picture> Read = new Dictionary<string, Picture>(StringComparer.Ordinal);

        private Picture(string id, int colour, PictureLayer[] layers)
        {
            Id = id;
            Colour = colour;
            Layers = layers;
        }

        public string Id { get; }
        /// <summary>0xRRGGBB, as <see cref="EffectLooks"/> or the book has it.</summary>
        public int Colour { get; }
        public IReadOnlyList<PictureLayer> Layers { get; }

        /// <summary>The picture for this content id, or null if the book has none.</summary>
        public static Picture? Of(string id)
        {
            if (Read.TryGetValue(id, out Picture? known)) return known;
            if (PictureBook.Traits.TryGetValue(id, out (int Colour, string Page) trait)) return Read[id] = Parse(id, trait.Colour, trait.Page);
            if (!PictureBook.Pages.TryGetValue(id, out string? page)) return null;
            int colour = PictureBook.Metals.TryGetValue(id, out int metal) ? metal : EffectLooks.ColourOf(id);
            return Read[id] = Parse(id, colour, page);
        }

        /// <summary>
        /// The colour of a tone, 0xRRGGBB. An ability's colour may be as dark as Vesper's darkness: as a picture it is
        /// lifted until its brightest part is at least 150, or it could not be told from the ground.
        /// </summary>
        public int Tint(PictureTone tone) => tone switch
        {
            PictureTone.Dark => 0x120F18,
            PictureTone.Fire => 0xFFB454,
            PictureTone.Pale => Each(Lifted, c => c + (245f - c) * 0.62f),
            PictureTone.Deep => Each(Lifted, c => c * 0.5f),
            _ => Each(Lifted, c => c),
        };

        /// <summary>What the picture lies on: a shadow of its colour.</summary>
        public int Ground => Each(1f, c => c * 0.22f + 8f);

        private float Lifted => Math.Max(1f, 150f / Math.Max(1, Math.Max(Colour >> 16 & 255, Math.Max(Colour >> 8 & 255, Colour & 255))));

        private int Each(float lift, Func<float, float> change)
        {
            int Part(int shift) => (int)Math.Clamp(MathF.Round(change((Colour >> shift & 255) * lift)), 0f, 255f) << shift;
            return Part(16) | Part(8) | Part(0);
        }

        /// <exception cref="FormatException">It is not written as <see cref="PictureBook"/> says.</exception>
        internal static Picture Parse(string id, int colour, string page)
        {
            string[] parts = page.Split('|');
            var layers = new PictureLayer[parts.Length];
            for (int i = 0; i < parts.Length; i++) layers[i] = Layer(id, parts[i]);
            return new Picture(id, colour, layers);
        }

        private static PictureLayer Layer(string id, string text)
        {
            int space = text.IndexOf(' '), letters = 0;
            while (letters < space && char.IsLetter(text[letters])) letters++;
            if (space < 1 || !Enum.TryParse(text.Substring(0, letters), ignoreCase: true, out PictureTone tone)) throw Bad(id, text);
            float width = letters == space ? 0f : Number(id, text.Substring(letters, space - letters));
            string path = text.Substring(space + 1);
            if (path[0] != '@') return new PictureLayer(tone, width, Steps(id, path, Vec2.Zero, 1f, 0f));
            string[] placed = path.Substring(1).Split(' ');
            if (placed.Length != 5 || !PictureBook.Shapes.TryGetValue(placed[0], out string? shape)) throw Bad(id, text);
            return new PictureLayer(tone, width, Steps(id, shape, new Vec2(Number(id, placed[1]), Number(id, placed[2])),
                Number(id, placed[3]) / Size, Number(id, placed[4])));
        }

        private static PictureStep[] Steps(string id, string path, Vec2 at, float size, float degrees)
        {
            float turn = degrees * MathF.PI / 180f, cos = MathF.Cos(turn) * size, sin = MathF.Sin(turn) * size;
            var steps = new List<PictureStep>();
            string[] words = path.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int w = 0;
            while (w < words.Length)
            {
                char op = words[w][0];
                if (words[w].Length > 1) words[w] = words[w].Substring(1); // "M0" is "M 0"
                else w++;
                switch (op)
                {
                    case 'M':
                    case 'L': steps.Add(new PictureStep(op, Point())); break;
                    case 'Q': steps.Add(new PictureStep(op, Point(), Point())); break;
                    case 'C': steps.Add(new PictureStep(op, Point(), Point(), Point())); break;
                    case 'O': steps.Add(new PictureStep(op, Point(), radius: Next() * size)); break;
                    case 'Z': steps.Add(new PictureStep(op)); break;
                    default: throw Bad(id, path);
                }
            }
            return steps.ToArray();

            float Next() => w < words.Length ? Number(id, words[w++]) : throw Bad(id, path);
            Vec2 Point()
            {
                float x = Next(), y = Next();
                return new Vec2(at.X + x * cos - y * sin, at.Y + x * sin + y * cos);
            }
        }

        private static float Number(string id, string text) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : throw Bad(id, text);

        private static FormatException Bad(string id, string text) => new FormatException($"the picture of {id} cannot be read at '{text}'");
    }
}
