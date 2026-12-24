using System.Collections.Generic;
using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Shared data-driven contour for Hole 1 (Par 4 Dogleg Right) so the 3D mowed turf/grass,
    /// course trees, golfer initial aim, and top-right 2D minimap outline stay 1:1 synchronized.
    /// </summary>
    public static class FairwayContour
    {
        public struct CenterlineSample
        {
            public Vector2 PositionXZ;
            public Vector2 TangentXZ;
            public Vector2 RightNormalXZ;
            public float HalfWidthM;
            public float ArcLengthM;
        }

        public struct FairwaySample
        {
            public float SignedDistance;
            public float ProgressM;
            public float DistToBasketM;
        }

        private readonly struct ControlPoint
        {
            public readonly Vector2 PositionXZ;
            public readonly float HalfWidthM;

            public ControlPoint(float x, float z, float halfWidthM)
            {
                PositionXZ = new Vector2(x, z);
                HalfWidthM = halfWidthM;
            }
        }

        public const int HolePar = 4;
        public static readonly Vector2 TeePositionXZ = new Vector2(0f, 0f);
        public const float TeeAimYawDeg = 0f;
        public static readonly Vector2 LandingZoneXZ = new Vector2(0f, 78f);
        public static readonly Vector2 BasketPositionXZ = new Vector2(58f, 128f);

        public const float DefaultHalfWidth = 10.5f;
        public const float GreenRadiusM = 12.5f;
        public const float Circle1RadiusM = 10.0f;

        public const float WorldMinX = -32f;
        public const float WorldMaxX = 88f;
        public const float WorldMinZ = -14f;
        public const float WorldMaxZ = 158f;

        public const float MaskMinX = -60f;
        public const float MaskMaxX = 120f;
        public const float MaskMinZ = -32f;
        public const float MaskMaxZ = 188f;

        public const int BoundarySegments = 96;
        private const int MaskResolution = 384;
        private const float Leg1AimSwitchProgressM = 56f;

        private static readonly ControlPoint[] ControlPoints =
        {
            new ControlPoint(0f, -4.0f, 6.0f),
            new ControlPoint(0f, 4.0f, 7.5f),
            new ControlPoint(-2.5f, 34.0f, 9.5f),
            new ControlPoint(0.5f, 76.0f, 12.5f),
            new ControlPoint(24.0f, 102.0f, 9.8f),
            new ControlPoint(58.0f, 128.0f, 12.5f)
        };

        private static CenterlineSample[] _samples;
        private static float _centerlineLengthM;
        private static float _teeArcLengthM;
        private static Texture2D _sharedMaskTex;
        private static FairwaySample[] _bakedGrid;

        public static IReadOnlyList<CenterlineSample> Samples
        {
            get
            {
                EnsureSamples();
                return _samples;
            }
        }

        public static float CenterlineLengthM
        {
            get
            {
                EnsureSamples();
                return _centerlineLengthM;
            }
        }

        public static FairwaySample EvaluatePoint(float worldX, float worldZ)
        {
            EnsureSamples();

            Vector2 p = new Vector2(worldX, worldZ);
            float bestSd = float.NegativeInfinity;
            float bestProgress = 0f;

            for (int i = 0; i < _samples.Length - 1; i++)
            {
                CenterlineSample a = _samples[i];
                CenterlineSample b = _samples[i + 1];
                Vector2 ab = b.PositionXZ - a.PositionXZ;
                float abSq = ab.sqrMagnitude;
                float u = abSq > 1e-8f
                    ? Mathf.Clamp01(Vector2.Dot(p - a.PositionXZ, ab) / abSq)
                    : 0f;

                Vector2 closest = Vector2.Lerp(a.PositionXZ, b.PositionXZ, u);
                float halfW = Mathf.Lerp(a.HalfWidthM, b.HalfWidthM, u);
                float sdSeg = halfW - Vector2.Distance(p, closest);

                if (sdSeg > bestSd)
                {
                    bestSd = sdSeg;
                    bestProgress = Mathf.Lerp(a.ArcLengthM, b.ArcLengthM, u);
                }
            }

            float distToBasket = Vector2.Distance(p, BasketPositionXZ);
            float greenSd = GreenRadiusM - distToBasket;
            if (greenSd > bestSd)
            {
                bestSd = greenSd;
                if (bestProgress < _centerlineLengthM * 0.75f)
                {
                    bestProgress = _centerlineLengthM;
                }
            }

            return new FairwaySample
            {
                SignedDistance = bestSd,
                ProgressM = bestProgress,
                DistToBasketM = distToBasket
            };
        }

        public static FairwaySample EvaluatePointFast(float worldX, float worldZ)
        {
            if (worldX <= MaskMinX || worldX >= MaskMaxX ||
                worldZ <= MaskMinZ || worldZ >= MaskMaxZ)
            {
                return new FairwaySample
                {
                    SignedDistance = -25f,
                    ProgressM = worldZ,
                    DistToBasketM = Vector2.Distance(new Vector2(worldX, worldZ), BasketPositionXZ)
                };
            }

            EnsureBakedGrid();

            float gx = ((worldX - MaskMinX) / (MaskMaxX - MaskMinX)) * MaskResolution - 0.5f;
            float gz = ((worldZ - MaskMinZ) / (MaskMaxZ - MaskMinZ)) * MaskResolution - 0.5f;

            int x0 = Mathf.Clamp(Mathf.FloorToInt(gx), 0, MaskResolution - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt(gz), 0, MaskResolution - 1);
            int x1 = Mathf.Min(x0 + 1, MaskResolution - 1);
            int z1 = Mathf.Min(z0 + 1, MaskResolution - 1);

            float fx = Mathf.Clamp01(gx - x0);
            float fz = Mathf.Clamp01(gz - z0);

            int row0 = z0 * MaskResolution;
            int row1 = z1 * MaskResolution;
            FairwaySample s00 = _bakedGrid[row0 + x0];
            FairwaySample s10 = _bakedGrid[row0 + x1];
            FairwaySample s01 = _bakedGrid[row1 + x0];
            FairwaySample s11 = _bakedGrid[row1 + x1];

            float sd0 = Mathf.Lerp(s00.SignedDistance, s10.SignedDistance, fx);
            float sd1 = Mathf.Lerp(s01.SignedDistance, s11.SignedDistance, fx);
            float pr0 = Mathf.Lerp(s00.ProgressM, s10.ProgressM, fx);
            float pr1 = Mathf.Lerp(s01.ProgressM, s11.ProgressM, fx);
            float db0 = Mathf.Lerp(s00.DistToBasketM, s10.DistToBasketM, fx);
            float db1 = Mathf.Lerp(s01.DistToBasketM, s11.DistToBasketM, fx);

            return new FairwaySample
            {
                SignedDistance = Mathf.Lerp(sd0, sd1, fz),
                ProgressM = Mathf.Lerp(pr0, pr1, fz),
                DistToBasketM = Mathf.Lerp(db0, db1, fz)
            };
        }

        public static float SignedDistanceToBoundary(float worldX, float worldZ)
        {
            return EvaluatePoint(worldX, worldZ).SignedDistance;
        }

        public static float ComputeRecommendedAimYawDeg(Vector2 lieXZ, Vector2 targetXZ, bool isTeeShot)
        {
            if (isTeeShot)
            {
                return TeeAimYawDeg;
            }

            FairwaySample sample = EvaluatePoint(lieXZ.x, lieXZ.y);
            Vector2 aimTarget = sample.ProgressM < Leg1AimSwitchProgressM ? LandingZoneXZ : targetXZ;
            Vector2 delta = aimTarget - lieXZ;
            if (delta.sqrMagnitude <= 1e-4f)
            {
                return TeeAimYawDeg;
            }

            return Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
        }

        private static void EnsureBakedGrid(bool forceRebuild = false)
        {
            EnsureSamples();

            int totalCells = MaskResolution * MaskResolution;
            if (!forceRebuild && _bakedGrid != null && _bakedGrid.Length == totalCells)
            {
                return;
            }

            if (_bakedGrid == null || _bakedGrid.Length != totalCells)
            {
                _bakedGrid = new FairwaySample[totalCells];
            }

            for (int py = 0; py < MaskResolution; py++)
            {
                float v = (py + 0.5f) / MaskResolution;
                float wz = Mathf.Lerp(MaskMinZ, MaskMaxZ, v);
                int rowOffset = py * MaskResolution;
                for (int px = 0; px < MaskResolution; px++)
                {
                    float u = (px + 0.5f) / MaskResolution;
                    float wx = Mathf.Lerp(MaskMinX, MaskMaxX, u);
                    _bakedGrid[rowOffset + px] = EvaluatePoint(wx, wz);
                }
            }
        }

        public static void EnsureGlobalShaderMap(bool forceRebuild = false)
        {
            EnsureSamples();

            bool needsTexRebuild = forceRebuild;
            if (_sharedMaskTex == null)
            {
                _sharedMaskTex = new Texture2D(MaskResolution, MaskResolution, TextureFormat.RGBAHalf, false, true)
                {
                    name = "DgtFairwayMap",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                needsTexRebuild = true;
            }

            if (needsTexRebuild || _bakedGrid == null || _bakedGrid.Length != MaskResolution * MaskResolution)
            {
                EnsureBakedGrid(forceRebuild || _bakedGrid == null || _bakedGrid.Length != MaskResolution * MaskResolution);

                int totalCells = MaskResolution * MaskResolution;
                Color[] pixels = new Color[totalCells];
                for (int i = 0; i < totalCells; i++)
                {
                    FairwaySample sample = _bakedGrid[i];
                    pixels[i] = new Color(
                        sample.SignedDistance,
                        sample.ProgressM,
                        sample.DistToBasketM,
                        1.0f);
                }

                _sharedMaskTex.SetPixels(pixels);
                _sharedMaskTex.Apply(false, false);
            }

            Shader.SetGlobalTexture("_DgtFairwayMap", _sharedMaskTex);
            Shader.SetGlobalVector(
                "_DgtFairwayBounds",
                new Vector4(
                    MaskMinX,
                    MaskMinZ,
                    1f / (MaskMaxX - MaskMinX),
                    1f / (MaskMaxZ - MaskMinZ)));
        }

        private static void EnsureSamples()
        {
            if (_samples != null && _samples.Length == BoundarySegments + 1)
            {
                return;
            }

            int sampleCount = BoundarySegments + 1;
            _samples = new CenterlineSample[sampleCount];

            int segCount = ControlPoints.Length - 1;
            float cumulativeArc = 0f;
            Vector2 prevPos = ControlPoints[0].PositionXZ;
            float closestTeeDistSq = float.MaxValue;
            _teeArcLengthM = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float globalT = (i / (float)BoundarySegments) * segCount;
                int segIdx = Mathf.Min(Mathf.FloorToInt(globalT), segCount - 1);
                float localT = globalT - segIdx;

                ControlPoint p0 = ControlPoints[Mathf.Max(0, segIdx - 1)];
                ControlPoint p1 = ControlPoints[segIdx];
                ControlPoint p2 = ControlPoints[segIdx + 1];
                ControlPoint p3 = ControlPoints[Mathf.Min(ControlPoints.Length - 1, segIdx + 2)];

                Vector2 pos = CatmullRom(p0.PositionXZ, p1.PositionXZ, p2.PositionXZ, p3.PositionXZ, localT);
                float halfW = Mathf.Clamp(
                    CatmullRomScalar(p0.HalfWidthM, p1.HalfWidthM, p2.HalfWidthM, p3.HalfWidthM, localT),
                    5.0f,
                    14.5f);

                if (i > 0)
                {
                    cumulativeArc += Vector2.Distance(prevPos, pos);
                }

                prevPos = pos;

                float teeDistSq = (pos - TeePositionXZ).sqrMagnitude;
                if (teeDistSq < closestTeeDistSq)
                {
                    closestTeeDistSq = teeDistSq;
                    _teeArcLengthM = cumulativeArc;
                }

                _samples[i] = new CenterlineSample
                {
                    PositionXZ = pos,
                    HalfWidthM = halfW,
                    ArcLengthM = cumulativeArc
                };
            }

            for (int i = 0; i < sampleCount; i++)
            {
                Vector2 pPrev = _samples[Mathf.Max(0, i - 1)].PositionXZ;
                Vector2 pNext = _samples[Mathf.Min(sampleCount - 1, i + 1)].PositionXZ;
                Vector2 tangent = pNext - pPrev;
                tangent = tangent.sqrMagnitude > 1e-6f ? tangent.normalized : Vector2.up;

                _samples[i].TangentXZ = tangent;
                _samples[i].RightNormalXZ = new Vector2(tangent.y, -tangent.x);
                _samples[i].ArcLengthM -= _teeArcLengthM;
            }

            _centerlineLengthM = _samples[sampleCount - 1].ArcLengthM;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static float CatmullRomScalar(float v0, float v1, float v2, float v3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * v1) +
                (-v0 + v2) * t +
                (2f * v0 - 5f * v1 + 4f * v2 - v3) * t2 +
                (-v0 + 3f * v1 - 3f * v2 + v3) * t3);
        }
    }
}
