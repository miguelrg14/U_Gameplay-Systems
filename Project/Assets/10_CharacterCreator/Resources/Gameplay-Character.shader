// Skin, cloth, hair and steel with one light: vertex colour, soft terminator, sky and ground light, a highlight and a rim.
// The alpha of each vertex holds how open it is to the sky, measured on the distance field the mesh was made from.
Shader "Hidden/Gameplay/Character"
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
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half _Shine;
            half _Soft;
            CBUFFER_END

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

            half4 frag (Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(input.normalWS), v = normalize(_WorldSpaceCameraPos - input.positionWS);
                if (!front) n = -n;
                // The key light stays over the shoulder of whoever looks
                float3 right = normalize(cross(float3(0, 1, 0), v));
                float3 l = normalize(v * 0.75 + right * -0.6 + float3(0, 0.75, 0)), h = normalize(l + v);
                half open = input.color.a;
                half facing = dot(n, l);
                // Light goes a little past the edge in skin, and red goes furthest
                half3 lit = saturate((facing + half3(0.42, 0.2, 0.14) * _Soft + 0.08) / (1.08 + 0.3 * _Soft));
                half3 sky = lerp(half3(0.13, 0.11, 0.12), half3(0.3, 0.36, 0.48), n.y * 0.5 + 0.5) * open * open;
                half3 color = input.color.rgb * (lit * lerp(0.45, 1, open) * half3(1.12, 1.04, 0.94) + sky);
                half power = exp2(3 + 6 * _Shine);
                color += pow(saturate(dot(n, h)), power) * _Shine * _Shine * 1.6 * open * lerp(half3(1, 1, 1), input.color.rgb, 0.3) * saturate(facing * 4);
                half edge = pow(1 - saturate(dot(n, v)), 3.5);
                color += edge * saturate(dot(n, -right * -1) * 0.7 + 0.35) * open * half3(0.3, 0.42, 0.62) * (0.45 + 0.6 * _Shine);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
