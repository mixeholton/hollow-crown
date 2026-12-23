// A shape on the ground where an ability is aimed (AimView): a box with corners as round as told, up to a circle, faintly
// filled, with an outline as wide in metres and as sharp at any size. Unlit: it is a sign, not a thing in the world.
Shader "HollowCrown/Aim"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Half("Half its size, metres (x, y)", Vector) = (1, 1, 0, 0)
        _Round("Corner radius, metres", Float) = 1
        _Edge("Outline, metres", Float) = 0.08
        _Fill("Fill", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }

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
                float4 _Half;
                float _Round;
                float _Edge;
                half _Fill;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 metres : TEXCOORD0;
            };

            // The mesh is a square from -1 to 1 on the ground, scaled to the shape's half size.
            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.metres = position.xz * _Half.xy;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 past = abs(i.metres) - (_Half.xy - _Round);
                float outside = length(max(past, 0)) + min(max(past.x, past.y), 0) - _Round;
                float pixel = max(fwidth(outside), 1e-4);
                half inside = saturate(-outside / pixel);
                half middle = saturate((-outside - max(_Edge, pixel * 1.5)) / pixel); // an outline never thinner than it can be seen
                return half4(Greyed(_BaseColor.rgb), _BaseColor.a * (inside - middle * (1 - _Fill)));
            }
            ENDHLSL
        }
    }
}
