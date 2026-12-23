// Miguel Rodríguez Gallego
// The sea far below: three trains of waves, the sky mirrored at a slant, the sun's road on the water and foam where it meets stone.
// uv.x of each point holds how near a shore it is, worked out once, so no pixel has to look for one.
Shader "Hidden/Gameplay/PK-Sea"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "PK-Common.hlsl"

            struct V { float4 pos : SV_POSITION; float3 at : TEXCOORD0; half shore : TEXCOORD1; half4 haze : TEXCOORD2; };
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o; o.at = TransformObjectToWorld(p.xyz);
                float t = _Time.y; o.at.y += sin(o.at.x * 0.23 + t * 1.1) * 0.22 + sin(o.at.z * 0.31 - t * 0.9 + o.at.x * 0.07) * 0.18;
                o.pos = TransformWorldToHClip(o.at); o.shore = uv.x; o.haze = PkHazeAt(o.at); return o;
            }

            float2 Slope(float2 p, float2 dir, float len, float high, float t)
            {
                float k = 6.2832 / len; return dir * (cos(dot(dir, p) * k + t * sqrt(9.8 * k)) * high * k);
            }

            half4 frag(V i) : SV_Target
            {
                float2 p = i.at.xz; float t = _Time.y;
                float2 g = Slope(p, float2(0.8, 0.6), 17.0, 0.20, t) + Slope(p, float2(-0.35, 0.94), 8.3, 0.11, t) + Slope(p, float2(0.95, -0.3), 4.1, 0.05, t);
                half4 r = SAMPLE_TEXTURE2D(_PkNoise, sampler_PkNoise, p * 0.11 + t * 0.012);
                g += (r.rg - 0.5) * 0.45;
                float3 to = _WorldSpaceCameraPos - i.at; float d = length(to); float3 v = to / d;
                float3 n = normalize(float3(-g.x, 1.0 + saturate(d / 500.0) * 3.0, -g.y));
                float3 m = reflect(-v, n); m.y = abs(m.y);
                half c = 1 - saturate(dot(n, v)), fres = 0.03 + 0.97 * c * c * c * c * c;
                half3 sky = lerp(PkAir(normalize(float3(m.x, 0.02, m.z))), half3(0.09, 0.17, 0.4), sqrt(saturate(m.y)));
                half3 color = lerp(half3(0.012, 0.075, 0.095), sky, fres);
                half s = saturate(dot(m, PkSun));
                color += PkSunColor * (pow(s, 180) * 3.2 + pow(s, 18) * 0.12);
                half foam = saturate(i.shore * 1.6 - 0.9 + (r.a + r.r) * 0.55) * saturate(i.shore * 3);
                color = lerp(color, half3(0.75, 0.66, 0.6), foam);
                return half4(lerp(color, i.haze.rgb, i.haze.a), 1);
            }
            ENDHLSL
        }
    }
}
