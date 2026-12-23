// Miguel Rodríguez Gallego
// Everything thin that lives: grass, ivy, bushes, banners, birds, falling leaves. Solid shapes, no cut-out, so nothing is drawn twice.
// uv.x is how far the wind may move a point, uv.y a number of its own. It casts no shadow.
Shader "Hidden/Gameplay/PK-Leaf"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "PK-Common.hlsl"

            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half3 light : TEXCOORD0; float3 at : TEXCOORD1; half3 sun : TEXCOORD2; half4 c : COLOR; half4 haze : TEXCOORD3; };

            V vert(A a)
            {
                V o; float3 p = TransformObjectToWorld(a.p.xyz);
                float t = _Time.y, gust = 0.6 + 0.4 * sin(t * 0.7 + p.x * 0.11 + p.z * 0.07);
                p += float3(sin(t * 2.3 + p.x * 1.3 + p.y * 0.9 + a.uv.y * 6), 0.35 * sin(t * 3.1 + p.z * 2.1 + a.uv.y * 9), sin(t * 1.9 + p.z * 1.1 + p.y * 1.7)) * a.uv.x * 0.09 * gust;
                o.at = p; o.pos = TransformWorldToHClip(p);
                // lit at the points, both faces alike: the sun shows through a leaf
                float3 n = TransformObjectToWorldNormal(a.n), v = normalize(_WorldSpaceCameraPos - p);
                if (dot(n, v) < 0) n = -n;
                o.sun = PkSunColor * (saturate(dot(n, PkSun)) * 0.85 + saturate(-dot(v, PkSun)) * 0.45);
                o.light = PkAmbient(n, a.c.a) * 1.15; o.c = a.c; o.haze = PkHazeAt(p); return o;
            }

            half4 frag(V i) : SV_Target
            {
                return half4(lerp(i.c.rgb * (i.light + i.sun * PkShadow(i.at)), i.haze.rgb, i.haze.a), 1);
            }
            ENDHLSL
        }
    }
}
