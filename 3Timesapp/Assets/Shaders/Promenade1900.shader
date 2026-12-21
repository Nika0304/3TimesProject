// Trecătorii din Piața Operei (1900–1914): domni cu joben sau melon, doamne cu rochii lungi și umbrele, două
// trăsuri. Se plimbă încet pe trotuare, fără grabă și fără aglomerație.
//
// Mișcarea e toată în shader: fiecare siluetă e construită la mijlocul drumului ei, iar uv2 = drumul întreg (x, z,
// în coordonatele obiectului), uv3 = (cât din drum parcurge pe secundă, faza). La capete silueta se destramă în puncte
// și reapare la celălalt capăt. uv0 = (faza legănatului, înălțimea relativă), uv1 = (când apare, 0..1; piciorul:
// −1 / +1 se mișcă în contratimp, 0 = fix). Seara (_PastNight) rămân mai puțini oameni.
Shader "ThreeTimes/Promenade1900"
{
    Properties
    {
        _Reveal ("Cât au apărut (0..1)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent-45" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Promenade1900"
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
            CBUFFER_END
            float _PastNight;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float4 info : TEXCOORD2;   // apariția, cât din drum, mers (0/1), cheia pentru seară
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float rate = v.uv3.x;
                float key = v.uv3.y;
                float walking = rate > 0.0 ? 1.0 : 0.0;
                float f = walking > 0.5 ? frac(_Time.y * rate + key) : 0.5;
                float2 path = v.uv2;
                float len = length(path);
                float2 dir = len > 0.001 ? path / len : float2(0, 1);
                float h = v.uv0.y;

                float3 p = v.positionOS.xyz;
                p.xz += path * (f - 0.5);
                // Pașii: picioarele (și picioarele cailor) înainte-înapoi, corpul urcă puțin la fiecare pas.
                float stepPhase = _Time.y * 5.8 + key * 40.0;
                float leg = saturate(1.0 - h / 0.46);
                p.xz += dir * v.uv1.y * sin(stepPhase) * 0.17 * leg * walking;
                p.y += abs(sin(stepPhase)) * 0.022 * (1.0 - leg) * walking;
                // Cine stă pe loc se leagănă abia vizibil.
                float sway = (1.0 - walking) * h * h;
                p.x += sin(_Time.y * 0.9 + v.uv0.x * 6.28) * 0.02 * sway;

                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.info = float4(v.uv1.x, f, walking, frac(key * 7.13));
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 px = floor(i.positionCS.xy);
                float dither = frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715))));

                clip(saturate((_Reveal * 1.05 - i.info.x) / 0.05) - dither);
                // La capetele drumului: se destramă în puncte și reapar.
                float ends = lerp(1.0, smoothstep(0.0, 0.07, i.info.y) * smoothstep(1.0, 0.93, i.info.y), i.info.z);
                clip(ends - dither);
                // Seara: o parte din oameni au plecat acasă.
                clip(i.info.w - _PastNight * 0.55);

                float camDist = distance(_WorldSpaceCameraPos, i.positionWS);
                clip(smoothstep(1.6, 3.2, camDist) - dither);

                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
                Light sun = GetMainLight();
                half3 ambient = SampleSH(n);
                half ndl = saturate(dot(n, sun.direction));
                half3 color = i.color.rgb * (ambient * 0.95 + sun.color * ndl * 0.4);
                half rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0);
                color += SampleSH(float3(0, 1, 0)) * rim * 0.1;
                // Seara: mai întunecați, cu lumina caldă a felinarelor.
                color = lerp(color, color * half3(0.75, 0.6, 0.45) + i.color.rgb * half3(0.12, 0.08, 0.04), _PastNight);

                half3 air = SampleSH(float3(0, 1, 0)) * 1.1;
                color = lerp(color, air, saturate((camDist - 20.0) / 300.0) * 0.5);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
