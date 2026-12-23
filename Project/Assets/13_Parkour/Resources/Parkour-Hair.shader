// Miguel Rodríguez Gallego
// Locks of hair as ribbons: drawn as a few strands each, split towards the tip, with a soft shine that runs across them.
// uv: across, along, a number of the lock. The tangent is the way the lock runs, the normal that of the head under it.
Shader "Hidden/Gameplay/Parkour-Hair"
{
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "PK-Common.hlsl"
            float _PkFade;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; half4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 along : TEXCOORD2; float3 uv : TEXCOORD3; half4 color : COLOR; };

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.along = TransformObjectToWorldDir(input.tangentOS.xyz);
                output.uv = input.uv.xyz;
                output.color = input.color;
                return output;
            }

            half4 frag (Varyings input) : SV_Target
            {
                clip(frac(52.9829 * frac(dot(input.positionCS.xy, float2(0.06711, 0.00584)))) - _PkFade);
                // Four or five hairs side by side, each with its own end
                float column = floor(input.uv.x * 5 + input.uv.z * 3);
                float one = frac(sin(column * 91.7 + input.uv.z * 437.3) * 43758.5453);
                clip(1.04 - input.uv.y - one * 0.45);
                float3 n = normalize(input.normalWS), v = normalize(_WorldSpaceCameraPos - input.positionWS), t = normalize(input.along);
                float3 right = normalize(cross(float3(0, 1, 0), v));
                float3 l = normalize(v * 0.75 + right * -0.6 + float3(0, 0.75, 0)), h = normalize(l + v);
                half open = input.color.a;
                half lit = saturate(dot(n, l) * 0.7 + 0.35);
                half3 sky = lerp(half3(0.13, 0.11, 0.12), half3(0.3, 0.36, 0.48), n.y * 0.5 + 0.5);
                half shadow = lerp(0.35, 1, PkShadow(input.positionWS));
                half3 color = input.color.rgb * (0.7 + 0.6 * one) * (lit * half3(0.8, 0.75, 0.7) + PkSunColor * saturate(dot(n, PkSun)) * 0.55 * shadow + sky * 0.8) * open;
                float th = dot(normalize(t + n * (one - 0.5) * 0.35), h);
                float gloss = pow(saturate(sqrt(1 - th * th)), 70);
                color += gloss * saturate(dot(n, l) + 0.2) * open * (0.035 + input.color.rgb * 0.7);
                half4 haze = PkHazeAt(input.positionWS);
                return half4(lerp(color, haze.rgb, haze.a), 1);
            }
            ENDHLSL
        }
    }
}
