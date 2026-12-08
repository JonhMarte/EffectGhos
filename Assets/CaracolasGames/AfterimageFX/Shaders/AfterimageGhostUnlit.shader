// Afterimage FX - Ghost Unlit (URP only)
// Transparent unlit shader for ghost silhouettes.
//
// FADE CONTRACT
//   Afterimage FX writes _GhostColor through a MaterialPropertyBlock on every ghost renderer.
//   RGB = tint, A = final opacity (profile color alpha x fade x intensity). Any shader that declares a
//   Color property named _GhostColor and uses its alpha as opacity works with the fade.
//   The material's own _GhostColor is only used when no property block is set (e.g. previews).
//
// RENDER STATE (defaults)
//   Queue Transparent (3000), Blend SrcAlpha OneMinusSrcAlpha (Alpha) or SrcAlpha One (Additive),
//   ZWrite Off, ZTest LEqual, Cull Back. No shadows, no fog, no lighting, not written to the
//   camera depth/normals textures.
//
// OPTIONS
//   Fresnel rim (_FRESNEL_ON): edges brighter/more opaque than the core. Uses mesh normals.
//   Glow: _GlowIntensity multiplies RGB; with HDR + Bloom it glows. Does not change opacity.
//   Depth prepass: an extra "SRPDefaultUnlit" pass (disabled by default, enabled per material by the
//   material inspector) writes the ghost's depth first, so each ghost piece shows only its front-most
//   surface: an even, solid silhouette without inner faces showing through.
Shader "Caracolas Games/Afterimage FX/Ghost Unlit"
{
    Properties
    {
        [HDR] _GhostColor ("Ghost Color (A = opacity, driven per ghost)", Color) = (0.35, 0.85, 1, 0.5)
        _GlowIntensity ("Glow Intensity", Range(1, 8)) = 1

        [Toggle(_FRESNEL_ON)] _Fresnel ("Fresnel Rim", Float) = 0
        [HDR] _RimColor ("Rim Color", Color) = (1, 1, 1, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _CoreOpacity ("Core Opacity (with rim)", Range(0, 1)) = 0.35

        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5      // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10     // OneMinusSrcAlpha
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4       // LessEqual
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2                // Back
        [ToggleUI] _DepthPrepass ("Depth Prepass", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Sphere"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Every material property in one constant buffer: SRP Batcher compatible material.
        // (Renderers that also have a MaterialPropertyBlock, like ghosts, are drawn outside the SRP Batcher.)
        CBUFFER_START(UnityPerMaterial)
            half4 _GhostColor;
            half4 _RimColor;
            half _GlowIntensity;
            half _RimPower;
            half _CoreOpacity;
        CBUFFER_END
        ENDHLSL

        // Optional depth prepass. URP draws "SRPDefaultUnlit" before "UniversalForward" for each object.
        // ZWrite follows _DepthPrepass (0 = Off, 1 = On), so with the option off this pass changes nothing even
        // where it still runs; the material inspector also disables the pass (SetShaderPassEnabled) to save the draw.
        Pass
        {
            Name "GhostDepthPrepass"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ZWrite [_DepthPrepass]
            ZTest [_ZTest]
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing

            struct AttributesDepth
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsDepth VertDepth(AttributesDepth input)
            {
                VaryingsDepth output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 FragDepth(VaryingsDepth input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Ghost"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _FRESNEL_ON

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                #if defined(_FRESNEL_ON)
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                #if defined(_FRESNEL_ON)
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                #endif
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                half3 rgb = _GhostColor.rgb * _GlowIntensity;
                half alpha = _GhostColor.a;

                #if defined(_FRESNEL_ON)
                // Meshes without normals give a zero normal: SafeNormalize keeps the result finite.
                float3 n = SafeNormalize(input.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 v = SafeNormalize(input.viewDirWS);
                half rim = pow(1.0h - saturate(dot(n, v)), _RimPower);
                rgb += _RimColor.rgb * _RimColor.a * rim * _GlowIntensity;
                alpha *= lerp(_CoreOpacity, 1.0h, rim);
                #endif

                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }

    CustomEditor "CaracolasGames.AfterimageFX.Editor.AfterimageGhostShaderGUI"
    Fallback Off
}
