// Miguel Rodríguez Gallego
// Cloth, leather and eyes of the courier: vertex colour (alpha is how open), the low sun with its shadows, a soft fill from
// whoever looks so that he never turns into a silhouette, a rim from the sea side, and a fade by dots when the camera is too near.
Shader "Hidden/Gameplay/PK-Hero"
{
    Properties
    {
        _Shine ("Shine", Range(0, 1)) = 0.1
        _Soft ("Light through the skin", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "PK-Common.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half _Shine;
            half _Soft;
            CBUFFER_END
            float _PkFade;

            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 at : TEXCOORD1; half4 c : COLOR; };

            V vert(A a) { V o; o.at = TransformObjectToWorld(a.p.xyz); o.pos = TransformWorldToHClip(o.at); o.n = TransformObjectToWorldNormal(a.n); o.c = a.c; return o; }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                clip(frac(52.9829 * frac(dot(i.pos.xy, float2(0.06711, 0.00584)))) - _PkFade);
                float3 n = normalize(i.n), v = normalize(_WorldSpaceCameraPos - i.at);
                if (!front) n = -n;
                float3 right = normalize(cross(float3(0, 1, 0), v));
                float3 fill = normalize(v * 0.75 + right * -0.6 + float3(0, 0.75, 0));
                half open = i.c.a, shadow = PkShadow(i.at), facing = dot(n, PkSun);
                half3 sun = saturate((facing + half3(0.3, 0.14, 0.1) * _Soft) / (1 + 0.3 * _Soft)) * PkSunColor * 0.75 * lerp(0.35, 1, shadow);
                half3 light = sun + saturate(dot(n, fill) * 0.7 + 0.3) * half3(0.5, 0.46, 0.44) + PkAmbient(n, 1) * 0.6;
                half3 color = i.c.rgb * light * lerp(0.45, 1, open);
                float3 h = normalize(PkSun + v);
                color += pow(saturate(dot(n, h)), exp2(3 + 6 * _Shine)) * _Shine * _Shine * 2.0 * open * shadow * saturate(facing * 4);
                color += pow(saturate(dot(n, normalize(fill + v))), exp2(3 + 6 * _Shine)) * _Shine * _Shine * open;
                half edge = pow(1 - saturate(dot(n, v)), 3);
                color += edge * saturate(facing + 0.6) * open * half3(0.55, 0.36, 0.24) * (0.4 + _Shine);
                half4 haze = PkHazeAt(i.at);
                return half4(lerp(color, haze.rgb, haze.a), 1);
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
