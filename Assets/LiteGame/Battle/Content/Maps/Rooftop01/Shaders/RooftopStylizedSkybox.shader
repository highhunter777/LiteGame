Shader "LiteGame/Maps/RooftopStylizedSkybox"
{
    Properties
    {
        _SkyBoxRotX("Skybox Rotation X", Float) = 0.0

        [Header(Sky Color)]
        [HDR]_ColorTop("Color Top", Color) = (0.04, 0.33, 0.85, 1)
        [HDR]_ColorMiddle("Color Middle", Color) = (0.28, 0.71, 1.0, 1)
        [HDR]_ColorBottom("Color Bottom", Color) = (0.78, 0.92, 1.0, 1)
        _MiddleSmoothness("Middle Smoothness", Range(0.0, 1.0)) = 0.90
        _MiddleOffset("Middle Offset", Float) = -0.08
        _TopSmoothness("Top Smoothness", Range(0.0, 1.0)) = 0.92
        _TopOffset("Top Offset", Float) = -0.05

        [Header(Sun)]
        _SunSize("Sun Size", Range(0.0, 1.0)) = 0.06
        [HDR]_SunColor("Sun Color", Color) = (1.65, 1.60, 1.48, 1)

        [Header(Clouds)]
        [HDR]_CloudsColor("Clouds Color", Color) = (1, 1, 1, 0.92)
        _CloudsTexture("Clouds Texture", 2D) = "black" {}
        _CloudsThreshold("Clouds Threshold", Range(0.0, 1.0)) = 0.06
        _CloudsSmoothness("Clouds Smoothness", Range(0.0, 1.0)) = 0.12
        _SunCloudIntensity("Sun Cloud Intensity", Range(0.0, 1.0)) = 0.40
        _PanningSpeedX("Panning Speed X", Float) = 0.002
        _PanningSpeedY("Panning Speed Y", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Background"
            "Queue" = "Background"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Skybox"
        }

        Pass
        {
            Name "RooftopSkybox"
            Blend One Zero
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _SkyBoxRotX;
                half4 _ColorTop;
                half4 _ColorMiddle;
                half4 _ColorBottom;
                float _MiddleSmoothness;
                float _MiddleOffset;
                float _TopSmoothness;
                float _TopOffset;
                float _SunSize;
                half4 _SunColor;
                half4 _CloudsColor;
                float4 _CloudsTexture_ST;
                float _CloudsThreshold;
                float _CloudsSmoothness;
                float _SunCloudIntensity;
                float _PanningSpeedX;
                float _PanningSpeedY;
            CBUFFER_END

            TEXTURE2D(_CloudsTexture);
            SAMPLER(sampler_CloudsTexture);

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.viewDir = input.uv;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDir);
                float2 uv = float2(atan2(dir.x, dir.z) / TWO_PI, asin(clamp(dir.y, -1.0, 1.0)) / HALF_PI) + float2(_SkyBoxRotX, 0.0);

                float midT = smoothstep(0.0, max(0.001, 0.5 - (1.0 - _MiddleSmoothness) * 0.5), dir.y - _MiddleOffset);
                float topT = smoothstep(0.5, max(0.501, 1.0 - (1.0 - _TopSmoothness) * 0.5), dir.y - _TopOffset);
                half4 col = lerp(_ColorBottom, _ColorMiddle, midT);
                col = lerp(col, _ColorTop, topT);

                float cloudsThreshold = dir.y - _CloudsThreshold;
                float cloudsTex = SAMPLE_TEXTURE2D(_CloudsTexture, sampler_CloudsTexture,
                    uv * _CloudsTexture_ST.xy + _CloudsTexture_ST.zw + float2(_PanningSpeedX, _PanningSpeedY) * _Time.y).r;
                float clouds = smoothstep(cloudsThreshold, cloudsThreshold + _CloudsSmoothness, cloudsTex);

                float sunSDF = distance(dir, normalize(_MainLightPosition.xyz));
                float sun = max(clouds * _CloudsColor.a, smoothstep(0.0, max(0.001, _SunSize), sunSDF));

                float cloudSmooth = smoothstep(cloudsThreshold, cloudsThreshold + _CloudsSmoothness + 0.1, cloudsTex)
                                  - smoothstep(cloudsThreshold + _CloudsSmoothness + 0.1, cloudsThreshold + _CloudsSmoothness + 0.4, cloudsTex);
                clouds = lerp(clouds, cloudSmooth, 0.5) * midT * _CloudsColor.a;

                float silverLining = (smoothstep(cloudsThreshold, cloudsThreshold + _CloudsSmoothness, cloudsTex)
                                    - smoothstep(cloudsThreshold + 0.02, cloudsThreshold + _CloudsSmoothness + 0.02, cloudsTex))
                                    * smoothstep(_SunSize * 3.0, 0.0, sunSDF) * _CloudsColor.a;

                col = lerp(_SunColor, col, sun);
                half4 cloudsCol = lerp(_CloudsColor, _CloudsColor * _SunColor, cloudSmooth * smoothstep(0.3, 0.0, sunSDF) * _SunCloudIntensity);
                col = lerp(col, cloudsCol, clouds);
                col += silverLining * _SunColor;
                return half4(col.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
