// Miguel Rodríguez Gallego
// One low sun, sky from above, bounce from below, and haze over the sea: every shader of the monastery takes its light here.
// All of it is kept cheap: the web runs this on whatever chip the machine has.
#ifndef PK_COMMON
#define PK_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

static const float3 PkSun = float3(0.6201, 0.3001, -0.7201);
static const half3 PkSunColor = half3(2.1, 1.38, 0.82);
#define PK_SEA -22.0

TEXTURE2D(_PkNoise); SAMPLER(sampler_PkNoise);

float PkShadow(float3 p)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    half s = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
    // no hard end where the shadow map stops
    return lerp(s, 1.0, saturate((length(p - _WorldSpaceCameraPos) - 40.0) * 0.1));
#else
    return 1.0;
#endif
}

// What the sky above and the ground below give a surface; open is how much of the sky it sees
half3 PkAmbient(float3 n, half open)
{
    return lerp(half3(0.27, 0.18, 0.14), half3(0.30, 0.38, 0.60), n.y * 0.5 + 0.5) * open;
}

// The colour of the air towards a direction: blue away from the sun, gold near it
half3 PkAir(float3 dir)
{
    float toward = saturate(dot(dir, PkSun) * 0.5 + 0.5); toward *= toward * toward;
    return lerp(half3(0.30, 0.37, 0.55), half3(0.95, 0.55, 0.30), toward);
}

// Haze, worked out at the points and only mixed in at the pixels
half4 PkHazeAt(float3 p)
{
    float3 v = p - _WorldSpaceCameraPos; float d = length(v);
    float thick = exp(-max(p.y - PK_SEA, 0.0) * 0.028);
    float f = 1.0 - exp(-max(d - 12.0, 0.0) * 0.0085 * thick);
    return half4(PkAir(v / max(d, 0.001)), saturate(f) * 0.96);
}
#endif
