// Explosions, trails and sparks of fire, drawn by EffectFlames.
// Without a sheet a particle is a spark: a thin line of heat.
Shader "Arena/FireParticles"
{
    Properties
    {
        [NoScaleOffset] _Sheet ("Fotogrammi", 2D) = "white" {}
        _Energy ("Calore", Range(0, 4)) = 1.15
        _Pull ("Avanti nella profondità, in metri", Range(0, 2)) = 0.3
        [Toggle] _Spark ("Scintilla, senza fotogrammi", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FireParticles"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArenaFire.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Energy;
                float _Pull;
                half _Spark;
            CBUFFER_END

            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);

            struct Attributes
            {
                float4 positionOS : POSITION;
                // r: heat. a: cover.
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float blend : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                half3 data : TEXCOORD1;
                half3 light : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = ArenaPulledDepth(TransformObjectToWorld(input.positionOS.xyz), _Pull);
                output.uv = input.uv;
                output.data = half3(input.blend, input.color.r * _Energy, input.color.a);
                output.light = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * 0.4h;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half2 middle = 1.0h - abs(input.uv.xy * 2.0h - 1.0h);
                half4 spark = half4(ArenaHeat(input.data.y * 4.0h * saturate(middle.y * 1.6h) * saturate(middle.x * 2.0h)) * input.data.z, 0);
                half4 sheet = lerp(SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.xy), SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.zw), input.data.x);
                return lerp(ArenaFireColor(sheet, input.data.y, input.data.z, input.light), spark, _Spark);
            }
            ENDHLSL
        }
    }
}
