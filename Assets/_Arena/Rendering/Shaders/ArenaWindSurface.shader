// Funnels, sleeves, blades and threads of air: soft streaks that run over a mesh. UV0 goes with the current along U.
// Vertex color: r how much it covers, g 1 dust of the ground and 0 mist, b moves the pattern, a 1 for a thread without holes.
Shader "Arena/WindSurface"
{
    Properties
    {
        // R: streaks along U. G: wide clouds. From Tools/Texture/vento.py.
        [NoScaleOffset] _FlowMap ("Corrente", 2D) = "gray" {}
        _FlowSpeed ("Corrente, disegni al secondo", Range(-8, 8)) = 0.6
        _Density ("Densità", Range(0, 3)) = 1
        _Edge ("Morbidezza dei bordi", Range(0.02, 1)) = 0.7
        _Rim ("Si vede solo di taglio, come una bolla", Range(0, 1)) = 0
        _Dust ("Polvere", Color) = (0.75, 0.69, 0.61, 1)
        _Mist ("Foschia", Color) = (0.83, 0.87, 0.86, 1)
        [HideInInspector] _Dissolve ("Dissolvenza", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "ArenaWind.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _FlowSpeed;
            half _Density;
            half _Edge;
            half _Rim;
            half4 _Dust;
            half4 _Mist;
            half _Dissolve;
        CBUFFER_END

        TEXTURE2D(_FlowMap);
        SAMPLER(sampler_FlowMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half4 normalWS : TEXCOORD1;
            float4 uv : TEXCOORD2;
            half4 color : TEXCOORD3;
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            // The light and the shadow change slowly along the mesh: once for vertex is enough.
            Light sun = GetMainLight(TransformWorldToShadowCoord(output.positionWS));
            output.normalWS = half4(TransformObjectToWorldNormal(input.normalOS), sun.shadowAttenuation);
            // Two layers at different speeds. The time is cut to a turn so that it stays precise.
            output.uv.xy = input.uv + float2(input.color.b - frac(_Time.y * _FlowSpeed), input.color.b * 2.0);
            output.uv.zw = input.uv * 2.0 + float2(input.color.b * 3.0 - frac(_Time.y * _FlowSpeed * 1.5), input.color.b);
            output.color = input.color;
            return output;
        }

        half4 Fragment(Varyings input) : SV_Target
        {
            half2 large = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, input.uv.xy).rg;
            half fine = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, input.uv.zw).r;
            half carried = large.r * 0.45h + fine * 0.25h + large.g * 0.45h;
            half streaks = smoothstep(0.42h, 0.80h, carried);
            streaks = lerp(streaks, 0.35h + 0.65h * streaks, input.color.a);

            half3 normal = normalize(input.normalWS.xyz);
            half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
            half across = abs(dot(normal, view));
            half soft = lerp(smoothstep(0.0h, _Edge, across), saturate(1.0h - across) * smoothstep(0.0h, 0.45h, across) * 1.4h, _Rim);

            half alpha = streaks * _Density * input.color.r * soft * ArenaWindNear(input.positionCS.w);
            alpha *= 1.0h - smoothstep(0.0h, 0.4h, _Dissolve * 1.4h - carried);
            alpha = min(alpha, 0.88h);
            clip(alpha - 0.004h);

            half facing = saturate(dot(normal, _MainLightPosition.xyz) * 0.5h + 0.5h);
            half3 light = ArenaWindLight(facing, saturate(carried * 1.5h - 0.35h), _MainLightColor.rgb * input.normalWS.w);
            return half4(lerp(_Mist.rgb, _Dust.rgb, input.color.g) * light, alpha);
        }
        ENDHLSL

        // The far side of a funnel first, then the near one: together they would cover each other at random.
        Pass
        {
            Name "WindFar"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            ENDHLSL
        }

        // The near side.
        Pass
        {
            Name "WindNear"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            ENDHLSL
        }
    }
}
