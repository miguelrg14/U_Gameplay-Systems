// Miguel Rodríguez Gallego
// The night market. Still things carry their light in their vertex colour, worked out at the start; moving ones (_Dynamic) take
// the nearest lamps here. _Fade takes dots out of what stands in the way, and _CamCut takes the roofs off for the map.
Shader "Hidden/Gameplay/Cam-Lit"
{
    Properties
    {
        _Dynamic ("Lit while moving", Float) = 0
        _Shine ("Shine", Range(0, 1)) = 0.15
        _Fade ("Fade", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Dynamic;
            float _Shine;
            float _Fade;
            CBUFFER_END
            float4 _CamLampAt[6];
            float4 _CamLampColour[6];
            float _CamCut;

            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 at : TEXCOORD1; float4 c : COLOR; };

            V vert(A a) { V o; o.at = TransformObjectToWorld(a.p.xyz); o.pos = TransformWorldToHClip(o.at); o.n = TransformObjectToWorldNormal(a.n); o.c = a.c; return o; }

            float3 Tone(float3 c) { return saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14)); }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                if (_CamCut > 0) clip(_CamCut - i.at.y);
                if (_Fade > 0) clip(frac(52.9829 * frac(dot(i.pos.xy, float2(0.06711, 0.00584)))) - _Fade);
                float3 colour = i.c.rgb;
                if (_Dynamic > 0.5)
                {
                    float3 n = normalize(i.n), v = normalize(_WorldSpaceCameraPos - i.at);
                    if (!front) n = -n;
                    float3 light = lerp(float3(0.10, 0.08, 0.10), float3(0.20, 0.25, 0.42), n.y * 0.5 + 0.5), shine = 0;
                    for (int k = 0; k < 6; k++)
                    {
                        float3 d = _CamLampAt[k].xyz - i.at; float far2 = dot(d, d); float3 l = d * rsqrt(far2 + 1e-4);
                        float3 reach = _CamLampColour[k].rgb / (1 + far2 * 0.35);
                        light += reach * saturate(dot(n, l) * 0.75 + 0.25);
                        shine += reach * pow(saturate(dot(n, normalize(l + v))), 30 + 90 * _Shine) * _Shine;
                    }
                    // a soft light from whoever looks, and a cool edge from the sky
                    light += saturate(dot(n, v)) * float3(0.22, 0.2, 0.22);
                    float edge = pow(1 - saturate(dot(n, v)), 3);
                    colour = colour * light + shine + edge * float3(0.16, 0.24, 0.46) * (0.4 + _Shine);
                    // alpha is what shines by itself
                    colour += i.c.rgb * i.c.a * 2.2;
                }
                return half4(Tone(colour), 1);
            }
            ENDHLSL
        }
    }
}
