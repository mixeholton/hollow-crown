using System;

namespace HollowCrown.Sim.Bots.Utility
{
    public enum CurveShape : byte
    {
        /// <summary>y = m·(x − c)^k + b: linear when k = 1.</summary>
        Polynomial,
        /// <summary>y = k / (1 + e^(−m·(x − c))) + b: an S that rises when m &gt; 0 and falls when m &lt; 0.</summary>
        Logistic,
    }

    /// <summary>
    /// Turns a 0..1 input into a 0..1 score (docs/BLUEPRINT.md §6.1). The four parameters follow Dave Mark's
    /// infinite-axis utility talks: m slope or steepness, k exponent or height, b vertical shift, c horizontal shift.
    /// Inputs and outputs are clamped to 0..1, and anything that is not a number scores 0.
    /// </summary>
    public readonly struct ResponseCurve
    {
        public readonly CurveShape Shape;
        public readonly float M;
        public readonly float K;
        public readonly float B;
        public readonly float C;

        public ResponseCurve(CurveShape shape, float m, float k, float b, float c)
        {
            Shape = shape;
            M = m;
            K = k;
            B = b;
            C = c;
        }

        /// <summary>y = slope·x + intercept.</summary>
        public static ResponseCurve Linear(float slope = 1f, float intercept = 0f) =>
            new ResponseCurve(CurveShape.Polynomial, slope, 1f, intercept, 0f);

        /// <summary>y = 1 − x.</summary>
        public static ResponseCurve Inverse => Linear(-1f, 1f);

        /// <summary>y = x^exponent: above 1 it ignores small inputs, below 1 it rewards them.</summary>
        public static ResponseCurve Power(float exponent) => new ResponseCurve(CurveShape.Polynomial, 1f, exponent, 0f, 0f);

        /// <summary>An S through 0.5 at <paramref name="midpoint"/>; negative steepness makes it fall.</summary>
        public static ResponseCurve Logistic(float steepness, float midpoint) =>
            new ResponseCurve(CurveShape.Logistic, steepness, 1f, 0f, midpoint);

        public float Evaluate(float x)
        {
            if (float.IsNaN(x)) return 0f;
            if (x < 0f) x = 0f;
            else if (x > 1f) x = 1f;
            float y = Shape == CurveShape.Logistic
                ? K / (1f + MathF.Exp(-M * (x - C))) + B
                : M * MathF.Pow(x - C, K) + B;
            if (!(y > 0f)) return 0f; // NaN too
            return y < 1f ? y : 1f;
        }
    }
}
