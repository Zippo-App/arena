#ifndef ARENA_WATER_INCLUDED
#define ARENA_WATER_INCLUDED

// Realistic water. It bends what is behind, mirrors the sky, lets the sun through and turns white where it breaks.
// It reads the copy of the scene that the pipeline takes before the transparent queue (Opaque Texture).
// The sheets and the flow come from Tools/Texture/acqua.py.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

/// normal and view: in the world, view goes to the camera. screen: where it is seen, 0..1. bend: how much it moves
/// what is behind, already divided by the distance. meters: how thick it is. foam: 0 clear, 1 white.
/// around: how much the foam takes light from every side, like fine drops do.
half3 ArenaWaterColor(half3 normal, half3 view, float2 screen, half bend, half meters, half foam, half around, half3 sunlight, half3 sunDirection)
{
    half3 ambient = SampleSH(half3(0, 1, 0));
    half facing = clamp(dot(normal, view), 0.02h, 1.0h);
    half mirror = 0.02h + 0.98h * pow(1.0h - facing, 5.0h);
    half toSun = dot(normal, sunDirection);

    half3 normalVS = mul((half3x3)UNITY_MATRIX_V, normal);
    float2 behind = saturate(screen - normalVS.xy * bend * float2(_ScreenParams.y / _ScreenParams.x, 1));
    half3 clear = exp(-half3(1.9h, 0.62h, 0.55h) * meters);
    half through = saturate(dot(-view, sunDirection) * 0.5h + 0.5h);
    half3 inside = half3(0.030h, 0.098h, 0.104h) * (ambient * 1.5h + sunlight * (0.32h * saturate(toSun * 0.5h + 0.5h) + 0.85h * through * through)) * (1.0h - clear);
    half3 color = SampleSceneColor(behind) * clear + inside;

    half3 bounced = reflect(-view, normal);
    half3 sky = DecodeHDREnvironment(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, bounced, 1.5), unity_SpecCube0_HDR);
    half glint = pow(saturate(dot(normal, normalize(view + sunDirection))), 200.0h) * step(0.0h, toSun);
    color = lerp(color, sky, mirror) + sunlight * glint * 1.1h;

    half3 white = half3(0.60h, 0.64h, 0.66h) * (ambient * 1.15h + sunlight * 0.42h * saturate(toSun * (1.0h - around) + around));
    return lerp(color, white, foam);
}

#endif
