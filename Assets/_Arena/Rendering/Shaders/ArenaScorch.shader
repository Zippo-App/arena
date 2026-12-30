// Burnt ground with embers in the cracks. Its border is the real one of the area that hurts, so it can be read from afar.
Shader "Arena/Scorch"
{
    Properties
    {
        _Embers ("Braci", Range(0, 4)) = 1.4
        _Border ("Bordo acceso", Range(0, 4)) = 1.2
        _Black ("Annerito", Range(0, 1)) = 0.8
        _Pull ("Avanti nella profondità, in metri", Range(0, 1)) = 0.12
        [HideInInspector] _Dissolve ("Scomparsa", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Scorch"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ArenaStyle.hlsl"
            #include "ArenaFire.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Embers;
                half _Border;
                half _Black;
                float _Pull;
                half _Dissolve;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                // From -1 to 1 on the area.
                float2 place : TEXCOORD0;
                // x: 0 round, 1 strip.
                float2 kind : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 data : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = ArenaPulledDepth(output.positionWS, _Pull);
                output.data = float3(input.place, input.kind.x);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half away = lerp(length(input.data.xy), max(abs(input.data.x), abs(input.data.y)), step(0.5, input.data.z));
                float3 place = float3(input.positionWS.x, 0, input.positionWS.z);
                half torn = ArenaClouds(place * 2.1);
                half inside = saturate((1.0h - away) * 14.0h);
                half burnt = inside * saturate(0.35h + (1.0h - away) * 1.2h + (torn - 0.5h) * 1.6h) * (1.0h - _Dissolve);
                // Embers breathe slowly, each part at its own time.
                half alive = 0.55h + 0.45h * sin(_Time.y * 3.0 + torn * 19.0);
                half crack = 1.0h - smoothstep(0.0h, 0.085h, ArenaCracks(place * 2.6 + 4.0));
                half border = inside * smoothstep(0.90h, 0.97h, away) * (0.45h + torn);
                half heat = (crack * burnt * alive * _Embers + border * _Border * saturate(1.0h - _Dissolve * 2.0h));
                return half4(ArenaHeat(heat), saturate(burnt * _Black));
            }
            ENDHLSL
        }
    }
}
