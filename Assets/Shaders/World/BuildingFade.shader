// URP/Lit ile aynı görünüm; karakterin önünü kapatan binada ya da ağaçta, karakterin çevresinde yumuşak kenarlı bir pencere açar.
// Pencerenin içinde _Fade azaldıkça pikseller ızgara düzeninde boş bırakılır.
// Derinlik ve normal geçişleri de aynı pikselleri boş bırakır, böylece bulut sisi ve SSAO doğru çalışır. Gölge tam kalır.
Shader "Cloud Harvest/Building Fade"
{
    Properties
    {
        _Fade("Visible", Range(0, 1)) = 1
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0, 1)) = 0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecGlossMap("Specular", 2D) = "white" {}
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _BumpScale("Scale", Float) = 1
        _BumpMap("Normal Map", 2D) = "bump" {}
        _OcclusionStrength("Strength", Range(0, 1)) = 1
        [HDR] _EmissionColor("Emission", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        float _Fade;        // pencerenin ortasında binanın ne kadarı görünür; MaterialPropertyBlock ile değişir
        float4 _FadeCenter; // xyz karakterin dünya konumu, w pencerenin yarıçapı (metre)

        void ClipFade(float4 positionCS)
        {
            static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            // Karakterin ekrandaki yeri ve pencerenin yarıçapı, piksel olarak
            float4 c = TransformWorldToHClip(_FadeCenter.xyz);
            float2 ndc = c.xy / c.w;
            #if UNITY_UV_STARTS_AT_TOP
                ndc.y = -ndc.y;
            #endif
            float2 center = (ndc * 0.5 + 0.5) * _ScaledScreenParams.xy;
            float radius = _FadeCenter.w * abs(UNITY_MATRIX_P._m11) / c.w * 0.5 * _ScaledScreenParams.y;
            float visible = lerp(_Fade, 1.0, smoothstep(0.55, 1.0, distance(positionCS.xy, center) / max(radius, 1.0)));

            uint2 p = uint2(positionCS.xy) & 3;
            clip(visible - (bayer[p.y * 4 + p.x] + 0.5) / 16.0);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On Cull[_Cull]

            HLSLPROGRAM
            #pragma vertex LitPassVertex
            #pragma fragment frag
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma shader_feature_local_fragment _SPECULAR_SETUP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half4 frag(Varyings input) : SV_Target
            {
                ClipFade(input.positionCS);
                half4 color;
                LitPassFragment(input, color);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull[_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull[_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag(float4 positionCS : SV_POSITION) : SV_Target { ClipFade(positionCS); return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull[_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(normalOS);
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target { ClipFade(IN.positionCS); return half4(NormalizeNormalPerPixel(IN.normalWS), 0); }
            ENDHLSL
        }
    }
}
