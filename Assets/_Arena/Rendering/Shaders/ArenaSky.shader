// The sky of an arena, painted like the rest: flat bands, clouds with one hard shade, no photographic noise.
Shader "Arena/Sky"
{
    Properties
    {
        _Horizon ("Orizzonte, come la nebbia della scena", Color) = (0.93, 0.78, 0.62, 1)
        _Middle ("Fascia centrale", Color) = (0.55, 0.72, 0.74, 1)
        _Zenith ("Alto", Color) = (0.20, 0.38, 0.52, 1)
        _CloudLit ("Nuvole al sole", Color) = (1, 0.93, 0.82, 1)
        _CloudShade ("Nuvole in ombra", Color) = (0.62, 0.60, 0.70, 1)
        [HDR] _SunColor ("Sole", Color) = (1.6, 1.15, 0.7, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fragment _ _ARENA_PLAIN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArenaStyle.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon;
                half4 _Middle;
                half4 _Zenith;
                half4 _CloudLit;
                half4 _CloudShade;
                half4 _SunColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 color = ArenaSky(
                    normalize(input.direction), _MainLightPosition.xyz, _Time.y,
                    _Horizon.rgb, _Middle.rgb, _Zenith.rgb, _CloudLit.rgb, _CloudShade.rgb, _SunColor.rgb);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
