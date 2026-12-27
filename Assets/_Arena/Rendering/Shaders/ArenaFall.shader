// Water that falls, and the mist where it lands.
Shader "Arena/Fall"
{
    Properties
    {
        _Thin ("Acqua sottile", Color) = (0.42, 0.52, 0.54, 1)
        _White ("Acqua bianca", Color) = (0.90, 0.94, 0.95, 1)
        [NoScaleOffset] _NoiseMap ("Rumore", 2D) = "gray" {}
        _Speed ("Velocità, metri al secondo", Range(0, 12)) = 5.5
        _Mist ("Densità della nebbia", Range(0, 1)) = 0.34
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
                // The sheet: meters across and meters down. The mist: 0 to 1.
                float2 uv : TEXCOORD0;
                // x: 0 to 1 across the sheet, or a seed for the mist. y: 0 sheet, 1 mist.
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
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.data = float4(input.uv, input.kind);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 light = SampleSH(half3(0, 1, 0)) + sun.color * sun.shadowAttenuation * 0.5h;
                float2 uv = input.data.xy;
                half alpha;
                half3 color;
                if (input.data.w > 0.5)
                {
                    half drift = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv * 0.35 + float2(input.data.z, input.data.z * 3.7 - _Time.y * 0.07)).r;
                    half away = length(uv * 2.0 - 1.0);
                    alpha = saturate(1.0h - away) * smoothstep(0.25h, 0.75h, drift) * _Mist;
                    color = _White.rgb;
                }
                else
                {
                    float down = uv.y - _Time.y * _Speed;
                    half wide = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, float2(uv.x * 0.42, down * 0.055)).r;
                    half fine = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, float2(uv.x * 1.15 + 0.37, down * 0.12)).r;
                    half body = saturate((wide * 0.55h + fine * 0.45h - 0.28h) * 2.3h);
                    half border = min(input.data.z, 1.0 - input.data.z) * 2.0;
                    alpha = saturate(0.40h + body * 0.75h) * smoothstep(0.0h, 0.45h, border + (fine - 0.5h) * 0.5h);
                    color = lerp(_Thin.rgb, _White.rgb, body);
                }
                color *= light * alpha;
                return half4(MixFogColor(color, unity_FogColor.rgb * alpha, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
