// The fire of the braziers: three crossed cards, each with its own seed.
Shader "Arena/Flame"
{
    Properties
    {
        [HDR] _Core ("Cuore", Color) = (3.4, 2.0, 0.75, 1)
        [HDR] _Edge ("Bordo", Color) = (2.0, 0.42, 0.06, 1)
        [NoScaleOffset] _NoiseMap ("Rumore", 2D) = "gray" {}
        _Speed ("Velocità", Range(0, 3)) = 0.95
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Core;
                half4 _Edge;
                float _Speed;
            CBUFFER_END

            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                // x: seed. y: size of the brazier.
                float2 kind : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 data : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.data = float3(input.uv, input.kind.x);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = input.data.xy;
                float seed = input.data.z * 5.3;
                float rise = _Time.y * _Speed;
                half slow = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, float2(uv.x * 0.42 + seed, uv.y * 0.36 - rise * 0.55 + seed)).r;
                half quick = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, float2(uv.x * 0.95 - seed, uv.y * 0.70 - rise)).r;
                half side = abs(uv.x - 0.5h) * 2.0h;
                half heat = 1.12h - side * 1.2h - uv.y * 1.25h + (slow * 0.6h + quick * 0.4h - 0.5h) * 1.7h * (0.25h + uv.y);
                half alpha = saturate(heat * 2.6h) * smoothstep(0.0h, 0.08h, uv.y) * smoothstep(0.98h, 0.45h, uv.y + (quick - 0.5h) * 0.25h) * smoothstep(1.0h, 0.82h, side);
                // A card seen from its side is a line: it fades and leaves the others.
                half facing = abs(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                alpha *= smoothstep(0.05h, 0.55h, facing);
                half3 color = lerp(_Edge.rgb, _Core.rgb, smoothstep(0.25h, 0.95h, heat));
                return half4(color * alpha, alpha * 0.55h);
            }
            ENDHLSL
        }
    }
}
