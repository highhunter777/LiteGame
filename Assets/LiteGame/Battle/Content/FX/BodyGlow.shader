Shader "LiteGame/FX/BodyGlow"
{
    Properties
    {
        [HDR] _GlowColor("Glow Color", Color) = (2.2, 1.55, 0.35, 1)
        [HDR] _RimColor("Rim Color", Color) = (2.6, 2.0, 0.7, 1)

        _FresnelPower("Fresnel Power", Range(0.5, 8)) = 2.6
        _FresnelIntensity("Fresnel Intensity", Range(0, 4)) = 1.15

        [NoScaleOffset] _FlowTex("Flow Noise (R)", 2D) = "gray" {}
        _FlowColor("Flow Color", Color) = (1, 0.92, 0.65, 1)
        _FlowTiling("Flow Tiling", Float) = 2.0
        _FlowSpeed("Flow Speed", Float) = 0.35
        _FlowIntensity("Flow Intensity", Range(0, 2)) = 0.38
        _FlowContrast("Flow Contrast", Range(0.1, 4)) = 1.7

        _PulseSpeed("Pulse Speed", Range(0, 8)) = 1.6
        _PulseAmount("Pulse Amount", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BodyGlow"
            // Additive: glow adds light on top of the body, never darkens it.
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FlowTex);
            SAMPLER(sampler_FlowTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half4 _RimColor;
                half4 _FlowColor;
                half _FresnelPower;
                half _FresnelIntensity;
                half _FlowTiling;
                half _FlowSpeed;
                half _FlowIntensity;
                half _FlowContrast;
                half _PulseSpeed;
                half _PulseAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                output.uv         = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // --- Fresnel: the more oblique the view, the brighter the edge ---
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float ndv = saturate(dot(normalize(input.normalWS), viewDir));
                half fresnel = pow(1.0 - ndv, _FresnelPower) * _FresnelIntensity;

                // --- Scrolling flow: noise samples upward over time ---
                float2 uv = input.uv * _FlowTiling;
                uv.y -= _Time.y * _FlowSpeed;
                half noise = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, uv).r;
                // Contrast around mid-grey so only the bright bands read as streaks.
                half band = saturate((noise - 0.5) * _FlowContrast + 0.5);
                half flow = band * _FlowIntensity;

                // --- Breathing pulse, kept subtle so it never strobes ---
                half pulse = 1.0 - _PulseAmount * (0.5 + 0.5 * sin(_Time.y * _PulseSpeed));

                half3 rgb = _GlowColor.rgb * fresnel * pulse
                          + _RimColor.rgb * fresnel * pulse * 0.35            // edge gets an extra hot rim
                          + _FlowColor.rgb * flow * pulse * fresnel;          // streaks ride the rim

                // Additive: alpha is unused, output rgb only.
                return half4(rgb, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
