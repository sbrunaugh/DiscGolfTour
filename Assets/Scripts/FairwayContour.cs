using System.Collections.Generic;
using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Shared data-driven contour for the active hole so the 3D mowed turf/grass,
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
            public float WaterSignedDistance;
        }

        private struct StreamSample
        {
            public Vector2 PositionXZ;
            public float HalfWidthM;
        }

        public const int BoundarySegments = 144;
        private const int StreamSegments = 64;
        private const int MaskResolution = 512;

        private static int _activeHoleIndex;
        private static int _revision = 1;
        private static CenterlineSample[] _samples;
        private static StreamSample[] _streamSamples;
        private static float _centerlineLengthM;
        private static float _teeArcLengthM;
        private static Texture2D _sharedMaskTex;
        private static Texture2D _sharedWaterTex;
        private static FairwaySample[] _bakedGrid;

        public static int ActiveHoleIndex => _activeHoleIndex;
        public static CourseHoleDefinition ActiveHole => CourseHoleCatalog.GetHole(_activeHoleIndex);
        public static int Revision => _revision;

        public static int HoleNumber => ActiveHole.HoleNumber;
        public static int HolePar => ActiveHole.Par;
        public static Vector2 TeePositionXZ => ActiveHole.TeePositionXZ;
        public static float TeeAimYawDeg => ActiveHole.TeeAimYawDeg;
        public static Vector2 BasketPositionXZ => ActiveHole.BasketPositionXZ;

        public static float DefaultHalfWidth => ActiveHole.DefaultHalfWidth;
        public static float GreenRadiusM => ActiveHole.GreenRadiusM;
        public static float Circle1RadiusM => ActiveHole.Circle1RadiusM;
        public static bool HasWater => ActiveHole.WaterLayout != null;
        public static float ObLineOffsetM => ActiveHole.WaterLayout != null ? ActiveHole.WaterLayout.ObLineOffsetM : 0.55f;

        public static float WorldMinX => ActiveHole.WorldMinX;
        public static float WorldMaxX => ActiveHole.WorldMaxX;
        public static float WorldMinZ => ActiveHole.WorldMinZ;
        public static float WorldMaxZ => ActiveHole.WorldMaxZ;

        public static float MaskMinX => ActiveHole.MaskMinX;
        public static float MaskMaxX => ActiveHole.MaskMaxX;
        public static float MaskMinZ => ActiveHole.MaskMinZ;
        public static float MaskMaxZ => ActiveHole.MaskMaxZ;

        public static float PlayableMinX => ActiveHole.PlayableMinX;
        public static float PlayableMaxX => ActiveHole.PlayableMaxX;
        public static float PlayableMinZ => ActiveHole.PlayableMinZ;
        public static float PlayableMaxZ => ActiveHole.PlayableMaxZ;

        public static bool SetActiveHole(int holeIndex, bool forceRebuild = false)
        {
            int wrapped = CourseHoleCatalog.WrapHoleIndex(holeIndex);
            if (!forceRebuild && wrapped == _activeHoleIndex && _samples != null)
            {
                return false;
            }

            _activeHoleIndex = wrapped;
            _revision++;
            _samples = null;
            _streamSamples = null;
            _bakedGrid = null;
            EnsureGlobalShaderMap(forceRebuild: true);
            return true;
        }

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

        public static float EvaluateWaterSignedDistance(float worldX, float worldZ)
        {
            EnsureSamples();
            WaterLayoutConfig cfg = ActiveHole.WaterLayout;
            if (cfg == null)
            {
                return -100f;
            }

            Vector2 p = new Vector2(worldX, worldZ);
            float waterSd = float.NegativeInfinity;

            if (_streamSamples != null && _streamSamples.Length >= 2)
            {
                for (int i = 0; i < _streamSamples.Length - 1; i++)
                {
                    StreamSample a = _streamSamples[i];
                    StreamSample b = _streamSamples[i + 1];
                    Vector2 ab = b.PositionXZ - a.PositionXZ;
                    float abSq = ab.sqrMagnitude;
                    float u = abSq > 1e-8f
                        ? Mathf.Clamp01(Vector2.Dot(p - a.PositionXZ, ab) / abSq)
                        : 0f;

                    Vector2 closest = Vector2.Lerp(a.PositionXZ, b.PositionXZ, u);
                    float halfW = Mathf.Lerp(a.HalfWidthM, b.HalfWidthM, u);
                    float segSd = halfW - Vector2.Distance(p, closest);
                    if (segSd > waterSd)
                    {
                        waterSd = segSd;
                    }
                }
            }

            if (cfg.HasBasin)
            {
                float basinSd = EvaluateEllipseSignedDistance(p, cfg.BasinCenterXZ, cfg.BasinRadiiXZ);
                waterSd = float.IsNegativeInfinity(waterSd)
                    ? basinSd
                    : SmoothMax(waterSd, basinSd, cfg.BasinSmoothBlendM);
            }

            if (float.IsNegativeInfinity(waterSd))
            {
                return -100f;
            }

            if (cfg.HasIsland)
            {
                float islandSd = EvaluateEllipseSignedDistance(p, cfg.IslandCenterXZ, cfg.IslandRadiiXZ);
                waterSd = Mathf.Min(waterSd, -islandSd);
            }

            return waterSd;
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
                if (HasWater)
                {
                    Vector2 holeDir = (BasketPositionXZ - TeePositionXZ).normalized;
                    bestProgress = Vector2.Dot(p - TeePositionXZ, holeDir);
                }
                else if (bestProgress < _centerlineLengthM * 0.75f)
                {
                    bestProgress = _centerlineLengthM;
                }
            }

            float waterSd = EvaluateWaterSignedDistance(worldX, worldZ);
            if (HasWater && waterSd > -0.60f)
            {
                bestSd = Mathf.Min(bestSd, -0.60f - waterSd);
            }

            return new FairwaySample
            {
                SignedDistance = bestSd,
                ProgressM = bestProgress,
                DistToBasketM = distToBasket,
                WaterSignedDistance = waterSd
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
                    DistToBasketM = Vector2.Distance(new Vector2(worldX, worldZ), BasketPositionXZ),
                    WaterSignedDistance = -100f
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
            float w0 = Mathf.Lerp(s00.WaterSignedDistance, s10.WaterSignedDistance, fx);
            float w1 = Mathf.Lerp(s01.WaterSignedDistance, s11.WaterSignedDistance, fx);

            return new FairwaySample
            {
                SignedDistance = Mathf.Lerp(sd0, sd1, fz),
                ProgressM = Mathf.Lerp(pr0, pr1, fz),
                DistToBasketM = Mathf.Lerp(db0, db1, fz),
                WaterSignedDistance = Mathf.Lerp(w0, w1, fz)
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
            Vector2 aimTarget = targetXZ;
            AimWaypoint[] waypoints = ActiveHole.AimWaypoints;
            if (waypoints != null)
            {
                for (int i = 0; i < waypoints.Length; i++)
                {
                    if (sample.ProgressM < waypoints[i].SwitchProgressM)
                    {
                        aimTarget = waypoints[i].TargetXZ;
                        break;
                    }
                }
            }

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

            if (_sharedWaterTex == null)
            {
                _sharedWaterTex = new Texture2D(MaskResolution, MaskResolution, TextureFormat.RHalf, false, true)
                {
                    name = "DgtWaterMap",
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
                Color[] waterPixels = new Color[totalCells];
                for (int i = 0; i < totalCells; i++)
                {
                    FairwaySample sample = _bakedGrid[i];
                    pixels[i] = new Color(
                        sample.SignedDistance,
                        sample.ProgressM,
                        sample.DistToBasketM,
                        1.0f);
                    waterPixels[i] = new Color(sample.WaterSignedDistance, 0f, 0f, 1.0f);
                }

                _sharedMaskTex.SetPixels(pixels);
                _sharedMaskTex.Apply(false, false);

                _sharedWaterTex.SetPixels(waterPixels);
                _sharedWaterTex.Apply(false, false);
            }

            Shader.SetGlobalTexture("_DgtFairwayMap", _sharedMaskTex);
            Shader.SetGlobalTexture("_DgtWaterMap", _sharedWaterTex);
            Shader.SetGlobalFloat("_DgtHasWater", HasWater ? 1f : 0f);
            Shader.SetGlobalFloat("_DgtObLineOffsetM", ObLineOffsetM);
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

            FairwayControlPoint[] controlPoints = ActiveHole.ControlPoints;
            int sampleCount = BoundarySegments + 1;
            _samples = new CenterlineSample[sampleCount];

            int segCount = controlPoints.Length - 1;
            float cumulativeArc = 0f;
            Vector2 prevPos = controlPoints[0].PositionXZ;
            float closestTeeDistSq = float.MaxValue;
            _teeArcLengthM = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float globalT = (i / (float)BoundarySegments) * segCount;
                int segIdx = Mathf.Min(Mathf.FloorToInt(globalT), segCount - 1);
                float localT = globalT - segIdx;

                FairwayControlPoint p0 = controlPoints[Mathf.Max(0, segIdx - 1)];
                FairwayControlPoint p1 = controlPoints[segIdx];
                FairwayControlPoint p2 = controlPoints[segIdx + 1];
                FairwayControlPoint p3 = controlPoints[Mathf.Min(controlPoints.Length - 1, segIdx + 2)];

                Vector2 pos = CatmullRom(p0.PositionXZ, p1.PositionXZ, p2.PositionXZ, p3.PositionXZ, localT);
                float halfW = Mathf.Clamp(
                    CatmullRomScalar(p0.HalfWidthM, p1.HalfWidthM, p2.HalfWidthM, p3.HalfWidthM, localT),
                    4.5f,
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
            EnsureStreamSamples();
        }

        private static void EnsureStreamSamples()
        {
            WaterLayoutConfig cfg = ActiveHole.WaterLayout;
            if (cfg == null || cfg.StreamPoints == null || cfg.StreamPoints.Length < 2)
            {
                _streamSamples = null;
                return;
            }

            StreamControlPoint[] pts = cfg.StreamPoints;
            int count = StreamSegments + 1;
            _streamSamples = new StreamSample[count];
            int segCount = pts.Length - 1;

            for (int i = 0; i < count; i++)
            {
                float globalT = (i / (float)StreamSegments) * segCount;
                int segIdx = Mathf.Min(Mathf.FloorToInt(globalT), segCount - 1);
                float localT = globalT - segIdx;

                StreamControlPoint p0 = pts[Mathf.Max(0, segIdx - 1)];
                StreamControlPoint p1 = pts[segIdx];
                StreamControlPoint p2 = pts[segIdx + 1];
                StreamControlPoint p3 = pts[Mathf.Min(pts.Length - 1, segIdx + 2)];

                Vector2 pos = CatmullRom(p0.PositionXZ, p1.PositionXZ, p2.PositionXZ, p3.PositionXZ, localT);
                float halfW = Mathf.Max(2f, CatmullRomScalar(p0.HalfWidthM, p1.HalfWidthM, p2.HalfWidthM, p3.HalfWidthM, localT));

                _streamSamples[i] = new StreamSample
                {
                    PositionXZ = pos,
                    HalfWidthM = halfW
                };
            }
        }

        private static float EvaluateEllipseSignedDistance(Vector2 p, Vector2 center, Vector2 radii)
        {
            float rx = Mathf.Max(0.5f, radii.x);
            float ry = Mathf.Max(0.5f, radii.y);
            Vector2 d = p - center;
            float nx = d.x / rx;
            float ny = d.y / ry;
            float k0 = Mathf.Sqrt(nx * nx + ny * ny);
            if (k0 <= 1e-6f)
            {
                return Mathf.Min(rx, ry);
            }

            float gx = d.x / (rx * rx);
            float gy = d.y / (ry * ry);
            float k1 = Mathf.Sqrt(gx * gx + gy * gy);
            return (1f - k0) * (k0 / k1);
        }

        private static float SmoothMax(float a, float b, float k)
        {
            if (k <= 1e-4f)
            {
                return Mathf.Max(a, b);
            }

            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(a, b, h) + k * h * (1f - h);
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
