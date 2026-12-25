// Every model's own look (docs/THEME.md §3): flat painted colours from the vertices, a warm wrapped light so that the
// side away from the sun still reads, the same candlelight as falls on a body painted in code (BodyShapes.Candlelight), a
// cold rim, and a glow that no light changes.
Shader "HollowCrown/Painted"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        [HDR] _Glow("Glow", Color) = (0, 0, 0, 1)
        _Painted("Vertex colours", Range(0, 1)) = 1
        _Rim("Rim", Color) = (0.79, 0.82, 0.95, 0.35)
        _Candle("Candlelight, and how much", Color) = (1, 0.71, 0.33, 0.3)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Greyed.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _Glow;
            half4 _Rim;
            half4 _Candle;
            half _Painted;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                half4 colour : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 colour : COLOR;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                half3 paint = v.colour.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                paint = SRGBToLinear(paint);
                #endif
                o.colour = lerp(half3(1, 1, 1), paint, _Painted) * _BaseColor.rgb;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half facing = saturate(dot(n, sun.direction) * 0.6h + 0.4h) * lerp(0.55h, 1.0h, sun.shadowAttenuation);
                half3 light = sun.color * facing + SampleSH(n) + _Candle.rgb * _Candle.a * 1.06h; // as Palace.shader, without its flicker
                half rim = pow(1.0h - saturate(dot(n, view)), 3.0h) * _Rim.a;
                return half4(Greyed(Fogged(i.colour * light + rim * _Rim.rgb * 0.5h + _Glow.rgb, i.world, max(_Glow.r, max(_Glow.g, _Glow.b)))), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = TransformObjectToWorld(v.position.xyz);
                float4 p = TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(v.normal), _LightDirection));
                return ApplyShadowClamping(p);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformObjectToHClip(v.position.xyz);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
