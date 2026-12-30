// The shared look: every surface has one lit colour and one shaded colour with a crisp edge between them,
// the ground is painted in broad brush strokes, and far things fade to blue-green.
#ifndef VALLEY_TOON_INCLUDED
#define VALLEY_TOON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Weather.hlsl"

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

// 1 in the sun, 0 in a cast shadow.
half Sunlight(float3 position)
{
    Light light = GetMainLight(TransformWorldToShadowCoord(position), position, half4(1, 1, 1, 1));
    return lerp(smoothstep(0.38, 0.62, light.shadowAttenuation), 0.62, _Weather.z * 0.85); // A grey sky has no shadows.
}

half3 Haze(half3 color, float3 position)
{
    float far = distance(position, _WorldSpaceCameraPos);
    half3 air = lerp(half3(0.20, 0.55, 0.74), lerp(half3(0.34, 0.45, 0.55), half3(0.66, 0.75, 0.84), saturate(_Weather.x)), _Weather.z);
    air += _Lightning.z * half3(0.20, 0.24, 0.30);
    half thick = 0.68 * smoothstep(60, 520, far);
    thick = max(thick, max(_Falling.x * 0.8, _Falling.y * 0.9) * smoothstep(10, 230, far)); // Rain and snowfall hide the hills.
    return lerp(Gloom(color), air, thick);
}

// Where a point is on the painted ground. Height counts too, so strokes do not stretch down steep slopes.
float2 PaintPlace(float3 position)
{
    return float2(position.x * 0.86 - position.z * 0.51, position.x * 0.51 + position.z * 0.86) + position.y * float2(0.55, 0.95);
}

// Strokes are smaller up close, and only the broad ones are left far away, where thin ones would flicker.
float Strokes(float2 place, float2 broad, float seed)
{
    float fine = saturate(1.2 - distance(place, PaintPlace(_WorldSpaceCameraPos)) / 90);
    float value = ToonNoise(place * broad + seed) * 0.6 + ToonNoise(place * broad * 3.6 + seed + 9) * 0.28;
    return value + lerp(0.06, ToonNoise(place * broad * 12 + seed) * 0.12, fine);
}

// For the outline mask: lines fade away while an object changes to another level of detail,
// because they would trace every hole of the fade.
half LineStrength()
{
    #if defined(LOD_FADE_CROSSFADE)
    float shown = unity_LODFade.x > 0 ? unity_LODFade.x : 1 + unity_LODFade.x;
    return 0.6 + 0.4 * smoothstep(0.85, 0.97, shown);
    #else
    return 1;
    #endif
}

// Where snow lies, in patches while it comes and goes. "up" is how level the surface is, "less" keeps some spots bare.
half SnowCover(float3 position, half up, half less)
{
    float patches = ToonNoise(position.xz * 0.9) * 0.6 + ToonNoise(position.xz * 3.1) * 0.4;
    return smoothstep(0.08, 0.15, _Weather.x * (1.25 - less) - patches * 0.9) * smoothstep(0.35, 0.45, up) * Open(position);
}

// Snow on the ground keeps the brush strokes, in the faintest blue.
half3 SnowGround(float2 place, half lit)
{
    return SnowColor(lit) * lerp(half3(0.80, 0.89, 0.98), 1, smoothstep(0.47, 0.49, Strokes(place, float2(0.16, 0.42), 0)));
}

// Rings where raindrops hit water.
half RainRings(float3 position)
{
    if (_Falling.x < 0.01) return 0;
    half rings = 0;
    for (int i = 0; i < 2; i++)
    {
        float2 place = position.xz * (2.1 + i * 0.9) + i * 7.3, cell = floor(place);
        float pick = ToonHash(cell), time = _Time.y * 1.4 + pick * 9, age = frac(time);
        float2 middle = 0.35 + 0.3 * float2(ToonHash(cell + floor(time)), ToonHash(cell + floor(time) + 31));
        float ring = abs(length(frac(place) - middle) - age * 0.33);
        rings += smoothstep(0.035, 0.015, ring) * (1 - age) * step(pick, _Falling.x);
    }
    return saturate(rings) * smoothstep(45, 15, distance(position, _WorldSpaceCameraPos));
}

struct GroundPaint
{
    half meadow, forest, soil, path; // Share of each kind of ground.
};

// The terrain and the grass on it use the same colours, so blades cut ragged edges into every patch.
half3 PaintGround(float2 place, GroundPaint ground, half lit)
{
    float strokes = Strokes(place, float2(0.16, 0.42), 0);
    half3 grass = lerp(half3(0.162, 0.462, 0.058), half3(0.355, 0.655, 0.073), smoothstep(0.515, 0.53, strokes));
    grass = lerp(grass, half3(0.42, 0.72, 0.09), smoothstep(0.655, 0.665, strokes));
    grass = lerp(grass, lerp(half3(0.085, 0.335, 0.075), half3(0.135, 0.42, 0.07), smoothstep(0.5, 0.515, strokes)), ground.forest);
    half3 shade = half3(0.010, 0.170, 0.068) * lerp(0.86, 1.18, smoothstep(0.5, 0.52, strokes));
    half3 color = lerp(shade, grass, lit);

    float smudges = Strokes(place, float2(0.8, 2.1), 31);
    half3 soil = lerp(half3(0.30, 0.125, 0.060), half3(0.215, 0.085, 0.045), smoothstep(0.50, 0.515, smudges));
    color = lerp(color, lerp(soil * half3(0.40, 0.42, 0.72), soil, lit), ground.soil);
    half3 path = lerp(half3(0.930, 0.522, 0.243), half3(0.707, 0.342, 0.188), smoothstep(0.545, 0.56, smudges));
    return lerp(color, lerp(path * half3(0.29, 0.31, 0.74), path, lit), ground.path);
}

struct ToonSurface
{
    half3 albedo;
    half3 normal;
    float3 position;
    half3 shade;     // Colour of the shade, multiplied with the albedo.
    half gloss;      // Above 0 adds a hard highlight.
};

half3 ToonLighting(ToonSurface s)
{
    half facing = dot(s.normal, _MainLightPosition.xyz);
    half lit = smoothstep(0.10, 0.14, facing) * Sunlight(s.position);
    half3 color = s.albedo * lerp(s.shade, 1, lit);
    half3 middle = normalize(_MainLightPosition.xyz + GetWorldSpaceNormalizeViewDir(s.position));
    return color + smoothstep(0.955, 0.97, dot(s.normal, middle)) * s.gloss * lit * 0.55;
}
#endif
