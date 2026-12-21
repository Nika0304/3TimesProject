// Viitorul: rețeaua fină de lumină de pe sol, în jurul tău (FutureLook). Liniile sunt în coordonatele lumii (nu
// alunecă odată cu tine), la 1 m una de alta, se sting spre margine și sub picioare; o undă lentă trece prin ele.
// _Scan: raza cercului de lumină de la trecerea în Viitor (negativ = nu e). Amestec aditiv (doar lumină).
Shader "ThreeTimes/FutureGrid"
{
    Properties
    {
        _ColorA ("Aproape", Color) = (0.45, 0.86, 1, 1)
        _ColorB ("Departe", Color) = (0.66, 0.55, 1, 1)
        _Center ("Centrul (xyz) și raza (w)", Vector) = (0, 0, 0, 14)
        _Weight ("Cât se vede", Float) = 0
        _Scan ("Raza cercului trecerii", Float) = -10
        _Cell ("Pasul rețelei (m)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "FutureGrid"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ColorA;
                float4 _ColorB;
                float4 _Center;
                float _Weight;
                float _Scan;
                float _Cell;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };

            Varyings vert (Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 w = i.world.xz;
                float cell = max(0.25, _Cell);
                float2 g = abs(frac(w / cell - 0.5) - 0.5) * cell;   // distanța până la cea mai apropiată linie (m)
                float2 px = fwidth(w) * 1.2;
                float2 lines = 1.0 - smoothstep(float2(0.0, 0.0), max(px, float2(0.012, 0.012)), g);
                float lineA = max(lines.x, lines.y);
                // Punctele de intersecție, puțin mai luminoase.
                float dotA = lines.x * lines.y;

                float r = distance(w, _Center.xz);
                float radius = max(1.0, _Center.w);
                float edge = saturate(1.0 - r / radius);
                edge = edge * edge;
                float near = smoothstep(0.6, 2.2, r);                  // nu chiar sub picioare
                float wave = 0.65 + 0.35 * sin(r * 0.9 - _Time.y * 1.4);

                float scan = _Scan > 0.0 ? exp(-pow((r - _Scan) / 0.5, 2.0)) * saturate(1.0 - _Scan / radius + 0.2) : 0.0;

                float a = (lineA * 0.22 * wave + dotA * 0.35) * edge * near + scan * 0.75;
                a *= _Weight;
                float3 c = lerp(_ColorA.rgb, _ColorB.rgb, saturate(r / radius));
                return half4(c * a, 0);
            }
            ENDHLSL
        }
    }
}
