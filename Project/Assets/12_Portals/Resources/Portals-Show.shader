// The finished picture, over the whole screen
Shader "Hidden/Gameplay/Portals-Show"
{
    Properties { _Screen ("Finished picture", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            HLSLPROGRAM
            #pragma vertex Whole
            #pragma fragment Picture
            #include "UnityCG.cginc"
            sampler2D _Screen;
            struct S { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            S Whole (float4 vertex : POSITION) { S o; o.pos = float4(vertex.xy * 2 - 1, 0.5, 1); o.uv = vertex.xy; if (_ProjectionParams.x < 0) o.pos.y = -o.pos.y; return o; }
            float4 Picture (S i) : SV_Target { float4 c = tex2D(_Screen, i.uv); float2 q = i.uv - 0.5; return float4(c.rgb * (1 - 0.35 * dot(q, q)), 1); }
            ENDHLSL
        }
    }
}
