// Standing flames and burning projectiles: many cards in one mesh, one draw. Shapes from Tools/Blender/fiamme.py.
// Every card turns to the camera around its own axis, and starts from another moment of the same loop.
Shader "Arena/FireCards"
{
    Properties
    {
        [NoScaleOffset] _Sheet ("Fotogrammi", 2D) = "black" {}
        _Grid ("Colonne, righe, fotogrammi al secondo", Vector) = (8, 6, 32, 0)
        _Energy ("Calore", Range(0, 4)) = 1.05
        _Pull ("Avanti nella profondità, in metri", Range(0, 2)) = 0.35
        [Toggle] _Flies ("Lungo la direzione di volo", Float) = 0
        [HideInInspector] _Dissolve ("Scomparsa", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FireCards"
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
                float4 _Grid;
                half _Energy;
                float _Pull;
                float _Flies;
                half _Dissolve;
            CBUFFER_END

            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);

            struct Attributes
            {
                // The card as it was drawn, from its foot: x across, y along.
                float4 positionOS : POSITION;
                // r: seed. g: heat. b: 1 when mirrored.
                half4 color : COLOR;
                float2 corner : TEXCOORD0;
                // How far this corner is from the foot of its card.
                float2 fromFoot : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                // Blend between two frames, heat, cover.
                half3 data : TEXCOORD1;
                half3 light : TEXCOORD2;
            };

            float2 Cell(float2 corner, float frame)
            {
                float column = fmod(frame, _Grid.x);
                float row = floor(frame / _Grid.x);
                return float2((column + corner.x) / _Grid.x, 1.0 - (row + 1.0 - corner.y) / _Grid.y);
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 footOS = input.positionOS.xyz - (_Flies > 0.5 ? float3(input.fromFoot.x, 0, input.fromFoot.y) : float3(input.fromFoot, 0));
                float3 foot = TransformObjectToWorld(footOS);
                float3 axisOS = _Flies > 0.5 ? float3(0, 0, 1) : float3(0, 1, 0);
                float3 axis = mul((float3x3)UNITY_MATRIX_M, axisOS);
                float along = length(axis);
                axis /= max(along, 0.0001);
                // The widest of the two sides, so a thin strip does not squeeze its flames.
                float3 sideOS = mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0));
                float3 otherOS = mul((float3x3)UNITY_MATRIX_M, _Flies > 0.5 ? float3(0, 1, 0) : float3(0, 0, 1));
                float wide = max(length(sideOS), length(otherOS));

                float3 view = normalize(GetCameraPositionWS() - foot);
                float3 side = cross(axis, view);
                float turned = length(side);
                // Looked at from its axis the card would be a line: it lies down on the screen instead.
                float3 right = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(1, 0, 0)));
                side = turned > 0.02 ? side / turned : right;
                float3 up = normalize(lerp(cross(view, side), axis, saturate(turned * 2.5)));
                // From behind, a comet is seen short.
                along *= _Flies > 0.5 ? lerp(0.35, 1.0, saturate(turned)) : 1.0;
                float3 position = foot + side * (input.fromFoot.x * wide) + up * (input.fromFoot.y * along);

                output.positionCS = ArenaPulledDepth(position, _Pull);
                float count = _Grid.x * _Grid.y;
                float time = fmod(_Time.y * _Grid.z * (0.9 + 0.3 * input.color.b) + input.color.r * count * 7.0, count);
                float frame = floor(time);
                output.uv = float4(Cell(input.corner, frame), Cell(input.corner, fmod(frame + 1.0, count)));
                half left = 1.0h - _Dissolve;
                output.data = half3(time - frame, input.color.g * _Energy * left, saturate(left * 1.4h));
                output.light = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * 0.4h;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 sheet = lerp(SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.xy), SAMPLE_TEXTURE2D(_Sheet, sampler_Sheet, input.uv.zw), input.data.x);
                return ArenaFireColor(sheet, input.data.y, input.data.z, input.light);
            }
            ENDHLSL
        }
    }
}
