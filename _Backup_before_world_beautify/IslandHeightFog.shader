Shader "Cloud Harvest/Island Height Fog"
{
    Properties
    {
        _FogColor("Fog Color", Color) = (0.75, 0.85, 0.93, 1)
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
            float4 _FogColor;
            float4 _CloudHarvestFog;
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(i), Hash(i+float2(1,0)), f.x),
                    lerp(Hash(i+float2(0,1)), Hash(i+1), f.x), f.y);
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
                float3 ray = end-start;
                float crossing = saturate((_CloudHarvestFog.x-start.y) /
                    (abs(ray.y) > 0.0001 ? ray.y : 0.0001));
                float2 cloudUV = lerp(start,end,crossing).xz * 0.045 + _Time.y * float2(0.003,0.001);
                float clouds = Noise(cloudUV)*0.7 + Noise(cloudUV*2.7)*0.3;
                float top = _CloudHarvestFog.x + (clouds-0.5)*0.6;
                float a = top-start.y, b = top-end.y;
                float averageDepth;
                if (a > 0 && b > 0) averageDepth = (a+b)*0.5;
                else averageDepth = pow(max(max(a,b),0),2) / (2*max(abs(b-a),0.0001));
                float opacity = 1-exp(-min(length(ray)*averageDepth*_CloudHarvestFog.y,80));
                float3 color = _FogColor.rgb * lerp(0.93,1.07,clouds);
                return half4(color, saturate(opacity));
            }
            ENDHLSL
        }
    }
}
