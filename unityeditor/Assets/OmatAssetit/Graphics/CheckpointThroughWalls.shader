Shader "KuuppaKart/CheckpointThroughWalls"
{
    Properties
    {
        _GlowColor ("Glow Color", Color) = (1, 0.08, 0.03, 0.95)
        _OutlineWidth ("Outline Width", Range(0.001, 0.35)) = 0.12
        _PulseSpeed ("Pulse Speed", Range(0, 10)) = 3.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+100"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "ThroughWallsGlow"

            Tags
            {
                "LightMode" = "SRPDefaultUnlit"
            }

            Blend SrcAlpha One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlowColor;
                float _OutlineWidth;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;

                float3 expandedPosition = input.positionOS.xyz +
                    normalize(input.normalOS) * _OutlineWidth;

                output.positionHCS = TransformObjectToHClip(expandedPosition);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half pulse = 0.7h + 0.3h * sin(_Time.y * _PulseSpeed);

                return half4(_GlowColor.rgb * pulse, _GlowColor.a);
            }

            ENDHLSL
        }
    }
}