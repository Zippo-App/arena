#ifndef ARENA_STYLE_INCLUDED
#define ARENA_STYLE_INCLUDED

// Marks shared by everything that is not a character, to look like the armor of the characters.

float ArenaHash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1) * 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float ArenaNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(lerp(ArenaHash(i), ArenaHash(i + float3(1, 0, 0)), f.x),
             lerp(ArenaHash(i + float3(0, 1, 0)), ArenaHash(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(ArenaHash(i + float3(0, 0, 1)), ArenaHash(i + float3(1, 0, 1)), f.x),
             lerp(ArenaHash(i + float3(0, 1, 1)), ArenaHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float ArenaClouds(float3 p)
{
    return ArenaNoise(p) * 0.62 + ArenaNoise(p * 2.3 + 7.0) * 0.38;
}

/// Zero on the borders between broken pieces, more towards their middle.
float ArenaCracks(float3 p)
{
    float3 cell = floor(p);
    float3 f = p - cell;
    float nearest = 9.0;
    float second = 9.0;
    for (int x = -1; x <= 1; x++)
    for (int y = -1; y <= 1; y++)
    for (int z = -1; z <= 1; z++)
    {
        float3 offset = float3(x, y, z);
        float3 c = cell + offset;
        float3 d = offset + float3(ArenaHash(c), ArenaHash(c + 17.3), ArenaHash(c + 41.7)) - f;
        float square = dot(d, d);
        second = min(second, max(nearest, square));
        nearest = min(nearest, square);
    }
    return sqrt(second) - sqrt(nearest);
}

/// Grime, chipped paint and scratches with hard borders. Position in meters. Fades out far away, where it would flicker.
half3 ArenaWear(half3 color, float3 position, float distanceToCamera, half amount)
{
    float near = saturate(1.0 - distanceToCamera / 45.0);
    float grime = ArenaClouds(position * float3(0.9, 0.55, 0.9));
    float grain = ArenaClouds(position * 6.0);
    half dark = step(0.60, grime + (grain - 0.5) * 0.35) * 0.16 + step(0.71, grime + (grain - 0.5) * 0.5) * 0.16;

    // Chips show a lighter material with a dark border.
    float chip = ArenaClouds(position * 2.7 + 31.0) + (grain - 0.5) * 0.25;
    half light = step(0.735, chip) * 0.20;
    dark += step(0.715, chip) * step(chip, 0.735) * 0.35;

    float scratch = ArenaNoise(position * float3(2.2, 17.0, 2.2) + position.zxy * 3.0);
    dark += step(0.90, scratch) * step(0.5, grime) * 0.22 * near;

    half k = amount * (0.35 + 0.65 * near);
    return lerp(color * (1.0 - dark * k), half3(0.72, 0.80, 0.77), light * k);
}

#endif
