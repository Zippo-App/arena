// Water that falls in strands, the foam where it lands and the mist above it.
Shader "Arena/Fall"
{
    Properties
    {
        _Thin ("Acqua sottile", Color) = (0.20, 0.30, 0.33, 1)
        _White ("Acqua bianca", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _NoiseMap ("Rumore", 2D) = "gray" {}
        _Speed ("Velocità della caduta, 1 = reale", Range(0, 2)) = 1
        _Mist ("Densità della nebbia", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }

        Pass
        {
            Name "Fall"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Thin;
                half4 _White;
                float _Speed;
                half _Mist;
            CBUFFER_END

            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                // The strand: meters across and seconds since it left the rock. The foam: meters
                // from where the water lands. The mist: 0 to 1.
                float2 uv : TEXCOORD0;
                // x: 0 to 1 across the strand, 1 to 0 from the middle of the foam, or a seed for the mist.
                // y: 0 to 0.5 how frayed the strand is, -1 foam, 1 + radius in meters for the mist.
                float2 kind : TEXCOORD1;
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
                if (input.kind.y > 0.5)
                {
                    // The mist always turns to face the camera, but stays upright.
                    float2 corner = (input.uv * 2.0 - 1.0) * (input.kind.y - 1.0);
                    float3 center = output.positionWS - float3(corner, 0);
                    float2 toCamera = normalize(_WorldSpaceCameraPos.xz - center.xz + 1e-4);
                    output.positionWS = center + float3(-toCamera.y * corner.x, corner.y, toCamera.x * corner.x);
                }
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.data = float4(input.uv, input.kind);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // The bias keeps the strands readable from across the arena.
            half Noise(float2 uv)
            {
                return SAMPLE_TEXTURE2D_BIAS(_NoiseMap, sampler_NoiseMap, uv, -0.8).r;
            }

            // The noise without its large dark areas: they would dry up a whole strand at a time.
            half EvenNoise(float2 uv, half evenness)
            {
                return Noise(uv) - (SAMPLE_TEXTURE2D_LOD(_NoiseMap, sampler_NoiseMap, uv, 5).r - 0.5h) * evenness;
            }

            half4 Strand(float2 uv, float across, half fray)
            {
                // Seconds, not meters: the pattern stretches as the water picks up speed.
                float fall = uv.y - _Time.y * _Speed;
                float x = uv.x + (Noise(float2(uv.x * 0.35, fall * 0.25)) - 0.5) * 0.45;
                half strand = EvenNoise(float2(x * 0.9, fall * 0.16), 1.0h);
                half clump = EvenNoise(float2(x * 0.25 + 0.3, fall * 0.45), 0.8h);
                half fine = Noise(float2(x * 2.3 + 0.6, fall * 0.5));
                half water = strand * 0.45h + clump * 0.35h + fine * 0.2h;
                half age = saturate(uv.y);
                half border = saturate(min(across, 1.0 - across) * 2.0);
                half cover = smoothstep(0.0h, 0.14h, water - lerp(0.19h, 0.32h, age) - (1.0h - border) * 0.30h - fray);
                half foam = smoothstep(0.34h, 0.56h, water + age * 0.07h);
                half relief = 1.0h + (strand - EvenNoise(float2(x * 0.9 + 0.02, fall * 0.16), 1.0h)) * 2.2h;
                return half4(lerp(_Thin.rgb, _White.rgb, foam) * relief, cover * lerp(0.45h, 0.97h, foam));
            }

            half4 Foam(float2 uv, half inside)
            {
                float2 local = float2(uv.x - round(uv.x / 5.3) * 5.3, uv.y);
                float2 away = local / max(length(local), 0.2);
                float2 phase = frac(_Time.y * 0.55 + float2(0.0, 0.5));
                half first = Noise(uv * 0.38 - away * phase.x * 0.42);
                half second = Noise(uv * 0.38 + 0.37 - away * phase.y * 0.42);
                half churn = lerp(first, second, abs(phase.x * 2.0 - 1.0));
                // Foam gathers in threads around the bubbles, and closes up only where the water strikes.
                half threads = 1.0h - saturate(abs(churn - 0.5h) * 9.0h);
                half grain = Noise(uv * 1.7 - away * phase.x * 0.25);
                half alpha = smoothstep(0.55h, 0.95h, threads * 0.55h + grain * 0.55h + inside * inside * 0.5h) * smoothstep(0.0h, 0.35h, inside);
                return half4(lerp(_Thin.rgb, _White.rgb, saturate(0.45h + grain * 0.9h)), alpha * 0.9h);
            }

            half4 Mist(float2 uv, float seed, float height)
            {
                float2 drift = float2(seed, seed * 3.7 - _Time.y * 0.09);
                half cloud = Noise(uv * 0.22 + drift) * 0.65h + Noise(uv * 0.6 - drift.yx * 1.6) * 0.35h;
                half disc = saturate(1.0h - length(uv * 2.0 - 1.0));
                // It thins out just above the water instead of being cut by it.
                return half4(_White.rgb, disc * smoothstep(0.3h, 0.7h, cloud) * smoothstep(-0.15, 0.6, height) * _Mist);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 light = SampleSH(half3(0, 1, 0)) * 1.6h + sun.color * sun.shadowAttenuation * 0.5h;
                half4 water = input.data.w > 0.5 ? Mist(input.data.xy, input.data.z, input.positionWS.y)
                    : input.data.w < -0.5 ? Foam(input.data.xy, input.data.z)
                    : Strand(input.data.xy, input.data.z, input.data.w);
                water.rgb *= light * water.a;
                return half4(MixFogColor(water.rgb, unity_FogColor.rgb * water.a, input.fog), water.a);
            }
            ENDHLSL
        }
    }
}
