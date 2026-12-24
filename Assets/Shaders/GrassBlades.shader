Shader "DiscGolfTour/GrassBlades"
{
    Properties
    {
        _DeepGrassColor("Fairway Deep Color", Color) = (0.14, 0.31, 0.09, 1)
        _MidGrassColor("Fairway Mid Color", Color) = (0.24, 0.48, 0.14, 1)
        _HighlightGrassColor("Fairway Tip Highlight", Color) = (0.36, 0.60, 0.21, 1)
        _GreenGrassColor("Putting Green Color", Color) = (0.28, 0.56, 0.17, 1)
        _DryPatchColor("Fairway Dry Patch Color", Color) = (0.24, 0.30, 0.13, 1)

        _RoughGrassColor("Rough Root Grass Color", Color) = (0.11, 0.19, 0.06, 1)
        _RoughDryThatchColor("Rough Dry Thatch Color", Color) = (0.28, 0.24, 0.11, 1)
        _RoughSoilColor("Rough Woodland Soil Color", Color) = (0.16, 0.12, 0.07, 1)
        _RoughTipColor("Rough Wild Seed-Tip Color", Color) = (0.44, 0.40, 0.19, 1)

        _StripeWidth("Mowing Stripe Width (m)", Float) = 4.5
        _StripeStrength("Mowing Stripe Strength", Range(0.0, 0.25)) = 0.095
        _MacroScale("Macro Noise Scale", Float) = 0.045

        _RootAO("Root Ambient Occlusion", Range(0.0, 0.8)) = 0.50
        _TipBrightness("Tip Highlight Boost", Range(0.0, 1.0)) = 0.46
        _Translucency("Sun Translucency", Range(0.0, 1.0)) = 0.30
        _WindDirection("Wind Direction XZ", Vector) = (0.8, 0.0, 0.6, 0.0)
        _WindSpeed("Wind Speed", Float) = 1.65
        _WindStrength("Fairway Wind Strength (m)", Float) = 0.015
        _RoughWindStrength("Rough Wind Strength (m)", Float) = 0.085
        _FadeStartDist("Fairway Fade Start (m)", Float) = 22.0
        _FadeEndDist("Fairway Fade End (m)", Float) = 35.0
        _RoughFadeStartDist("Rough Fade Start (m)", Float) = 56.0
        _RoughFadeEndDist("Rough Fade End (m)", Float) = 76.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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
            half4 _RoughTipColor;
            float _StripeWidth;
            float _StripeStrength;
            float _MacroScale;
            float _RootAO;
            float _TipBrightness;
            float _Translucency;
            float4 _WindDirection;
            float _WindSpeed;
            float _WindStrength;
            float _RoughWindStrength;
            float _FadeStartDist;
            float _FadeEndDist;
            float _RoughFadeStartDist;
            float _RoughFadeEndDist;
        CBUFFER_END

        float3 ComputeDisplacedBladeWorldPos(float3 positionOS, float3 bladeParams)
        {
            float3 rootWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float3 posWS = TransformObjectToWorld(positionOS);

            float sd = 0.0;
            float progressM = 0.0;
            float distToBasket = 999.0;
            DgtSampleFairwayMap(rootWS.xz, sd, progressM, distToBasket);
            float fairwayMask = smoothstep(-0.35, 0.35, sd);

            float fadeStart = lerp(_RoughFadeStartDist, _FadeStartDist, fairwayMask);
            float fadeEnd = lerp(_RoughFadeEndDist, _FadeEndDist, fairwayMask);
            float windStr = lerp(_RoughWindStrength, _WindStrength, fairwayMask);

            float camDist = length(_WorldSpaceCameraPos.xyz - rootWS);
            float distScale = 1.0 - smoothstep(fadeStart, fadeEnd, camDist);
            posWS.y = lerp(rootWS.y, posWS.y, distScale);

            float t = bladeParams.z;
            float phase = bladeParams.y * 6.2831853;
            float gust = sin(rootWS.x * 0.32 + rootWS.z * 0.24 + _Time.y * _WindSpeed) * 0.65
                       + sin(rootWS.x * 0.85 - rootWS.z * 0.70 + _Time.y * (_WindSpeed * 1.45) + phase) * 0.35;
            float2 windDir = normalize(_WindDirection.xz + float2(1e-4, 0.0));
            float sway = gust * windStr * (t * t) * distScale;

            posWS.xz += windDir * sway;
            posWS.y -= abs(sway) * 0.22;
            return posWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 faceNormalWS : TEXCOORD1;
                float3 bladeParams : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posWS = ComputeDisplacedBladeWorldPos(input.positionOS.xyz, input.color.rgb);
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.faceNormalWS = TransformObjectToWorldNormal(input.normalOS);
                output.bladeParams = input.color.rgb;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float bladeRand = input.bladeParams.x;
                float t = input.bladeParams.z;

                float sd = 0.0;
                float fairwayMask = 0.0;
                float greenMask = 0.0;
                float c1RingMask = 0.0;
                float stripeVal = 0.5;
                float roughClump = 0.0;

                float3 albedo = EvaluateCourseGroundPalette(
                    input.positionWS.xz,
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

                albedo *= lerp(0.88, 1.14, bladeRand);
                float ao = lerp(1.0 - _RootAO, 1.12, smoothstep(0.0, 0.80, t));

                float3 roughTip = lerp(float3(_RoughGrassColor.rgb) * 1.35, float3(_RoughTipColor.rgb), saturate(bladeRand * 0.65 + roughClump * 0.45));
                float3 tipCol = lerp(roughTip, float3(_HighlightGrassColor.rgb), fairwayMask);
                float tipStrength = lerp(_TipBrightness * 1.25, _TipBrightness, fairwayMask);
                albedo = lerp(albedo, tipCol, t * tipStrength);
                albedo *= ao;

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float faceSign = dot(viewDirWS, input.faceNormalWS) >= 0.0 ? 1.0 : -1.0;
                float3 normalWS = normalize(lerp(input.faceNormalWS * faceSign, float3(0.0, 1.0, 0.0), 0.72));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half3 ambient = SampleSH(normalWS);
                half atten = half(mainLight.distanceAttenuation * mainLight.shadowAttenuation);
                half wrapNdotL = saturate((dot(normalWS, mainLight.direction) + 0.22h) / 1.22h);

                half backLit = pow(saturate(dot(viewDirWS, -float3(mainLight.direction))), 3.0h) * half(t * _Translucency);
                float3 halfDir = SafeNormalize(float3(mainLight.direction) + viewDirWS);
                half spec = pow(saturate(dot(normalWS, halfDir)), 18.0h) * half(0.04 * t);

                half3 direct = mainLight.color * atten * (half3(albedo) * (wrapNdotL + backLit) + spec);
                half3 color = direct + half3(albedo) * ambient;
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

            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 posWS = ComputeDisplacedBladeWorldPos(input.positionOS.xyz, input.color.rgb);
                output.positionCS = TransformWorldToHClip(posWS);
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
