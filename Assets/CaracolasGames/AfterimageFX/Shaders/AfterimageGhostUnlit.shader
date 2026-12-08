// Afterimage FX - Ghost Unlit (URP)
// Minimal transparent unlit shader for ghost silhouettes.
//
// Fade contract: Afterimage FX writes _GhostColor through a MaterialPropertyBlock every frame.
// RGB = tint, A = final opacity (already multiplied by the fade). Any external shader that
// declares a Color property named _GhostColor and uses its alpha as opacity is compatible.
//
// Render state: alpha blend, ZWrite Off, ZTest LEqual, back faces culled by default.
// Phase 13 extends this shader (Fresnel rim, optional depth prepass).
Shader "Caracolas Games/Afterimage FX/Ghost Unlit"
{
    Properties
    {
        [HDR] _GhostColor ("Ghost Color (A = opacity)", Color) = (0.35, 0.85, 1, 0.5)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Ghost"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GhostColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return _GhostColor;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
