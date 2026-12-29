using System;
using HollowCrown.Sim.Claimants;

namespace HollowCrown.Client
{
    /// <summary>
    /// What a Claimant can by nature, for the small picture on its level's ring: which picture, its name, and what it does.
    /// The words themselves are <see cref="StatsText"/>'s, from the data alone.
    /// </summary>
    public static class TraitText
    {
        /// <summary>
        /// The picture's id in the <see cref="PictureBook"/>, or "" for whoever has nothing but its four abilities. Never
        /// that of one of the four: two alike beside each other would be taken for one thing.
        /// </summary>
        public static string PictureOf(ClaimantDefinition c)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (c.SentenceRatio > 0f) return "trait.sentence";
            if (c.TetherLimit > 0) return "trait.threads";
            if (c.PealRatio > 0f) return "trait.bell";
            if (c.LongShot.Max > 0f) return "trait.long_shot";
            if (c.Leech > 0f) return "trait.blood";
            if (c.Hide.Most > 0f) return "trait.hide";
            if (c.Plates > 0) return "trait.plates";
            if (c.Edge.Bonus > 0f) return "trait.edge";
            if (c.Heat.Most > 0) return "trait.heat";
            if (c.Burial != null) return c.Burial.Dig.Id;
            if (c.Talons != null) return c.Talons.Id;
            if (c.CaskShare > 0f) return "trait.cask";
            if (c.SpringShare > 0f) return "trait.nails";
            if (c.Bread != null) return c.Bread.Id;
            if (c.Pelts != null) return c.Pelts[Sim.Units.Pelt.Wolf].Id;
            if (c.Usury.IsAny) return "trait.loan";
            if (c.Roll.IsAny) return "trait.roll";
            if (c.Post.IsAny) return "trait.post";
            if (c.RoundTicks > 0) return "trait.round";
            if (c.Tide.IsAny) return "trait.tide";
            if (c.Measure != null) return "trait.beat";
            if (c.Loading != null) return "trait.loading";
            if (c.Echo.IsAny) return "trait.magpie";
            if (c.Burden.IsAny) return "trait.burden";
            if (c.Gang.IsAny) return "trait.gang";
            if (c.Snares != null) return c.Snares.Caught.Id;
            if (c.Backs > 0f) return "trait.backs";
            if (c.Blows != null)
                foreach (Sim.Abilities.AbilityDefinition? blow in c.Blows.Blows)
                    if (blow != null) return blow.Id;
            if (c.Bodies != null) return c.Bodies.Likeness != null ? "trait.likenesses" : "trait.bodies";
            if (c.HasPairs) return "trait.pairs";
            return "";
        }

        /// <summary>"Long shot"; "" for none.</summary>
        public static string Name(ClaimantDefinition c)
        {
            string text = StatsText.Trait(c);
            return text.Substring(0, Math.Max(0, text.IndexOf(": ", StringComparison.Ordinal)));
        }

        /// <summary>What it does, in sentences; "" for none.</summary>
        public static string Words(ClaimantDefinition c)
        {
            string text = StatsText.Trait(c);
            if (text.Length == 0) return "";
            string words = text.Substring(text.IndexOf(": ", StringComparison.Ordinal) + 2);
            return char.ToUpperInvariant(words[0]) + words.Substring(1);
        }
    }
}
