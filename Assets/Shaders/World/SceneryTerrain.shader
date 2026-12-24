// Yürünemeyen manzara arazisi (ada omuzları, tepeler, uçurumlar, yüzen adacıklar).
// Dünya-uzayı triplanar doku; köşe rengi: R = çimen, G = kaya (aksi toprak), B = eğimden bağımsız çimen, A = gölgelendirme.
Shader "Cloud Harvest/Scenery Terrain"
{
    Properties
    {
        _GrassTex("Grass", 2D) = "white" {}
        _SoilTex("Soil", 2D) = "white" {}
        _RockTex("Rock", 2D) = "white" {}
        _GrassTint("Grass Tint", Color) = (1,1,1,1)
        _SoilTint("Soil Tint", Color) = (1,1,1,1)
        _RockTint("Rock Tint", Color) = (1,1,1,1)
        _Tiling("Grass / Soil Tiling (1/m)", Float) = 1
        _RockTiling("Rock Tiling (1/m)", Float) = 0.5
        _DeepColor("Deep Rock Color", Color) = (0.42,0.46,0.58,1)
        _DeepStart("Deep Start Y", Float) = -1
        _DeepEnd("Deep End Y", Float) = -5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        // Bütün geçişler aynı malzeme bloğunu kullanmalı (SRP Batcher)
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _GrassTint, _SoilTint, _RockTint, _DeepColor;
            float _Tiling, _RockTiling, _DeepStart, _DeepEnd;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
            TEXTURE2D(_SoilTex);  SAMPLER(sampler_SoilTex);
            TEXTURE2D(_RockTex);  SAMPLER(sampler_RockTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : COLOR;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = p.positionCS;
                OUT.positionWS = p.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(p.positionCS.z);
                return OUT;
            }

            float Hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            float3 Triplanar(TEXTURE2D_PARAM(tex, smp), float3 p, float3 w, float tiling)
            {
                float3 x = SAMPLE_TEXTURE2D(tex, smp, p.zy * tiling).rgb;
                float3 y = SAMPLE_TEXTURE2D(tex, smp, p.xz * tiling).rgb;
                float3 z = SAMPLE_TEXTURE2D(tex, smp, p.xy * tiling).rgb;
                return x * w.x + y * w.y + z * w.z;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 w = pow(abs(n), 4.0);
                w /= (w.x + w.y + w.z);

                float3 grass = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, IN.positionWS.xz * _Tiling).rgb * _GrassTint.rgb;
                float3 soil = Triplanar(TEXTURE2D_ARGS(_SoilTex, sampler_SoilTex), IN.positionWS, w, _Tiling) * _SoilTint.rgb;
                float3 rock = Triplanar(TEXTURE2D_ARGS(_RockTex, sampler_RockTex), IN.positionWS, w, _RockTiling) * _RockTint.rgb;

                // büyük ölçekli ton farkı: çimen tek renk bir halı gibi durmasın
                float patch = ValueNoise(IN.positionWS.xz * 0.23) * 0.65 + ValueNoise(IN.positionWS.xz * 0.71 + 13.7) * 0.35;
                grass *= lerp(0.86, 1.10, patch);
                // kayada yatay katman izleri
                float band = ValueNoise(float2(IN.positionWS.y * 2.6 + patch * 1.5, dot(IN.positionWS.xz, float2(0.13, 0.11))));
                rock *= lerp(0.84, 1.10, smoothstep(0.25, 0.75, band));

                float slope = smoothstep(0.36, 0.62, n.y);
                float grassW = IN.color.r * lerp(slope, 1.0, IN.color.b);
                float3 albedo = lerp(lerp(soil, rock, IN.color.g), grass, grassW);

                // Bulut denizine yaklaştıkça kaya soğuk/puslu bir tona döner.
                float deep = saturate((IN.positionWS.y - _DeepStart) / (_DeepEnd - _DeepStart));
                albedo = lerp(albedo, albedo * _DeepColor.rgb * 1.6, deep * (1.0 - grassW));
                albedo *= IN.color.a;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(n, mainLight.direction));
                float3 ambient = SampleSH(n);
                float directAO = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(IN.positionCS));
                    ambient *= ao.indirectAmbientOcclusion;
                    directAO = ao.directAmbientOcclusion;
                #endif
                float3 color = albedo * (ambient + mainLight.color * (ndl * mainLight.shadowAttenuation * directAO));
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // Bu üç geçiş URP/Lit'ten UsePass ile alınmaz: Unity 6 iki gölgelendiricinin anahtar kelimelerini
        // uyuşmaz bulup "Incompatible keyword states" hatası veriyor.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float3 biased = ApplyShadowBias(positionWS, TransformObjectToWorldNormal(normalOS), lightDir);
                return ApplyShadowClamping(TransformWorldToHClip(biased));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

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
