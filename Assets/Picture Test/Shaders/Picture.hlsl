// The painted look of the reference picture: every surface has one lit colour and one shaded colour,
// with a crisp edge between them, and a dark line around it.
#ifndef PICTURE_INCLUDED
#define PICTURE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float Hash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}

// 1 in the sun, 0 in a cast shadow.
half Sun(float3 position)
{
    Light light = GetMainLight(TransformWorldToShadowCoord(position), position, half4(1, 1, 1, 1));
    return smoothstep(0.38, 0.62, light.shadowAttenuation);
}

// Far things turn blue-green, most of all near the ground.
half3 Haze(half3 color, float3 position)
{
    float far = saturate((distance(position, _WorldSpaceCameraPos) - 60) / 130);
    float low = 1 - saturate((position.y - 4) / 42);
    return lerp(color, half3(0.13, 0.50, 0.66), far * (0.10 + 0.62 * low * low));
}

// Pushes a vertex outwards by a number of pixels, to draw a line behind the object.
float4 LineVertex(float3 position, float3 direction, float width)
{
    float4 clip = TransformWorldToHClip(position);
    float pixels = width * lerp(0.62, 1, saturate(9 / clip.w)) * _ScreenParams.y / 1080;
    float2 push = mul((float3x3)UNITY_MATRIX_VP, direction).xy * _ScreenParams.xy;
    clip.xy += push / max(length(push), 1e-4) * pixels * 2 / _ScreenParams.xy * clip.w;
    return clip;
}
#endif
