Shader "Pogo Park/Moving Gravity Visual"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Arrow Texture", 2D) = "white" {}
        [MainColor] _Tint ("Arrow Tint", Color) = (1, 1, 1, 1)
        _Tiling ("Tiling (X, Y)", Vector) = (2, 4, 0, 0)
        _Speed ("Scroll Speed (X, Y)", Vector) = (0, 1, 0, 0)
        _ArrowRotation ("Arrow Rotation (Degrees)", Range(-180, 180)) = -90
        _Opacity ("Opacity", Range(0, 1)) = 0.75
        _GlowColor ("Glow Color", Color) = (0.25, 0.8, 1, 1)
        _EmissionStrength ("Emission Strength", Range(0, 4)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _Tiling;
                float4 _Speed;
                float4 _GlowColor;
                float _ArrowRotation;
                float _Opacity;
                float _EmissionStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                return output;
            }

            float2 GetFaceUV(float3 positionOS, float3 normalOS)
            {
                float3 faceAxis = abs(normalize(normalOS));

                // Keep world-up/down arrows vertical on all four vertical faces.
                if (faceAxis.x > faceAxis.z && faceAxis.x > faceAxis.y)
                    return float2(positionOS.z, positionOS.y) + 0.5;

                if (faceAxis.z > faceAxis.y)
                    return float2(positionOS.x, positionOS.y) + 0.5;

                // The top and bottom faces use their two in-plane axes.
                return float2(positionOS.x, positionOS.z) + 0.5;
            }

            float2 RotateUV(float2 uv, float angleDegrees)
            {
                float angle = radians(angleDegrees);
                float sine;
                float cosine;
                sincos(angle, sine, cosine);

                uv -= 0.5;
                uv = float2(
                    cosine * uv.x - sine * uv.y,
                    sine * uv.x + cosine * uv.y);
                return uv + 0.5;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = GetFaceUV(input.positionOS, input.normalOS);
                uv = RotateUV(uv, _ArrowRotation);
                uv *= _Tiling.xy;
                uv += _Time.y * _Speed.xy;

                half4 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half3 arrowColor = textureColor.rgb * _Tint.rgb;
                half alpha = textureColor.a * _Tint.a * _Opacity;

                // Adds colored emission to the arrow pixels; Bloom can create a soft halo.
                half3 colorWithGlow = arrowColor + arrowColor * _GlowColor.rgb * _EmissionStrength;
                return half4(colorWithGlow, alpha);
            }
            ENDHLSL
        }
    }
}
