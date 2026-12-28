// Shallow water that runs. The mesh says where it goes and how close the shore is: see ArtSource/Blender/ENV_Rovine.
Shader "Arena/River"
{
    Properties
    {
        _Shallow ("Acqua bassa", Color) = (0.30, 0.36, 0.30, 1)
        _Deep ("Acqua più fonda", Color) = (0.07, 0.15, 0.15, 1)
        _Foam ("Schiuma", Color) = (0.86, 0.90, 0.90, 1)
        [NoScaleOffset] [Normal] _WaveMap ("Onde", 2D) = "bump" {}
        [NoScaleOffset] _NoiseMap ("Rumore", 2D) = "gray" {}
        _WaveMeters ("Larghezza delle onde in metri", Range(0.5, 6)) = 2.4
        _WaveStrength ("Altezza delle onde", Range(0, 2)) = 0.55
        _FlowSpeed ("Corrente, metri al secondo", Range(0, 4)) = 1.1
        _Mirror ("Riflesso del cielo", Range(0, 1)) = 0.75
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }

        Pass
        {
            Name "River"
            Tags { "LightMode" = "UniversalForward" }
            // The color already holds its alpha, so that reflections stay bright where the water is clear.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                half4 _Foam;
                float _WaveMeters;
                half _WaveStrength;
                float _FlowSpeed;
                half _Mirror;
            CBUFFER_END

            TEXTURE2D(_WaveMap);
            SAMPLER(sampler_WaveMap);
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                // Where the water goes, on x and z.
                float2 flow : TEXCOORD0;
                // x: 0 on the shore, 1 in the middle. y: how much the water is broken by a fall.
                float2 place : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 data : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.data = float4(input.flow, input.place);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                const float phaseSeconds = 1.6;
                float2 flow = input.data.xy * _FlowSpeed;
                half shore = saturate(input.data.z);
                half broken = saturate(input.data.w);

                // Two copies of the waves run with the current and take turns, so that no one is seen going back.
                float first = frac(_Time.y / phaseSeconds);
                float second = frac(_Time.y / phaseSeconds + 0.5);
                half turn = abs(first * 2.0 - 1.0);
                float2 here = input.positionWS.xz - flow * first * phaseSeconds;
                float2 there = input.positionWS.xz - flow * second * phaseSeconds + 7.3;
                half strength = _WaveStrength * (1.0h + broken * 1.5h);
                half3 wave = lerp(
                    UnpackNormalScale(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, here / _WaveMeters), strength),
                    UnpackNormalScale(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, there / _WaveMeters), strength), turn);
                half noise = lerp(
                    SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, here * 0.45).r,
                    SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, there * 0.45).r, turn);
                half3 normal = normalize(half3(wave.x, wave.z, wave.y));

                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 sunlight = sun.color * sun.shadowAttenuation;
                half3 ambient = SampleSH(half3(0, 1, 0));

                half facing = saturate(dot(normal, view));
                half mirror = 0.03h + 0.97h * pow(1.0h - facing, 5.0h);
                half3 bounced = reflect(-view, normal);
                bounced.y = abs(bounced.y);
                half3 sky = DecodeHDREnvironment(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, bounced, 1.0), unity_SpecCube0_HDR);
                half3 halfway = normalize(view + sun.direction);
                half3 glint = sunlight * pow(saturate(dot(normal, halfway)), 260.0h) * 3.0h;

                half3 body = lerp(_Shallow.rgb, _Deep.rgb, shore) * (ambient + sunlight * saturate(sun.direction.y));
                half bodyAlpha = lerp(0.30h, 0.72h, shore);

                // A thin broken line on the shore, and white water under the fall.
                half border = (1.0h - smoothstep(0.03h, 0.20h, shore)) * smoothstep(0.50h, 0.68h, noise) * 0.55h;
                half white = saturate(border + smoothstep(1.0h - broken, 1.25h - broken, noise + 0.12h) * saturate(broken * 2.0h));
                half3 foam = _Foam.rgb * (ambient + sunlight * 0.55h);

                half3 color = body * bodyAlpha + sky * mirror * _Mirror + glint;
                half alpha = saturate(bodyAlpha + mirror * _Mirror);
                color = lerp(color, foam, white);
                alpha = lerp(alpha, 0.95h, white);
                return half4(MixFogColor(color, unity_FogColor.rgb * alpha, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
