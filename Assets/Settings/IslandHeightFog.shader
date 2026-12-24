Shader "Cloud Harvest/Island Height Fog"
{
    // Adaların altındaki bulut denizi: derinliğe bağlı yükseklik sisi + kabarık, güneşle aydınlanan bulut yüzeyi.
    Properties
    {
        _FogColor("Lit Cloud Color", Color) = (0.96, 0.975, 1, 1)
        _ShadowColor("Shadow Cloud Color", Color) = (0.62, 0.75, 0.94, 1)
        _HorizonColor("Distance Haze Color", Color) = (0.80, 0.89, 0.99, 1)
        _Billow("Billow Height", Range(0, 3)) = 1.4
        _Scale("Cloud Scale", Range(0.01, 0.3)) = 0.085
        _Speed("Drift Speed", Range(0, 0.1)) = 0.012
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _FogColor, _ShadowColor, _HorizonColor;
            float _Billow, _Scale, _Speed;
            float4 _CloudHarvestFog; // x = üst sınır, y = yoğunluk, w = açık/kapalı

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(i), Hash(i+float2(1,0)), f.x),
                    lerp(Hash(i+float2(0,1)), Hash(i+1), f.x), f.y);
            }
            // Kabarık bulut alanı (0..1)
            float Clouds(float2 xz)
            {
                float2 uv = xz * _Scale;
                float2 drift = _Time.y * _Speed * float2(1.0, 0.35);
                float warp = Noise(uv * 0.55 - drift * 0.6);
                uv += warp * 0.45;
                // |2n-1|: tepeleri yuvarlak, araları kıvrımlı -> pamuk kümeleri
                float a = abs(Noise(uv + drift) * 2.0 - 1.0);
                float b = abs(Noise(uv * 2.3 + drift * 1.7 + 17.1) * 2.0 - 1.0);
                float c = abs(Noise(uv * 5.3 + drift * 2.4 + 41.7) * 2.0 - 1.0);
                return pow(saturate(a * 0.60 + b * 0.28 + c * 0.12), 0.75);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_CloudHarvestFog.w < 0.5) return 0;
                float2 uv = input.texcoord;
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    float nearDepth = 1;
                #else
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                    float nearDepth = UNITY_NEAR_CLIP_VALUE;
                #endif
                float3 start = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 end = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float ceiling = _CloudHarvestFog.x + _Billow;
                if (start.y > ceiling && end.y > ceiling) return 0; // bulutların üstünde kalan pikseller

                float3 ray = end-start;
                float crossing = saturate((_CloudHarvestFog.x-start.y) /
                    (abs(ray.y) > 0.0001 ? ray.y : 0.0001));
                float3 hit = lerp(start,end,crossing);
                float clouds = Clouds(hit.xz);
                float top = _CloudHarvestFog.x + (clouds-0.5)*_Billow;
                float a = top-start.y, b = top-end.y;
                float averageDepth;
                if (a > 0 && b > 0) averageDepth = (a+b)*0.5;
                else averageDepth = pow(max(max(a,b),0),2) / (2*max(abs(b-a),0.0001));
                float opacity = 1-exp(-min(length(ray)*averageDepth*_CloudHarvestFog.y,80));
                if (opacity < 0.003) return 0;

                // bulut yüzeyinin eğiminden sahte normal -> güneş ışığı
                const float e = 0.9;
                float cx = Clouds(hit.xz + float2(e, 0));
                float cz = Clouds(hit.xz + float2(0, e));
                float3 normal = normalize(float3((clouds - cx) * _Billow * 2.6, e, (clouds - cz) * _Billow * 2.6));
                float sun = saturate(dot(normal, normalize(_MainLightPosition.xyz)));
                float light = smoothstep(0.02, 0.55, clouds) * lerp(0.55, 1.0, smoothstep(0.35, 0.95, sun)); // kıvrımlar gölgeli
                float3 color = lerp(_ShadowColor.rgb, _FogColor.rgb, saturate(light));

                float distance = length(hit - _WorldSpaceCameraPos);
                color = lerp(color, _HorizonColor.rgb, 1 - exp(-distance * 0.006));
                return half4(color, saturate(opacity));
            }
            ENDHLSL
        }
    }
}
