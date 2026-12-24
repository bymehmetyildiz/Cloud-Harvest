// Bulut denizinden taşan yumuşak bulut kümeleri. Gölge düşürmez; derinlik/normal ön geçişine yazar
// (yükseklik sisi ve SSAO doğru çalışsın diye).
Shader "Cloud Harvest/Scenery Cloud"
{
    Properties
    {
        _Color("Lit Color", Color) = (1, 1, 1, 1)
        _ShadowColor("Shadow Color", Color) = (0.70, 0.80, 0.96, 1)
        _RimColor("Rim Color", Color) = (1, 0.98, 0.92, 1)
        _RimPower("Rim Power", Range(0.5, 6)) = 2.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        // Bütün geçişler aynı malzeme bloğunu kullanmalı (SRP Batcher)
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Color, _ShadowColor, _RimColor;
            float _RimPower;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = p.positionCS;
                OUT.positionWS = p.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();
                float wrap = dot(n, mainLight.direction) * 0.5 + 0.5;
                float up = n.y * 0.5 + 0.5;
                float light = saturate(smoothstep(0.2, 0.85, wrap) * 0.7 + up * 0.4);
                float3 color = lerp(_ShadowColor.rgb, _Color.rgb, light);
                float rim = pow(1.0 - saturate(dot(n, v)), _RimPower);
                color = lerp(color, _RimColor.rgb, rim * 0.35);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // URP/Lit'ten UsePass ile alınmaz; nedeni SceneryTerrain.shader içinde yazıyor.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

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
            half4 frag(Varyings IN) : SV_Target { return half4(NormalizeNormalPerPixel(IN.normalWS), 0); }
            ENDHLSL
        }
    }
}
