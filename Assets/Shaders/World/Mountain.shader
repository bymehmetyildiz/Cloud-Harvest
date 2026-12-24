// Çevre dağları: doku kullanmaz. Yüzeyler düz (low-poly) gölgelenir, tepeler karlıdır, uzaklaştıkça pusa karışır.
Shader "Cloud Harvest/Mountain"
{
    Properties
    {
        _RockColor("Rock Color", Color) = (0.62, 0.62, 0.67, 1)
        _RockShadow("Rock Shadow", Color) = (0.33, 0.37, 0.49, 1)
        _GrassColor("Grass Color", Color) = (0.50, 0.67, 0.22, 1)
        _GrassShadow("Grass Shadow", Color) = (0.20, 0.42, 0.27, 1)
        _GrassLine("Grass Line (0 = base, 1 = peak)", Range(0, 1)) = 0.52
        _SnowColor("Snow Color", Color) = (0.97, 0.985, 1, 1)
        _SnowShadow("Snow Shadow", Color) = (0.62, 0.74, 0.94, 1)
        _SnowLine("Snow Line (0 = base, 1 = peak)", Range(0, 1)) = 0.60
        _HazeColor("Haze Color", Color) = (0.80, 0.89, 0.99, 1)
        _HazeStart("Haze Start (m)", Float) = 18
        _HazeDensity("Haze Density", Range(0, 0.05)) = 0.007
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _RockColor, _RockShadow, _GrassColor, _GrassShadow, _SnowColor, _SnowShadow, _HazeColor;
            float _GrassLine, _SnowLine, _HazeStart, _HazeDensity;
        CBUFFER_END

        // Üçgenin kendi normali; mesh'te normal saklamaya gerek kalmaz
        float3 FaceNormal(float3 positionWS)
        {
            float3 n = normalize(cross(ddy(positionWS), ddx(positionWS)));
            return dot(n, GetWorldSpaceViewDir(positionWS)) < 0 ? -n : n;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float height : TEXCOORD1;
            };

            Varyings vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.height = uv.x; // 0 = etek, 1 = zirve
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 p = IN.positionWS;
                float3 n = FaceNormal(p);
                float light = smoothstep(0.25, 0.95, dot(n, GetMainLight().direction) * 0.5 + 0.5);
                // Son terim: güneş görmeyen yamaçlarda da yüzeyler birbirinden ayrılsın
                light = saturate(light * 0.75 + saturate(n.y) * 0.25 + dot(n.xz, float2(0.8, -0.35)) * 0.28);

                // Kar sınırı: dalgalı, yatık yüzeylerde daha aşağı iner
                float wave = sin(p.x * 1.3 + p.z * 0.7) + sin(p.z * 1.9 - p.x * 0.6) + sin((p.x + p.z) * 3.1) * 0.5;
                float snowHeight = IN.height + wave * 0.022 + (n.y - 0.6) * 0.35;
                float snow = smoothstep(-0.012, 0.012, snowHeight - _SnowLine);

                float3 rock = lerp(_RockShadow.rgb, _RockColor.rgb, light);
                // Çim: eteklerde, yatık yüzeylerde yukarı tırmanır; dik yüzeyler kaya kalır
                float grassHeight = IN.height + wave * 0.03 - (n.y - 0.6) * 0.6;
                float grass = 1 - smoothstep(-0.02, 0.02, grassHeight - _GrassLine);
                float3 green = lerp(_GrassShadow.rgb, _GrassColor.rgb, saturate(light + wave * 0.05));
                float3 ground = lerp(rock, green, grass);

                float3 color = lerp(ground, lerp(_SnowShadow.rgb, _SnowColor.rgb, light), snow);

                float distance = length(p - _WorldSpaceCameraPos);
                float haze = 1 - exp(-max(distance - _HazeStart, 0) * _HazeDensity);
                return half4(lerp(color, _HazeColor.rgb, haze * 0.8), 1);
            }
            ENDHLSL
        }

        // Yükseklik sisi ve SSAO derinliğe baktığı için gerekli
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
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target { return half4(FaceNormal(IN.positionWS), 0); }
            ENDHLSL
        }
    }
}
