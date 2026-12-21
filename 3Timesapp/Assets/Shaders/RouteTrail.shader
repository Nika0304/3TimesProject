// Drumul traseului prin cameră (RouteTrail): săgeți de lumină pe jos, stâlpul opririi și cercul de la ea.
// Totul e desenat din coordonate (fără texturi). uv2.x = distanța de-a lungul drumului (pentru unda care curge spre
// oprire), uv2.y = ce desenăm: 0 săgeată, 1 stâlp, 2 cerc. Culoarea traseului și transparența vin din vârfuri.
// Amestec „premultiplicat”: miezul alb se vede și pe asfaltul luminos, marginea colorată strălucește.
Shader "ThreeTimes/RouteTrail"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "RouteTrail"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };

            Varyings vert (Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.uv = input.uv;
                o.uv2 = input.uv2;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float kind = i.uv2.y;
                float t = _Time.y;
                float a = 0.0;
                float core = 0.0;

                if (kind < 0.5)
                {
                    // Săgeata: un „^” moale, cu vârful înainte.
                    float x = (i.uv.x - 0.5) * 2.0;
                    float y = i.uv.y;
                    float centerLine = 0.74 - 0.44 * abs(x);
                    float d = abs(y - centerLine) * 0.92;
                    float arm = 1.0 - smoothstep(0.78, 1.0, abs(x));
                    core = (1.0 - smoothstep(0.045, 0.085, d)) * arm;
                    float glow = exp(-d * d * 55.0) * arm;
                    float s = sin(i.uv2.x * 0.7 - t * 3.2) * 0.5 + 0.5;
                    float wave = 0.5 + 0.5 * s * s * s;
                    a = (core * 0.95 + glow * 0.55) * wave;
                }
                else if (kind < 1.5)
                {
                    // Stâlpul: o rază subțire care se stinge în sus și pâlpâie ușor.
                    float x = (i.uv.x - 0.5) * 2.0;
                    float y = i.uv.y;
                    float fade = pow(saturate(1.0 - y), 1.6) * smoothstep(0.0, 0.03, y);
                    float beam = exp(-x * x * 9.0);
                    core = exp(-x * x * 70.0) * fade;
                    float shimmer = 0.82 + 0.18 * sin(y * 16.0 - t * 2.4);
                    a = beam * 0.5 * shimmer * fade + core * 0.55;
                }
                else
                {
                    // Cercul de pe jos, la oprire, cu o undă care pleacă din mijloc.
                    float r = length(i.uv - 0.5) * 2.0;
                    float ring = exp(-pow((r - 0.72) / 0.06, 2.0));
                    float p = frac(t * 0.45);
                    float pulse = exp(-pow((r - p * 0.72) / 0.07, 2.0)) * (1.0 - p);
                    core = ring;
                    a = (ring * 0.85 + pulse * 0.6) * (1.0 - smoothstep(0.92, 1.0, r));
                }

                a = saturate(a * i.color.a);
                float3 c = lerp(i.color.rgb, float3(1.0, 1.0, 1.0), saturate(core) * 0.6);
                return half4(c * a, a);
            }
            ENDHLSL
        }
    }
}
