using System.Collections.Generic;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Claimants
{
    /// <summary>One more body of a Claimant: what it looks like and how much room it takes. All else it has from the first.</summary>
    public sealed class BodyDefinition
    {
        /// <summary>"body.fen": what a client goes by to draw it.</summary>
        public string Id = "";
        public string Name = "";
        public float Radius;
        /// <summary>Its own health, as a share of the max health stat; 0 when all bodies have one health together.</summary>
        public float Health;
        public float Size = 1f;
    }

    /// <summary><c>"likeness": { "blows": 0.25, "hurts": 2 }</c>: what a likeness deals, as a share, and how many times the damage it takes.</summary>
    public sealed class LikenessRule
    {
        public float Blows, Hurts;
    }

    /// <summary>
    /// <c>"bodies": { "first": "Odo", "share": 0.6, "reach": 10, "others": [ { "id": "body.fen", "name": "Fen", "radius": 0.5,
    /// "size": 0.8 } ] }</c>: a Claimant of two or three bodies, each ordered by itself. They have one health together, or, with
    /// <c>"health"</c> said for every one of them, each its own; whichever falls, they fall together. With <c>"likeness"</c> the
    /// others are likenesses of the first (<see cref="Units.Likenesses"/>): there when called, and in all as large and as whole.
    /// </summary>
    public sealed class Bodies
    {
        /// <summary>What the first body is called by itself.</summary>
        public string First = "";
        /// <summary>What a blow of one body does, as a share of the attack damage.</summary>
        public float Share;
        /// <summary>How far the others may be from the first, in metres.</summary>
        public float Reach;
        /// <summary>The first body's own health, as <see cref="BodyDefinition.Health"/>.</summary>
        public float Health;
        /// <summary>Whether each has a health of its own.</summary>
        public bool Apart => Health > 0f;
        /// <summary>That the others are likenesses; null when they are bodies like the first.</summary>
        public LikenessRule? Likeness;
        public BodyDefinition[] Others = System.Array.Empty<BodyDefinition>();

        /// <summary>One screen has to show them all.</summary>
        public const float LongestReach = 14f;
        public const string IdPrefix = "body.";

        internal static Bodies Read(ObjectReader r)
        {
            var bodies = new Bodies { First = r.RequireString("first"), Share = r.RequireFloat("share"), Reach = r.RequireFloat("reach"), Health = r.OptionalFloat("health", 0f) };
            if (!(bodies.Share > 0f && bodies.Share <= 1f)) r.Error("share must be above 0 and at most 1");
            if (!(bodies.Reach > 0f && bodies.Reach <= LongestReach)) r.Error($"reach must be above 0 and at most {LongestReach}");
            if (!(bodies.Health >= 0f && bodies.Health <= 1f)) r.Error("health must be from 0 to 1");
            if (r.OptionalObject("likeness") is ObjectReader l)
            {
                bodies.Likeness = new LikenessRule { Blows = l.RequireFloat("blows"), Hurts = l.RequireFloat("hurts") };
                if (!(bodies.Likeness.Blows >= 0f && bodies.Likeness.Blows <= 1f)) l.Error("blows must be from 0 to 1");
                if (!(bodies.Likeness.Hurts >= 1f)) l.Error("hurts must be at least 1");
                if (bodies.Share != 1f || bodies.Health != 1f) r.Error("whoever has likenesses is one body: share and health are 1");
                l.ReportUnknownProperties();
            }
            IReadOnlyList<JsonValue> list = r.RequireArray("others");
            if (list.Count < 1 || list.Count >= Units.Unit.MaxBodies) r.Error($"others must be 1 to {Units.Unit.MaxBodies - 1}");
            var others = new List<BodyDefinition>();
            for (int i = 0; i < list.Count; i++)
            {
                ObjectReader o = r.Child(list[i], $"others[{i}]");
                var body = new BodyDefinition { Id = o.RequireString("id"), Name = o.RequireString("name"), Radius = o.RequireFloat("radius"), Size = o.OptionalFloat("size", 1f), Health = o.OptionalFloat("health", 0f) };
                if (!body.Id.StartsWith(IdPrefix, System.StringComparison.Ordinal)) o.Error($"id must begin with \"{IdPrefix}\"");
                if (body.Health > 0f != bodies.Apart || !(body.Health >= 0f && body.Health <= 1f)) o.Error("health must be above 0 and at most 1 for every body, or said for none");
                if (bodies.Likeness != null && body.Health != 1f) o.Error("a likeness is as whole as its original: health is 1");
                if (!(body.Radius > 0f)) o.Error("radius must be positive");
                if (!(body.Size >= ClaimantCatalogue.SmallestSize && body.Size <= ClaimantCatalogue.LargestSize)) o.Error($"size must be from {ClaimantCatalogue.SmallestSize} to {ClaimantCatalogue.LargestSize}");
                o.ReportUnknownProperties();
                others.Add(body);
            }
            bodies.Others = others.ToArray();
            r.ReportUnknownProperties();
            return bodies;
        }
    }
}
