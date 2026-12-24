Shader "DiscGolfTour/FairwayTurf"
{
    Properties
    {
        _DeepGrassColor("Fairway Deep Color", Color) = (0.14, 0.31, 0.09, 1)
        _MidGrassColor("Fairway Mid Color", Color) = (0.24, 0.48, 0.14, 1)
        _HighlightGrassColor("Fairway Highlight Color", Color) = (0.36, 0.60, 0.21, 1)
        _GreenGrassColor("Putting Green Color", Color) = (0.28, 0.56, 0.17, 1)
        _DryPatchColor("Fairway Dry Patch Color", Color) = (0.24, 0.30, 0.13, 1)

        _RoughGrassColor("Rough Grass Color", Color) = (0.11, 0.19, 0.06, 1)
        _RoughDryThatchColor("Rough Dry Thatch Color", Color) = (0.28, 0.24, 0.11, 1)
        _RoughSoilColor("Rough Woodland Soil Color", Color) = (0.16, 0.12, 0.07, 1)

        _StripeWidth("Mowing Stripe Width (m)", Float) = 4.5
        _StripeStrength("Mowing Stripe Strength", Range(0.0, 0.25)) = 0.095
        _MacroScale("Macro Noise Scale", Float) = 0.045
        _MicroScale("Fairway Grain Scale", Float) = 4.2
        _NormalStrength("Fairway Normal Strength", Range(0.0, 1.0)) = 0.22
        _RoughMicroScale("Rough Grain Scale", Float) = 1.35
        _RoughNormalStrength("Rough Normal Strength", Range(0.0, 1.0)) = 0.62
        _Smoothness("Turf Smoothness", Range(0.0, 1.0)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GrassCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepGrassColor;
                half4 _MidGrassColor;
                half4 _HighlightGrassColor;
                half4 _GreenGrassColor;
                half4 _DryPatchColor;
                half4 _RoughGrassColor;
                half4 _RoughDryThatchColor;
                half4 _RoughSoilColor;
                float _StripeWidth;
                float _StripeStrength;
                float _MacroScale;
                float _MicroScale;
                float _NormalStrength;
                float _RoughMicroScale;
                float _RoughNormalStrength;
                float _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;

                float sd = 0.0;
                float fairwayMask = 0.0;
                float greenMask = 0.0;
                float c1RingMask = 0.0;
                float stripeVal = 0.5;
                float roughClump = 0.0;

                float3 albedo = EvaluateCourseGroundPalette(
                    posWS.xz,
                    float3(_DeepGrassColor.rgb),
                    float3(_MidGrassColor.rgb),
                    float3(_GreenGrassColor.rgb),
                    float3(_DryPatchColor.rgb),
                    float3(_RoughGrassColor.rgb),
                    float3(_RoughDryThatchColor.rgb),
                    float3(_RoughSoilColor.rgb),
                    _StripeWidth,
                    _StripeStrength,
                    _MacroScale,
                    sd,
                    fairwayMask,
                    greenMask,
                    c1RingMask,
                    stripeVal,
                    roughClump);

                float camDist = length(_WorldSpaceCameraPos.xyz - posWS);
                float microFade = 1.0 - smoothstep(14.0, 52.0, camDist);

                // Fairway fine mowed grain
                float2 fwMicroUV = posWS.xz * _MicroScale;
                float fwMicro = DgtFbm3(fwMicroUV);
                float fwEps = 0.04;
                float fwDX = (DgtFbm3(fwMicroUV + float2(fwEps, 0.0)) - fwMicro) / fwEps;
                float fwDZ = (DgtFbm3(fwMicroUV + float2(0.0, fwEps)) - fwMicro) / fwEps;

                // Rough coarse lumpy thatch/soil grain
                float2 rMicroUV = posWS.xz * _RoughMicroScale;
                float rMicro = DgtRoughClumpNoise(rMicroUV);
                float rDetail = DgtValueNoise(posWS.xz * (_RoughMicroScale * 4.5));
                float rEps = 0.08;
                float rDX = (DgtRoughClumpNoise(rMicroUV + float2(rEps, 0.0)) - rMicro) / rEps;
                float rDZ = (DgtRoughClumpNoise(rMicroUV + float2(0.0, rEps)) - rMicro) / rEps;

                float dX = lerp(rDX, fwDX, fairwayMask);
                float dZ = lerp(rDZ, fwDZ, fairwayMask);
                float normalStr = lerp(_RoughNormalStrength, _NormalStrength, fairwayMask);
                float mowTiltZ = (stripeVal - 0.5) * 0.12 * fairwayMask;

                float3 normalWS = normalize(float3(
                    -dX * normalStr * microFade,
                    1.0,
                    -dZ * normalStr * microFade + mowTiltZ));

                float fwGrainContrast = lerp(0.92, 1.08, fwMicro);
                float rGrainContrast = lerp(0.76, 1.24, saturate(rMicro * 0.7 + rDetail * 0.3));
                albedo *= lerp(1.0, lerp(rGrainContrast, fwGrainContrast, fairwayMask), microFade);
                albedo = lerp(
                    albedo,
                    float3(_HighlightGrassColor.rgb),
                    smoothstep(0.56, 0.86, fwMicro) * 0.18 * fairwayMask * microFade);

                float4 shadowCoord = TransformWorldToShadowCoord(posWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half3 ambient = SampleSH(normalWS);
                half atten = half(mainLight.distanceAttenuation * mainLight.shadowAttenuation);
                half wrapNdotL = saturate((dot(normalWS, mainLight.direction) + 0.20h) / 1.20h);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 halfDir = SafeNormalize(float3(mainLight.direction) + viewDirWS);
                float localSmoothness = lerp(0.03, _Smoothness, fairwayMask);
                half spec = pow(saturate(dot(normalWS, halfDir)), 20.0h) * half(localSmoothness * 0.24);

                half3 color = mainLight.color * atten * (half3(albedo) * wrapNdotL + spec) + half3(albedo) * ambient;
                color = BlendDistanceFog(color, input.positionCS);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
