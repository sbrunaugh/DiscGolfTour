Shader "DiscGolfTour/TreeFoliage"
{
    Properties
    {
        _PineDeepColor("Pine Deep Color", Color) = (0.07, 0.18, 0.09, 1)
        _PineTipColor("Pine Tip Color", Color) = (0.16, 0.34, 0.14, 1)
        _LeafDeepColor("Hardwood Deep Color", Color) = (0.11, 0.25, 0.09, 1)
        _LeafTipColor("Hardwood Tip Color", Color) = (0.26, 0.45, 0.15, 1)
        _WarmVariationColor("Warm Tint Color", Color) = (0.32, 0.43, 0.13, 1)
        _LeafNoiseScale("Leaf Mottling Scale", Float) = 2.6
        _LeafBumpStrength("Leaf Normal Breakup", Range(0.0, 1.0)) = 0.28
        _Translucency("Sun Translucency", Range(0.0, 1.0)) = 0.34
        _WindDirection("Wind Direction XZ", Vector) = (0.8, 0.0, 0.6, 0.0)
        _WindSpeed("Wind Speed", Float) = 1.25
        _WindStrength("Wind Strength (m)", Float) = 0.065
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

        CBUFFER_START(UnityPerMaterial)
            half4 _PineDeepColor;
            half4 _PineTipColor;
            half4 _LeafDeepColor;
            half4 _LeafTipColor;
            half4 _WarmVariationColor;
            float _LeafNoiseScale;
            float _LeafBumpStrength;
            float _Translucency;
            float4 _WindDirection;
            float _WindSpeed;
            float _WindStrength;
        CBUFFER_END

        float3 ApplyTreeWind(float3 posWS, float flutter)
        {
            float2 windDir = normalize(_WindDirection.xz + float2(1e-4, 0.0));
            float phase = posWS.x * 0.27 + posWS.z * 0.31 + posWS.y * 0.43;
            float wave = sin(phase + _Time.y * _WindSpeed) * 0.65
                       + sin(posWS.x * 1.4 - posWS.z * 1.1 + posWS.y * 1.7 + _Time.y * (_WindSpeed * 1.85)) * 0.35;
            float disp = wave * _WindStrength * flutter;
            posWS.xz += windDir * disp;
            posWS.y += sin(phase * 1.9 + _Time.y * (_WindSpeed * 1.4)) * (_WindStrength * 0.28 * flutter);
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

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GrassCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 vertColor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyTreeWind(posWS, input.color.b);
                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.vertColor = input.color.rgb;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;
                float species = input.uv.x;
                float treeTint = input.uv.y;
                float ao = input.vertColor.r;
                float tipGrad = input.vertColor.g;

                float2 leafCoord = posWS.xz * _LeafNoiseScale + float2(posWS.y * 1.7, -posWS.y * 1.3);
                float mottle = DgtFbm3(leafCoord);

                float eps = 0.06;
                float mX = DgtFbm3(leafCoord + float2(eps, 0.0));
                float mZ = DgtFbm3(leafCoord + float2(0.0, eps));
                float dX = (mX - mottle) / eps;
                float dZ = (mZ - mottle) / eps;

                float camDist = length(_WorldSpaceCameraPos.xyz - posWS);
                float bumpFade = 1.0 - smoothstep(18.0, 60.0, camDist);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 baseNorm = normalize(input.normalWS);
                float faceSign = dot(viewDirWS, baseNorm) >= 0.0 ? 1.0 : -1.0;
                float3 normalWS = normalize(baseNorm * faceSign + float3(-dX, 0.0, -dZ) * (_LeafBumpStrength * bumpFade));

                float3 pineCol = lerp(float3(_PineDeepColor.rgb), float3(_PineTipColor.rgb), tipGrad);
                float3 leafCol = lerp(float3(_LeafDeepColor.rgb), float3(_LeafTipColor.rgb), tipGrad);
                float3 albedo = lerp(pineCol, leafCol, species);

                albedo = lerp(albedo, float3(_WarmVariationColor.rgb), treeTint * 0.28);
                albedo *= lerp(0.86, 1.14, mottle);
                albedo *= ao;

                float4 shadowCoord = TransformWorldToShadowCoord(posWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half3 ambient = SampleSH(normalWS);
                half atten = half(mainLight.distanceAttenuation * mainLight.shadowAttenuation);
                half wrapNdotL = saturate((dot(normalWS, mainLight.direction) + 0.28h) / 1.28h);
                half backLit = pow(saturate(dot(viewDirWS, -float3(mainLight.direction))), 2.5h) * half(tipGrad * _Translucency);

                half3 color = mainLight.color * atten * half3(albedo) * (wrapNdotL + backLit) + half3(albedo) * ambient;
                color = BlendDistanceFog(color, input.positionCS);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }

            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyTreeWind(posWS, input.color.b);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirWS = normalize(_LightPosition - posWS);
            #else
                float3 lightDirWS = _LightDirection;
            #endif

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, lightDirWS));
                output.positionCS = ApplyShadowClamping(posCS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_TARGET
            {
                return 0;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                posWS = ApplyTreeWind(posWS, input.color.b);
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
