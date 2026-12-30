// The realistic materials of the characters: URP Lit, with the flash of a hit and the line around the enemies.
// The line is a pass that the materials keep off: EnemyOutlines turns it on in copies of them.
Shader "Arena/Mago"
{
    Properties
    {
        // The same properties of Universal Render Pipeline/Lit: its passes are used as they are.
        _WorkflowMode ("Metodo", Float) = 1
        [MainTexture] _BaseMap ("Colore", 2D) = "white" {}
        [MainColor] _BaseColor ("Tinta", Color) = (1, 1, 1, 1)
        _Cutoff ("Taglio della trasparenza", Range(0, 1)) = 0.5
        _Smoothness ("Lucido", Range(0, 1)) = 0.5
        _SmoothnessTextureChannel ("Canale del lucido", Float) = 0
        _Metallic ("Metallo", Range(0, 1)) = 0
        _MetallicGlossMap ("Metallo e lucido", 2D) = "white" {}
        _SpecColor ("Riflesso", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap ("Riflesso e lucido", 2D) = "white" {}
        [ToggleOff] _SpecularHighlights ("Riflessi delle luci", Float) = 1
        [ToggleOff] _EnvironmentReflections ("Riflessi dell'ambiente", Float) = 1
        _BumpScale ("Forza del rilievo", Float) = 1
        [Normal] _BumpMap ("Rilievo", 2D) = "bump" {}
        _Parallax ("Altezza", Range(0.005, 0.08)) = 0.005
        _ParallaxMap ("Mappa dell'altezza", 2D) = "black" {}
        _OcclusionStrength ("Ombra nelle pieghe", Range(0, 1)) = 1
        _OcclusionMap ("Mappa delle pieghe", 2D) = "white" {}
        [HDR] _EmissionColor ("Intensità delle luci", Color) = (0, 0, 0)
        _EmissionMap ("Luci", 2D) = "white" {}
        _DetailMask ("Maschera dei dettagli", 2D) = "white" {}
        _DetailAlbedoMapScale ("Forza del dettaglio", Range(0, 2)) = 1
        _DetailAlbedoMap ("Dettaglio", 2D) = "linearGrey" {}
        _DetailNormalMapScale ("Forza del rilievo di dettaglio", Range(0, 2)) = 1
        [Normal] _DetailNormalMap ("Rilievo di dettaglio", 2D) = "bump" {}
        [HideInInspector] _ClearCoatMask ("_ClearCoatMask", Float) = 0
        [HideInInspector] _ClearCoatSmoothness ("_ClearCoatSmoothness", Float) = 0
        _Surface ("__surface", Float) = 0
        _Blend ("__blend", Float) = 0
        _Cull ("Facce nascoste", Float) = 2
        [ToggleUI] _AlphaClip ("Taglia le parti trasparenti", Float) = 0
        [HideInInspector] _SrcBlend ("__src", Float) = 1
        [HideInInspector] _DstBlend ("__dst", Float) = 0
        [HideInInspector] _SrcBlendAlpha ("__srcA", Float) = 1
        [HideInInspector] _DstBlendAlpha ("__dstA", Float) = 0
        [HideInInspector] _ZWrite ("__zw", Float) = 1
        [HideInInspector] _BlendModePreserveSpecular ("_BlendModePreserveSpecular", Float) = 1
        [HideInInspector] _AlphaToMask ("__alphaToMask", Float) = 0
        [ToggleUI] _ReceiveShadows ("Riceve ombre", Float) = 1
        _QueueOffset ("Ordine", Float) = 0
        [HideInInspector] _MainTex ("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color ("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] [NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector] [NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector] [NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

    struct ArenaAttributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float2 uv : TEXCOORD0;
    };

    struct ArenaVaryings
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
        half fog : TEXCOORD1;
    };

    // The torn hems and the hair are drawn in the texture.
    void ArenaClip(float2 uv)
    {
        #if defined(_ALPHATEST_ON)
        clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
        #endif
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "UniversalMaterialType" = "Lit" "Queue" = "Geometry" }

        UsePass "Universal Render Pipeline/Lit/ForwardLit"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            // Hems and hair have one side only.
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fog

            // The same for every enemy. In alpha, the thickness for each meter of distance.
            float4 _ArenaEnemyOutline;

            ArenaVaryings Vertex(ArenaAttributes input)
            {
                ArenaVaryings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 fromCamera = position - GetCameraPositionWS();
                position += TransformObjectToWorldNormal(input.normalOS) * min(length(fromCamera) * _ArenaEnemyOutline.a, 0.05);
                output.positionCS = TransformWorldToHClip(position);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(output.positionCS.z);
                // As deep as if it were a little behind: the body covers it, and only the line around the figure is left.
                float4 behind = TransformWorldToHClip(position + normalize(fromCamera) * 0.35);
                output.positionCS.z = behind.z / behind.w * output.positionCS.w;
                return output;
            }

            half4 Fragment(ArenaVaryings input) : SV_Target
            {
                ArenaClip(input.uv);
                return half4(MixFog(_ArenaEnemyOutline.rgb, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Flash"
            // The last tag that the pipeline draws: over the colors of the first pass.
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local _ALPHATEST_ON

            // Given by HitFlash to a renderer for a moment. It is not a property of the materials.
            float _Flash;

            ArenaVaryings Vertex(ArenaAttributes input)
            {
                ArenaVaryings output;
                // Almost always there is nothing to draw: every triangle becomes a point outside of the screen.
                output.positionCS = _Flash > 0 ? TransformObjectToHClip(input.positionOS.xyz) : float4(2, 2, 2, 1);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = 0;
                return output;
            }

            half4 Fragment(ArenaVaryings input) : SV_Target
            {
                ArenaClip(input.uv);
                return half4(2.2, 2.2, 2.2, saturate(_Flash));
            }
            ENDHLSL
        }
    }
}
