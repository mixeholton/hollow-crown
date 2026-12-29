using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The pictures of abilities and Regalia on the HUD (docs/THEME.md §3): one each, whole, and in no side's colour.</summary>
public class PictureTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();

    private static IEnumerable<string> Abilities() =>
        Enumerable.Range(0, Content.Claimants.Count).SelectMany(c => Content.Claimants[c].Abilities.Concat(Content.Claimants[c].Pairs)).Where(a => a != null).Select(a => a!.Id).Distinct()
            .Concat(Enumerable.Range(0, Content.Spells.Count).Select(i => Content.Spells[i].Id));

    /// <summary>What they can by nature, where that has a picture that is no ability's.</summary>
    private static IEnumerable<string> Traits() => Enumerable.Range(0, Content.Claimants.Count).Select(c => TraitText.PictureOf(Content.Claimants[c])).Where(t => t.StartsWith("trait."));

    private static IEnumerable<string> Everything() => Abilities().Concat(Traits()).Concat(Enumerable.Range(0, Content.Regalia.Count).Select(i => Content.Regalia[i].Id)).Append(RecapHud.Attack);

    /// <summary>Points along every line of a layer, close enough together to know how far it reaches.</summary>
    private static IEnumerable<Vec2> Points(PictureLayer layer)
    {
        Vec2 at = Vec2.Zero;
        foreach (PictureStep s in layer.Steps)
        {
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f, u = 1f - t;
                if (s.Op == 'Q') yield return at * (u * u) + s.A * (2f * u * t) + s.B * (t * t);
                if (s.Op == 'C') yield return at * (u * u * u) + s.A * (3f * u * u * t) + s.B * (3f * u * t * t) + s.D * (t * t * t);
                if (s.Op == 'O') yield return s.A + new Vec2(MathF.Cos(t * 2f * MathF.PI), MathF.Sin(t * 2f * MathF.PI)) * s.Radius;
            }
            if (s.Op == 'M' || s.Op == 'L') yield return s.A;
            at = s.Op == 'Q' ? s.B : s.Op == 'C' ? s.D : s.Op == 'Z' ? at : s.A;
        }
    }

    [TestCaseSource(nameof(Everything))]
    public void Every_ability_and_piece_has_a_picture_that_fills_its_square_and_stays_in_it(string id)
    {
        Picture picture = Picture.Of(id)!;
        Assert.That(picture, Is.Not.Null, "nobody has drawn it");
        Assert.That(Picture.Of(id), Is.SameAs(picture), "read once");
        Assert.That(picture.Layers.Count, Is.InRange(2, 16));
        var all = new List<Vec2>();
        foreach (PictureLayer layer in picture.Layers)
        {
            Assert.That(layer.Steps[0].Op, Is.EqualTo('M').Or.EqualTo('O'), "a line starts somewhere");
            Assert.That(layer.Width, Is.InRange(0f, 16f));
            all.AddRange(Points(layer));
        }
        Assert.That(all.Min(p => Math.Min(p.X, p.Y)), Is.GreaterThanOrEqualTo(-6f), "the frame is six wide");
        Assert.That(all.Max(p => Math.Max(p.X, p.Y)), Is.LessThanOrEqualTo(106f));
        Assert.That(Math.Max(all.Max(p => p.X) - all.Min(p => p.X), all.Max(p => p.Y) - all.Min(p => p.Y)), Is.GreaterThan(60f), "large enough to know");
    }

    [Test]
    public void No_two_are_drawn_alike_and_none_is_left_over()
    {
        string[] all = Everything().Distinct().ToArray(); // both who mix two of three have the one
        Assert.That(all.Length, Is.GreaterThanOrEqualTo(102));
        string Drawn(string id) => string.Join("|", Picture.Of(id)!.Layers.Select(l => $"{l.Tone} {l.Width} " + string.Join(" ", l.Steps.Select(s => $"{s.Op}{s.A}{s.B}{s.D}{s.Radius}"))));
        Assert.That(all.Select(Drawn), Is.Unique);
        Assert.That(Picture.Of("brakka.chisel"), Is.Null);
        Assert.That(Picture.Of("regalia.iron"), Is.Null);
    }

    /// <summary>Blue and red say whose side something is on. Hue and strength, as the eye takes them.</summary>
    [TestCaseSource(nameof(Everything))]
    public void It_is_neither_blue_nor_red_and_stands_out_from_its_ground(string id)
    {
        Picture picture = Picture.Of(id)!;
        int own = picture.Tint(PictureTone.Own);
        foreach (int side in new[] { 0x336BD9, 0xD14038 }) Assert.That(Apart(own, side), Is.GreaterThan(60f), $"{own:X6} is {side:X6}");
        Assert.That(Light(own) - Light(picture.Ground), Is.GreaterThan(50f));
        Assert.That(Light(picture.Tint(PictureTone.Pale)), Is.GreaterThan(Light(own) + 5f));
        Assert.That(Light(picture.Tint(PictureTone.Deep)), Is.EqualTo(Light(own) / 2f).Within(2f));
        Assert.That(picture.Tint(PictureTone.Dark), Is.EqualTo(0x120F18));
        Assert.That(picture.Tint(PictureTone.Fire), Is.EqualTo(0xFFB454));
        if (id.Contains("regalia.") || id.StartsWith("trait.") || id == RecapHud.Attack) Assert.That(own, Is.Not.EqualTo(EffectLooks.NoColour), "a colour of its own");
        else Assert.That(picture.Colour, Is.EqualTo(EffectLooks.ColourOf(id)));
    }

    private static float Light(int c) => 0.3f * (c >> 16 & 255) + 0.59f * (c >> 8 & 255) + 0.11f * (c & 255);

    private static float Apart(int a, int b)
    {
        float sum = 0f;
        for (int shift = 0; shift <= 16; shift += 8) sum += MathF.Pow((a >> shift & 255) - (b >> shift & 255), 2);
        return MathF.Sqrt(sum);
    }

    [Test]
    public void A_shape_is_laid_with_its_middle_where_it_says_as_large_and_turned_clockwise()
    {
        // The hammer's head is at the top, its handle ends at the foot: turned by 90 degrees the head is on the right.
        PictureLayer hammer = Picture.Of("tobias.clapper")!.Layers[0];
        Assert.That(hammer.Steps.Count(s => s.Op == 'M'), Is.EqualTo(2));
        PictureLayer arrow = Picture.Of("ilse.piercing_arrow")!.Layers[1]; // "pale @arrow 52 50 96 90"
        Assert.That((arrow.Tone, arrow.Width), Is.EqualTo((PictureTone.Pale, 0f)));
        Assert.That(arrow.Steps[0].A.X, Is.EqualTo(52f + 48f).Within(1e-3f), "its point, on the right");
        Assert.That(arrow.Steps[0].A.Y, Is.EqualTo(50f).Within(1e-3f));
        PictureLayer shackle = Picture.Of("mordaunt.shackle")!.Layers[0]; // "pale9 O 50 60 25"
        Assert.That((shackle.Width, shackle.Steps.Count, shackle.Steps[0].Op, shackle.Steps[0].A, shackle.Steps[0].Radius),
            Is.EqualTo((9f, 1, 'O', new Vec2(50, 60), 25f)));
        PictureLayer bell = Picture.Of("tobias.toll")!.Layers[0]; // the clapper under it is a circle of 9, at 62 %
        Assert.That(bell.Steps.Last().Radius, Is.EqualTo(9f * 0.62f).Within(1e-4f));
    }
}
