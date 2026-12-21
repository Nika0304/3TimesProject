// Clădirile din Trecut (Opera din 1900, palatele, Catedrala).
//
// Aspectul: lumină de cer înnorat (mai mult lumină ambientală, soarele moale), umbre în adâncituri și sub fețele
// orientate în jos, vechimea zidurilor (pete, dâre verticale de la ploaie, murdărie spre bază) și ferestre care
// reflectă cerul, ca să nu pară o randare curată „lipită” peste cameră.
//
// Construcția (_Reveal de la 0 la 1): clădirea se ridică cărămidă cu cărămidă, pornind dintr-un colț
// (_RevealOrigin, în coordonatele obiectului) și extinzându-se în arc pe toată clădirea (_RevealSpan, în metri).
// Fiecare cărămidă apare întâi ca un contur auriu de mortar, apoi se umple, cu o strălucire care se stinge.
//
// Scrie 4 în stencil: „cerul pictat” (SkyMask) nu se desenează peste clădirile din Trecut.
Shader "ThreeTimes/PastLit"
{
    Properties
    {
        _BaseColor ("Culoare", Color) = (1, 1, 1, 1)
        _BaseMap ("Textură", 2D) = "white" {}
        _Smoothness ("Luciu", Range(0, 1)) = 0.1
        _Reflect ("Reflexia cerului (geamuri)", Range(0, 1)) = 0
        _Weather ("Vechime (pete, dâre)", Range(0, 1)) = 1
        _Reveal ("Construcție (0..1)", Range(0, 1)) = 1
        _RevealOrigin ("Colțul de unde începe (obiect, m)", Vector) = (0, 0, 0, 0)
        _RevealSpan ("Cât de departe ajunge (m)", Float) = 50
        _EdgeColor ("Mortarul proaspăt", Color) = (1, 0.82, 0.45, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Fețe", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "PastLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            // Se desenează DUPĂ „cerul pictat” (SkyMask, Transparent-60), deci peste el. Pe unele telefoane
            // stencilul nu funcționa și cerul acoperea fațada (petele albe din testul din 6 dec).
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
                half _Reflect;
                half _Weather;
                float _Reveal;
                float4 _RevealOrigin;
                float _RevealSpan;
                half4 _EdgeColor;
                float _Cull;
            CBUFFER_END

            // Seara (PastNight, 0 = zi … 1 = noapte): ferestre luminate, lumina caldă a felinarelor jos pe ziduri.
            float _PastNight;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
            };

            Varyings vert (Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                return o;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise3(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i + float3(0, 0, 0)), Hash3(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 nOS = normalize(i.normalOS);
                float3 pOS = i.positionOS;

                // Când telefonul ajunge foarte aproape de zid (mergi pe trotuar lângă palat), zidul se destramă
                // în puncte fine în loc să „intri” în clădire și să vezi pe dinăuntru.
                float camDist = distance(_WorldSpaceCameraPos, i.positionWS);
                if (camDist < 1.8)
                {
                    float2 px = floor(i.positionCS.xy);
                    float dither = frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));
                    clip(smoothstep(0.5, 1.8, camDist) - dither);
                }

                // Coordonatele „pe zid”: de-a lungul peretelui și pe verticală (pe fețele orizontale: x și z).
                float3 tangent = float3(nOS.z, 0, -nOS.x);
                bool wall = dot(tangent, tangent) > 0.09;
                float u = wall ? dot(pOS, normalize(tangent)) : pOS.x;
                float v = wall ? pOS.y : pOS.z;

                // ---------------- construcția, cărămidă cu cărămidă
                half glow = 0;
                half mortar = 0;
                if (_Reveal < 0.999)
                {
                    float row = floor(v / 0.3);
                    float cu = u / 0.6 + fmod(abs(row), 2.0) * 0.5;
                    float col = floor(cu);
                    float2 f = float2(frac(cu), frac(v / 0.3));
                    float3 id = float3(col, row, floor(dot(nOS, float3(3, 5, 7))));
                    float jitter = Hash3(id + 17.0);
                    // Când apare cărămida: după distanța de la colț, cu puțină neregularitate (nu un front perfect).
                    float d = distance(pOS, _RevealOrigin.xyz) / max(1.0, _RevealSpan);
                    // Frontul larg și neregulat din testul din 6 dec (varianta aleasă de Nicoleta, 9 dec).
                    float appear = d * 0.88 + jitter * 0.12;
                    float local = (_Reveal * 1.15 - appear) / 0.045;
                    clip(local);
                    float edgeM = min(min(f.x, 1.0 - f.x) * 0.6, min(f.y, 1.0 - f.y) * 0.3);
                    bool outline = edgeM < 0.035;
                    // Întâi doar conturul de mortar, apoi se umple.
                    if (local < 0.45 && !outline) clip(-1);
                    if (local < 1.0)
                    {
                        mortar = outline ? 1.0 - saturate(local) * 0.6 : 0;
                        glow = 1.0 - saturate(local);
                    }
                }

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;

                // ---------------- vechimea zidurilor
                if (_Weather > 0.01)
                {
                    float dirt = Noise3(i.positionWS * 0.35) * 0.16 + Noise3(i.positionWS * 2.3) * 0.06;
                    float streak = Noise3(float3(u * 3.5, pOS.y * 0.18, 0.0)) ;
                    streak = smoothstep(0.55, 0.95, streak) * 0.14;
                    float grime = (1.0 - saturate(pOS.y / 5.0)) * 0.14;
                    albedo *= 1.0 - (dirt + streak + grime) * _Weather;
                    // Piatra nu e uniformă: fiecare bloc are altă nuanță (doar pe ziduri, foarte discret).
                    float block = Hash3(floor(float3(u / 0.9, v / 0.45, dot(nOS, float3(3, 5, 7)))));
                    albedo *= 1.0 + (block - 0.5) * 0.07 * _Weather;
                }
                // Umbra de contact de la baza zidului, unde clădirea atinge pavajul.
                albedo *= lerp(0.8, 1.0, saturate(pOS.y / 1.1));

                // ---------------- lumina: cer înnorat, umbre în adâncituri
                float3 n = normalize(i.normalWS);
                Light sun = GetMainLight();
                half ndl = saturate(dot(n, sun.direction));
                half3 ambient = SampleSH(n);
                half ao = lerp(0.58, 1.0, saturate(n.y * 0.5 + 0.5));
                // Lumina vine de undeva: fețele spre soare puțin mai calde și mai luminoase, cele din spate mai reci.
                half3 warm = half3(1.06, 1.0, 0.9);
                half3 color = albedo * (ambient * 1.05 + sun.color * warm * ndl * 0.6) * ao;

                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                if (_Smoothness > 0.01)
                {
                    float3 hv = normalize(sun.direction + view);
                    half spec = pow(saturate(dot(n, hv)), lerp(8.0, 96.0, _Smoothness)) * _Smoothness;
                    color += sun.color * spec * 0.5;
                }
                if (_Reflect > 0.01)
                {
                    // Geamurile reflectă cerul (mai mult privite din unghi).
                    half fresnel = 0.25 + 0.75 * pow(1.0 - saturate(dot(n, view)), 3.0);
                    half3 sky = SampleSH(reflect(-view, n)) * 1.2;
                    color = lerp(color, sky, _Reflect * fresnel);
                }

                // ---------------- seara: zidurile mai întunecate, lumina caldă a felinarelor jos, ferestre aprinse
                if (_PastNight > 0.01)
                {
                    half3 lampWarm = half3(1.0, 0.72, 0.42);
                    color *= lerp(1.0, 0.55, _PastNight);
                    // Felinarele de pe trotuar luminează doar partea de jos a zidurilor.
                    half pool = (1.0 - saturate(pOS.y / 7.0)) * (wall ? 1.0 : 0.3);
                    color += albedo * lampWarm * pool * 0.3 * _PastNight;
                    if (_Reflect > 0.01)
                    {
                        // Doar o parte din ferestre sunt aprinse (lumină de lămpi, caldă), schimbându-se lin de la o
                        // fereastră la alta: nu un zid întreg aprins.
                        float lit = smoothstep(0.5, 0.68, Noise3(i.positionWS * 0.22 + 3.7));
                        half flicker = 0.92 + 0.08 * sin(_Time.y * 1.7 + Hash3(floor(i.positionWS * 0.5)) * 6.28);
                        color = lerp(color, lampWarm * 1.1 * flicker, lit * 0.85 * _PastNight);
                    }
                }

                // Perspectiva aeriană: clădirile departe se pierd puțin în aerul pieței, ca cele reale din imaginea
                // camerei (fără asta, o clădire de la 150 m e la fel de clară ca una de la 20 m și pare lipită).
                half3 air = SampleSH(float3(0, 1, 0)) * 1.15;
                color = lerp(color, air, saturate((camDist - 25.0) / 350.0) * 0.4);

                color = lerp(color, _EdgeColor.rgb * 1.5, max(mortar, glow * 0.55));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
