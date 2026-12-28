// Shared by the three ice shaders (FrostCoat, IceCrystal, GroundIce): noise and simple ice light.
#ifndef RPG_FROST_COMMON_INCLUDED
#define RPG_FROST_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float FrostHash3(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float2 FrostHash2(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.xx + q.yz) * q.zy);
}

float FrostNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    float a = lerp(FrostHash3(i), FrostHash3(i + float3(1, 0, 0)), f.x);
    float b = lerp(FrostHash3(i + float3(0, 1, 0)), FrostHash3(i + float3(1, 1, 0)), f.x);
    float c = lerp(FrostHash3(i + float3(0, 0, 1)), FrostHash3(i + float3(1, 0, 1)), f.x);
    float d = lerp(FrostHash3(i + float3(0, 1, 1)), FrostHash3(i + float3(1, 1, 1)), f.x);
    return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
}

// Distance to the nearest crack (0 = on it) between random cells, and a random number per plate.
float2 FrostCracks(float2 p)
{
    float2 cell = floor(p);
    float2 f = p - cell;
    float first = 8.0;
    float second = 8.0;
    float plate = 0.0;
    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 o = float2(x, y);
            float2 h = FrostHash2(cell + o);
            float2 d = o + h - f;
            float dist = dot(d, d);
            if (dist < first)
            {
                second = first;
                first = dist;
                plate = h.x;
            }
            else if (dist < second)
            {
                second = dist;
            }
        }
    }
    return float2(sqrt(second) - sqrt(first), plate);
}

// Soft sun, ambient, a glint and a little light of its own, so ice still reads in the dark.
half3 FrostLight(half3 albedo, half3 normalWS, half3 viewWS, float3 positionWS, half gloss, half glow)
{
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    half wrap = saturate(dot(normalWS, sun.direction) * 0.6 + 0.4);
    half3 light = sun.color * (wrap * sun.shadowAttenuation) + SampleSH(normalWS);
    half3 halfway = normalize(sun.direction + viewWS);
    half glint = pow(saturate(dot(normalWS, halfway)), 60.0) * gloss;
    return albedo * (light + glow) + sun.color * (glint * sun.shadowAttenuation);
}

#endif
