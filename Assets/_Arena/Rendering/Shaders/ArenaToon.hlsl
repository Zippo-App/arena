#ifndef ARENA_TOON_INCLUDED
#define ARENA_TOON_INCLUDED

// Shared by Arena/Toon and Arena/Toon Nemico, that must have the same properties.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "ArenaStyle.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_EmissionMap);
SAMPLER(sampler_EmissionMap);

// The same block in every pass keeps the shader compatible with the SRP Batcher.
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _EmissionColor;
    half4 _ShadowTint;
    half4 _RimColor;
    half4 _OutlineColor;
    half _ShadowEdge;
    half _RimWidth;
    half _Flash;
    float _OutlineWidth;
CBUFFER_END

// About the same thickness on screen at every distance, within limits.
float ArenaOutlineMeters(float3 positionWS)
{
    return clamp(distance(positionWS, GetCameraPositionWS()) * _OutlineWidth, 0.004, 0.03) * step(0.00001, _OutlineWidth);
}

#endif
