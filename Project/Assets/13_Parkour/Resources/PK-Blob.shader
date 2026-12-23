// Miguel Rodríguez Gallego
// A soft round shadow lying on whatever a foot or a hand is near: uv runs from -1 to 1, vertex alpha is how dark.
Shader "Hidden/Gameplay/PK-Blob"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            V vert(float4 p : POSITION, float2 uv : TEXCOORD0, half4 c : COLOR) { V o; o.pos = TransformObjectToHClip(p.xyz); o.uv = uv; o.c = c; return o; }
            half4 frag(V i) : SV_Target { half k = saturate(1 - dot(i.uv, i.uv)); return half4(0.02, 0.015, 0.02, k * k * i.c.a); }
            ENDHLSL
        }
    }
}
