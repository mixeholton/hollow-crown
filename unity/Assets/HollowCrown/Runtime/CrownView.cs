using System;
using HollowCrown.Client;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowCrown.View
{
    /// <summary>
    /// The Hollow Crown (docs/THEME.md): a broken ring of gold, lit inside, one of its points snapped off. Where it lies it
    /// hovers over a ring as wide as the spot a right click claims it from (<see cref="PlayerControls.CrownPickRadius"/>);
    /// worn, it hovers small over the head of the Crowned one as drawn, and is not shown while that one is not. It turns,
    /// rises and sinks and leans a little, always. Nothing is allocated per frame.
    /// </summary>
    public sealed class CrownView : IDisposable
    {
        /// <summary>The radius of its band, in metres: where it lies, and worn.</summary>
        public const float LyingSize = 0.62f, WornSize = 0.32f;
        /// <summary>How high its band hovers in the middle of its sway: over the ground, and over the wearer's head.</summary>
        public const float LyingLift = 0.75f, WornLift = 0.22f;
        /// <summary>How far it rises and sinks from there, for a band of one metre.</summary>
        public const float Bob = 0.16f;
        public const float DegreesPerSecond = 34f, Lean = 7f;

        /// <summary>How far over the wearer's head its highest point ever is: its bar stands above that.</summary>
        public const float WornTop = WornLift + (BandHeight + TallPoint + Bob) * WornSize;

        private const int Segments = 28, Crack = 2;
        private const float BandHeight = 0.34f, TallPoint = 0.95f, Flare = 0.1f, Thick = 0.09f;

        private static readonly Color Gold = PalaceProps.Hex(0xEDC75C), GoldDark = PalaceProps.Hex(0x9C7630);

        private readonly Mesh _mesh, _ring;

        public CrownView(Transform? parent)
        {
            Material material = PalaceGrounds.Load(PalaceGrounds.Things);
            var painted = new PaintedMesh(_ => 0.3f); // some light of its own
            Paint(painted);
            Crown = Put(parent, "Crown", _mesh = painted.ToMesh("Crown"), material);
            var spot = new PaintedMesh(_ => 0.75f);
            PaintSpot(spot);
            Spot = Put(parent, "Crown's place", _ring = spot.ToMesh("Crown's place"), material);
        }

        public GameObject Crown { get; }
        /// <summary>The ring on the ground under it, while it lies there.</summary>
        public GameObject Spot { get; }
        public bool Shown => Crown.activeSelf;

        /// <param name="now">Seconds, for its hovering.</param>
        public void Apply(MatchNews news, UnitScene scene, double now)
        {
            bool lies = news.CrownStatus == CrownStatus.OnGround;
            if (Spot.activeSelf != lies) Spot.SetActive(lies);
            if (lies)
            {
                Spot.transform.localPosition = MapSpace.ToWorld(news.CrownPosition);
                Show(MapSpace.ToWorld(news.CrownPosition, LyingLift), LyingSize, now);
                return;
            }
            int wearer = news.CrownStatus == CrownStatus.Carried ? scene.Find(news.CrownCarrier) : -1;
            if (wearer >= 0 && !scene[wearer].Dead) Show(MapSpace.ToWorld(scene[wearer].Position, UnitViews.ClaimantHeight * scene.Looks[scene[wearer].Archetype].Size * (1f + scene[wearer].Swollen) + WornLift), WornSize, now);
            else if (Crown.activeSelf) Crown.SetActive(false);
        }

        private void Show(Vector3 at, float size, double now)
        {
            float t = (float)(now % 3600.0); // a float keeps no milliseconds after some hours
            Transform crown = Crown.transform;
            crown.localPosition = at + new Vector3(0f, Bob * size * Mathf.Sin(t * 1.9f), 0f);
            crown.localRotation = Quaternion.Euler(Lean * Mathf.Sin(t * 1.3f), 0f, Lean * Mathf.Cos(t * 1.1f)) * Quaternion.Euler(0f, t * DegreesPerSecond % 360f, 0f);
            crown.localScale = new Vector3(size, size, size);
            if (!Crown.activeSelf) Crown.SetActive(true);
        }

        // ---------------------------------------------------------------- shapes; the band's radius is 1

        private static Vector3 Round(float turn, float radius, float height) =>
            new Vector3(Mathf.Cos(turn * 2f * Mathf.PI) * radius, height, Mathf.Sin(turn * 2f * Mathf.PI) * radius);

        private static void Paint(PaintedMesh mesh)
        {
            // The band, open where it is cracked: gold without, candlelight within.
            for (int s = Crack; s < Segments; s++)
            {
                float a = s / (float)Segments, b = (s + 1) / (float)Segments;
                Vector3 lowA = Round(a, 1f, 0f), lowB = Round(b, 1f, 0f), highA = Round(a, 1f + Flare, BandHeight), highB = Round(b, 1f + Flare, BandHeight);
                Vector3 inLowA = Round(a, 1f - Thick, 0f), inLowB = Round(b, 1f - Thick, 0f), inHighA = Round(a, 1f + Flare - Thick, BandHeight), inHighB = Round(b, 1f + Flare - Thick, BandHeight);
                mesh.Glow = 0.04f;
                mesh.Colour = s % 2 == 0 ? Gold : Gold * 0.88f;
                mesh.Quad(lowB, highB, highA, lowA);
                mesh.Colour = Gold * 1.1f;
                mesh.Quad(highA, highB, inHighB, inHighA);
                mesh.Colour = GoldDark;
                mesh.Quad(lowB, lowA, inLowA, inLowB);
                mesh.Glow = 0.9f;
                mesh.Colour = PalaceProps.Candlelight;
                mesh.Quad(inLowA, inHighA, inHighB, inLowB);
            }
            mesh.Glow = 0.04f;
            Rim(mesh, 0.02f, 0.055f, 1f);
            Rim(mesh, BandHeight - 0.02f, 0.05f, 1f + Flare);
            // The points: a tall one and a low one by turns, leaning outwards; the one beside the crack is snapped.
            const int points = 8;
            for (int p = 0; p < points; p++)
            {
                float turn = (p + 0.75f) / points;
                bool tall = p % 2 == 0, snapped = p == 0;
                float height = snapped ? 0.24f : tall ? TallPoint : 0.55f, radius = 1f + Flare - Thick * 0.5f;
                Vector3 foot = Round(turn, radius, BandHeight - 0.03f), top = Round(turn, radius + height * 0.22f, BandHeight + height);
                mesh.Colour = tall ? Gold : Gold * 0.92f;
                mesh.Bar(foot, top, 0.13f, snapped ? 0.09f : 0.012f, 5);
                if (!snapped)
                {
                    mesh.Colour = Gold * 1.1f;
                    Vector3 knob = Vector3.Lerp(foot, top, 0.42f);
                    mesh.Bar(knob - (top - foot).normalized * 0.05f, knob + (top - foot).normalized * 0.05f, 0.13f, 0.13f, 6);
                }
                // A dark stone under every tall point, with light behind it.
                if (!tall) continue;
                mesh.Colour = PalaceProps.Hex(0x2A1B2E);
                Vector3 stone = Round(turn, 1.03f + Flare * 0.5f, BandHeight * 0.5f);
                mesh.Bar(stone, Round(turn, 1.1f + Flare * 0.5f, BandHeight * 0.5f), 0.1f, 0.04f, 6);
            }
            // Sparks of its light, rising out of the hollow and falling from the crack.
            mesh.Glow = 1f;
            mesh.Colour = PalaceProps.Candlelight;
            for (int m = 0; m < 7; m++) mesh.Mote(Round(m * 0.37f, 0.25f + 0.09f * (m % 5), 0.15f), 0.055f, -1.5f, m / 7f);
            for (int m = 0; m < 3; m++) mesh.Mote(Round(0.035f + 0.01f * m, 1f, 0.1f), 0.05f, 1.6f, 0.2f + m / 3f);
            mesh.Still();
        }

        private static void Rim(PaintedMesh mesh, float height, float thick, float radius)
        {
            mesh.Colour = GoldDark * 1.2f;
            for (int s = Crack; s < Segments; s++)
                mesh.Bar(Round(s / (float)Segments, radius, height), Round((s + 1) / (float)Segments, radius, height), thick, thick, 4);
        }

        private static void PaintSpot(PaintedMesh mesh)
        {
            mesh.Glow = 0.8f;
            mesh.Colour = Gold;
            mesh.Ring(new Vector3(0f, 0.07f, 0f), PlayerControls.CrownPickRadius - 0.09f, PlayerControls.CrownPickRadius, 40);
            mesh.Colour = PalaceProps.Candlelight;
            for (int m = 0; m < 8; m++) mesh.Mote(Round(m / 8f, PlayerControls.CrownPickRadius * 0.85f, 0.1f), 0.035f, -1.3f, m * 0.37f % 1f);
            mesh.Still();
        }

        private static GameObject Put(Transform? parent, string name, Mesh mesh, Material material)
        {
            var thing = new GameObject(name);
            if (parent != null) thing.transform.SetParent(parent, false);
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            thing.SetActive(false);
            return thing;
        }

        public void Dispose()
        {
            PalaceGrounds.DestroyNow(Crown);
            PalaceGrounds.DestroyNow(Spot);
            PalaceGrounds.DestroyNow(_mesh);
            PalaceGrounds.DestroyNow(_ring);
        }
    }
}
