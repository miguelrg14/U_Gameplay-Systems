// Miguel Rodríguez Gallego
// Soft round glows that face the camera, added on top: the air round each lantern. Uv is the corner, times the size.
Shader "Hidden/Gameplay/Cam-Glow"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _CamCut;
            struct A { float4 p : POSITION; float4 c : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A a)
            {
                V o; float3 view = TransformWorldToView(TransformObjectToWorld(a.p.xyz));
                view.xy += a.uv.xy * a.uv.z; view.z += min(a.uv.z, 0.35);
                o.pos = TransformWViewToHClip(view); o.c = a.c; o.uv = a.uv.xy; return o;
            }
            half4 frag(V i) : SV_Target
            {
                if (_CamCut > 0) discard;
                float d = saturate(1 - length(i.uv));
                return half4(i.c.rgb * d * d, 1);
            }
            ENDHLSL
        }
    }
}
