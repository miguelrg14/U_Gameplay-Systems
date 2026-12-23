// Miguel Rodríguez Gallego
// The courier's skin: light that wraps past the edge and turns warm there, a faint shine broken by pores, and a warm rim.
// Vertex colour is the skin itself (lips, flush and roots painted in) and alpha how open the place is.
Shader "Hidden/Gameplay/Parkour-Skin"
{
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "PK-Common.hlsl"
            float _PkFade;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; };

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }

            half4 frag (Varyings input) : SV_Target
            {
                clip(frac(52.9829 * frac(dot(input.positionCS.xy, float2(0.06711, 0.00584)))) - _PkFade);
                float3 n = normalize(input.normalWS), v = normalize(_WorldSpaceCameraPos - input.positionWS);
                float3 right = normalize(cross(float3(0, 1, 0), v));
                float3 l = normalize(v * 0.75 + right * -0.6 + float3(0, 0.75, 0)), h = normalize(l + v);
                half open = input.color.a;
                half facing = dot(n, l);
                half3 lit = saturate((facing + half3(0.46, 0.24, 0.17)) / half3(1.42, 1.28, 1.24));
                // A warm band where light turns into shadow
                half3 edge = half3(0.09, 0.022, 0.0) * saturate(1 - abs(facing - 0.05) * 2.6);
                half3 sky = lerp(half3(0.2, 0.14, 0.12), half3(0.3, 0.34, 0.42), n.y * 0.5 + 0.5) * open;
                // the fill from whoever looks, and the low sun on top of it
                half3 sun = saturate((dot(n, PkSun) + half3(0.36, 0.18, 0.13)) / 1.36) * PkSunColor * 0.5 * lerp(0.35, 1, PkShadow(input.positionWS));
                half3 color = input.color.rgb * (lit * lerp(0.6, 1, open) * half3(0.82, 0.76, 0.7) + sun * lerp(0.5, 1, open) + edge + sky * 0.7);
                // Pores: only in the shine, and gone before they can flicker
                float3 p = input.positionWS;
                float grain = frac(sin(dot(floor(p * 900), float3(12.9898, 78.233, 37.719))) * 43758.5453);
                half near = saturate(1.5 - length(fwidth(p)) * 1400);
                color += pow(saturate(dot(n, h)), 24) * 0.055 * open * saturate(facing * 3) * (1 + (grain - 0.5) * 0.8 * near);
                half rim = pow(1 - saturate(dot(n, v)), 3.5);
                color += rim * saturate(dot(n, right) * 0.7 + 0.35) * open * half3(0.22, 0.11, 0.07);
                half4 haze = PkHazeAt(input.positionWS);
                return half4(lerp(color, haze.rgb, haze.a), 1);
            }
            ENDHLSL
        }
    }
}
