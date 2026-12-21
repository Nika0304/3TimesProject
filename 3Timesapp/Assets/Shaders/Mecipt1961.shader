// MECIPT-1 (1961), așezat pe podeaua unei săli: dulapuri vopsite, tuburi electronice care se încălzesc, becuri de
// semnalizare care clipesc (registrele de 31 de biți), pupitrul de comandă.
//
// uv1 = (felul luminii, sămânța): 0 = fără, 1 = filamentul unui tub (portocaliu, se aprinde încet), 2 = bec de
// semnalizare (clipește după ritmul lui), 3 = conturul de așezare (lumină slabă, rece). uv2.x = când apare piesa (0..1).
// _Reveal: montajul (piesele apar pe rând, cu o margine caldă); _Power: pornirea (tuburile se încing, becurile prind
// viață); _Ghost: conturul de așezare (doar felul 3 se vede).
Shader "ThreeTimes/Mecipt1961"
{
    Properties
    {
        _Reveal ("Montajul (0..1)", Range(0, 1)) = 1
        _Power ("Pornirea (0..1)", Range(0, 1)) = 1
        _Ghost ("Doar conturul de așezare", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent-45" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Mecipt1961"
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
                float _Power;
                float _Ghost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float3 info : TEXCOORD2;   // felul luminii, sămânța, apariția
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.info = float3(v.uv1.x, v.uv1.y, v.uv2.x);
                return o;
            }

            float Hash(float x) { return frac(sin(x * 91.3458) * 47453.5453); }

            half4 frag (Varyings i) : SV_Target
            {
                float2 px = floor(i.positionCS.xy);
                float dither = frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));
                float kind = round(i.info.x);
                float seed = i.info.y;

                // Conturul de așezare: doar el, cât timp alegi locul.
                if (_Ghost > 0.5)
                {
                    clip(kind > 2.5 ? 1 : -1);
                    half pulse = 0.55 + 0.45 * sin(_Time.y * 3.0);
                    return half4(half3(0.75, 0.9, 1.0) * pulse, 1);
                }
                clip(kind > 2.5 ? -1 : 1);

                // Montajul: fiecare piesă apare când _Reveal îi trece pragul.
                float local = (_Reveal * 1.1 - i.info.z) / 0.06;
                clip(saturate(local) - dither);
                half edge = 1.0 - saturate(local - 0.6);

                // Prea aproape de telefon: puncte fine în loc să intri în dulap.
                float camDist = distance(_WorldSpaceCameraPos, i.positionWS);
                clip(smoothstep(0.25, 0.6, camDist) - dither);

                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                Light sun = GetMainLight();
                half3 ambient = SampleSH(n);
                half ndl = saturate(dot(n, sun.direction));
                half3 color = i.color.rgb * (ambient * 1.0 + sun.color * ndl * 0.45);
                // Vopseaua emailată lucește puțin.
                float3 hv = normalize(sun.direction + viewDir);
                color += sun.color * pow(saturate(dot(n, hv)), 40.0) * 0.12;

                half3 glow = 0;
                if (kind > 0.5 && kind < 1.5)
                {
                    // Filamentul: se încinge în câteva secunde, cu o pâlpâire abia vizibilă.
                    half warm = saturate(_Power * 1.4 - Hash(seed) * 0.4);
                    half flicker = 0.9 + 0.1 * sin(_Time.y * (7.0 + Hash(seed + 3.0) * 5.0) + seed * 20.0);
                    glow = half3(1.0, 0.42, 0.1) * warm * flicker * 1.6;
                }
                else if (kind > 1.5)
                {
                    // Becurile registrelor: fiecare se aprinde și se stinge în ritmul lui (calculatorul lucrează).
                    float rate = 1.5 + Hash(seed) * 6.0;
                    float on = step(0.45, Hash(floor(_Time.y * rate + seed * 13.0) + seed));
                    glow = half3(1.0, 0.75, 0.45) * on * step(0.6, _Power) * 1.8;
                }
                color += glow;
                color = lerp(color, half3(1.0, 0.8, 0.5), edge * 0.5 * saturate(1.0 - _Reveal));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
