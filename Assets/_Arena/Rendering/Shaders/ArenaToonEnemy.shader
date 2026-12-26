// Arena/Toon with one more line around the whole figure, for the enemies. EnemyOutlines gives it to copies of their materials.
Shader "Arena/Toon Nemico"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colore", 2D) = "white" {}
        [MainColor] _BaseColor ("Tinta", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _EmissionMap ("Luci", 2D) = "black" {}
        [HDR] _EmissionColor ("Intensità delle luci", Color) = (2, 2, 2, 1)
        _ShadowTint ("Colore dell'ombra", Color) = (0.68, 0.65, 0.77, 1)
        _ShadowEdge ("Inizio dell'ombra", Range(-1, 1)) = 0.12
        _RimColor ("Luce sul bordo", Color) = (0.7, 0.93, 0.87, 1)
        _RimWidth ("Larghezza della luce sul bordo", Range(0, 1)) = 0.3
        [HideInInspector] _Flash ("Lampo quando subisce un colpo", Range(0, 1)) = 0
        _OutlineColor ("Contorno", Color) = (0.05, 0.03, 0.06, 1)
        _OutlineWidth ("Spessore del contorno", Range(0, 0.01)) = 0.0021
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        UsePass "Arena/Toon/TOON"
        UsePass "Arena/Toon/OUTLINE"
        UsePass "Arena/Toon/SHADOWCASTER"
        UsePass "Arena/Toon/DEPTHONLY"
        UsePass "Arena/Toon/DEPTHNORMALS"

        Pass
        {
            Name "Silhouette"
            // The third tag that the pipeline draws, after the ones of the two passes of Arena/Toon.
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "ArenaToon.hlsl"

            // The same for every enemy. In alpha, the thickness for each meter of distance.
            float4 _ArenaEnemyOutline;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 fromCamera = position - GetCameraPositionWS();
                // It starts where the ink line ends.
                float thickness = ArenaOutlineMeters(position) + min(length(fromCamera) * _ArenaEnemyOutline.a, 0.05);
                position += TransformObjectToWorldNormal(input.normalOS) * thickness;
                output.positionCS = TransformWorldToHClip(position);
                output.fog = ComputeFogFactor(output.positionCS.z);
                // As deep as if it were a little behind: the body covers it, and only the line around the figure is left.
                float4 behind = TransformWorldToHClip(position + normalize(fromCamera) * 0.35);
                output.positionCS.z = behind.z / behind.w * output.positionCS.w;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(MixFog(_ArenaEnemyOutline.rgb, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
