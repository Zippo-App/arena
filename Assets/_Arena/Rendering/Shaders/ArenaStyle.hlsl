#ifndef ARENA_STYLE_INCLUDED
#define ARENA_STYLE_INCLUDED

// Marks shared by everything that is not a character, to look like the armor of the characters.
// Include it after the Core.hlsl of URP.
// With _ARENA_PLAIN, on the low graphics levels, only the large marks are left.

// Random values made once by Arena.Data.NoiseField. Computing them here, eight for each noise and about ten
// noises for each pixel, was most of the work of the graphics card.
// r: value of a cell, g: value of the same cell one layer above, ba: two more values of the cell.
TEXTURE2D(_ArenaNoise);
SAMPLER(sampler_ArenaNoise);
#define ARENA_NOISE_CELLS 256.0
// How far the next layer is in the texture. The same numbers are in NoiseField.
#define ARENA_NOISE_LAYER float2(37.0, 239.0)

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
    // The filter of the texture blends four corners of two layers at once. Far cells are brought near, to keep the decimals.
    float2 cell = i.xy + ARENA_NOISE_LAYER * i.z;
    cell -= floor(cell / ARENA_NOISE_CELLS) * ARENA_NOISE_CELLS;
    float2 layers = SAMPLE_TEXTURE2D_LOD(_ArenaNoise, sampler_ArenaNoise, (cell + f.xy + 0.5) / ARENA_NOISE_CELLS, 0).rg;
    return lerp(layers.x, layers.y, f.z);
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
        int3 at = int3(cell + offset);
        // The mask also brings negative cells inside the texture.
        float3 d = offset + LOAD_TEXTURE2D(_ArenaNoise, (at.xy + int2(ARENA_NOISE_LAYER) * at.z) & 255).rba - f;
        float square = dot(d, d);
        second = min(second, max(nearest, square));
        nearest = min(nearest, square);
    }
    return sqrt(second) - sqrt(nearest);
}

/// Grime, chipped paint and scratches with hard borders. Position in meters. Fades out far away, where it would flicker.
half3 ArenaWear(half3 color, float3 position, float distanceToCamera, half amount)
{
    UNITY_BRANCH
    if (amount <= 0.0) return color;
#if defined(_ARENA_PLAIN)
    float stain = ArenaClouds(position * float3(0.9, 0.55, 0.9));
    return color * (1.0 - (step(0.60, stain) + step(0.71, stain)) * 0.16 * amount);
#else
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

    // Sand of the concrete, only within a few steps.
    float close = saturate(1.0 - distanceToCamera / 9.0);
    UNITY_BRANCH
    if (close > 0.0) dark += step(0.70, ArenaNoise(position * 34.0)) * 0.16 * close;

    half k = amount * (0.35 + 0.65 * near);
    return lerp(color * (1.0 - dark * k), half3(0.72, 0.80, 0.77), light * k);
#endif
}

/// Clouds of the sky over the arena, 0 clear and 1 covered. The same shape moves on the ground as a shadow.
float ArenaCloudCover(float2 metres, float seconds)
{
    float3 p = float3(metres * 0.021 + seconds * float2(0.020, 0.011), seconds * 0.006);
    return ArenaNoise(p) * 0.6 + ArenaNoise(p * 2.4 + 5.0) * 0.28 + ArenaNoise(p * 5.3 + 9.0) * 0.12;
}

/// Light that comes from everywhere: cold from the sky, warm where the sunny ground reflects it.
half3 ArenaAmbient(half3 shadowTint, half3 bounceTint, float normalUp, half occlusion)
{
    half3 ambient = lerp(bounceTint, shadowTint, smoothstep(-0.7, 0.35, normalUp));
    // Closed corners get darker and colder, in two steps like the rest of the style.
    half dark = smoothstep(0.18, 0.30, occlusion) * 0.16 + smoothstep(0.42, 0.56, occlusion) * 0.20 + occlusion * 0.22;
    return ambient * lerp(half3(1, 1, 1), half3(0.62, 0.56, 0.74), saturate(dark * 1.7));
}

/// The strength of a lamp or of a flame on a surface, in three flat steps with a short fade between them.
half ArenaBands(half strength)
{
    return smoothstep(0.05, 0.08, strength) * 0.22 + smoothstep(0.20, 0.25, strength) * 0.33 + smoothstep(0.55, 0.63, strength) * 0.45;
}

/// Leaves move with the wind, more on top. Everything that is near moves together.
float3 ArenaWind(float3 position, float seconds, float amount)
{
    float gust = ArenaNoise(float3(position.xz * 0.11 - seconds * float2(0.55, 0.32), 0.0));
    float flutter = sin(seconds * 3.1 + dot(position, float3(1.7, 1.1, 1.3)));
    float push = (gust * 1.3 + flutter * 0.18) * amount * saturate(0.25 + position.y * 0.35);
    return position + float3(0.8, -0.12, 0.45) * push;
}

/// Things of the scenery that move. The kinds are written by Tools/Blender/dettagli.py.
float3 ArenaMove(float3 position, float kind, float seconds)
{
    if (kind <= 0.0) return position;
    if (kind <= 1.0)
    {
        // Cloth and cables: the wind passes over them as a wave.
        float gust = ArenaNoise(float3(position.xz * 0.11 - seconds * float2(0.55, 0.32), 0.0));
        float wave = sin(seconds * 2.3 - position.y * 2.1 + dot(position.xz, float2(0.9, 0.7)));
        return position + float3(0.8, 0.10, 0.45) * kind * (gust * 0.45 - 0.12 + wave * (0.05 + gust * 0.10));
    }
    if (kind < 10.0) return position;

    // Birds: turn around the middle of the arena, beat the wings for a while and then glide.
    float bird = floor(kind);
    float wing = frac(kind) * 2.0;
    float angle = seconds * 0.16;
    float s = sin(angle);
    float c = cos(angle);
    float beating = smoothstep(-0.2, 0.3, sin(seconds * 0.55 + bird * 1.3));
    float up = sin(seconds * 9.0 + bird * 1.9) * 0.34 * beating + 0.10 * (1.0 - beating);
    float3 turned = float3(position.x * c + position.z * s, position.y, position.z * c - position.x * s);
    return turned + float3(0.0, wing * up + sin(seconds * 0.4 + bird) * 0.7, 0.0);
}

/// What still water shows of the arena: the sky, the ring of houses around it and the tree in the middle.
/// Wall: x radius, y height. Tree: x trunk, y leaves, z height of the leaves. In meters, around the origin.
half3 ArenaMirror(float3 position, float3 direction, float3 toSun, float seconds, float2 wall, float3 tree, half3 horizon, half3 zenith, half3 cloudLit)
{
    float up = max(direction.y, 0.02);
    half3 seen = lerp(horizon, zenith, smoothstep(0.05, 0.75, up));
    float2 plane = direction.xz / (up + 0.16);
    seen = lerp(seen, cloudLit, smoothstep(0.535, 0.550, ArenaClouds(float3(plane * 1.05 + seconds * float2(0.008, 0.0045), 1.0))) * 0.85);

    float2 along = direction.xz;
    float a = max(dot(along, along), 0.0001);
    float b = dot(position.xz, along);
    float reach = (-b + sqrt(max(b * b - a * (dot(position.xz, position.xz) - wall.x * wall.x), 0.0))) / a;
    float3 hit = position + direction * reach;
    float turn = atan2(hit.x, hit.z) * 5.0929;
    float height = wall.y * (0.72 + 0.5 * ArenaHash(float3(floor(turn), 3.0, 7.0)));
    half window = step(0.32, frac(turn * 3.0)) * step(0.45, frac(hit.y / 2.7));
    half3 house = horizon * lerp(half3(0.25, 0.35, 0.42), half3(0.17, 0.25, 0.32), window);
    seen = lerp(house, seen, step(height, hit.y) * step(0.01, wall.x) + step(wall.x, 0.01));

    float nearest = max(-b / a, 0.0);
    float2 side = position.xz + along * nearest;
    half trunk = step(length(side), tree.x) * step(position.y + direction.y * nearest, tree.z);
    float2 above = position.xz + along * (tree.z - position.y) / up;
    half leaves = step(length(above) + ArenaNoise(float3(above * 1.3, 2.0)) * 2.2, tree.y);
    return lerp(seen, half3(0.055, 0.050, 0.045) + half3(0.0, 0.035, 0.0) * leaves, max(trunk, leaves));
}

/// The haze takes the color of the sun when looking towards it.
half3 ArenaHaze(half3 fog, half3 sunColor, float3 fromCamera, float3 toSun)
{
    float towards = saturate(dot(fromCamera, toSun));
    return fog + sunColor * (pow(towards, 5.0) * 0.16 + pow(towards, 40.0) * 0.22);
}

/// Painted sky: a gradient in flat bands, a sun with a halo and clouds with a lit and a shaded side.
half3 ArenaSky(float3 direction, float3 toSun, float seconds, half3 horizon, half3 middle, half3 zenith, half3 cloudLit, half3 cloudShade, half3 sunColor)
{
    float up = max(direction.y, 0.0);
    half3 sky = lerp(horizon, middle, smoothstep(0.0, 0.26, up));
    sky = lerp(sky, zenith, smoothstep(0.18, 0.85, up));

    float towards = saturate(dot(direction, toSun));
    half3 light = sunColor * (pow(towards, 6.0) * 0.16 + pow(towards, 60.0) * 0.28 + smoothstep(0.9975, 0.9982, towards) * 3.0);

    // Flat layer seen from below, closer together towards the horizon.
    float2 plane = direction.xz / (up + 0.16);
    float3 p = float3(plane * 1.05 + seconds * float2(0.008, 0.0045), seconds * 0.004);
    float shape = ArenaNoise(p) * 0.52 + ArenaNoise(p * 2.3 + 5.0) * 0.27 + ArenaNoise(p * 5.1 + 9.0) * 0.14 + ArenaNoise(p * 11.0 + 3.0) * 0.07;
    half cover = smoothstep(0.535, 0.550, shape) * smoothstep(0.02, 0.14, direction.y);
    UNITY_BRANCH
    if (cover <= 0.0) return sky + light;
#if defined(_ARENA_PLAIN)
    half lit = 1.0;
#else
    // The same clouds moved towards the sun tell which border is lit.
    float3 q = p + float3(toSun.xz * 0.16, 0.0);
    float behind = ArenaNoise(q) * 0.52 + ArenaNoise(q * 2.3 + 5.0) * 0.27 + ArenaNoise(q * 5.1 + 9.0) * 0.14 + ArenaNoise(q * 11.0 + 3.0) * 0.07;
    half lit = smoothstep(-0.005, 0.015, shape - behind + 0.02);
#endif
    half core = smoothstep(0.63, 0.645, shape);
    half3 cloud = lerp(cloudShade, cloudLit, lit * (1.0 - core * 0.55)) + sunColor * pow(towards, 5.0) * 0.20;
    // Clouds fade into the haze far away.
    cloud = lerp(horizon, cloud, smoothstep(0.03, 0.30, direction.y));
    return lerp(sky + light, cloud, cover * 0.94);
}

#endif
