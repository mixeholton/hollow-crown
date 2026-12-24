// What flies about (MoteView): squares turned to the camera, each painted by its shape. Sparks are light and add to the
// picture; chips, flakes and smoke cover it, and go dark where the player's team does not see. One pass, one draw:
// the colour is multiplied by its cover already, so that light has none.
Shader "HollowCrown/Mote"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+1" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Greyed.hlsl"

            struct Attributes
            {
                float3 centre : POSITION;
                half4 colour : COLOR;
                float4 square : TEXCOORD0; // which corner, half its size, how far it has turned
                float4 flight : TEXCOORD1; // metres a second, its shape: 0 spark, 1 shard, 2 smoke, 3 flake
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 colour : COLOR;
                float4 square : TEXCOORD0; // which corner, how far it has turned, its shape
                float3 world : TEXCOORD1;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20, up = UNITY_MATRIX_I_V._m01_m11_m21;
                float2 corner = i.square.xy;
                float size = i.square.z, turn = i.square.w, shape = i.flight.w;
                float2 along = float2(1, 0);
                float stretch = 1;
                if (shape < 0.5) // drawn out along its flight, as an eye would see it
                {
                    float2 way = float2(dot(i.flight.xyz, right), dot(i.flight.xyz, up));
                    float speed = length(way);
                    if (speed > 0.05) along = way / speed;
                    stretch = 1 + min(4, 0.022 * speed / max(size, 0.01));
                }
                else along = float2(cos(turn), sin(turn));
                if (shape > 2.5) stretch = 0.25 + 0.75 * abs(cos(turn * 0.7)); // it turns over
                float2 across = float2(-along.y, along.x);
                float2 at = (along * corner.x * stretch + across * corner.y) * size;
                // Large soft ones stand a little nearer to the eye, or the ground would cut through them.
                float nearer = shape < 0.5 || abs(shape - 2) < 0.5 ? size : 0;
                o.world = i.centre;
                float3 world = i.centre + right * at.x + up * at.y + normalize(GetCameraPositionWS() - i.centre) * nearer;
                o.position = TransformWorldToHClip(world);
                o.colour = i.colour;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.colour.rgb = SRGBToLinear(o.colour.rgb);
                #endif
                o.square = float4(corner, turn, shape);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 at = i.square.xy;
                float turn = i.square.z, shape = i.square.w;
                half there = i.colour.a;
                half3 colour = i.colour.rgb;
                if (shape < 0.5)
                {
                    half glow = saturate(1 - length(at));
                    half core = smoothstep(0.55, 1, glow);
                    return half4(Greyed((colour * glow * glow * 1.6 + core * lerp(colour, half3(1, 1, 1), 0.6)) * there), 0);
                }
                half cover;
                if (shape < 1.5) // a chip, broken along straight edges, lit as it tumbles
                {
                    cover = step(abs(at.x) + 0.7 * abs(at.y), 0.85);
                    colour *= 0.62 + 0.38 * sin(2 * turn + 1.5 * at.x);
                }
                else if (shape < 2.5)
                {
                    half lumps = 0.8 + 0.2 * sin(at.x * 5 + turn * 3) * sin(at.y * 4 - turn * 2);
                    cover = smoothstep(1, 0.15, length(at)) * lumps;
                }
                else
                {
                    cover = step(length(float2(at.x, at.y * 1.5)), 1);
                    colour *= 0.8 + 0.2 * at.x;
                }
                cover *= there;
                return half4(Greyed(Fogged(colour, i.world, 0)) * cover, cover);
            }
            ENDHLSL
        }
    }
}
