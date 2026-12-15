// Flat-coloured surface lit by one directional light, with a 1 m grid drawn in world space so distances,
// heights and slopes can be read off the geometry. Used for the level blocks of the 3D demos.
Shader "Hidden/Gameplay/Lit"
{
    Properties
    {
        _Color ("Colour", Color) = (0.7, 0.72, 0.75, 1)
        _LightDirection ("Light direction", Vector) = (0.45, 0.8, -0.35, 0)
        _GridStrength ("Grid strength", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _LightDirection;
            half _GridStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            // Anti-aliased distance to the nearest grid line along one axis, in pixels
            float GridLine(float x)
            {
                float w = fwidth(x);
                float d = abs(frac(x - 0.5) - 0.5);
                return 1.0 - saturate(d / max(w, 1e-5) - 0.5);
            }

            half4 frag (Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 l = normalize(_LightDirection.xyz);
                float diffuse = saturate(dot(n, l));
                float fill = saturate(-n.y) * 0.1 + saturate(dot(n, -l)) * 0.08;

                // Grid on the two axes that lie in the surface
                float3 p = input.positionWS;
                float3 a = abs(n);
                float grid;
                if (a.y >= a.x && a.y >= a.z) grid = max(GridLine(p.x), GridLine(p.z));
                else if (a.x >= a.z) grid = max(GridLine(p.y), GridLine(p.z));
                else grid = max(GridLine(p.x), GridLine(p.y));

                half3 albedo = _Color.rgb * (1.0 - grid * _GridStrength);
                return half4(albedo * (0.3 + 0.7 * diffuse + fill), 1);
            }
            ENDHLSL
        }
    }
}
