// Miguel Rodríguez Gallego
// Worn stone: vertex colour (alpha is how open the place is), grain and stains from one tiling noise, moss on what looks up.
Shader "Hidden/Gameplay/PK-Stone"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "PK-Common.hlsl"

            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half3 n : TEXCOORD0; float3 at : TEXCOORD1; half4 c : COLOR; half2 wear : TEXCOORD2; half4 haze : TEXCOORD3; };

            V vert(A a) { V o; o.at = TransformObjectToWorld(a.p.xyz); o.pos = TransformWorldToHClip(o.at); o.n = TransformObjectToWorldNormal(a.n); o.c = a.c; o.wear = a.uv; o.haze = PkHazeAt(o.at); return o; }

            half4 frag(V i) : SV_Target
            {
                half3 n = normalize(i.n), w = abs(n);
                // The one face of the noise that looks most like this one
                float2 q = w.y > 0.7 ? i.at.xz : w.x > w.z ? i.at.zy : i.at.xy;
                half4 t = SAMPLE_TEXTURE2D(_PkNoise, sampler_PkNoise, q * 0.37);
                // Stains and rain streaks: stretched down the walls
                half4 big = SAMPLE_TEXTURE2D(_PkNoise, sampler_PkNoise, float2((i.at.x + i.at.z) * 0.07, i.at.y * 0.021 + (i.at.x - i.at.z) * 0.004));
                half3 color = i.c.rgb * (0.7 + 0.6 * t.r) * (0.8 + 0.4 * big.g);
                color *= lerp(1.0, 0.64, smoothstep(0.52, 0.75, big.b) * (1 - w.y));
                color = lerp(color, color * half3(1.25, 1.02, 0.72), smoothstep(0.55, 0.8, t.g) * 0.5);
                // Courses of blocks, half a block along from one to the next, each a shade of its own, with dark joints between
                float2 block = float2(q.x / 0.95 + floor(q.y / 0.45) * 0.47 + (t.g - 0.5) * 0.06, q.y / 0.45);
                float2 edge = (0.5 - abs(frac(block) - 0.5)) * float2(0.95, 0.45);
                half tone = frac(sin(dot(floor(block), float2(12.9898, 78.233))) * 43758.5453);
                color *= lerp(1.0, (0.78 + 0.44 * tone) * (0.45 + 0.55 * saturate((min(edge.x, edge.y) - 0.006 - t.r * 0.014) * 70.0)), saturate(i.wear.y));
                // Living rock (wear.y below zero): beds laid one on another, some pale, and dark cracks running down them
                if (i.wear.y < 0)
                {
                    half4 rock = SAMPLE_TEXTURE2D(_PkNoise, sampler_PkNoise, float2((i.at.x + i.at.z) * 0.23, i.at.y * 0.021));
                    float bed = i.at.y * 0.8 + (big.g - 0.5) * 1.1 + (t.g - 0.5) * 0.35;
                    half layer = frac(sin(floor(bed) * 91.7) * 43758.5453);
                    color *= (0.86 + 0.3 * layer) * (0.68 + 0.32 * saturate(frac(bed) * 9.0));
                    // (long upright splits, here and there)
                    color *= 1.0 - 0.5 * saturate(1.0 - abs(rock.b - 0.5 + (t.r - 0.5) * 0.06) * 30.0) * smoothstep(0.45, 0.65, big.r) * (1 - w.y);
                }
                // The sea keeps the foot of every rock wet and dark, with a pale crust of salt above
                float above = i.at.y - PK_SEA - (t.g - 0.5) * 1.6;
                color *= lerp(0.34, 1.0, saturate((above - 1.6) * 1.4));
                color += half3(0.10, 0.09, 0.075) * saturate(1.0 - abs(above - 2.5) * 2.2);
                half moss = smoothstep(0.50, 0.68, t.g * 0.6 + big.g * 0.55) * saturate(n.y * 2 - 0.9) * i.wear.x;
                color = lerp(color, half3(0.06, 0.11, 0.03) * (0.6 + 1.2 * t.r), moss);
                half3 bent = n + (t.r - 0.5) * half3(0.3, 0.5, -0.3);
                half sun = saturate(dot(bent, PkSun));
                if (sun > 0) sun *= PkShadow(i.at);
                half3 light = PkSunColor * sun * lerp(0.4, 1.0, i.c.a) + PkAmbient(n, i.c.a);
                return half4(lerp(color * light, i.haze.rgb, i.haze.a), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 p : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 at = TransformObjectToWorld(p.xyz), n = TransformObjectToWorldNormal(normal);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(at, n, _LightDirection)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
