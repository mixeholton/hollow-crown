// Where somebody is about to go from or to come out (JourneysView): on the ground a ring in the side's colour, that fills
// round like a clock's face until the time has come (an open ring where one leaves, a broken one where one comes out), and
// over it a stand of candlelight that grows with it. As it is made the light shoots up and is gone.
Shader "HollowCrown/Journey"
{
    Properties
    {
        [MainColor] _BaseColor("Its side's colour", Color) = (1, 1, 1, 1)
        _Light("The light's colour", Color) = (1, 0.706, 0.33, 1)
        _Radius("Radius, metres", Float) = 1
        _Share("How much of the wait is over", Range(0, 1)) = 0
        _Burst("How far it has burst; below 0 before it", Range(-1, 1)) = -1
        _Coming("1 where one comes out", Range(0, 1)) = 0
        _Clock("Seconds since it began", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-107" }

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
                half4 _Light;
                float _Radius;
                half _Share;
                half _Burst;
                half _Coming;
                float _Clock;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0; // x: 0 the ground, 1 the light's wall
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 place : TEXCOORD0; // metres along the ground, and how high up the wall, 0 to 1
                half wall : TEXCOORD1;
            };

            // The mesh is a square from -1 to 1 on the ground and a round wall one high on it, scaled to the radius and the height.
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.position = TransformObjectToHClip(i.position.xyz);
                o.place = float3(i.position.xz * _Radius, i.position.y);
                o.wall = i.uv.x;
                return o;
            }

            // From the north and round by the east, 0 to 1.
            float Turn(float2 at) { return frac(atan2(at.x, at.y) / TWO_PI + 1); }

            half4 Ground(float2 at, float2 a_pixel)
            {
                float far = length(at), within = _Radius - far;
                float pixel = max(max(a_pixel.x, a_pixel.y), 1e-4), turn = Turn(at);
                half inside = saturate(within / pixel);
                float thick = max(0.16, pixel * 1.5);
                half ring = saturate((thick - within) / pixel);
                half dashes = lerp(1, step(0.35, frac(turn * 12)), _Coming);
                if (_Burst >= 0)
                {
                    half left = 1 - _Burst;
                    return half4(lerp(_Light.rgb, _BaseColor.rgb, ring), saturate(left * left * 0.8 + ring * left) * inside);
                }
                half over = step(turn, _Share);
                half fill = lerp(0.12, 0.46, over) * saturate((within - thick * 0.6) / pixel + 0.3);
                return half4(_BaseColor.rgb, saturate(max(fill, ring * dashes)) * inside);
            }

            half4 Wall(float2 at, float up)
            {
                // Streaks that go up where one leaves and down where one comes out.
                float turn = Turn(at), way = lerp(-1, 1, _Coming);
                half streak = 0.6 + 0.4 * sin(TWO_PI * (turn * 9 + 1.6 * up)) * sin(TWO_PI * (turn * 4 - up + way * _Clock * -0.9));
                half fade = (1 - up) * (1 - up);
                half strong = _Burst >= 0 ? 0.95 * (1 - _Burst) : lerp(0.22, 0.6, _Share);
                return half4(_Light.rgb, saturate(fade * streak * strong));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 a_pixel = fwidth(i.place.xy);
                half4 colour = i.wall > 0.5 ? Wall(i.place.xy, i.place.z) : Ground(i.place.xy, a_pixel);
                colour.rgb = Greyed(colour.rgb);
                return colour;
            }
            ENDHLSL
        }
    }
}
