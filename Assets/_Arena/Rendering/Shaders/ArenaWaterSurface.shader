// Waves, columns, whips and bubbles: a mesh of water. UV0 runs along the current, in meters.
// Vertex color: r foam, g thickness over 2 meters, b 0 on an open edge and 1 inside, a how much it sways.
Shader "Arena/WaterSurface"
{
    Properties
    {
        // R, G: normal, with V along the current. B: web of foam. A: streaks.
        [NoScaleOffset] _FlowMap ("Corrente", 2D) = "gray" {}
        _FlowSpeed ("Corrente, metri al secondo", Range(-20, 20)) = 5
        _FlowTiles ("Disegno per metro, di lato e lungo la corrente", Vector) = (0.30, 0.17, 0, 0)
        _Ripples ("Increspature", Range(0, 2)) = 1
        _Foam ("Schiuma", Range(0, 2)) = 1
        _Bend ("Quanto piega ciò che c'è dietro", Range(0, 0.5)) = 0.1
        _Sway ("Ondeggiamento, in metri", Range(0, 0.5)) = 0.06
        [HideInInspector] _Dissolve ("Dissolvenza", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WaterSurface"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            // It hides its own far side: what is behind arrives from the copy of the scene.
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ArenaWater.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FlowTiles;
                float _FlowSpeed;
                half _Ripples;
                half _Foam;
                half _Bend;
                float _Sway;
                half _Dissolve;
            CBUFFER_END

            TEXTURE2D(_FlowMap);
            SAMPLER(sampler_FlowMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 color : TEXCOORD4;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                float time = _Time.y * 6.0;
                float wave = sin(input.uv.x * 2.7 + time) * 0.5 + sin(input.uv.x * 6.1 - input.uv.y * 2.3 + time * 1.7) * 0.3 + sin(input.uv.y * 9.0 - input.uv.x * 1.3 + time * 2.3) * 0.2;
                output.positionWS = position + output.normalWS * (wave * _Sway * input.color.a);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Flow(float2 uv, float2 tiles, float speed)
            {
                return SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, float2(uv.x * tiles.x, (uv.y + _Time.y * speed) * tiles.y));
            }

            half4 Fragment(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 large = Flow(input.uv, _FlowTiles.xy, _FlowSpeed);
                half4 medium = Flow(input.uv + float2(0.31, 0), _FlowTiles.xy * 2.05, _FlowSpeed * 0.8);
                half4 grain = Flow(input.uv + float2(0.2, 0.4), _FlowTiles.xy * float2(3.2, 3.6), _FlowSpeed * 0.65);
                half4 fine = Flow(input.uv, _FlowTiles.xy * float2(7.7, 11), _FlowSpeed * 0.33);

                // Foam: white where the mesh asks for it, pulled in streaks and broken in grains.
                half web = large.b * 0.75h + medium.b * 0.4h;
                half foam = saturate((input.color.r * (0.45h + web + 0.35h * (medium.a - 0.5h)) - 0.18h) * 1.25h + saturate(web * medium.a * 1.3h - 0.15h) * 0.6h);
                half grains = grain.b * 0.6h + fine.b * 0.5h;
                foam = clamp((foam * (0.42h + 0.95h * grains) + saturate(foam - 0.55h) * 0.45h) * _Foam, 0.0h, 0.95h);

                half2 ripple = ((large.rg - 0.5h) * 1.5h + (medium.rg - 0.5h)) * half2(0.62h, 0.40h) * _Ripples + (half2(grain.r, fine.g) - 0.5h) * 1.1h * foam;
                half3 normal = normalize(input.normalWS);
                half3 side = normalize(input.tangentWS.xyz);
                half3 along = cross(normal, side) * input.tangentWS.w;
                normal = normalize(normal + side * ripple.x + along * ripple.y) * (front ? 1.0h : -1.0h);

                half cover = smoothstep(0.0h, 0.16h, input.color.b + grains * 0.22h - 0.12h) * step(0.001h, input.color.b);
                cover *= 1.0h - smoothstep(0.0h, 0.35h, _Dissolve * 1.35h - grains);
                clip(cover - 0.02h);

                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half away = max(input.positionCS.w, 0.5);
                half meters = input.color.g * 2.0h;
                half3 color = ArenaWaterColor(normal, view, GetNormalizedScreenSpaceUV(input.positionCS), _Bend * min(meters, 1.0h) / away, meters, foam, 0.45h, sun.color * sun.shadowAttenuation, sun.direction);
                return half4(color, cover);
            }
            ENDHLSL
        }
    }
}
