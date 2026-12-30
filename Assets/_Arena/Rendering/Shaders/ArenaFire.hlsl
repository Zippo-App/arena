#ifndef ARENA_FIRE_INCLUDED
#define ARENA_FIRE_INCLUDED

// Realistic fire. The sheets come from a gas simulation: Tools/Texture/fiamme.py.
// R: square root of the heat that is seen, over 7. G: smoke in the light. A: how much it covers.
// The color is added on what is behind and the smoke covers it, so use Blend One OneMinusSrcAlpha.

/// From the dark red of the edges to the yellow of the heart, like a real flame.
half3 ArenaHeat(half heat)
{
    half3 color = lerp(half3(0, 0, 0), half3(0.09, 0.009, 0.001), saturate(heat / 0.12));
    color = lerp(color, half3(0.70, 0.095, 0.006), saturate((heat - 0.12) / 0.33));
    color = lerp(color, half3(1.9, 0.52, 0.03), saturate((heat - 0.45) / 0.65));
    color = lerp(color, half3(3.4, 1.6, 0.14), saturate((heat - 1.1) / 1.3));
    color = lerp(color, half3(5.2, 3.4, 0.55), saturate((heat - 2.4) / 2.1));
    return lerp(color, half3(7.0, 5.6, 1.9), saturate((heat - 4.5) / 2.5));
}

/// energy: how hot it is, 1 as simulated. cover: 0 hidden, 1 whole. light: what falls on the smoke.
half4 ArenaFireColor(half4 sheet, half energy, half cover, half3 light)
{
    half heat = sheet.r * sheet.r * 7.0h * energy;
    return half4(ArenaHeat(heat) + sheet.g * 0.045h * light, sheet.a) * cover;
}

/// Moves only the depth towards the camera, in meters: the card does not cut a wall or the ground with a straight line.
float4 ArenaPulledDepth(float3 positionWS, float meters)
{
    float4 positionCS = TransformWorldToHClip(positionWS);
    float3 toCamera = GetCameraPositionWS() - positionWS;
    float away = max(length(toCamera), 0.001);
    float4 nearer = TransformWorldToHClip(positionWS + toCamera / away * min(meters, away * 0.5));
    positionCS.z = nearer.z / nearer.w * positionCS.w;
    return positionCS;
}

#endif
