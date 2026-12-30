// Splashes, jets and drops, drawn by EffectFlames. Every pixel has its own normal, so they catch the light like water.
Shader "Arena/WaterParticles"
{
    Properties
    {
        // R, G: normal on the card, B: foam, both multiplied by the cover. A: cover. From Tools/Texture/acqua.py.
        [NoScaleOffset] _Sheet ("Fotogrammi", 2D) = "black" {}
        _Foam ("Schiuma", Range(0, 3)) = 1.15
        _Meters ("Spessore, in metri", Range(0, 2)) = 0.4
        _Bend ("Quanto piega ciò che c'è dietro", Range(0, 0.5)) = 0.12
        _Pull ("Avanti nella profondità, in metri", Range(0, 2)) = 0.3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WaterParticles"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArenaFire.hlsl"
            #include "ArenaWater.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Foam;
                half _Meters;
                half _Bend;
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
                // One shadow for the whole card: a drop is too small to be cut by one.
                Light sun = GetMainLight(TransformWorldToShadowCoord(output.positionWS));
                output.data = half4(input.blend, input.color.a, sun.shadowAttenuation, 0);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 sheet = lerp(SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.xy), SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.zw), input.data.x);
                half alpha = sheet.a * input.data.y;
                clip(alpha - 0.004h);

                // The card may be turned or stretched: its own axes on the screen say where the normal points.
                float3 dx = ddx(input.positionWS), dy = ddy(input.positionWS);
                float2 ux = ddx(input.uv.xy), uy = ddy(input.uv.xy);
                half3 right = normalize(dx * uy.y - dy * ux.y);
                half3 up = normalize(dy * ux.x - dx * uy.x);
                half side = sign(ux.x * uy.y - ux.y * uy.x);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // The sheet holds everything already multiplied by the cover, so that small frames do not get dark edges.
                half whole = 1.0h / max(sheet.a, 0.04h);
                half2 flat = clamp((sheet.rg * 2.0h - 1.0h) * whole, -0.97h, 0.97h);
                half3 normal = normalize((right * flat.x + up * flat.y) * side + view * sqrt(saturate(1.0h - dot(flat, flat))));

                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                half away = max(input.positionCS.w, 0.5);
                half3 sunlight = _MainLightColor.rgb * input.data.z;
                half3 color = ArenaWaterColor(normal, view, screen, _Bend / away, _Meters * sheet.a, saturate(sheet.b * whole * _Foam), 0.85h, sunlight, _MainLightPosition.xyz);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
