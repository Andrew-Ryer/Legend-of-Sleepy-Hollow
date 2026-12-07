Shader "Skybox/Procedural Day URP Cloud Layers"
{
    Properties
    {
        [Header(Day Sky)]
        _DayTopColor ("Sky Top Color", Color) = (0.05, 0.35, 0.9, 1)
        _DayHorizonColor ("Horizon Color", Color) = (0.6, 0.85, 1, 1)
        _Tint ("Tint Color", Color) = (1, 1, 1, 1)
        _Exposure ("Exposure", Range(0, 8)) = 1
        _Rotation ("Sky Rotation", Range(0, 360)) = 0

        [Header(Sun)]
        _SunColor ("Sun Color", Color) = (1, 0.85, 0.45, 1)
        _SunSize ("Sun Size", Range(0.0001, 0.1)) = 0.015
        _SunGlowSize ("Sun Glow Size", Range(0.01, 1)) = 0.25
        _SunIntensity ("Sun Intensity", Range(0, 20)) = 4
        _SunDirection ("Sun Direction", Vector) = (0, 1, 0, 0)
        _SunFadeStart ("Sun Fade Start", Range(-1, 1)) = 0.05
        _SunFadeEnd ("Sun Fade End", Range(-1, 1)) = -0.1

        [Header(Cloud Pattern)]
        _CloudSeed ("Cloud Pattern Seed", Range(0, 1000)) = 1

        [Header(Low Cloud Layer)]
        _Cloud1Color ("Low Cloud Color", Color) = (1, 1, 1, 1)
        _Cloud1Height ("Low Layer Height", Range(10, 1000)) = 100
        _Cloud1Scale ("Low Cloud Size", Range(10, 1000)) = 180
        _Cloud1Coverage ("Low Cloud Coverage", Range(0, 1)) = 0.48
        _Cloud1Softness ("Low Cloud Edge Softness", Range(0.001, 0.4)) = 0.08
        _Cloud1Wind ("Low Layer Wind (U, V)", Vector) = (0.003, 0.001, 0, 0)

        [Header(Middle Cloud Layer)]
        _Cloud2Color ("Middle Cloud Color", Color) = (0.92, 0.96, 1, 1)
        _Cloud2Height ("Middle Layer Height", Range(10, 1000)) = 250
        _Cloud2Scale ("Middle Cloud Size", Range(10, 1000)) = 260
        _Cloud2Coverage ("Middle Cloud Coverage", Range(0, 1)) = 0.42
        _Cloud2Softness ("Middle Cloud Edge Softness", Range(0.001, 0.4)) = 0.07
        _Cloud2Wind ("Middle Layer Wind (U, V)", Vector) = (-0.002, 0.0015, 0, 0)

        [Header(High Cloud Layer)]
        _Cloud3Color ("High Cloud Color", Color) = (0.82, 0.9, 1, 1)
        _Cloud3Height ("High Layer Height", Range(10, 1000)) = 500
        _Cloud3Scale ("High Cloud Size", Range(10, 1000)) = 360
        _Cloud3Coverage ("High Cloud Coverage", Range(0, 1)) = 0.36
        _Cloud3Softness ("High Cloud Edge Softness", Range(0.001, 0.4)) = 0.06
        _Cloud3Wind ("High Layer Wind (U, V)", Vector) = (0.001, -0.001, 0, 0)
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
            #pragma vertex Vert
            #pragma fragment Frag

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
                half4 _Tint;
                half _Exposure;
                float _Rotation;

                half4 _SunColor;
                half _SunSize;
                half _SunGlowSize;
                half _SunIntensity;
                float4 _SunDirection;
                half _SunFadeStart;
                half _SunFadeEnd;

                float _CloudSeed;

                half4 _Cloud1Color;
                float _Cloud1Height;
                float _Cloud1Scale;
                float _Cloud1Coverage;
                float _Cloud1Softness;
                float4 _Cloud1Wind;

                half4 _Cloud2Color;
                float _Cloud2Height;
                float _Cloud2Scale;
                float _Cloud2Coverage;
                float _Cloud2Softness;
                float4 _Cloud2Wind;

                half4 _Cloud3Color;
                float _Cloud3Height;
                float _Cloud3Scale;
                float _Cloud3Coverage;
                float _Cloud3Softness;
                float4 _Cloud3Wind;
            CBUFFER_END

            float3 RotateAroundYInDegrees(float3 dir, float degrees)
            {
                float radians = degrees * PI / 180.0;
                float s;
                float c;
                sincos(radians, s, c);

                float2x2 rotationMatrix = float2x2(c, -s, s, c);
                float2 rotatedXZ = mul(rotationMatrix, dir.xz);

                return normalize(float3(rotatedXZ.x, dir.y, rotatedXZ.y));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionWS =
                    RotateAroundYInDegrees(input.positionOS.xyz, _Rotation);
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 local = frac(p);

                local = local * local * (3.0 - 2.0 * local);

                float bottomLeft = Hash21(cell);
                float bottomRight = Hash21(cell + float2(1.0, 0.0));
                float topLeft = Hash21(cell + float2(0.0, 1.0));
                float topRight = Hash21(cell + float2(1.0, 1.0));

                float bottom = lerp(bottomLeft, bottomRight, local.x);
                float top = lerp(topLeft, topRight, local.x);

                return lerp(bottom, top, local.y);
            }

            float CloudNoise(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.5;

                value += ValueNoise(p) * amplitude;
                p = p * 2.03 + float2(17.1, 9.2);
                amplitude *= 0.5;

                value += ValueNoise(p) * amplitude;
                p = p * 2.01 + float2(8.3, 21.7);
                amplitude *= 0.5;

                value += ValueNoise(p) * amplitude;
                p = p * 2.02 + float2(13.7, 5.8);
                amplitude *= 0.5;

                value += ValueNoise(p) * amplitude;

                return value / 0.9375;
            }

            float SampleCloudLayer(
                float3 direction,
                float layerHeight,
                float cloudScale,
                float coverage,
                float softness,
                float4 wind,
                float seed)
            {
                float safeY = max(direction.y, 0.025);
                float2 planePosition = direction.xz * (layerHeight / safeY);
                float2 uv = planePosition / max(cloudScale, 0.01);

                uv += float2(seed * 19.19, seed * 73.73);
                uv += wind.xy * _Time.y;

                float noise = CloudNoise(uv);
                float threshold = 1.0 - coverage;
                float edge = max(softness, 0.001);

                float cloudMask = smoothstep(
                    threshold - edge,
                    threshold + edge,
                    noise
                );

                float horizonFade = smoothstep(0.015, 0.18, direction.y);

                return cloudMask * horizonFade;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.directionWS);

                // Restored from the previous shader: map the full direction
                // range from bottom (-1) through the horizon (0) to the top (1).
                float height01 = saturate(direction.y * 0.5 + 0.5);
                float gradient = smoothstep(0.0, 1.0, height01);

                half3 skyColor = lerp(
                    _DayHorizonColor.rgb,
                    _DayTopColor.rgb,
                    gradient
                );

                float3 sunDirection = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(direction, sunDirection));

                float sunDisk = smoothstep(
                    1.0 - _SunSize,
                    1.0,
                    sunDot
                );

                float sunGlow = smoothstep(
                    1.0 - _SunGlowSize,
                    1.0,
                    sunDot
                );
                sunGlow *= sunGlow;

                float sunVisibility = smoothstep(
                    _SunFadeEnd,
                    _SunFadeStart,
                    sunDirection.y
                );

                half3 sunColor = _SunColor.rgb * _SunIntensity * sunVisibility;

                skyColor += sunColor * sunGlow * 0.35;
                skyColor += sunColor * sunDisk;

                float cloud1 = SampleCloudLayer(
                    direction,
                    _Cloud1Height,
                    _Cloud1Scale,
                    _Cloud1Coverage,
                    _Cloud1Softness,
                    _Cloud1Wind,
                    _CloudSeed
                );

                float cloud2 = SampleCloudLayer(
                    direction,
                    _Cloud2Height,
                    _Cloud2Scale,
                    _Cloud2Coverage,
                    _Cloud2Softness,
                    _Cloud2Wind,
                    _CloudSeed + 31.7
                );

                float cloud3 = SampleCloudLayer(
                    direction,
                    _Cloud3Height,
                    _Cloud3Scale,
                    _Cloud3Coverage,
                    _Cloud3Softness,
                    _Cloud3Wind,
                    _CloudSeed + 83.1
                );

                skyColor = lerp(skyColor, _Cloud1Color.rgb, cloud1);
                skyColor = lerp(skyColor, _Cloud2Color.rgb, cloud2);
                skyColor = lerp(skyColor, _Cloud3Color.rgb, cloud3);

                skyColor *= _Tint.rgb;
                skyColor *= _Exposure;

                return half4(skyColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}