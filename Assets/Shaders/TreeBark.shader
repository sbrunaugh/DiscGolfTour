Shader "DiscGolfTour/TreeBark"
{
    Properties
    {
        _PineBarkDark("Pine Bark Dark", Color) = (0.17, 0.11, 0.08, 1)
        _PineBarkLight("Pine Bark Light", Color) = (0.34, 0.22, 0.15, 1)
        _HardwoodBarkDark("Hardwood Bark Dark", Color) = (0.18, 0.16, 0.14, 1)
        _HardwoodBarkLight("Hardwood Bark Light", Color) = (0.36, 0.33, 0.29, 1)
        _MossColor("Root Moss Color", Color) = (0.14, 0.24, 0.10, 1)
        _FurrowScaleX("Furrow Radial Scale", Float) = 9.0
        _FurrowScaleY("Furrow Vertical Scale", Float) = 1.4
        _NormalStrength("Bark Normal Strength", Range(0.0, 1.0)) = 0.45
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

            Cull Back
            ZWrite On
            ZTest LEqual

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
                half4 _PineBarkDark;
                half4 _PineBarkLight;
                half4 _HardwoodBarkDark;
                half4 _HardwoodBarkLight;
                half4 _MossColor;
                float _FurrowScaleX;
                float _FurrowScaleY;
                float _NormalStrength;
            CBUFFER_END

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
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.vertColor = input.color.rgb;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;
                float3 baseNormalWS = normalize(input.normalWS);

                float ao = input.vertColor.r;
                float species = input.vertColor.g;
                float heightAboveRoot = input.vertColor.b;

                float2 barkUV = float2(input.uv.x * _FurrowScaleX, input.uv.y * _FurrowScaleY);
                float furrow = DgtFbm3(barkUV);
                float fine = DgtFbm3(input.uv * float2(22.0, 5.5));

                float eps = 0.05;
                float furrowU = DgtFbm3(barkUV + float2(eps, 0.0));
                float furrowV = DgtFbm3(barkUV + float2(0.0, eps));
                float dU = (furrowU - furrow) / eps;
                float dV = (furrowV - furrow) / eps;

                float camDist = length(_WorldSpaceCameraPos.xyz - posWS);
                float bumpFade = 1.0 - smoothstep(15.0, 55.0, camDist);

                float3 tangentWS = normalize(cross(float3(0.0, 1.0, 0.0), baseNormalWS) + float3(1e-4, 0.0, 0.0));
                float3 bitangentWS = normalize(cross(baseNormalWS, tangentWS));
                float3 normalWS = normalize(baseNormalWS - (tangentWS * dU + bitangentWS * (dV * 0.4)) * (_NormalStrength * bumpFade));

                float3 pineCol = lerp(float3(_PineBarkDark.rgb), float3(_PineBarkLight.rgb), saturate(furrow * 0.8 + fine * 0.35));
                float3 hardCol = lerp(float3(_HardwoodBarkDark.rgb), float3(_HardwoodBarkLight.rgb), saturate(furrow * 0.8 + fine * 0.35));
                float3 albedo = lerp(pineCol, hardCol, species);

                float mossMask = smoothstep(0.65, 0.0, heightAboveRoot) * saturate(fine * 1.4) * 0.30;
                albedo = lerp(albedo, float3(_MossColor.rgb), mossMask);
                albedo *= ao;

                float4 shadowCoord = TransformWorldToShadowCoord(posWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half3 ambient = SampleSH(normalWS);
                half atten = half(mainLight.distanceAttenuation * mainLight.shadowAttenuation);
                half ndotl = saturate(dot(normalWS, mainLight.direction));

                half3 color = mainLight.color * (atten * ndotl) * half3(albedo) + half3(albedo) * ambient;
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

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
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
