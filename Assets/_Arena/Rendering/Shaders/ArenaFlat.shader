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
        [Header(Acqua)]
        _WaterHorizon ("Cielo basso riflesso", Color) = (0.90, 0.80, 0.68, 1)
        _WaterZenith ("Cielo alto riflesso", Color) = (0.30, 0.54, 0.66, 1)
        _WaterWall ("Case intorno: raggio e altezza in metri", Vector) = (0, 0, 0, 0)
        _WaterTree ("Albero al centro: tronco, chioma, altezza in metri", Vector) = (0, 0, 0, 0)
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
        half4 _WaterHorizon;
        half4 _WaterZenith;
        float4 _WaterWall;
        float4 _WaterTree;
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
        // x: how closed the place is, 0 open. y: how the point moves, 0 still.
        // Written by Tools/Blender/occlusione.py, missing on small props.
        float2 uv : TEXCOORD0;
    };

    /// Every pass moves the leaves in the same way, or shadow and ink would detach from them.
    float3 PositionWS(float3 positionOS, float kind)
    {
        float3 position = ArenaMove(TransformObjectToWorld(positionOS), kind, _Time.y);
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
            #pragma multi_compile_fragment _ _ARENA_PLAIN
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
                half kind : TEXCOORD4;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = PositionWS(input.positionOS.xyz, input.uv.y);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.closed = input.uv.x;
                output.kind = input.uv.y;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            /// Still water is a mirror with flat borders, water that falls is stripes that run down.
            half3 Water(half3 color, float3 position, half kind, half sunlight, Light sun)
            {
                if (kind > 2.5h)
                {
                    float2 across = float2(dot(position.xz, float2(8.1, 9.7)), position.y * 0.42 + _Time.y * 2.6);
                    half stripe = ArenaNoise(float3(across, 0.0)) * 0.65h + ArenaNoise(float3(across.x * 2.3, across.y * 1.7, 5.0)) * 0.35h;
                    half3 falling = lerp(color * 0.38h, half3(0.72, 0.84, 0.86), smoothstep(0.44h, 0.46h, stripe) * 0.45h + smoothstep(0.58h, 0.60h, stripe) * 0.55h);
                    return falling * lerp(0.62h, 1.0h, sunlight) * sun.color;
                }
                float3 fromCamera = normalize(position - GetCameraPositionWS());
                float2 ripple = float2(ArenaNoise(float3(position.xz * 2.6 + _Time.y * 0.35, _Time.y * 0.3)), ArenaNoise(float3(position.zx * 2.6 - _Time.y * 0.30, _Time.y * 0.3 + 9.0))) - 0.5;
                float3 surface = normalize(float3(ripple.x * 0.07, 1.0, ripple.y * 0.07));
                float3 mirrored = reflect(fromCamera, surface);
                half3 seen = ArenaMirror(position, mirrored, sun.direction, _Time.y, _WaterWall.xy, _WaterTree.xyz, _WaterHorizon.rgb, _WaterZenith.rgb, half3(1.0, 0.92, 0.82));
                half grazing = 0.45h + 0.5h * pow(1.0h - saturate(-fromCamera.y), 2.0h);
                half3 water = lerp(color * 0.35h * lerp(0.6h, 1.0h, sunlight) * sun.color, seen * 1.1h, grazing);
                return water + sun.color * step(0.996h, dot(mirrored, sun.direction)) * sunlight * 2.0h;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 color = SRGBToLinear(input.color.rgb) * _BaseColor.rgb;
                UNITY_BRANCH
                if (input.kind > 1.5h && input.kind < 3.5h)
                {
                    half3 water = Water(color, input.positionWS, input.kind, ArenaSunlight(sun, input.positionWS, 1.0h), sun);
                    return half4(ArenaFog(water, input.positionWS, input.fog, sun), 1);
                }

                half3 normal = normalize(input.normalWS);
                half towardsSun = dot(normal, sun.direction);
                // A leaf seen against the sun glows.
                half through = _Translucency * step(towardsSun, 0.1h) * step(-0.85h, towardsSun);
                half lit = ArenaSunlight(sun, input.positionWS, max(step(0.1h, towardsSun), through));

                // Masses of leaves are not all of one green.
                UNITY_BRANCH
                if (_Translucency >= 0.01h) color *= lerp(half3(0.80, 0.88, 0.92), half3(1.28, 1.14, 0.80), ArenaClouds(input.positionWS * 0.45));
                half3 worn = ArenaWear(color, input.positionWS, distance(input.positionWS, GetCameraPositionWS()), _Wear);
                half3 ambient = ArenaAmbient(_ShadowTint.rgb, ArenaBounceTint(_ShadowTint.rgb), normal.y, input.closed);
                half inCorner = 1.0h - saturate(input.closed - 0.5h) * 0.3h;
                half3 solid = worn * (lerp(ambient, half3(1, 1, 1), lit * inCorner) * sun.color + ArenaLamps(input.positionWS, normal) * 1.6h);
                solid += color * half3(0.55, 0.62, 0.12) * through * lit * sun.color * 0.5h;
                // Kind 4 is a lamp about to break.
                half light = input.kind > 3.5h && input.kind < 5.0h ? lerp(0.35h, 1.0h, step(0.38, ArenaNoise(float3(_Time.y * 5.0, floor(input.positionWS.xz))))) : 1.0h;
                half3 result = lerp(solid, color * _Glow * light, input.color.a);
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
                float3 position = PositionWS(input.positionOS.xyz, input.uv.y);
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
                float3 position = PositionWS(input.positionOS.xyz, input.uv.y);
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
                return TransformWorldToHClip(PositionWS(input.positionOS.xyz, input.uv.y));
            }

            half4 Fragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
