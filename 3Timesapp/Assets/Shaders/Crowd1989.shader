// Mulțimea din 20 decembrie 1989 (și lumânările de pe treptele Catedralei): siluete întunecate, fără fețe, care se
// mișcă ușor. Fiecare siluetă are o fază (uv0.x) pentru legănat, înălțimea relativă a punctului (uv0.y: 0 la
// picioare, 1 la cap) și momentul în care „sosește” (uv1.x, 0..1): mulțimea se strânge treptat (_Reveal).
// Lângă telefon siluetele se destramă în puncte (nu intri „prin” oameni), iar departe se pierd în aerul pieței.
Shader "ThreeTimes/Crowd1989"
{
    Properties
    {
        _Reveal ("Cât s-a strâns mulțimea (0..1)", Range(0, 1)) = 1
        _Sway ("Cât se leagănă", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent-45" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Crowd1989"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Reveal;
                float _Sway;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float appear : TEXCOORD2;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float phase = v.uv0.x * 6.2831;
                float h = v.uv0.y * v.uv0.y;
                float t = _Time.y;
                float3 p = v.positionOS.xyz;
                p.x += (sin(t * 1.1 + phase) * 0.035 + sin(t * 2.3 + phase * 2.7) * 0.012) * h * _Sway;
                p.z += cos(t * 0.9 + phase * 1.7) * 0.02 * h * _Sway;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.appear = v.uv1.x;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            half4 frag (Varyings i) : SV_Target
            {
                float2 px = floor(i.positionCS.xy);
                float dither = frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));

                // Sosirea: fiecare siluetă apare când _Reveal îi trece pragul (cu o margine fină, în puncte).
                clip(saturate((_Reveal * 1.05 - i.appear) / 0.05) - dither);

                // Lângă telefon: puncte fine în loc de un om „lipit” de cameră.
                float camDist = distance(_WorldSpaceCameraPos, i.positionWS);
                clip(smoothstep(1.8, 3.4, camDist) - dither);

                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                Light sun = GetMainLight();
                half3 ambient = SampleSH(n);
                half ndl = saturate(dot(n, sun.direction));
                half3 color = i.color.rgb * (ambient * 0.95 + sun.color * ndl * 0.35);
                // Un contur ușor de lumină pe margini (siluetele se desprind de fundal).
                half rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0);
                color += SampleSH(float3(0, 1, 0)) * rim * 0.12;

                half3 air = SampleSH(float3(0, 1, 0)) * 1.1;
                color = lerp(color, air, saturate((camDist - 20.0) / 300.0) * 0.5);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
