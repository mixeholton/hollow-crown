// Where a cast lands (CastGroundView): while it winds up, its edge in its side's colour and a tide of it running out from the
// middle, which reaches the edge as the blow falls; then a burst in the ability's own colour, brightest at once, with a
// wave going out through it.
Shader "HollowCrown/Cast"
{
    Properties
    {
        [MainColor] _BaseColor("Its side's colour", Color) = (1, 1, 1, 1)
        _Inside("The ability's colour", Color) = (1, 1, 1, 1)
        _Radius("Radius, metres", Float) = 1
        _Windup("How far it is wound up", Range(0, 1)) = 1
        _Burst("How far the burst has gone; below 0 before it", Range(-1, 1)) = -1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-108" }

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
                half _Windup;
                half _Burst;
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
                float thick = max(0.12, pixel * 1.5);
                half ring = saturate((thick - within) / pixel);

                half4 colour;
                if (_Burst < 0)
                {
                    float tide = _Radius * _Windup - far; // metres behind the tide's front
                    half full = saturate(tide / pixel);
                    half front = full * saturate(1 - tide / 0.35);
                    colour = half4(_BaseColor.rgb, lerp(0.16, 0.34, full) + 0.4 * front);
                    colour = lerp(colour, half4(_BaseColor.rgb, 1), ring);
                }
                else
                {
                    half left = 1 - _Burst;
                    half wave = saturate(1 - abs(far - _Radius * sqrt(_Burst)) / max(0.18, _Radius * 0.12));
                    half3 hot = lerp(_Inside.rgb, half3(1, 1, 1), 0.55 * left * left);
                    colour = half4(lerp(hot, half3(1, 1, 1), 0.35 * wave), saturate(0.7 * left * left + 0.55 * wave * left));
                    colour = lerp(colour, half4(_BaseColor.rgb, left), ring);
                }
                colour.a *= inside;
                colour.rgb = Greyed(colour.rgb);
                return colour;
            }
            ENDHLSL
        }
    }
}
