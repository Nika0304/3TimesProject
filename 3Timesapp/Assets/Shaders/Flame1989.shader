// Flăcările lumânărilor de pe treptele Catedralei: fiecare flacără e un pătrățel întors mereu spre cameră, cu o
// lumină caldă care pâlpâie. Poziția e centrul flăcării; uv0 = colțul (-1..1); uv1.x = mărimea, uv1.y = faza;
// uv2.x = momentul în care se aprinde (0..1), uv2.y = 1 pentru halou (lumina mare și slabă din jur).
Shader "ThreeTimes/Flame1989"
{
    Properties
    {
        _Reveal ("Cât s-au aprins lumânările (0..1)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Flame1989"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Reveal;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float strength : TEXCOORD1;
                float halo : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float t = _Time.y;
                float phase = v.uv1.y * 6.2831;
                float flicker = 0.85 + 0.1 * sin(t * 11.0 + phase) + 0.05 * sin(t * 23.0 + phase * 3.1);
                float lit = saturate((_Reveal * 1.05 - v.uv2.x) / 0.04);
                float size = v.uv1.x * flicker * lit;
                float3 centerVS = TransformWorldToView(TransformObjectToWorld(v.positionOS.xyz));
                float2 offset = v.uv0 * size;
                if (v.uv2.y < 0.5) offset.y = offset.y * 1.7 + size * 0.5;   // flacăra e alungită în sus
                centerVS.xy += offset;
                o.positionCS = TransformWViewToHClip(centerVS);
                o.corner = v.uv0;
                o.strength = flicker * lit;
                o.halo = v.uv2.y;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float d = length(i.corner);
                if (i.halo > 0.5)
                {
                    float g = saturate(1.0 - d);
                    return half4(half3(1.0, 0.62, 0.3) * g * g * 0.22 * i.strength, 0);
                }
                float core = saturate(1.0 - length(float2(i.corner.x * 1.6, i.corner.y)));
                core = core * core;
                half3 col = lerp(half3(1.0, 0.45, 0.12), half3(1.0, 0.92, 0.7), core);
                return half4(col * core * 1.6 * i.strength, 0);
            }
            ENDHLSL
        }
    }
}
