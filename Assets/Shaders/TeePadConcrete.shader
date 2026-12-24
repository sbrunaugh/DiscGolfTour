Shader "DiscGolfTour/TeePadConcrete"
{
    Properties
    {
        _ConcreteLight("Concrete Light", Color) = (0.58, 0.57, 0.54, 1)
        _ConcreteMid("Concrete Mid", Color) = (0.47, 0.46, 0.43, 1)
        _ConcreteDark("Concrete Dark", Color) = (0.33, 0.32, 0.30, 1)
        _CreviceColor("Joint & Crack Color", Color) = (0.19, 0.19, 0.17, 1)
        _EdgeDirtColor("Edge Dirt Stain Color", Color) = (0.27, 0.25, 0.20, 1)
        _FoulLineColor("Front Foul Line Color", Color) = (0.82, 0.81, 0.76, 1)
        _FoulLineStrength("Foul Line Opacity", Range(0.0, 1.0)) = 0.42
        _BroomStrength("Broom Finish Strength", Range(0.0, 1.0)) = 0.28
        _GrainStrength("Aggregate Grain Strength", Range(0.0, 1.0)) = 0.50
        _WearStrength("Foot Traffic Wear", Range(0.0, 1.0)) = 0.40
        _CrackStrength("Hairline Crack Strength", Range(0.0, 1.0)) = 0.30
        _NormalStrength("Surface Normal Strength", Range(0.0, 1.0)) = 0.38
        _BaseSmoothness("Concrete Smoothness", Range(0.0, 1.0)) = 0.14
        _PadSize("Pad Size (Width, Length)", Vector) = (1.60, 3.40, 0, 0)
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

            CBUFFER_START(UnityPerMaterial)
                half4 _ConcreteLight;
                half4 _ConcreteMid;
                half4 _ConcreteDark;
                half4 _CreviceColor;
                half4 _EdgeDirtColor;
                half4 _FoulLineColor;
                float _FoulLineStrength;
                float _BroomStrength;
                float _GrainStrength;
                float _WearStrength;
                float _CrackStrength;
                float _NormalStrength;
                float _BaseSmoothness;
                float4 _PadSize;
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
                float3 localPos : TEXCOORD4;
            };

            float TeeHash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float TeeValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = TeeHash21(i);
                float b = TeeHash21(i + float2(1.0, 0.0));
                float c = TeeHash21(i + float2(0.0, 1.0));
                float d = TeeHash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float TeeFbm3(float2 p)
            {
                float value = 0.0;
                float amp = 0.55;
                float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);

                value += amp * TeeValueNoise(p);
                p = mul(rot, p) * 2.03;
                amp = 0.30;
                value += amp * TeeValueNoise(p);
                p = mul(rot, p) * 2.03;
                amp = 0.15;
                value += amp * TeeValueNoise(p);
                return value;
            }

            float TeeFbm4(float2 p)
            {
                float value = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);

                value += amp * TeeValueNoise(p);
                p = mul(rot, p) * 2.04;
                amp = 0.27;
                value += amp * TeeValueNoise(p);
                p = mul(rot, p) * 2.04;
                amp = 0.14;
                value += amp * TeeValueNoise(p);
                p = mul(rot, p) * 2.04;
                amp = 0.07;
                value += amp * TeeValueNoise(p);
                return value;
            }

            float EvaluateSurfaceHeight(
                float2 xz,
                float halfW,
                float halfL,
                float jointZ,
                float broomFade,
                float grainFade)
            {
                float edgeDistX = halfW - abs(xz.x);
                float edgeDistZ = halfL - abs(xz.y);
                float edgeDist = min(edgeDistX, edgeDistZ);

                // Smooth hand-troweled border (~7.5 cm) and control joint shoulders (~2.5 cm)
                float borderMask = smoothstep(0.055, 0.095, edgeDist);
                float jointDist = min(abs(xz.y - jointZ), abs(xz.y + jointZ));
                float jointMask = smoothstep(0.014, 0.032, jointDist);
                float broomMask = borderMask * jointMask;

                // Transverse broom finish (striations stretched along X)
                float broomWave = TeeValueNoise(float2(xz.x * 9.0, xz.y * 92.0));
                float broomFine = TeeValueNoise(float2(xz.x * 16.0 + 4.3, xz.y * 160.0));
                float broomH = ((broomWave * 0.65 + broomFine * 0.35) - 0.5) * broomMask * _BroomStrength * broomFade;

                // Fine sand / aggregate micro-relief
                float grainH = (TeeFbm3(xz * 28.0) - 0.5) * 0.65 * _GrainStrength * grainFade;

                // Subtle trowel-edger ridge at the inner edge of the 7.5 cm frame
                float trowelLip = exp(-pow((edgeDist - 0.075) / 0.012, 2.0)) * 0.12;

                return broomH + grainH - trowelLip;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.localPos = input.positionOS.xyz;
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
                float2 xz = input.localPos.xz;

                float halfW = max(0.25, _PadSize.x * 0.5);
                float halfL = max(0.50, _PadSize.y * 0.5);
                float jointZ = _PadSize.y / 6.0;

                float ao = input.vertColor.r;
                float bevelMask = input.vertColor.g;
                float vertJointMask = input.vertColor.b;

                float camDist = length(_WorldSpaceCameraPos.xyz - posWS);
                float broomFade = 1.0 - smoothstep(7.0, 24.0, camDist);
                float grainFade = 1.0 - smoothstep(10.0, 38.0, camDist);
                float bumpFade = 1.0 - smoothstep(9.0, 32.0, camDist);

                // 1. Macro curing mottling & subtle per-bay tonal shift
                float macro1 = TeeFbm4(xz * 1.15 + float2(3.7, -2.1));
                float macro2 = TeeFbm3(xz * 3.4 + float2(-8.2, 5.4));
                float bayId = step(-jointZ, xz.y) + step(jointZ, xz.y);
                float bayTint = (TeeHash21(float2(bayId * 13.7, 4.1)) - 0.5) * 0.06;

                float3 concreteBase = lerp(float3(_ConcreteDark.rgb), float3(_ConcreteMid.rgb), smoothstep(0.24, 0.58, macro1));
                concreteBase = lerp(concreteBase, float3(_ConcreteLight.rgb), smoothstep(0.52, 0.84, macro1 * 0.7 + macro2 * 0.3));
                concreteBase += bayTint;

                // 2. Transverse broom finish albedo modulation (masked off on smooth troweled frame & joint shoulders)
                float edgeDist = min(halfW - abs(xz.x), halfL - abs(xz.y));
                float borderMask = smoothstep(0.055, 0.095, edgeDist);
                float jointDist = min(abs(xz.y - jointZ), abs(xz.y + jointZ));
                float jointShoulderMask = smoothstep(0.014, 0.032, jointDist);
                float broomMask = borderMask * jointShoulderMask;

                float broomVal = TeeValueNoise(float2(xz.x * 9.0, xz.y * 92.0));
                concreteBase *= lerp(1.0, lerp(0.95, 1.04, broomVal), broomMask * _BroomStrength * broomFade);

                // Troweled perimeter frame reads slightly smoother & lighter
                concreteBase = lerp(concreteBase, concreteBase * 1.05, (1.0 - borderMask) * (1.0 - bevelMask) * 0.45);

                // 3. Fine sand / aggregate speckle (light quartz + dark micro-pores)
                float speck = TeeValueNoise(xz * 42.0 + float2(11.3, 7.9));
                float fineGrain = TeeFbm3(xz * 24.0);
                float quartz = smoothstep(0.84, 0.96, speck);
                float pore = smoothstep(0.18, 0.04, speck);
                concreteBase = lerp(concreteBase, float3(_ConcreteLight.rgb) * 1.12, quartz * 0.32 * _GrainStrength * grainFade);
                concreteBase = lerp(concreteBase, float3(_CreviceColor.rgb), pore * 0.30 * _GrainStrength * grainFade);
                concreteBase *= lerp(1.0, lerp(0.94, 1.06, fineGrain), 0.45 * _GrainStrength * grainFade);

                // 4. Foot-traffic wear path (center-back run-up toward front plant zone)
                float wearX = 1.0 - smoothstep(0.12, 0.34, abs(xz.x + 0.01));
                float wearZ = smoothstep(-1.25, -0.55, xz.y) * (1.0 - smoothstep(0.95, 1.38, xz.y));
                float wearNoise = TeeFbm3(xz * 2.8 + float2(1.9, -4.4));
                float wearMask = saturate(wearX * wearZ * smoothstep(0.28, 0.72, wearNoise)) * _WearStrength;
                concreteBase = lerp(concreteBase, concreteBase * 0.87 + float3(0.015, 0.012, 0.008), wearMask * 0.75);

                // 5. Control joints & weathered front foul line
                float analyticJoint = 1.0 - smoothstep(0.004, 0.011, jointDist);
                float jointMask = saturate(max(vertJointMask, analyticJoint * 0.85));
                concreteBase = lerp(concreteBase, float3(_CreviceColor.rgb), jointMask * 0.78);

                float foulZCenter = halfL - 0.16;
                float foulBand = 1.0 - smoothstep(0.018, 0.028, abs(xz.y - foulZCenter));
                float foulLengthMask = 1.0 - smoothstep(halfW - 0.11, halfW - 0.075, abs(xz.x));
                float foulChip = smoothstep(0.32, 0.68, TeeFbm3(xz * 14.0 + float2(-3.1, 9.2)));
                float foulMask = foulBand * foulLengthMask * foulChip * _FoulLineStrength;
                concreteBase = lerp(concreteBase, float3(_FoulLineColor.rgb), foulMask);

                // 6. Subtle meandering hairline crack in back-left / mid-left bay
                float crackWarp = (TeeFbm3(float2(xz.y * 2.4, xz.x * 2.4) + float2(5.1, -2.7)) - 0.5) * 0.24;
                float crackLineDist = abs((xz.x + 0.30) - (xz.y + 0.65) * 0.22 + crackWarp);
                float crackSpan = smoothstep(-1.35, -0.95, xz.y) * (1.0 - smoothstep(-0.35, -0.10, xz.y));
                float crackBreakup = smoothstep(0.25, 0.62, TeeValueNoise(xz * 9.5 + float2(2.1, 6.7)));
                float crackMask = (1.0 - smoothstep(0.002, 0.007, crackLineDist)) * crackSpan * crackBreakup * _CrackStrength;
                concreteBase = lerp(concreteBase, float3(_CreviceColor.rgb), crackMask * 0.72);

                // 7. Edge / bevel dirt & turf-contact weathering
                float dirtNoise = TeeFbm3(xz * 4.5 + float2(-6.3, 3.8));
                float perimeterDirt = (1.0 - smoothstep(0.0, 0.11, edgeDist)) * smoothstep(0.25, 0.75, dirtNoise);
                float sideDirtMask = saturate(bevelMask * 0.75 + perimeterDirt * 0.45);
                concreteBase = lerp(concreteBase, float3(_EdgeDirtColor.rgb), sideDirtMask * 0.58);

                // Baked geometric AO
                concreteBase *= ao;

                // 8. Analytic finite-difference micro-normals (local XZ -> world space)
                float eps = 0.006;
                float hC = EvaluateSurfaceHeight(xz, halfW, halfL, jointZ, broomFade, grainFade);
                float hX = EvaluateSurfaceHeight(xz + float2(eps, 0.0), halfW, halfL, jointZ, broomFade, grainFade);
                float hZ = EvaluateSurfaceHeight(xz + float2(0.0, eps), halfW, halfL, jointZ, broomFade, grainFade);
                float dX = (hX - hC) / eps;
                float dZ = (hZ - hC) / eps;

                float3 perturbOS = float3(-dX, 0.0, -dZ) * (_NormalStrength * bumpFade * (1.0 - bevelMask * 0.75) * 0.06);
                float3 perturbWS = TransformObjectToWorldDir(perturbOS, false);
                float3 normalWS = normalize(baseNormalWS + perturbWS);

                // Lighting (URP Main Light + Shadows + SH Ambient + Blinn-Phong Matte Specular + Fog)
                float4 shadowCoord = TransformWorldToShadowCoord(posWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                half3 ambient = SampleSH(normalWS);
                half atten = half(mainLight.distanceAttenuation * mainLight.shadowAttenuation);
                half ndotl = saturate(dot(normalWS, mainLight.direction));

                float smoothness = saturate(_BaseSmoothness + wearMask * 0.10 - jointMask * 0.11 - sideDirtMask * 0.06);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 halfDir = SafeNormalize(float3(mainLight.direction) + viewDirWS);
                float specPower = lerp(12.0, 48.0, smoothness);
                half spec = pow(saturate(dot(normalWS, halfDir)), half(specPower)) * half(smoothness * 0.25);

                half3 color = mainLight.color * atten * (half3(concreteBase) * ndotl + spec) + half3(concreteBase) * ambient;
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
