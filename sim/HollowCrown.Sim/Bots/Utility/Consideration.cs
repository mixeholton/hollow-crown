namespace HollowCrown.Sim.Bots.Utility
{
    /// <summary>
    /// Reads one fact for a decision, as a number the curve expects in 0..1. <paramref name="target"/> is the index
    /// in the context's perception of the unit being judged, or −1 for an action without a target.
    /// </summary>
    public delegate float BotInput(BotContext context, int target);

    /// <summary>One axis of a decision: an input through a response curve (docs/BLUEPRINT.md §6.1).</summary>
    public sealed class Consideration
    {
        public string Name { get; }
        public BotInput Input { get; }
        public ResponseCurve Curve { get; }

        public Consideration(string name, BotInput input, ResponseCurve curve)
        {
            Name = name;
            Input = input;
            Curve = curve;
        }

        public float Score(BotContext context, int target) => Curve.Evaluate(Input(context, target));
    }
}
