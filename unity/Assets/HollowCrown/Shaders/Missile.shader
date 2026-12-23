// A missile in the air (FieldView): its own colour in the middle of the head, its side's round the edge and down the tail,
// which fades out behind it. Unlit: a missile must be seen in the dark as well as in the light.
Shader "HollowCrown/Missile"
{
    Properties
    {
        [MainColor] _BaseColor("Its own colour", Color) = (1, 1, 1, 1)
        _Side("Its side's colour", Color) = (1, 1, 1, 1)
        _Tail("Tail, in radii", Float) = 6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Greyed.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Side;
                float _Tail;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float back : TEXCOORD2;
            };

            Varyings Vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position.xyz);
                o.position = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.view = GetWorldSpaceViewDir(world);
                o.back = -position.z / _Tail; // 0 at the head, 1 at the end of the tail
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half facing = saturate(dot(normalize(i.normal), normalize(i.view)));
                half back = saturate(i.back);
                half own = smoothstep(0.4, 0.65, facing) * saturate(1.3 - back * 2.5);
                return half4(Greyed(lerp(_Side.rgb, _BaseColor.rgb, own)), saturate(1.3 * (1 - back) * (1 - back)));
            }
            ENDHLSL
        }
    }
}
