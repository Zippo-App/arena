// Broken rock raised, thrown and crushed by the mage of the earth: the same stone of the arena, lit like it.
// The shapes come from Tools/Blender/rocce.py, which explains colors and UVs. It works on whole shapes and on the chips of EffectParticles.
Shader "Arena/Rock"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Colore", 2D) = "grey" {}
        [NoScaleOffset] [Normal] _BumpMap ("Rilievo", 2D) = "bump" {}
        _BumpScale ("Forza del rilievo", Range(0, 3)) = 1.4
        _BaseColor ("Tinta della roccia", Color) = (1, 0.98, 0.97, 1)
        _Soil ("Terra attaccata", Color) = (0.36, 0.29, 0.21, 1)
        _Amber ("Luce nelle crepe", Range(0, 6)) = 2.2
        [HideInInspector] _Dissolve ("Scomparsa", Range(0, 1)) = 0
        [HideInInspector] _Highlight ("Evidenziata perché si può scagliare", Range(0, 1)) = 0
        _HighlightColor ("Colore dell'evidenziazione", Color) = (0.95, 0.72, 0.36, 1)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "ArenaStyle.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _Soil;
        half4 _HighlightColor;
        half _BumpScale;
        half _Amber;
        half _Dissolve;
        half _Highlight;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        // r: where the amber cracks open, g: soil, b: light that reaches the point.
        half4 color : COLOR;
        float2 uv : TEXCOORD0;
    };

    /// It crumbles in pieces.
    void ArenaCrumble(float2 uv)
    {
        clip(ArenaClouds(float3(uv * 6.0, 2.0)) * 0.8 + 0.12 - _Dissolve * 1.01);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Rock"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uvAndFog : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uvAndFog = float3(input.uv, ComputeFogFactor(output.positionCS.z));
                return output;
            }

            /// The relief without tangents: the directions of the texture are read from the screen.
            half3 Relief(half3 normal, float3 position, float2 uv)
            {
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                float3 dx = ddx(position), dy = ddy(position);
                float2 ux = ddx(uv), uy = ddy(uv);
                float3 acrossY = cross(dy, normal), acrossX = cross(normal, dx);
                float3 right = acrossY * ux.x + acrossX * uy.x;
                float3 up = acrossY * ux.y + acrossX * uy.y;
                float size = rsqrt(max(max(dot(right, right), dot(up, up)), 1e-20));
                // The order of the rows on the screen changes with the graphics API.
                size *= dot(cross(dx, dy), normal) < 0.0 ? -1.0 : 1.0;
                return normalize(right * (size * bump.x) + up * (size * bump.y) + normal * bump.z);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = input.uvAndFog.xy;
                ArenaCrumble(uv);
                half3 face = normalize(input.normalWS);
                half3 normal = Relief(face, input.positionWS, uv);

                half3 stone = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half grain = dot(stone, half3(0.3h, 0.6h, 0.1h));
                // Soil lies on what looks up and in the hollows, and goes away in patches.
                half soil = smoothstep(0.45h, 0.85h, input.color.g * 0.8h + saturate(face.y) * 0.25h + (ArenaClouds(float3(uv * 3.0, 7.0)) - 0.5h) * 0.9h);
                half3 color = lerp(stone * _BaseColor.rgb, _Soil.rgb * (0.55h + grain), soil * 0.85h);

                half open = lerp(0.35h, 1.0h, input.color.b);
                // Where no light arrives, as at the bottom of a crack, there is only the dark.
                open *= smoothstep(0.0h, 0.30h, input.color.b);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 light = sun.color * (saturate(dot(normal, sun.direction)) * sun.shadowAttenuation * open);
                light += SampleSH(normal) * open;
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint index = 0u; index < count; index++)
                {
                    Light lamp = GetAdditionalLight(index, input.positionWS);
                    light += lamp.color * (lamp.distanceAttenuation * saturate(dot(normal, lamp.direction)));
                }
                #endif
                half3 result = color * light;

                // A few thin cracks with amber inside. It is rock, not lava.
                half veins = input.color.r * smoothstep(0.54h, 0.66h, ArenaClouds(float3(uv * 1.3, 11.0)));
                UNITY_BRANCH
                if (veins > 0.0h)
                {
                    float2 bent = uv * 2.1 + (ArenaNoise(float3(uv * 6.0, 4.0)) - 0.5) * 0.35;
                    float crack = ArenaCracks(float3(bent, 3.5));
                    result *= 1.0h - 0.7h * veins * (1.0h - smoothstep(0.012h, 0.045h, crack));
                    result += half3(1.0h, 0.36h, 0.05h) * (_Amber * veins * (1.0h - smoothstep(0.003h, 0.014h, crack)));
                }

                half turned = 1.0h - saturate(dot(normal, GetWorldSpaceNormalizeViewDir(input.positionWS)));
                result += _HighlightColor.rgb * (_Highlight * (0.09h + 0.75h * turned * turned));
                return half4(MixFog(result, input.uvAndFog.z), 1);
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, _LightDirection)));
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                ArenaCrumble(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                ArenaCrumble(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                ArenaCrumble(input.uv);
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
