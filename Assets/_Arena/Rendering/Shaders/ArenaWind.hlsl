#ifndef ARENA_WIND_INCLUDED
#define ARENA_WIND_INCLUDED

// Realistic wind: air is not seen, the dust and the mist that it carries are.

/// How much light reaches the dust, from the sun and from the sky. facing: 1 towards the sun, 0 behind.
half3 ArenaWindLight(half facing, half thickness, half3 sunlight)
{
    half3 sky = SampleSH(half3(0, 1, 0)) * 0.75h + SampleSH(half3(0, 0, 0)) * 0.25h;
    return sky * 1.1h + sunlight * (0.45h * facing * (0.35h + 0.75h * thickness));
}

/// Nothing covers the view of who is inside: it opens near the camera.
half ArenaWindNear(float eyeDepth)
{
    return saturate((eyeDepth - 0.6) / 1.8);
}

#endif
