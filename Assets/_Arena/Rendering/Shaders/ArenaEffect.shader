// Abilities. The shapes come from Tools/Blender/effetti.py, which explains colors and UVs.
// Stone is lit and worn like the armor of the characters. Smoke and fire are torn by moving noise, with ink on the border.
// Wind is made of threads that run along a band, with holes between them.
// Water is the opposite: closed and shiny, with a net of light that flows, white foam and ink all around.
Shader "Arena/Effect"
{
    Properties
    {
        [MainColor] _BaseColor ("Tinta", Color) = (1, 1, 1, 1)
        _Glow ("Intensità delle parti luminose", Range(0, 6)) = 1.6
        _ShadowTint ("Colore dell'ombra", Color) = (0.68, 0.65, 0.77, 1)
        _Wear ("Usura", Range(0, 1)) = 1
        [HideInInspector] _Dissolve ("Scomparsa", Range(0, 1)) = 0
        [HideInInspector] _Highlight ("Evidenziata perché si può scagliare", Range(0, 1)) = 0
        _HighlightColor ("Colore dell'evidenziazione", Color) = (0.59, 0.93, 0.81, 1)
        _OutlineColor ("Contorno", Color) = (0.05, 0.03, 0.06, 1)
        _OutlineWidth ("Spessore del contorno", Range(0, 0.01)) = 0.0018
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
    #include "ArenaStyle.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _ShadowTint;
        half4 _OutlineColor;
        half4 _HighlightColor;
        half _Glow;
        half _Wear;
        half _Dissolve;
        half _Highlight;
        float _OutlineWidth;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        half4 color : COLOR;
        // Height from root to tip, and material: 0 solid, 0.5 smoke, 1 fire, 1.7 water, 1.9 skin of a bubble, from 2 wind.
        float2 uv : TEXCOORD0;
    };

    /// The position in meters inside the effect, the same at every size and rotation.
    float3 MetersOS(float3 positionOS)
    {
        float4x4 m = UNITY_MATRIX_M;
        return positionOS * float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
    }

    /// One for the materials that are closed, so they have ink around them and give a shadow.
    half IsClosed(float material)
    {
        return material < 0.25 || (material > 1.6 && material < 1.8) ? 1 : 0;
    }

    void ClipSolid(float3 metersOS, half dissolve)
    {
        clip(ArenaClouds(metersOS * 3.0) * 0.8 + 0.12 - dissolve * 1.01);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Flat"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ARENA_PLAIN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArenaLighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                half3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 metersOS : TEXCOORD2;
                // Where the noise is read for smoke and fire: turned with the world, moved with the effect.
                float3 metersWS : TEXCOORD3;
                float3 uvAndFog : TEXCOORD4;
                half3 burnWS : TEXCOORD5;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.metersOS = MetersOS(input.positionOS.xyz);
                output.metersWS = output.positionWS - UNITY_MATRIX_M._m03_m13_m23;
                output.uvAndFog = float3(input.uv, ComputeFogFactor(output.positionCS.z));
                half3 backwards = -TransformObjectToWorldDir(float3(0, 0, 1));
                // Fire goes up, water falls.
                half isWater = step(1.6, input.uv.y) * step(input.uv.y, 1.95);
                output.burnWS = lerp(half3(0, 1.0 - 2.0 * isWater, 0), backwards, input.color.a);
                return output;
            }

            half3 Solid(Varyings input, half3 color, half3 light)
            {
                ClipSolid(input.metersOS, _Dissolve);
                half3 worn = ArenaWear(color, input.metersOS + 5.0, distance(input.positionWS, GetCameraPositionWS()), _Wear);
                half3 result = lerp(worn * light, color * _Glow, input.color.a);

                // Light in the cracks, thin like the lines on the armor.
                half open = input.uvAndFog.x * smoothstep(0.40, 0.62, ArenaClouds(input.metersOS * 0.9 + 11.0)) * (1.0 - input.color.a);
                UNITY_BRANCH
                if (open <= 0.0) return result;
                float crack = ArenaCracks(input.metersOS * 1.5 + 3.0);
                half glows = step(crack, 0.040 * open);
                half border = step(crack, 0.090 * open);
                result = lerp(result, _OutlineColor.rgb, border);
                return lerp(result, half3(1.0, 0.32, 0.02) * _Glow, glows);
            }

            /// Four steps from the ink of the border to the heart.
            half3 Torn(Varyings input, half3 color, half3 light)
            {
                half isFire = step(0.75, input.uvAndFog.y);
                half facing = abs(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                // Longer than wide in the direction it burns to.
                float3 place = input.metersWS - input.burnWS * (dot(input.metersWS, input.burnWS) * lerp(0.2, 0.5, isFire));
                place = place * lerp(2.6, 2.9, isFire) - input.burnWS * (_Time.y * lerp(0.8, 5.0, isFire));
                float torn = ArenaClouds(place) * 0.72 + ArenaNoise(place * 5.1) * 0.28;
                float body = (torn - 0.5) * 2.1 + 0.68 - input.uvAndFog.x * 0.9 - (1.0 - facing) * 0.7 - _Dissolve * 1.7;
                clip(body);

                half3 fire = body < 0.08 ? _OutlineColor.rgb
                    : body < 0.30 ? color * half3(0.36, 0.14, 0.12)
                    : body < 0.60 ? color * half3(0.86, 0.45, 0.4)
                    : body < 0.94 ? color * _Glow
                    : lerp(color, half3(1, 1, 1), 0.45) * _Glow;
                half3 tone = color * light;
                half3 smoke = body < 0.08 ? _OutlineColor.rgb : body < 0.36 ? tone * 0.6 : body < 0.70 ? tone * 0.8 : tone;
                return lerp(smoke, fire, isFire);
            }

            /// Water: flat tones, a net of light that flows, hard reflections of the sun and foam where uv.x is high.
            half3 Water(Varyings input, half3 color, half3 light, half3 sunward)
            {
                ClipSolid(input.metersOS, _Dissolve);
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = abs(dot(normal, view));
                // Longer than wide in the direction it flows to.
                float3 place = input.metersWS - input.burnWS * (dot(input.metersWS, input.burnWS) * 0.55);
                place = place * 1.9 - input.burnWS * (_Time.y * 3.4);
                float swell = ArenaNoise(place * 0.8 + 3.0);
                float net = ArenaCracks(place + swell * 0.8);
                float fine = ArenaNoise(place * 3.7);
                float foam = input.uvAndFog.x + (ArenaNoise(place * 1.7) - 0.5) * 0.55 + (fine - 0.5) * 0.35;

                // The skin of a bubble is there only where it turns away, and along the net.
                half skin = step(1.8, input.uvAndFog.y);
                float body = 0.60 - facing + 0.45 * step(net, 0.05) * step(facing, 0.92) + step(0.60, foam);
                clip(lerp(1.0, body, skin));

                half3 lamp = lerp(light, half3(1, 1, 1), 0.45);
                float depth = facing * 0.75 + swell * 0.55;
                half3 tone = depth > 0.92 ? color * half3(0.30, 0.46, 0.66) : depth > 0.62 ? color * half3(0.55, 0.74, 0.86) : color;
                tone = lerp(tone, color * 0.55 + half3(0.16, 0.42, 0.46), step(net, 0.075) * 0.85);
                half3 result = tone * lamp;
                // The sun on the ripples.
                half3 ripple = normalize(normal + (half3(ArenaNoise(place * 1.5 + 5.0), ArenaNoise(place * 1.5 + 9.0), swell) - 0.5) * 0.55);
                half shine = dot(ripple, normalize(sunward + view));
                result = shine > 0.985 ? half3(1.35, 1.45, 1.50) : shine > 0.955 ? lerp(result, half3(0.45, 0.85, 1.0), 0.5) : result;
                // A thin dark line closes the foam.
                half3 white = half3(0.86, 0.96, 1.0) * lerp(light, half3(1, 1, 1), 0.6);
                result = foam > 0.60 ? (foam > 0.72 ? white : white * half3(0.60, 0.80, 0.92)) : foam > 0.56 ? color * 0.20 : result;
                return lerp(result, _OutlineColor.rgb, skin * step(facing, 0.13));
            }

            /// Threads of air. They run from the tail to the head, break and come back: nothing is closed or shiny, unlike water.
            half3 Wind(Varyings input, half3 color, half3 light)
            {
                float along = input.uvAndFog.x;
                float border = 1.0 - abs(input.color.a * 2.0 - 1.0);
                float seed = round(input.uvAndFog.y * 64.0);
                float run = along * (input.uvAndFog.y - 2.0) - _Time.y * 5.5;
                float threads = ArenaNoise(float3(run * 0.9, input.color.a * 5.5, seed)) * 0.55
                    + ArenaNoise(float3(run * 1.9, input.color.a * 19.0, seed + 9.0)) * 0.45;
                float ends = smoothstep(0.0, 0.40, along) * (1.0 - smoothstep(0.80, 1.0, along));
                float body = threads - 1.02 + 0.34 * smoothstep(0.0, 0.55, border) + 0.34 * ends - _Dissolve * 0.9;
                clip(body);
                // A soft ink, because hard lines would weigh it down.
                half3 tone = color * lerp(light, half3(1, 1, 1), 0.55);
                return body < 0.035 ? lerp(_OutlineColor.rgb, tone, 0.30) : body < 0.12 ? tone * 0.72 : body < 0.27 ? tone : lerp(tone, half3(1, 1, 1), 0.6) * 1.15;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 normal = normalize(input.normalWS);
                half lit = ArenaSunlight(sun, input.positionWS, step(0.1h, dot(normal, sun.direction)));
                half3 ambient = ArenaAmbient(_ShadowTint.rgb, ArenaBounceTint(_ShadowTint.rgb), normal.y, 0);
                half3 light = lerp(ambient, half3(1, 1, 1), lit) * sun.color + ArenaLamps(input.positionWS, normal) * 1.6h;
                half3 color = SRGBToLinear(input.color.rgb) * _BaseColor.rgb;
                // Never choose with "?": HLSL runs every side of it, so the holes of one material would open in all the others.
                half3 result;
                if (input.uvAndFog.y < 0.25) result = Solid(input, color, light);
                else if (input.uvAndFog.y < 1.5) result = Torn(input, color, light);
                else if (input.uvAndFog.y < 1.95) result = Water(input, color, light, sun.direction);
                else result = Wind(input, color, light);
                // Soft on the faces, stronger where the shape turns away.
                half turned = 1.0h - abs(dot(normal, GetWorldSpaceNormalizeViewDir(input.positionWS)));
                result = lerp(result, _HighlightColor.rgb, _Highlight * (0.06h + 0.20h * step(0.62h, turned)));
                return half4(ArenaFog(result, input.positionWS, input.uvAndFog.z, sun), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
                float4 metersOSAndKind : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float thickness = clamp(distance(position, GetCameraPositionWS()) * _OutlineWidth, 0.004, 0.03) * (1 + _Highlight);
                // Glowing parts have no ink around them. For water alpha is the direction of the flow.
                position += TransformObjectToWorldNormal(input.normalOS) * thickness * (input.uv.y > 1.6 ? 1 : 1 - input.color.a);
                output.positionCS = TransformWorldToHClip(position);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.metersOSAndKind = float4(MetersOS(input.positionOS.xyz), input.uv.y);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // Smoke, fire and wind draw their own ink.
                clip(IsClosed(input.metersOSAndKind.w) - 0.5);
                ClipSolid(input.metersOSAndKind.xyz, _Dissolve);
                return half4(MixFog(lerp(_OutlineColor.rgb, _HighlightColor.rgb, _Highlight), input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 Vertex(Attributes input) : SV_POSITION
            {
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                float4 shadow = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, _LightDirection)));
                // Smoke and fire give no shadow: every corner in the same place draws nothing.
                return IsClosed(input.uv.y) > 0.5 ? shadow : float4(0, 0, 0, 1);
            }

            half4 Fragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Vertex(Attributes input) : SV_POSITION
            {
                // The torn border is not known here, so smoke and fire stay out of the depth texture.
                return IsClosed(input.uv.y) > 0.5 ? TransformObjectToHClip(input.positionOS.xyz) : float4(0, 0, 0, 1);
            }

            half4 Fragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
