Shader "Custom/Lava Shader Reworked URP"
{
    Properties
    {
        _Noise_0 ("Noise 0", 2D) = "gray" {}
        _Noise_1 ("Noise 1", 2D) = "gray" {}
        _ColorA ("Color A", Color) = (0.8566, 0.5501, 0.1471, 1)
        _ColorB ("Color B", Color) = (0.6151, 0.2738, 0.0638, 1)
        _ColorC ("Color C", Color) = (1, 0.5455, 0.1113, 1)
        _Gradient ("Displacement Gradient", Vector) = (0.15, 0.98, 0, 0)
        _ColorGradient ("Color Gradient", Vector) = (0.06, 0.34, 0.49, 0)
        _Height ("Height", Float) = 0.43
        _TriplanarBlend ("Triplanar Blend", Range(1, 16)) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise_0);
            SAMPLER(sampler_Noise_0);
            TEXTURE2D(_Noise_1);
            SAMPLER(sampler_Noise_1);

            CBUFFER_START(UnityPerMaterial)
                float4 _Noise_0_ST;
                float4 _Noise_1_ST;
                float4 _ColorA;
                float4 _ColorB;
                float4 _ColorC;
                float4 _Gradient;
                float4 _ColorGradient;
                float _Height;
                float _TriplanarBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            float3 GetTriplanarWeights(float3 normalWS)
            {
                float3 weights = pow(abs(normalize(normalWS)), _TriplanarBlend);
                return weights / max(weights.x + weights.y + weights.z, 1e-5);
            }

            float SampleTriplanarNoiseLOD(
                TEXTURE2D_PARAM(noiseTexture, noiseSampler),
                float3 positionWS,
                float3 normalWS,
                float4 textureST,
                float timeValue)
            {
                float tile = max(abs(textureST.x), 1e-4);
                float3 flow = float3(textureST.z, textureST.w, textureST.z) * timeValue;
                float3 p = positionWS * tile + flow;
                float3 weights = GetTriplanarWeights(normalWS);

                float xProjection = SAMPLE_TEXTURE2D_LOD(
                    noiseTexture, noiseSampler, p.zy, 0).r;
                float yProjection = SAMPLE_TEXTURE2D_LOD(
                    noiseTexture, noiseSampler, p.xz, 0).r;
                float zProjection = SAMPLE_TEXTURE2D_LOD(
                    noiseTexture, noiseSampler, p.xy, 0).r;

                return xProjection * weights.x
                     + yProjection * weights.y
                     + zProjection * weights.z;
            }

            float SampleTriplanarNoise(
                TEXTURE2D_PARAM(noiseTexture, noiseSampler),
                float3 positionWS,
                float3 normalWS,
                float4 textureST,
                float timeValue)
            {
                float tile = max(abs(textureST.x), 1e-4);
                float3 flow = float3(textureST.z, textureST.w, textureST.z) * timeValue;
                float3 p = positionWS * tile + flow;
                float3 weights = GetTriplanarWeights(normalWS);

                float xProjection = SAMPLE_TEXTURE2D(
                    noiseTexture, noiseSampler, p.zy).r;
                float yProjection = SAMPLE_TEXTURE2D(
                    noiseTexture, noiseSampler, p.xz).r;
                float zProjection = SAMPLE_TEXTURE2D(
                    noiseTexture, noiseSampler, p.xy).r;

                return xProjection * weights.x
                     + yProjection * weights.y
                     + zProjection * weights.z;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float timeValue = _Time.y;

                float noise0 = SampleTriplanarNoiseLOD(
                    TEXTURE2D_ARGS(_Noise_0, sampler_Noise_0),
                    positionWS, normalWS, _Noise_0_ST, timeValue);
                float noise1 = SampleTriplanarNoiseLOD(
                    TEXTURE2D_ARGS(_Noise_1, sampler_Noise_1),
                    positionWS, normalWS, _Noise_1_ST, timeValue);

                float displacementMask = smoothstep(
                    _Gradient.x,
                    _Gradient.y,
                    noise0 + noise1);

                positionWS.y += displacementMask * _Height;

                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.positionHCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float noise0 = SampleTriplanarNoise(
                    TEXTURE2D_ARGS(_Noise_0, sampler_Noise_0),
                    input.positionWS, input.normalWS, _Noise_0_ST, _Time.y);
                float noise1 = SampleTriplanarNoise(
                    TEXTURE2D_ARGS(_Noise_1, sampler_Noise_1),
                    input.positionWS, input.normalWS, _Noise_1_ST, _Time.y);

                float combinedNoise = saturate((noise0 + noise1) * 0.5);

                float colorBlendAB = smoothstep(
                    _ColorGradient.x, _ColorGradient.y, combinedNoise);
                float colorBlendC = smoothstep(
                    _ColorGradient.y, _ColorGradient.z, combinedNoise);

                half3 colorAB = lerp(_ColorA.rgb, _ColorB.rgb, colorBlendAB);
                half3 finalColor = lerp(colorAB, _ColorC.rgb, colorBlendC);

                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }
    }
}
