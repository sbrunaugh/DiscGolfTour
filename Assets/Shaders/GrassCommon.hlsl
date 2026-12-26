#ifndef DGT_GRASS_COMMON_INCLUDED
#define DGT_GRASS_COMMON_INCLUDED

TEXTURE2D(_DgtFairwayMap);
SAMPLER(sampler_DgtFairwayMap);
TEXTURE2D(_DgtWaterMap);
SAMPLER(sampler_DgtWaterMap);
float4 _DgtFairwayBounds; // xy = minXZ, zw = invSizeXZ
float _DgtHasWater;
float _DgtObLineOffsetM;

float DgtHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float DgtValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);

    float a = DgtHash21(i);
    float b = DgtHash21(i + float2(1.0, 0.0));
    float c = DgtHash21(i + float2(0.0, 1.0));
    float d = DgtHash21(i + float2(1.0, 1.0));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float DgtFbm3(float2 p)
{
    float value = 0.0;
    float amp = 0.55;
    float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);

    value += amp * DgtValueNoise(p);
    p = mul(rot, p) * 2.03;
    amp = 0.30;
    value += amp * DgtValueNoise(p);
    p = mul(rot, p) * 2.03;
    amp = 0.15;
    value += amp * DgtValueNoise(p);

    return value;
}

float DgtRoughClumpNoise(float2 p)
{
    float2 warp = float2(
        DgtValueNoise(p * 0.45 + float2(11.3, 4.7)),
        DgtValueNoise(p * 0.45 + float2(-7.9, 19.2))) - 0.5;
    float baseClump = DgtFbm3(p + warp * 1.45);
    float ridge = 1.0 - abs(DgtValueNoise(p * 1.85 - warp * 0.9) * 2.0 - 1.0);
    return saturate(baseClump * 0.72 + ridge * 0.28);
}

void DgtSampleFairwayMap(float2 worldXZ, out float sd, out float progressM, out float distToBasket)
{
    float2 uv = (worldXZ - _DgtFairwayBounds.xy) * _DgtFairwayBounds.zw;
    if (uv.x <= 0.001 || uv.x >= 0.999 || uv.y <= 0.001 || uv.y >= 0.999)
    {
        sd = -25.0;
        progressM = worldXZ.y;
        distToBasket = 999.0;
        return;
    }

    float4 sampled = SAMPLE_TEXTURE2D_LOD(_DgtFairwayMap, sampler_DgtFairwayMap, uv, 0);
    if (sampled.a < 0.5)
    {
        sd = -25.0;
        progressM = worldXZ.y;
        distToBasket = 999.0;
        return;
    }

    sd = sampled.r;
    progressM = sampled.g;
    distToBasket = sampled.b;
}

float DgtSampleWaterSignedDistance(float2 worldXZ)
{
    if (_DgtHasWater < 0.5)
    {
        return -100.0;
    }

    float2 uv = (worldXZ - _DgtFairwayBounds.xy) * _DgtFairwayBounds.zw;
    if (uv.x <= 0.001 || uv.x >= 0.999 || uv.y <= 0.001 || uv.y >= 0.999)
    {
        return -100.0;
    }

    return SAMPLE_TEXTURE2D_LOD(_DgtWaterMap, sampler_DgtWaterMap, uv, 0).r;
}

float3 EvaluateCourseGroundPalette(
    float2 worldXZ,
    float3 deepCol,
    float3 midCol,
    float3 greenCol,
    float3 dryCol,
    float3 roughGrassCol,
    float3 roughThatchCol,
    float3 roughSoilCol,
    float stripeWidth,
    float stripeStrength,
    float macroScale,
    out float sd,
    out float fairwayMask,
    out float greenMask,
    out float c1RingMask,
    out float stripeVal,
    out float roughClump)
{
    float progressM = 0.0;
    float distToBasket = 999.0;
    DgtSampleFairwayMap(worldXZ, sd, progressM, distToBasket);

    fairwayMask = smoothstep(-0.45, 0.45, sd);
    greenMask = (1.0 - smoothstep(9.6, 10.4, distToBasket)) * fairwayMask;
    c1RingMask = (1.0 - smoothstep(0.08, 0.24, abs(distToBasket - 10.0))) * fairwayMask;
    float deepWoodsMask = smoothstep(-4.5, -14.0, sd);

    float macro1 = DgtFbm3(worldXZ * macroScale);
    float macro2 = DgtFbm3(worldXZ * (macroScale * 2.7) + float2(17.3, -9.1));

    // Fairway & putting green manicured turf
    float3 fwCol = lerp(deepCol, midCol, saturate(macro1 * 1.15));
    fwCol = lerp(fwCol, greenCol, greenMask * 0.72);
    fwCol = lerp(fwCol, dryCol, smoothstep(0.62, 0.90, macro2) * 0.14 * (1.0 - greenMask * 0.6));

    stripeVal = smoothstep(-0.38, 0.38, sin(progressM * (3.14159265 / max(stripeWidth, 0.5))));
    float mowMul = lerp(1.0 - stripeStrength, 1.0 + stripeStrength, stripeVal);
    fwCol *= mowMul;

    // Subtle tournament Circle 1 ring
    fwCol = lerp(fwCol, float3(0.82, 0.96, 0.76), c1RingMask * 0.18);

    // Rough & woodland floor (no mowing stripes, coarse wild clumps + dry thatch + soil)
    roughClump = DgtRoughClumpNoise(worldXZ * (macroScale * 4.4));
    float soilNoise = DgtFbm3(worldXZ * (macroScale * 3.1) + float2(-23.7, 14.2));
    float3 rCol = lerp(roughGrassCol * 0.85, roughGrassCol * 1.15, macro1);
    rCol = lerp(rCol, roughThatchCol, smoothstep(0.46, 0.84, roughClump) * 0.68);
    rCol = lerp(rCol, roughSoilCol, saturate(deepWoodsMask * 0.68 + smoothstep(0.62, 0.88, soilNoise) * 0.25));

    // Soft mowed-edge shadow collar just outside the cut
    float collarShadow = (1.0 - smoothstep(0.0, 0.95, max(0.0, -sd))) * (1.0 - fairwayMask);
    rCol *= lerp(1.0, 0.74, collarShadow);

    return lerp(rCol, fwCol, fairwayMask);
}

#endif // DGT_GRASS_COMMON_INCLUDED
