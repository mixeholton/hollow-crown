// The palace grounds (docs/THEME.md): painted by vertices, lit by a cold sky and by the household's candles, which are
// worked out beforehand and only flicker here. Everything that moves by itself moves in the vertex stage, so it costs the
// processor nothing: grass and banners in the wind, flames, falling petals, rising embers, ravens. Bodies (BodyShapes) are
// painted the same way: each renderer hands over how it walks, strikes, is hurt or hidden (BodyMotion.Pack), and what
// never says so stands still.
Shader "HollowCrown/Palace"
{
    Properties
    {
        // 0 things: the vertices' colours. 1 ground: earth and roads. 2 stone: laid in blocks.
        _Surface("Things, ground or stone", Float) = 0
        _Candle("Candlelight", Color) = (1, 0.71, 0.33, 1)
        _Wind("Wind", Range(0, 3)) = 1
        _Flash("Lighter, when hurt", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Greyed.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Candle;
            float _Surface;
            float _Wind;
            half _Flash;
        CBUFFER_END

        // What each vertex carries (PaintedMesh). Things: x glow, y phase, z how far it moves, w what kind of motion.
        // Ground: x metres to the road's edge, y which road, z and w nothing.
        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            half4 colour : COLOR; // a: how much candlelight falls on it
            float4 more : TEXCOORD0;
        };

        #define WIND 0
        #define FLAME 1
        #define MOTE 2
        #define BIRD 3
        #define STEP 4
        #define FLAP 5
        #define THROW 6

        float BodyPhase() { return (unity_RendererUserValue & 255) / 256.0; }
        float BodySwing() { return ((unity_RendererUserValue >> 8) & 255) / 255.0; }
        float BodyStrike() { return ((int)(unity_RendererUserValue << 8) >> 24) / 127.0; }
        half BodyFlash() { return ((unity_RendererUserValue >> 24) & 31) / 31.0h; }
        half BodyPale() { return (unity_RendererUserValue >> 29) & 1; }

        float3 OwnMotion(Attributes v, out float3 normal)
        {
            float3 p = v.position.xyz;
            normal = v.normal;
            if (_Surface > 0.5 || v.more.z == 0) return p;
            float phase = v.more.y * 6.2832, far = v.more.z, t = _Time.y;
            int kind = (int)(v.more.w + 0.5);
            if (kind == WIND)
            {
                float gust = 0.6 + 0.4 * sin(t * 0.43 + p.x * 0.05 + p.z * 0.03);
                float a = sin(t * 1.7 + phase + p.x * 0.31), b = sin(t * 3.1 + phase * 1.7 + p.z * 0.4);
                p.xz += far * _Wind * gust * (float2(0.8, 0.35) * a + float2(0.25, -0.3) * b);
            }
            else if (kind == FLAME)
            {
                p.x += far * (sin(t * 7.0 + phase) + 0.6 * sin(t * 12.7 + phase * 2.3));
                p.z += far * sin(t * 8.3 + phase * 1.3);
                p.y += far * (0.8 + 0.8 * sin(t * 10.1 + phase * 3.1));
            }
            else if (kind == MOTE)
            {
                // The normal holds the corner's place round the middle, so that it can turn and shrink away.
                float life = frac(t * 0.11 + v.more.y);
                float size = saturate(min(life, 1.0 - life) * 8.0);
                float turn = t * 2.3 + phase * 7.0;
                float3 corner = v.normal * size;
                corner = float3(corner.x, corner.y * cos(turn) - corner.z * sin(turn), corner.y * sin(turn) + corner.z * cos(turn));
                p.y -= far * life;
                p.x += _Wind * (life * 2.2 + 0.4 * sin(t * 1.1 + phase));
                p.z += _Wind * (life * 0.7 + 0.3 * sin(t * 1.4 + phase * 2.0));
                p += corner;
                normal = float3(0, 1, 0);
            }
            else if (kind == BIRD) // now and then it pecks
            {
                float now = frac(t * 0.09 + v.more.y);
                p.y -= far * saturate(sin(t * 11.0)) * step(now, 0.22);
            }
            else if (kind == STEP)
            {
                float round_ = (BodyPhase() + v.more.y) * 6.2832;
                p.z += far * BodySwing() * sin(round_);
                p.y += far * BodySwing() * 0.4 * saturate(cos(round_)); // lifted on the way forward
            }
            else if (kind == FLAP) p.y += far * (sin(t * 9.0 + phase) - 0.2);
            else // THROW
            {
                float strike = BodyStrike();
                p.z += far * (strike > 0 ? 1.7 : 0.25) * strike;
                p.y += far * 0.35 * saturate(strike);
            }
            return p;
        }

        float3 Moved(Attributes v, out float3 normal)
        {
            float3 p = OwnMotion(v, normal);
            if (_Surface > 0.5 || unity_RendererUserValue == 0) return p;
            p.z += 0.17 * BodyStrike() * p.y; // leans back, and into the blow
            p.y += 0.035 * BodySwing() * abs(cos(BodyPhase() * 6.2832)) * saturate(p.y * 3.0); // up and down, but not the feet
            return p;
        }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 colour : COLOR;
                float4 more : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 normal;
                o.world = TransformObjectToWorld(Moved(v, normal));
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                half3 paint = v.colour.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                paint = SRGBToLinear(paint);
                #endif
                o.colour = half4(paint, v.colour.a);
                o.more = v.more;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
            }

            half3 Earth(half3 grass, float2 p, float toEdge, float road)
            {
                // Each finer layer is turned against the last, so that no grid shows.
                float2 a = mul(float2x2(0.80, 0.60, -0.60, 0.80), p), b = mul(float2x2(0.31, 0.95, -0.95, 0.31), p);
                float broad = Noise(p * 0.22), mid = 0.65 * Noise(a * 0.9 + 17.0) + 0.35 * Noise(b * 2.1);
                float fine = 0.45 * Noise(b * 4.7) + 0.33 * Noise(a * 11.3) + 0.22 * Noise(p * 23.0);
                half3 bare = lerp(half3(0.31, 0.30, 0.29), lerp(half3(0.47, 0.45, 0.42), half3(0.45, 0.39, 0.32), saturate(road - 1.0)), saturate(road));
                half patch_ = smoothstep(0.52, 0.76, broad * 0.65 + mid * 0.35);
                half3 ground = lerp(grass, grass * 0.62 + half3(0.10, 0.09, 0.07), patch_);
                half trodden = smoothstep(0.35, -0.35, toEdge + (mid - 0.5) * 1.3 + (fine - 0.5) * 0.35);
                half worn = smoothstep(1.6, 0.0, toEdge) * (1.0 - trodden) * 0.35; // the road's edge is trodden too
                ground = lerp(ground, bare, saturate(trodden + worn));
                return ground * (0.88 + 0.24 * fine) * (0.93 + 0.14 * mid);
            }

            half3 Laid(half3 stone, float3 p, half3 n)
            {
                bool top = abs(n.y) > 0.6;
                float2 q = top ? p.xz : float2(abs(n.x) > abs(n.z) ? p.z : p.x, p.y);
                float2 size = top ? float2(1.1, 0.8) : float2(0.95, 0.42);
                float row = floor(q.y / size.y);
                float2 in_ = float2(q.x / size.x + 0.5 * fmod(abs(row), 2.0) + 0.23 * Hash(float2(row, 3.0)), q.y / size.y);
                float2 block = floor(in_), f = frac(in_);
                float2 edge = min(f, 1.0 - f) * size;
                float line_ = min(edge.x, edge.y);
                float pixel = max(fwidth(line_), 1e-4);
                half mortar = 1.0 - smoothstep(0.018, 0.03 + pixel, line_);
                half shade = 0.86 + 0.26 * Hash(block + 7.0);
                half chip = 0.94 + 0.12 * Noise(q * 5.0);
                half3 laid = stone * shade * chip;
                laid *= 1.0 + 0.10 * smoothstep(0.05, 0.0, (1.0 - f.y) * size.y - 0.03); // light along each block's upper edge
                laid = lerp(laid, stone * 0.5, mortar * 0.8);
                half moss = smoothstep(0.55, 0.8, Noise(p.xz * 0.7 + p.y) + (top ? 0.0 : 0.25 * saturate(1.0 - p.y)));
                return lerp(laid, laid * half3(0.62, 0.74, 0.50), moss * 0.7);
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                bool thing = _Surface < 0.5;
                bool floats = thing && i.more.z != 0 && (int)(i.more.w + 0.5) == MOTE; // thin: the light goes through it
                half3 n = normalize(i.normal) * (front || floats ? 1.0h : -1.0h);
                half3 paint = i.colour.rgb;
                half glow = 0;
                if (_Surface > 1.5) paint = Laid(paint, i.world, n);
                else if (_Surface > 0.5) paint = Earth(paint, i.world.xz, i.more.x, i.more.y);
                else glow = i.more.x;
                paint = lerp(paint, half3(1, 1, 1), 0.6h * BodyPale());
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half facing = saturate(dot(n, sun.direction) * 0.7h + 0.3h) * lerp(0.42h, 1.0h, sun.shadowAttenuation);
                float2 place = floor(i.world.xz / 7.0);
                half flicker = 0.92h + 0.05h * sin(_Time.y * 6.1 + place.x * 2.1 + place.y * 3.7) + 0.03h * sin(_Time.y * 13.7 + place.x * 5.3);
                half3 light = sun.color * facing + SampleSH(n) + _Candle.rgb * i.colour.a * flicker * 1.15h;
                half3 lit = lerp(paint * light, paint * (0.9h + 0.1h * flicker), saturate(glow)) + _Flash + 0.4h * BodyFlash();
                return half4(Greyed(Fogged(lit, i.world, glow)), 1);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 normal;
                float3 world = TransformObjectToWorld(Moved(v, normal));
                float4 p = TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(normal), _LightDirection));
                if (v.more.z != 0 && (int)(v.more.w + 0.5) == MOTE) return float4(0, 0, 0, 0); // what floats in the air throws none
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

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 normal;
                return TransformObjectToHClip(Moved(v, normal));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
