// Flat colors, one hard shadow, a colored rim and an ink outline.
Shader "Arena/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colore", 2D) = "white" {}
        [MainColor] _BaseColor ("Tinta", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _EmissionMap ("Luci", 2D) = "black" {}
        [HDR] _EmissionColor ("Intensità delle luci", Color) = (2, 2, 2, 1)
        _ShadowTint ("Colore dell'ombra", Color) = (0.68, 0.65, 0.77, 1)
        _ShadowEdge ("Inizio dell'ombra", Range(-1, 1)) = 0.12
        _RimColor ("Luce sul bordo", Color) = (0.7, 0.93, 0.87, 1)
        _RimWidth ("Larghezza della luce sul bordo", Range(0, 1)) = 0.3
        [HideInInspector] _Flash ("Lampo quando subisce un colpo", Range(0, 1)) = 0
        _OutlineColor ("Contorno", Color) = (0.05, 0.03, 0.06, 1)
        _OutlineWidth ("Spessore del contorno", Range(0, 0.01)) = 0.0021
    }

    HLSLINCLUDE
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
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArenaLighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 toCamera = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                half facing = dot(normal, sun.direction);
                half lit = ArenaSunlight(sun, input.positionWS, smoothstep(_ShadowEdge - 0.02h, _ShadowEdge + 0.02h, facing));
                half3 lamps = ArenaLamps(input.positionWS, normal);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 ambient = ArenaAmbient(_ShadowTint.rgb, ArenaBounceTint(_ShadowTint.rgb), normal.y, 0) * 1.1h;
                half3 color = albedo * (lerp(ambient, half3(1, 1, 1), lit) * sun.color + lamps * 1.6h);

                // The border takes the sun on one side and the sky on the other, so a character never melts into the scenery.
                half rim = step(1.0h - _RimWidth, 1.0h - saturate(dot(normal, toCamera))) * _RimColor.a;
                half inSun = step(0.0h, facing);
                half3 rimColor = lerp(_RimColor.rgb * 0.55h, sun.color * 0.9h, inSun * lerp(0.35h, 1.0h, lit));
                color = lerp(color, rimColor + lamps * 0.8h, rim * lerp(0.34h, 0.62h, inSun));

                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
                color = lerp(color, half3(2.2, 2.2, 2.2), _Flash);
                return half4(ArenaFog(color, input.positionWS, input.fog, sun), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            // Drawn by the pipeline in addition to the pass above.
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                // About the same thickness on screen at every distance, within limits.
                float thickness = clamp(distance(position, GetCameraPositionWS()) * _OutlineWidth, 0.004, 0.03);
                position += TransformObjectToWorldNormal(input.normalOS) * thickness * step(0.00001, _OutlineWidth);
                output.positionCS = TransformWorldToHClip(position);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fog), 1);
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 Vertex(Attributes input) : SV_POSITION
            {
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, _LightDirection)));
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

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Vertex(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 Fragment() : SV_Target
            {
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
