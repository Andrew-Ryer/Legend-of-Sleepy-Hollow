Shader "Skybox/Procedural Day URP"
{
    Properties
    {
        _DayTopColor ("Sky Top", Color) = (0.05, 0.35, 0.9, 1)
        _DayHorizonColor ("Horizon", Color) = (0.6, 0.85, 1, 1)

        _SunColor ("Sun Color", Color) = (1, 0.85, 0.45, 1)
        _SunSize ("Sun Size", Range(0.0001, 0.1)) = 0.015
        _SunGlowSize ("Sun Glow Size", Range(0.01, 1)) = 0.25
        _SunIntensity ("Sun Intensity", Range(0, 20)) = 4
        _SunDirection ("Sun Direction", Vector) = (0, 1, 0, 0)

        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Exposure ("Exposure", Range(0, 8)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "ProceduralDaySky"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DayTopColor;
                half4 _DayHorizonColor;
                half4 _SunColor;
                half _SunSize;
                half _SunGlowSize;
                half _SunIntensity;
                float4 _SunDirection;
                half4 _Tint;
                half _Exposure;
                float _Rotation;
            CBUFFER_END

            float3 RotateAroundY(float3 direction, float degrees)
            {
                float radians = degrees * PI / 180.0;
                float sine;
                float cosine;
                sincos(radians, sine, cosine);

                float2 rotated = mul(
                    float2x2(cosine, -sine, sine, cosine),
                    direction.xz
                );

                return normalize(float3(rotated.x, direction.y, rotated.y));
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionWS = RotateAroundY(input.positionOS.xyz, _Rotation);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.directionWS);

                float height01 = saturate(direction.y * 0.5 + 0.5);
                float gradient = smoothstep(0.0, 1.0, height01);
                half3 color = lerp(
                    _DayHorizonColor.rgb,
                    _DayTopColor.rgb,
                    gradient
                );

                float3 sunDirection = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(direction, sunDirection));

                float sunDisk = smoothstep(1.0 - _SunSize, 1.0, sunDot);
                float sunGlow = smoothstep(1.0 - _SunGlowSize, 1.0, sunDot);
                sunGlow *= sunGlow;

                half3 sunColor = _SunColor.rgb * _SunIntensity;
                color += sunColor * sunGlow * 0.35;
                color += sunColor * sunDisk;

                color *= _Tint.rgb * _Exposure;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}