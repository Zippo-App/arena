#ifndef ARENA_LIGHTING_INCLUDED
#define ARENA_LIGHTING_INCLUDED

// The light of the arena, shared by characters, scenery and abilities so that they always look like one picture.
// Include it after the Lighting.hlsl of URP and after ArenaStyle.hlsl.

// Written by Arena.Visuals. At zero, for example in the preview of a material, they change nothing.
half4 _ArenaBounce;          // rgb: light reflected by the ground, a: 1 when it is set
float4 _ArenaCloudShadow;    // x: strength, y: where a cloud begins

half3 ArenaBounceTint(half3 shadowTint)
{
    return lerp(shadowTint, _ArenaBounce.rgb, _ArenaBounce.a);
}

/// 1 in the sun, 0 in the shadow, with a hard border.
half ArenaSunlight(Light sun, float3 positionWS, half facing)
{
    half direct = facing * smoothstep(0.45h, 0.55h, sun.shadowAttenuation);
    UNITY_BRANCH
    if (direct <= 0.0h) return 0.0h;
    // Follows the light up to the height of the clouds, so that walls and ground agree.
    float2 above = positionWS.xz + sun.direction.xz / max(sun.direction.y, 0.2) * (40.0 - positionWS.y);
    half cloud = smoothstep(_ArenaCloudShadow.y, _ArenaCloudShadow.y + 0.05, ArenaCloudCover(above, _Time.y)) * _ArenaCloudShadow.x;
    return direct * (1.0h - cloud);
}

/// Flames, cracks and explosions light what is around them.
half3 ArenaLamps(float3 positionWS, half3 normalWS)
{
    half3 total = 0;
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    for (uint index = 0u; index < count; index++)
    {
        Light lamp = GetAdditionalLight(index, positionWS);
        // The peak decides the step, the color stays pure.
        half peak = max(max(lamp.color.r, lamp.color.g), max(lamp.color.b, 0.0001h));
        half strength = lamp.distanceAttenuation * peak * saturate(dot(normalWS, lamp.direction) * 0.7h + 0.3h);
        total += lamp.color / peak * ArenaBands(strength);
    }
#endif
    return total;
}

half3 ArenaFog(half3 color, float3 positionWS, half fogFactor, Light sun)
{
    half3 haze = ArenaHaze(unity_FogColor.rgb, sun.color, normalize(positionWS - GetCameraPositionWS()), sun.direction);
    return MixFogColor(color, haze, fogFactor);
}

#endif
