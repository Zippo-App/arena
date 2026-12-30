// Puffs of dust and leaves, drawn by EffectFlames. The sheets already know the light from three sides.
Shader "Arena/WindParticles"
{
    Properties
    {
        // R, G, B: light from the right, from the left and from above, multiplied by the cover. A: cover. From Tools/Texture/vento.py.
        [NoScaleOffset] _Sheet ("Fotogrammi", 2D) = "black" {}
        _Color ("Colore", Color) = (0.75, 0.69, 0.61, 1)
        _Cover ("Quanto copre", Range(0, 1)) = 0.5
        _Pull ("Avanti nella profondità, in metri", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WindParticles"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArenaFire.hlsl"
            #include "ArenaWind.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Cover;
                float _Pull;
            CBUFFER_END

            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);

            struct Attributes
            {
                float4 positionOS : POSITION;
                // a: cover.
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float blend : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 data : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = ArenaPulledDepth(output.positionWS, _Pull);
                output.uv = input.uv;
                Light sun = GetMainLight(TransformWorldToShadowCoord(output.positionWS));
                output.data = half4(input.blend, input.color.a * _Cover, sun.shadowAttenuation, 0);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 sheet = lerp(SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.xy), SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.zw), input.data.x);
                half cover = input.data.y * ArenaWindNear(input.positionCS.w);
                clip(sheet.a * cover - 0.004h);

                // The card is turned at random: its own axes say from which side the sun comes.
                float3 dx = ddx(input.positionWS), dy = ddy(input.positionWS);
                float2 ux = ddx(input.uv.xy), uy = ddy(input.uv.xy);
                half side = sign(ux.x * uy.y - ux.y * uy.x);
                half toRight = dot(normalize(dx * uy.y - dy * ux.y), _MainLightPosition.xyz) * side;
                half toUp = dot(normalize(dy * ux.x - dx * uy.x), _MainLightPosition.xyz) * side;
                half lit = sheet.r * saturate(toRight) + sheet.g * saturate(-toRight) + sheet.b * max(toUp, 0.15h);

                half3 sky = SampleSH(half3(0, 1, 0)) * 0.75h + SampleSH(half3(0, 0, 0)) * 0.25h;
                half3 color = _Color.rgb * (sky * sheet.a * 1.1h + _MainLightColor.rgb * (lit * input.data.z * 0.62h));
                return half4(color, sheet.a) * cover;
            }
            ENDHLSL
        }
    }
}
