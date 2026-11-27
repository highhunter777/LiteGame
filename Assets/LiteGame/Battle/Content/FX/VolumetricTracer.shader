Shader "LiteGame/FX/VolumetricTracer"
{
    Properties
    {
        [HDR] _CoreColor("Core Color", Color) = (4.0, 3.4, 2.2, 1)
        [HDR] _OuterColor("Outer Color", Color) = (2.6, 1.15, 0.25, 1)
        _CorePower("Core Sharpness", Range(1, 16)) = 6.0
        _OuterPower("Outer Falloff", Range(0.5, 6)) = 1.8
        _HeadFade("Head Taper", Range(0.01, 0.4)) = 0.08
        _TailFade("Tail Taper", Range(0.05, 0.9)) = 0.65
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricTracer"
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _OuterColor;
                half _CorePower;
                half _OuterPower;
                half _HeadFade;
                half _TailFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // uv.x: 0 = tail, 1 = leading head; uv.y: 0..1 across width (0.5 = center axis)
                half radial = 1.0h - abs(input.uv.y * 2.0h - 1.0h);
                radial = saturate(radial);

                half headMask = smoothstep(1.0h, 1.0h - _HeadFade, (half)input.uv.x);
                half tailMask = smoothstep(0.0h, _TailFade, (half)input.uv.x);
                half along = headMask * tailMask;

                half core = pow(radial, _CorePower) * along;
                half outer = pow(radial, _OuterPower) * along;

                half3 rgb = (_OuterColor.rgb * outer + _CoreColor.rgb * core) * input.color.rgb * input.color.a;
                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
