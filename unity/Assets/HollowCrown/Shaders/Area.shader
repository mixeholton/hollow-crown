// A circle that lies on the ground and does something to who stands in it (FieldView): its edge in its side's colour,
// where it really ends, and inside it the ability's own colour. What harms has teeth pointing in, what heals a second
// smooth ring, a lantern only dashes, darkness lies thick as soot with a ragged edge. A furrow is
// broken earth without an edge, so that the circles it is a row of are one. One that has to ripen first fills from its middle outwards.
Shader "HollowCrown/Area"
{
    Properties
    {
        [MainColor] _BaseColor("Its side's colour", Color) = (1, 1, 1, 1)
        _Inside("The ability's colour", Color) = (1, 1, 1, 1)
        _Radius("Radius, metres", Float) = 1
        _Ripe("How ripe", Range(0, 1)) = 1
        _Fade("How much of it is left to see", Range(0, 1)) = 1
        _Kind("0 harms, 1 helps, 2 lantern, 3 darkness, 4 furrow", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-110" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Greyed.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Inside;
                float _Radius;
                half _Ripe;
                half _Fade;
                half _Kind;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 metres : TEXCOORD0;
            };

            // The mesh is a square from -1 to 1 on the ground, scaled to the radius.
            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.metres = position.xz * _Radius;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float far = length(i.metres);
                float within = _Radius - far; // metres from the edge, inwards
                float2 a_pixel = fwidth(i.metres);
                float pixel = max(max(a_pixel.x, a_pixel.y), 1e-4);
                half inside = saturate(within / pixel);

                float around = atan2(i.metres.y, i.metres.x) / TWO_PI + 0.5;
                float tooth = abs(frac(around * max(8, round(_Radius * 6))) * 2 - 1); // about one a metre
                bool furrow = _Kind > 3.5, dark = _Kind > 2.5 && !furrow, lantern = _Kind > 1.5 && !dark, helps = _Kind > 0.5 && _Kind < 1.5;
                float thick = max(0.1, pixel * 1.5);
                float edge = lantern || helps ? thick : thick + 0.35 * max(0, tooth * 2 - 1);
                half ring = saturate((edge - within) / pixel);
                if (helps) ring = max(ring, saturate((thick * 0.5 - abs(within - 0.35)) / pixel + 0.5));
                if (lantern) ring *= step(0.5, tooth) * 0.7;

                half full = saturate((_Radius * _Ripe - far) / pixel);
                half fill = lantern ? 0.05 : lerp(0.15, 0.5, full);
                if (dark) // clouds of it, thinner toward the edge, never so thick that who stands in it is lost
                {
                    half cloud = 0.5 + 0.25 * sin(i.metres.x * 2.3 + 3 * sin(i.metres.y * 1.3)) + 0.25 * sin(i.metres.y * 2.9 + 2 * sin(i.metres.x * 1.7));
                    fill = lerp(0.62, 0.86, cloud) * saturate(within / 0.5 + 0.35);
                }
                if (furrow) // clods and gaps, its side's colour here and there in it
                {
                    half clod = 0.5 + 0.5 * sin(i.metres.x * 9.1 + 2.3 * sin(i.metres.y * 6.7)) * sin(i.metres.y * 8.3 + 1.9 * sin(i.metres.x * 5.9));
                    half soft = saturate(within / 0.35);
                    half3 earth = lerp(_Inside.rgb * 0.35, _Inside.rgb, clod);
                    half4 ground = half4(lerp(earth, _BaseColor.rgb, 0.45 * step(0.78, clod)), 0.55 * soft * _Fade);
                    ground.rgb = Greyed(ground.rgb);
                    return ground;
                }
                half4 colour = lerp(half4(_Inside.rgb, fill), half4(_BaseColor.rgb, 0.95), ring);
                colour.a *= inside * _Fade;
                colour.rgb = Greyed(colour.rgb);
                return colour;
            }
            ENDHLSL
        }
    }
}
