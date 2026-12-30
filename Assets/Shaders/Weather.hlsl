// Weather shared by all shaders of the valley. Weather.cs sets the values. Without it everything is 0: a sunny day.
#ifndef VALLEY_WEATHER_INCLUDED
#define VALLEY_WEATHER_INCLUDED

float4 _Weather;     // Snow on the ground, wetness, grey sky, storm.
float4 _Falling;     // Rain, snowfall, rainbow.
float4 _ShelterArea; // Corner of the roof map, pixels per metre, resolution.
float4 _Lightning;   // Direction of the bolt (x, z), brightness of the flash, which bolt.
TEXTURE2D(_ShelterMap); // Height of the roofs seen from above.

// 1 under the open sky, 0 below a roof.
half Open(float3 position)
{
    float2 pixel = (position.xz - _ShelterArea.xy) * _ShelterArea.z;
    if (any(pixel < 0) || any(pixel >= _ShelterArea.w)) return 1;
    return LOAD_TEXTURE2D_LOD(_ShelterMap, int2(pixel), 0).r > position.y + 0.35 ? 0 : 1;
}

// A rainstorm bends whole trees: the foot stays, the top is pushed along with the rain, and gusts roll across the valley.
// Trunk, leaves and distant pictures of one tree share their origin, so they stay together.
float3 StormBend(float3 position, float3 origin)
{
    float storm = smoothstep(0.3, 1, _Weather.w);
    float3 away = position - origin;
    if (storm <= 0 || away.y <= 0 || dot(away.xz, away.xz) > 225) return position; // Forests merged into one mesh stay still.
    const float2 wind = float2(0.927, 0.374);
    float own = frac(sin(dot(origin.xz, float2(12.99, 78.23))) * 43758.5) * 6.28;
    float gust = 0.75 + 0.35 * sin(_Time.y * 1.3 - dot(origin.xz, wind) * 0.10) + 0.20 * sin(_Time.y * 3.1 + own);
    float push = storm * gust * 0.30 * away.y * away.y / (away.y + 3);
    float aside = storm * 0.07 * sin(_Time.y * 2.3 + own * 2) * away.y * away.y / (away.y + 3);
    position.xz += wind * push + float2(-wind.y, wind.x) * aside;
    position.y -= push * push / (2 * away.y); // Bending also lowers the top.
    return position;
}

half3 Gloom(half3 color)
{
    half grey = dot(color, half3(0.3, 0.55, 0.15));
    color = lerp(color, lerp(color, grey, 0.28) * half3(0.60, 0.68, 0.78), _Weather.z);
    return color * (1 + _Lightning.z * half3(0.75, 0.90, 1.15));
}

half3 SnowColor(half lit)
{
    return lerp(half3(0.36, 0.52, 0.82), half3(0.88, 0.94, 1.0), lit);
}

half3 WetSky()
{
    return lerp(half3(0.30, 0.60, 0.92), half3(0.42, 0.52, 0.62), _Weather.z);
}
#endif
