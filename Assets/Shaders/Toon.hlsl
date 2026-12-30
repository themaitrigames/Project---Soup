// The shared look: hard-edged light and shade, warm sun, cool shadows and drifting cloud shadows.
#ifndef VALLEY_TOON_INCLUDED
#define VALLEY_TOON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float ToonHash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float ToonNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(ToonHash(i), ToonHash(i + float2(1, 0)), f.x), lerp(ToonHash(i + float2(0, 1)), ToonHash(i + float2(1, 1)), f.x), f.y);
}

// Broad patches of warmer and cooler green. Ground and grass share them, so they match.
half3 MeadowTint(float2 position)
{
    half patches = ToonNoise(position * 0.045) * 0.65 + ToonNoise(position * 0.13 + 17) * 0.35;
    half3 cool = half3(0.90, 1.05, 0.98), warm = half3(1.24, 1.10, 0.84);
    return lerp(cool, warm, smoothstep(0.32, 0.68, patches));
}

// Light from the sky, horizon and ground colours in the lighting settings. Read directly, because
// SampleSH has no data for objects drawn by the GPU Resident Drawer.
half3 SkyLight(half3 normal)
{
    half3 side = unity_AmbientEquator.rgb;
    return normal.y > 0 ? lerp(side, unity_AmbientSky.rgb, normal.y) : lerp(side, unity_AmbientGround.rgb, -normal.y);
}

float CloudShadow(float3 position)
{
    float2 p = position.xz * 0.012 + _Time.y * float2(0.012, 0.007);
    float cover = ToonNoise(p) * 0.7 + ToonNoise(p * 2.3 + 5) * 0.3;
    return 1 - 0.5 * smoothstep(0.58, 0.68, cover);
}

struct ToonSurface
{
    half3 albedo;
    half3 normal;
    float3 position;
    half shade;      // 0 deep inside, 1 in the open.
    half gloss;      // Above 0 adds a hard highlight.
    half glow;       // Light shining through, for leaves.
    half warmth;     // 1 gives people warm shadows, so skin never looks grey.
};

half3 ToonLighting(ToonSurface s)
{
    Light light = GetMainLight(TransformWorldToShadowCoord(s.position), s.position, half4(1, 1, 1, 1));
    float3 view = GetWorldSpaceNormalizeViewDir(s.position);

    // Two steps: a wide lit area, and a thin band of half light before the shadow.
    half facing = dot(s.normal, light.direction) * 0.5 + 0.5;
    half tone = smoothstep(0.50, 0.56, facing) * 0.72 + smoothstep(0.36, 0.42, facing) * 0.28;
    half cast = smoothstep(0.3, 0.7, light.shadowAttenuation) * CloudShadow(s.position);
    tone *= cast * lerp(0.7, 1, s.shade);

    half3 sky = SkyLight(half3(0, 1, 0)) * 0.6 + SkyLight(s.normal) * 0.4;
    half3 shaded = sky * lerp(half3(0.80, 0.88, 1.10), half3(1.06, 0.88, 0.90), s.warmth) * lerp(0.82, 1, s.shade);
    half3 sunny = light.color * 0.84 + sky * 0.46;
    half3 color = s.albedo * lerp(shaded, sunny, tone);

    // Sunlit edges, glowing leaves and hard highlights.
    half rim = smoothstep(0.62, 0.78, 1 - saturate(dot(s.normal, view))) * tone;
    color += s.albedo * light.color * rim * 0.22;
    color += s.albedo * light.color * pow(saturate(dot(-view, light.direction)), 4) * s.glow * cast * half3(0.9, 0.95, 0.35);
    half3 middle = normalize(light.direction + view);
    half highlight = smoothstep(0.955, 0.97, dot(s.normal, middle)) + 0.35 * smoothstep(0.90, 0.92, dot(s.normal, middle));
    color += light.color * highlight * s.gloss * tone * 0.55;
    return color;
}
#endif
