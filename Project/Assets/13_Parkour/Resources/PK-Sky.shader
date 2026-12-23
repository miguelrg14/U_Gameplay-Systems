// Miguel Rodríguez Gallego
// The evening sky on a box that goes with whatever camera looks, drawn last so that only what shows is worked out.
Shader "Hidden/Gameplay/PK-Sky"
{
    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+450" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "PK-Common.hlsl"

            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(float4 p : POSITION)
            {
                V o; o.dir = p.xyz; o.pos = TransformWorldToHClip(_WorldSpaceCameraPos + p.xyz * 100.0);
            #if UNITY_REVERSED_Z
                o.pos.z = o.pos.w * 0.000001;
            #else
                o.pos.z = o.pos.w * 0.999999;
            #endif
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir); float up = saturate(d.y), s = saturate(dot(d, PkSun));
                half3 low = PkAir(normalize(float3(d.x, 0.02, d.z))), color = lerp(low, half3(0.075, 0.14, 0.36), sqrt(up));
                color = lerp(color, low, exp(-up * 9));
                float s2 = s * s, s8 = s2 * s2 * s2 * s2;
                color += half3(1.0, 0.55, 0.22) * s8 * 0.55 + half3(1.0, 0.75, 0.4) * pow(s, 300) * 1.6;
                color += half3(14, 9, 5) * smoothstep(0.99955, 0.99975, s);
                if (d.y > 0.0)
                {
                    float2 q = d.xz / (d.y + 0.14);
                    half a = SAMPLE_TEXTURE2D(_PkNoise, sampler_PkNoise, q * 0.11 + _Time.y * 0.0016).a * 0.75 + SAMPLE_TEXTURE2D(_PkNoise, sampler_PkNoise, q * 0.37 - _Time.y * 0.002).g * 0.25;
                    half cloud = smoothstep(0.50, 0.72, a) * smoothstep(0.015, 0.2, d.y);
                    half3 lit = lerp(half3(0.22, 0.20, 0.34), half3(1.35, 0.66, 0.36), saturate(0.9 - (a - 0.5) * 3 + s2 * 0.4));
                    color = lerp(color, lit, cloud * 0.93);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
