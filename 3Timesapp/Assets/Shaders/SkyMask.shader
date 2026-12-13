// „Cerul pictat” din modul Trecut: acoperă părțile clădirilor de azi care ies peste clădirile vechi (de exemplu
// partea de sus, mai înaltă, a Operei de azi). Nu inventează o culoare: copiază cerul real din imaginea camerei,
// de deasupra, pe aceeași coloană a ecranului (cel mai luminos dintre câteva puncte de sus, adică cerul). Dacă
// imaginea camerei nu e disponibilă, folosește degradeul _TopColor / _HorizonColor.
// Se desenează înaintea clădirilor vechi (Transparent-60; ThreeTimes/PastLit e la Transparent-50), deci ele
// apar peste cer. Cu _Reveal < 1 apare din granulație (efectul din testul din 6 dec, ales de Nicoleta).
Shader "ThreeTimes/SkyMask"
{
    Properties
    {
        _TopColor ("Cer sus (de rezervă)", Color) = (0.86, 0.88, 0.90, 1)
        _HorizonColor ("Cer la orizont (de rezervă)", Color) = (0.94, 0.93, 0.90, 1)
        _Reveal ("Developare (0..1)", Range(0, 1)) = 1
        _UseCamera ("Copiază cerul din cameră", Float) = 1
        _ClipBelowY ("Nu picta sub înălțimea (lume, m)", Float) = 100000
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SkyMask"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                float _Reveal;
                float _UseCamera;
                float _ClipBelowY;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert (Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                return o;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half Luma(half3 c) { return dot(c, half3(0.299, 0.587, 0.114)); }

            half4 frag (Varyings i) : SV_Target
            {
                // Peste Operă, cerul se pictează doar sus (deasupra cornișei fațadei vechi), nu până la pavaj.
                clip(i.positionWS.y - _ClipBelowY);
                if (_Reveal < 0.999)
                {
                    float frame = floor(_Time.y * 18.0);
                    float v = Hash3(floor(i.positionWS * 1.2)) * 0.7 + Hash3(floor(i.positionWS * 9.0) + frame) * 0.3;
                    clip(_Reveal * 1.1 - v);
                }
                float2 uv = i.screenPos.xy / i.screenPos.w;
                half3 fallback = lerp(_HorizonColor.rgb, _TopColor.rgb, smoothstep(0.25, 1.0, uv.y)).rgb;
                if (_UseCamera < 0.5) return half4(fallback, 1);

                // Cerul real de deasupra, pe aceeași coloană: cel mai luminos dintre câteva puncte de sus.
                half3 best = SampleSceneColor(float2(uv.x, 0.97));
                half3 c = SampleSceneColor(float2(uv.x, 0.92)); if (Luma(c) > Luma(best)) best = c;
                c = SampleSceneColor(float2(uv.x, 0.86)); if (Luma(c) > Luma(best)) best = c;
                c = SampleSceneColor(float2(saturate(uv.x + 0.06), 0.95)); if (Luma(c) > Luma(best)) best = c;
                c = SampleSceneColor(float2(saturate(uv.x - 0.06), 0.95)); if (Luma(c) > Luma(best)) best = c;
                // Dacă imaginea camerei lipsește (neagră), rămâne degradeul.
                half3 sky = Luma(best) > 0.05 ? best : fallback;
                // Puțin mai deschis spre orizont, ca cerul adevărat.
                sky *= lerp(1.04, 1.0, smoothstep(0.3, 0.9, uv.y));
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
