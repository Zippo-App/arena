// Arenas: flat colors from the vertices, worn like the armor of the characters. Alpha 1 glows, alpha 0 is lit.
Shader "Arena/Flat"
{
    Properties
    {
        [MainColor] _BaseColor ("Tinta", Color) = (1, 1, 1, 1)
        _Glow ("Intensità delle parti luminose", Range(0, 6)) = 1.6
        _ShadowTint ("Colore dell'ombra", Color) = (0.68, 0.65, 0.77, 1)
        _Wear ("Usura", Range(0, 1)) = 0.8
        _Wind ("Vento, solo per le foglie", Range(0, 0.2)) = 0
        _Translucency ("Luce che attraversa le foglie", Range(0, 1)) = 0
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
        half _Glow;
        half _Wear;
        half _Translucency;
        float _Wind;
        float _OutlineWidth;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        half4 color : COLOR;
        // How closed the place is, 0 open. Written by Tools/Blender/occlusione.py, missing on small props.
        float2 uv : TEXCOORD0;
    };

    /// Every pass moves the leaves in the same way, or shadow and ink would detach from them.
    float3 PositionWS(float3 positionOS)
    {
        float3 position = TransformObjectToWorld(positionOS);
        return _Wind > 0.0 ? ArenaWind(position, _Time.y, _Wind) : position;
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArenaLighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                half3 normalWS : TEXCOORD0;
                half fog : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half closed : TEXCOORD3;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = PositionWS(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.closed = input.uv.x;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 normal = normalize(input.normalWS);
                half towardsSun = dot(normal, sun.direction);
                // A leaf seen against the sun glows.
                half through = _Translucency * step(towardsSun, 0.1h) * step(-0.85h, towardsSun);
                half lit = ArenaSunlight(sun, input.positionWS, max(step(0.1h, towardsSun), through));

                half3 color = SRGBToLinear(input.color.rgb) * _BaseColor.rgb;
                half3 worn = ArenaWear(color, input.positionWS, distance(input.positionWS, GetCameraPositionWS()), _Wear);
                half3 ambient = ArenaAmbient(_ShadowTint.rgb, ArenaBounceTint(_ShadowTint.rgb), normal.y, input.closed);
                half inCorner = 1.0h - saturate(input.closed - 0.5h) * 0.3h;
                half3 solid = worn * (lerp(ambient, half3(1, 1, 1), lit * inCorner) * sun.color + ArenaLamps(input.positionWS, normal) * 1.6h);
                solid += color * half3(0.55, 0.62, 0.12) * through * lit * sun.color * 0.5h;
                half3 result = lerp(solid, color * _Glow, input.color.a);
                return half4(ArenaFog(result, input.positionWS, input.fog, sun), 1);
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
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 position = PositionWS(input.positionOS.xyz);
                float thickness = clamp(distance(position, GetCameraPositionWS()) * _OutlineWidth, 0.004, 0.03);
                // Glowing parts have no ink around them.
                position += TransformObjectToWorldNormal(input.normalOS) * thickness * (1 - input.color.a);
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

            float4 Vertex(Attributes input) : SV_POSITION
            {
                float3 position = PositionWS(input.positionOS.xyz);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Vertex(Attributes input) : SV_POSITION
            {
                return TransformWorldToHClip(PositionWS(input.positionOS.xyz));
            }

            half4 Fragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
