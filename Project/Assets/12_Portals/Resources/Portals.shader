// A world seen through doors inside doors. Every level of depth draws only where the stencil says that number of doors have been crossed.
Shader "Hidden/Gameplay/Portals"
{
    Properties { _Level ("How many doors deep", Float) = 0 }
    SubShader
    {
        HLSLINCLUDE
        #pragma target 3.0
        #include "UnityCG.cginc"
        float4 _Eye, _Cut, _Slice, _Tint, _Fog, _Door[8], _DoorOut[8], _DoorUp[8], _Dark[12], _Lamps[8], _Light; float _Doors, _Tag, _Time2, _Air; sampler2D _Baked;

        float Hash (float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float Noise (float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }
        void Cut (float3 w) { clip(dot(_Cut, float4(w, 1))); clip(dot(_Slice, float4(w, 1))); }
        float3 Finish (float3 c, float3 w) { float far = distance(w, _Eye.xyz) / _Eye.w; c = lerp(_Fog.rgb, c, exp(-far * _Air)); c *= 1.55; c = c * (1 + c * 0.1) / (1 + c * 0.4); return lerp(c, c * _Tint.rgb * 1.6, _Tint.a); }

        struct A { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float2 kind : TEXCOORD1; };
        struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 color : TEXCOORD2; float2 uv : TEXCOORD3; float kind : TEXCOORD4; };
        V Vert (A v) { V o; o.pos = UnityObjectToClipPos(v.vertex); o.world = mul(unity_ObjectToWorld, v.vertex).xyz; o.normal = UnityObjectToWorldNormal(v.normal); o.color = v.color; o.uv = v.uv; o.kind = v.kind.x; return o; }

        // ── What does not move, with its light worked out beforehand ──
        float4 House (V i) : SV_Target
        {
            Cut(i.world); [loop] for (int k = 0; k < 8; k++)
            {
                if (k >= _Doors) break; float3 p = i.world - _Door[k].xyz; float h = _Door[k].w; if (abs(dot(p, _DoorOut[k].xyz)) > 0.02 * h) continue;
                float y = dot(p, _DoorUp[k].xyz) / h, x = dot(p, cross(_DoorUp[k].xyz, _DoorOut[k].xyz)) / h, top = 0.22; if (y > -0.5 && (y > top ? x * x + (y - top) * (y - top) < 0.0784 : abs(x) < 0.28)) discard;
            }
            float3 n = normalize(i.normal), a = abs(n); float2 p = a.y > 0.5 ? i.world.xz : a.x > 0.5 ? i.world.zy : i.world.xy; float3 c = i.color.rgb; float shine = 0, kind = floor(i.kind + 0.5);
            float2 baked = tex2D(_Baked, i.uv).rg; float lit = baked.r * 2.2, open = baked.g;
            if (kind == 0) c *= 0.94 + 0.1 * Noise(p * 3) + 0.04 * Noise(p * 31);
            else if (kind == 1) { float2 q = p / float2(1.2, 0.15); q.x += floor(q.y) * 0.37; float2 id = floor(q), f = abs(frac(q) - 0.5); c *= (0.75 + 0.5 * Hash(id)) * (0.85 + 0.3 * Noise(float2(p.x * 3 + id.y * 7, p.y * 60))); c *= 1 - 0.5 * max(smoothstep(0.49, 0.5, f.x), smoothstep(0.44, 0.5, f.y)); shine = 0.5; }
            else if (kind == 2) { float2 q = p / 0.8, id = floor(q), f = abs(frac(q) - 0.5); c *= lerp(0.86, 1.06, fmod(abs(id.x + id.y), 2)) * (0.93 + 0.14 * Noise(p * 5 + id * 3)); c *= 1 - 0.35 * smoothstep(0.482, 0.496, max(f.x, f.y)); shine = 0.6; }
            else if (kind == 3) { float2 f = abs(frac(p / 0.6) - 0.5); c *= 1 - 0.16 * smoothstep(0.47, 0.495, max(f.x, f.y)); lit += 0.12; }
            else if (kind == 4) { float2 g = a.y > 0.5 ? p.yx : p; float r = Noise(float2(g.x * 22, g.y * 1.6)), s = Noise(float2(g.x * 90, g.y * 5)); c *= 0.72 + 0.4 * r + 0.18 * s; shine = 0.35; }
            else if (kind == 5) { float3 o = c * 2.6; return float4(Finish(o, i.world), 1); }
            else if (kind == 6) c *= 0.8 + 0.4 * Hash(floor(p * 60)) * (0.85 + 0.15 * step(0.5, frac(p.x * 2.5)));
            else if (kind == 7) { c *= 0.9 + 0.2 * Noise(p * 2) + 0.1 * Hash(floor(p * 40)); float2 f = abs(frac(p / 2) - 0.5); c *= 1 - 0.3 * smoothstep(0.492, 0.498, max(f.x, f.y)); shine = 0.45; }
            else { shine = 1.2; c *= 0.9 + 0.15 * Noise(p * 40); }
            // Somebody standing or a ball takes light away from what is near
            [loop] for (int b = 0; b < 12; b++) { float4 q = _Dark[b]; if (q.w <= 0) break; float3 d = q.xyz - i.world; float m = max(length(d), q.w); float t = saturate(dot(n, d / m)) * q.w * q.w / (m * m); open *= 1 - 0.85 * t; lit *= 1 - 0.6 * t; }
            float3 o = c * (_Light.rgb * lit + lerp(float3(0.17, 0.16, 0.18), _Light.rgb * 0.3, 0.6) * open);
            float3 v = normalize(_Eye.xyz - i.world), r = reflect(-v, n); float fres = 0.03 + 0.5 * pow(1 - saturate(dot(v, n)), 5); [loop] for (int l = 0; l < 8; l++) { if (_Lamps[l].w <= 0) break; float3 d = _Lamps[l].xyz - i.world; float t = d.y / (abs(r.y) < 1e-3 ? 1e-3 : r.y); float2 q = (i.world + r * t - _Lamps[l].xyz).xz; float s = sqrt(_Lamps[l].w) * 0.5; if (t > 0) o += _Light.rgb * shine * fres * 6 * smoothstep(s * 1.5, s * 0.7, length(q)) * open; }
            return float4(Finish(o, i.world), 1);
        }

        // ── What moves ──
        float4 Thing (V i) : SV_Target
        {
            Cut(i.world); float3 n = normalize(i.normal), v = normalize(_Eye.xyz - i.world); float3 c = _Slice.w == 12345 ? 0 : i.color.rgb; float glow = i.kind;
            float up = n.y * 0.5 + 0.5, key = 0; float3 spec = 0; [loop] for (int l = 0; l < 8; l++) { if (_Lamps[l].w <= 0) break; float3 d = _Lamps[l].xyz - i.world; float m = dot(d, d); d /= sqrt(m); key += _Lamps[l].w * saturate(dot(n, d) * 0.8 + 0.2) * saturate(d.y + 0.15) / (1.5 + m) * 1.3; spec += pow(saturate(dot(n, normalize(d + v))), 60) * 0.4 / (1 + m * 0.05); }
            float3 o = c * (_Light.rgb * (key + 0.3 * up + 0.12) + glow * 1.7) + spec * _Light.rgb * (1 - glow); o += _Light.rgb * 0.18 * pow(1 - saturate(dot(n, v)), 4) * (1 - glow); return float4(Finish(o, i.world), 1);
        }

        float4 Bare (float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
        float4 Nothing () : SV_Target { return 0; }
        float4 Mist () : SV_Target { return float4(_Fog.rgb / (1 + _Fog.rgb * 0.3), 1); }
        struct Deep { float4 color : SV_Target; float depth : SV_Depth; };
        Deep Clear () { Deep o; o.color = float4(_Fog.rgb / (1 + _Fog.rgb * 0.3), 1);
            #if UNITY_REVERSED_Z
            o.depth = 0;
            #else
            o.depth = 1;
            #endif
            return o; }
        ENDHLSL

        Pass { Name "House" Stencil { Ref [_Level] Comp Equal }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment House
            ENDHLSL }
        Pass { Name "Thing" Cull Off Stencil { Ref [_Level] Comp Equal }
            HLSLPROGRAM
            #pragma vertex Tinted
            #pragma fragment Thing
            float4 _Ink; float _Glow; V Tinted (A v) { V o = Vert(v); o.color = _Ink; o.kind = _Glow; return o; }
            ENDHLSL }
        Pass { Name "Mark" Cull Off ZWrite Off ColorMask 0 Stencil { Ref [_Level] Comp Equal Pass IncrSat }
            HLSLPROGRAM
            #pragma vertex Bare
            #pragma fragment Nothing
            ENDHLSL }
        Pass { Name "Empty" Cull Off ZTest Always Stencil { Ref [_Level] Comp Equal }
            HLSLPROGRAM
            #pragma vertex Bare
            #pragma fragment Clear
            ENDHLSL }
        Pass { Name "Close" Cull Off ZTest Always ColorMask 0 Stencil { Ref [_Level] Comp Equal Pass DecrSat }
            HLSLPROGRAM
            #pragma vertex Bare
            #pragma fragment Nothing
            ENDHLSL }
        Pass { Name "Mist" Cull Off Stencil { Ref [_Level] Comp Equal }
            HLSLPROGRAM
            #pragma vertex Bare
            #pragma fragment Mist
            ENDHLSL }
    }
}
