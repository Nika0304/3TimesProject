// Steagurile din decembrie 1989: tricolorul cu gaură în mijloc (oamenii tăiau stema comunistă). Culorile și gaura
// se fac direct în shader (fără textură). Steagul flutură: valul crește spre capătul liber (uv.x = 1).
// uv1.x: momentul în care apare (0..1), uv1.y: faza valului, uv2.x: cât flutură (steagurile atârnate, mai puțin).
Shader "ThreeTimes/Flag1989"
{
    Properties
    {
        _Reveal ("Cât s-a strâns mulțimea (0..1)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent-44" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Flag1989"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Reveal;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float appear : TEXCOORD3;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float phase = v.uv1.y * 6.2831;
                float amp = v.uv2.x;
                float t = _Time.y;
                float x = v.uv0.x;
                float wave = sin(t * 3.4 - x * 5.0 + phase) * 0.11 + sin(t * 5.3 - x * 9.0 + phase * 1.7) * 0.035;
                float slope = cos(t * 3.4 - x * 5.0 + phase) * -0.55;
                float3 n = normalize(v.normalOS);
                float3 p = v.positionOS.xyz + n * wave * x * amp;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = normalize(TransformObjectToWorldNormal(n) + TransformObjectToWorldDir(float3(slope * amp, 0, 0)) * 0.6);
                o.uv = v.uv0;
                o.appear = v.uv1.x;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 px = floor(i.positionCS.xy);
                float dither = frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));
                clip(saturate((_Reveal * 1.05 - i.appear) / 0.05) - dither);
                float camDist = distance(_WorldSpaceCameraPos, i.positionWS);
                clip(smoothstep(1.5, 3.0, camDist) - dither);

                // Gaura din mijloc (unde era stema), cu marginea ușor neregulată, tăiată cu foarfeca.
                float2 c = (i.uv - 0.5) * float2(1.5, 1.0);
                float ragged = sin(atan2(c.y, c.x) * 9.0) * 0.012;
                clip(length(c) - (0.2 + ragged));

                half3 blue = half3(0.0, 0.17, 0.5);
                half3 yellow = half3(0.99, 0.82, 0.09);
                half3 red = half3(0.81, 0.07, 0.15);
                half3 albedo = i.uv.x < 0.3333 ? blue : (i.uv.x < 0.6667 ? yellow : red);

                float3 n = normalize(i.normalWS);
                Light sun = GetMainLight();
                half ndl = abs(dot(n, sun.direction));
                half3 color = albedo * (SampleSH(n) * 0.9 + sun.color * ndl * 0.4);
                half3 air = SampleSH(float3(0, 1, 0)) * 1.1;
                color = lerp(color, air, saturate((camDist - 20.0) / 300.0) * 0.45);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
