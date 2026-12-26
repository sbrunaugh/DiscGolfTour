using UnityEngine;

namespace DiscGolfTour
{
    public readonly struct FairwayControlPoint
    {
        public readonly Vector2 PositionXZ;
        public readonly float HalfWidthM;

        public FairwayControlPoint(float x, float z, float halfWidthM)
        {
            PositionXZ = new Vector2(x, z);
            HalfWidthM = halfWidthM;
        }
    }

    public readonly struct AimWaypoint
    {
        public readonly float SwitchProgressM;
        public readonly Vector2 TargetXZ;

        public AimWaypoint(float switchProgressM, Vector2 targetXZ)
        {
            SwitchProgressM = switchProgressM;
            TargetXZ = targetXZ;
        }
    }

    public readonly struct SidelineRowSpec
    {
        public readonly float ArcIntervalM;
        public readonly float OffsetMin;
        public readonly float OffsetMax;
        public readonly float RequiredSd;
        public readonly float MinSpacing;
        public readonly float PineProb;
        public readonly float ScaleMin;
        public readonly float ScaleMax;

        public SidelineRowSpec(
            float arcIntervalM,
            float offsetMin,
            float offsetMax,
            float requiredSd,
            float minSpacing,
            float pineProb,
            float scaleMin,
            float scaleMax)
        {
            ArcIntervalM = arcIntervalM;
            OffsetMin = offsetMin;
            OffsetMax = offsetMax;
            RequiredSd = requiredSd;
            MinSpacing = minSpacing;
            PineProb = pineProb;
            ScaleMin = scaleMin;
            ScaleMax = scaleMax;
        }
    }

    public readonly struct TreeGroveSpec
    {
        public readonly float MinX;
        public readonly float MaxX;
        public readonly float MinZ;
        public readonly float MaxZ;
        public readonly float Step;
        public readonly float Jitter;
        public readonly float RequiredSd;
        public readonly float MinSpacing;
        public readonly float PineProb;
        public readonly float ScaleMin;
        public readonly float ScaleMax;

        public TreeGroveSpec(
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float step,
            float jitter,
            float requiredSd,
            float minSpacing,
            float pineProb,
            float scaleMin,
            float scaleMax)
        {
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
            Step = step;
            Jitter = jitter;
            RequiredSd = requiredSd;
            MinSpacing = minSpacing;
            PineProb = pineProb;
            ScaleMin = scaleMin;
            ScaleMax = scaleMax;
        }
    }

    public readonly struct TreeSentinelSpec
    {
        public readonly Vector2 StartXZ;
        public readonly Vector2 StepDirXZ;
        public readonly float RequiredSdMin;
        public readonly float RequiredSdMax;
        public readonly float MinSpacing;
        public readonly float PineProb;
        public readonly float ScaleMin;
        public readonly float ScaleMax;

        public TreeSentinelSpec(
            Vector2 startXZ,
            Vector2 stepDirXZ,
            float requiredSdMin,
            float requiredSdMax,
            float minSpacing,
            float pineProb,
            float scaleMin,
            float scaleMax)
        {
            StartXZ = startXZ;
            StepDirXZ = stepDirXZ;
            RequiredSdMin = requiredSdMin;
            RequiredSdMax = requiredSdMax;
            MinSpacing = minSpacing;
            PineProb = pineProb;
            ScaleMin = scaleMin;
            ScaleMax = scaleMax;
        }
    }

    public readonly struct GreenBackdropSpec
    {
        public readonly float AngleStartDeg;
        public readonly float AngleEndDeg;
        public readonly float Ring0MinR;
        public readonly float Ring0MaxR;
        public readonly int Ring0Count;
        public readonly float Ring1MinR;
        public readonly float Ring1MaxR;
        public readonly int Ring1Count;
        public readonly float RequiredSd;
        public readonly float MinSpacing;
        public readonly float PineProb;
        public readonly float ScaleMin;
        public readonly float ScaleMax;

        public GreenBackdropSpec(
            float angleStartDeg,
            float angleEndDeg,
            float ring0MinR,
            float ring0MaxR,
            int ring0Count,
            float ring1MinR,
            float ring1MaxR,
            int ring1Count,
            float requiredSd,
            float minSpacing,
            float pineProb,
            float scaleMin,
            float scaleMax)
        {
            AngleStartDeg = angleStartDeg;
            AngleEndDeg = angleEndDeg;
            Ring0MinR = ring0MinR;
            Ring0MaxR = ring0MaxR;
            Ring0Count = ring0Count;
            Ring1MinR = ring1MinR;
            Ring1MaxR = ring1MaxR;
            Ring1Count = ring1Count;
            RequiredSd = requiredSd;
            MinSpacing = minSpacing;
            PineProb = pineProb;
            ScaleMin = scaleMin;
            ScaleMax = scaleMax;
        }
    }

    public sealed class TreeLayoutConfig
    {
        public int LayoutSeed { get; }
        public SidelineRowSpec[] SidelineRows { get; }
        public TreeGroveSpec[] Groves { get; }
        public TreeSentinelSpec[] Sentinels { get; }
        public GreenBackdropSpec GreenBackdrop { get; }

        public TreeLayoutConfig(
            int layoutSeed,
            SidelineRowSpec[] sidelineRows,
            TreeGroveSpec[] groves,
            TreeSentinelSpec[] sentinels,
            GreenBackdropSpec greenBackdrop)
        {
            LayoutSeed = layoutSeed;
            SidelineRows = sidelineRows;
            Groves = groves;
            Sentinels = sentinels;
            GreenBackdrop = greenBackdrop;
        }
    }

    public readonly struct StreamControlPoint
    {
        public readonly Vector2 PositionXZ;
        public readonly float HalfWidthM;

        public StreamControlPoint(float x, float z, float halfWidthM)
        {
            PositionXZ = new Vector2(x, z);
            HalfWidthM = halfWidthM;
        }
    }

    public sealed class WaterLayoutConfig
    {
        public StreamControlPoint[] StreamPoints { get; }
        public bool HasBasin { get; }
        public Vector2 BasinCenterXZ { get; }
        public Vector2 BasinRadiiXZ { get; }
        public float BasinSmoothBlendM { get; }
        public bool HasIsland { get; }
        public Vector2 IslandCenterXZ { get; }
        public Vector2 IslandRadiiXZ { get; }
        public float ObLineOffsetM { get; }
        public float ObStakeSpacingM { get; }
        public float BankObSpanMinX { get; }
        public float BankObSpanMaxX { get; }
        public int DecorSeed { get; }

        public WaterLayoutConfig(
            StreamControlPoint[] streamPoints,
            bool hasBasin,
            Vector2 basinCenterXZ,
            Vector2 basinRadiiXZ,
            float basinSmoothBlendM,
            bool hasIsland,
            Vector2 islandCenterXZ,
            Vector2 islandRadiiXZ,
            float obLineOffsetM,
            float obStakeSpacingM,
            float bankObSpanMinX,
            float bankObSpanMaxX,
            int decorSeed)
        {
            StreamPoints = streamPoints;
            HasBasin = hasBasin;
            BasinCenterXZ = basinCenterXZ;
            BasinRadiiXZ = basinRadiiXZ;
            BasinSmoothBlendM = basinSmoothBlendM;
            HasIsland = hasIsland;
            IslandCenterXZ = islandCenterXZ;
            IslandRadiiXZ = islandRadiiXZ;
            ObLineOffsetM = obLineOffsetM;
            ObStakeSpacingM = obStakeSpacingM;
            BankObSpanMinX = bankObSpanMinX;
            BankObSpanMaxX = bankObSpanMaxX;
            DecorSeed = decorSeed;
        }
    }

    public sealed class TerrainLayoutConfig
    {
        public float MaxHeightM { get; }
        public int HeightmapResolution { get; }
        public System.Func<float, float, float> HeightEvaluator { get; }

        public TerrainLayoutConfig(
            float maxHeightM,
            int heightmapResolution,
            System.Func<float, float, float> heightEvaluator)
        {
            MaxHeightM = maxHeightM;
            HeightmapResolution = heightmapResolution;
            HeightEvaluator = heightEvaluator;
        }
    }

    public sealed class CourseHoleDefinition
    {
        public int HoleNumber { get; }
        public string HoleName { get; }
        public int Par { get; }
        public Vector2 TeePositionXZ { get; }
        public float TeeAimYawDeg { get; }
        public Vector2 BasketPositionXZ { get; }
        public float DefaultHalfWidth { get; }
        public float GreenRadiusM { get; }
        public float Circle1RadiusM { get; }

        public float WorldMinX { get; }
        public float WorldMaxX { get; }
        public float WorldMinZ { get; }
        public float WorldMaxZ { get; }

        public float MaskMinX { get; }
        public float MaskMaxX { get; }
        public float MaskMinZ { get; }
        public float MaskMaxZ { get; }

        public float PlayableMinX { get; }
        public float PlayableMaxX { get; }
        public float PlayableMinZ { get; }
        public float PlayableMaxZ { get; }

        public Vector2 GroundCenterXZ { get; }
        public Vector2 GroundPlaneScaleXZ { get; }
        public Vector2 GrassFieldCenterXZ { get; }
        public Vector2 GrassFieldSizeXZ { get; }

        public FairwayControlPoint[] ControlPoints { get; }
        public AimWaypoint[] AimWaypoints { get; }
        public TreeLayoutConfig TreeLayout { get; }
        public WaterLayoutConfig WaterLayout { get; }
        public TerrainLayoutConfig TerrainLayout { get; }

        public CourseHoleDefinition(
            int holeNumber,
            string holeName,
            int par,
            Vector2 teePositionXZ,
            float teeAimYawDeg,
            Vector2 basketPositionXZ,
            float defaultHalfWidth,
            float greenRadiusM,
            float circle1RadiusM,
            float worldMinX,
            float worldMaxX,
            float worldMinZ,
            float worldMaxZ,
            float maskMinX,
            float maskMaxX,
            float maskMinZ,
            float maskMaxZ,
            float playableMinX,
            float playableMaxX,
            float playableMinZ,
            float playableMaxZ,
            Vector2 groundCenterXZ,
            Vector2 groundPlaneScaleXZ,
            Vector2 grassFieldCenterXZ,
            Vector2 grassFieldSizeXZ,
            FairwayControlPoint[] controlPoints,
            AimWaypoint[] aimWaypoints,
            TreeLayoutConfig treeLayout,
            WaterLayoutConfig waterLayout = null,
            TerrainLayoutConfig terrainLayout = null)
        {
            HoleNumber = holeNumber;
            HoleName = holeName;
            Par = par;
            TeePositionXZ = teePositionXZ;
            TeeAimYawDeg = teeAimYawDeg;
            BasketPositionXZ = basketPositionXZ;
            DefaultHalfWidth = defaultHalfWidth;
            GreenRadiusM = greenRadiusM;
            Circle1RadiusM = circle1RadiusM;
            WorldMinX = worldMinX;
            WorldMaxX = worldMaxX;
            WorldMinZ = worldMinZ;
            WorldMaxZ = worldMaxZ;
            MaskMinX = maskMinX;
            MaskMaxX = maskMaxX;
            MaskMinZ = maskMinZ;
            MaskMaxZ = maskMaxZ;
            PlayableMinX = playableMinX;
            PlayableMaxX = playableMaxX;
            PlayableMinZ = playableMinZ;
            PlayableMaxZ = playableMaxZ;
            GroundCenterXZ = groundCenterXZ;
            GroundPlaneScaleXZ = groundPlaneScaleXZ;
            GrassFieldCenterXZ = grassFieldCenterXZ;
            GrassFieldSizeXZ = grassFieldSizeXZ;
            ControlPoints = controlPoints;
            AimWaypoints = aimWaypoints;
            TreeLayout = treeLayout;
            WaterLayout = waterLayout;
            TerrainLayout = terrainLayout;
        }
    }

    /// <summary>
    /// Data-driven course catalog defining each hole's fairway geometry, bounds, aim waypoints, and tree layout.
    /// </summary>
    public static class CourseHoleCatalog
    {
        private static readonly CourseHoleDefinition[] Holes =
        {
            BuildHole1(),
            BuildHole2(),
            BuildHole3(),
            BuildHole4(),
            BuildHole5()
        };

        public static int HoleCount => Holes.Length;

        public static int WrapHoleIndex(int index)
        {
            return ((index % Holes.Length) + Holes.Length) % Holes.Length;
        }

        public static CourseHoleDefinition GetHole(int index)
        {
            return Holes[WrapHoleIndex(index)];
        }

        private static CourseHoleDefinition BuildHole1()
        {
            return new CourseHoleDefinition(
                holeNumber: 1,
                holeName: "Dogleg Right",
                par: 4,
                teePositionXZ: new Vector2(0f, 0f),
                teeAimYawDeg: 0f,
                basketPositionXZ: new Vector2(58f, 128f),
                defaultHalfWidth: 10.5f,
                greenRadiusM: 12.5f,
                circle1RadiusM: 10.0f,
                worldMinX: -32f,
                worldMaxX: 88f,
                worldMinZ: -14f,
                worldMaxZ: 158f,
                maskMinX: -60f,
                maskMaxX: 120f,
                maskMinZ: -32f,
                maskMaxZ: 188f,
                playableMinX: -85f,
                playableMaxX: 140f,
                playableMinZ: -20f,
                playableMaxZ: 185f,
                groundCenterXZ: new Vector2(28f, 75f),
                groundPlaneScaleXZ: new Vector2(30f, 28f),
                grassFieldCenterXZ: new Vector2(28f, 75f),
                grassFieldSizeXZ: new Vector2(250f, 240f),
                controlPoints: new[]
                {
                    new FairwayControlPoint(0f, -4.0f, 6.0f),
                    new FairwayControlPoint(0f, 4.0f, 7.5f),
                    new FairwayControlPoint(-2.5f, 34.0f, 9.5f),
                    new FairwayControlPoint(0.5f, 76.0f, 12.5f),
                    new FairwayControlPoint(24.0f, 102.0f, 9.8f),
                    new FairwayControlPoint(58.0f, 128.0f, 12.5f)
                },
                aimWaypoints: new[]
                {
                    new AimWaypoint(56f, new Vector2(0f, 78f))
                },
                treeLayout: new TreeLayoutConfig(
                    layoutSeed: 1337,
                    sidelineRows: new[]
                    {
                        new SidelineRowSpec(6.8f, 5.2f, 8.5f, -4.8f, 4.8f, 0.62f, 0.88f, 1.18f),
                        new SidelineRowSpec(9.0f, 13.0f, 24.0f, -10.5f, 4.8f, 0.65f, 0.92f, 1.24f)
                    },
                    groves: new[]
                    {
                        // Inside-corner sightline-blocker grove
                        new TreeGroveSpec(10f, 58f, 16f, 106f, 7.2f, 2.2f, -4.6f, 5.2f, 0.72f, 0.95f, 1.28f),
                        // Landing-zone backstop woods
                        new TreeGroveSpec(-24f, 22f, 94f, 122f, 8.5f, 2.3f, -5.2f, 5.2f, 0.65f, 0.94f, 1.25f)
                    },
                    sentinels: new[]
                    {
                        new TreeSentinelSpec(new Vector2(12.5f, 48f), new Vector2(1.0f, -0.4f), -6.5f, -4.6f, 4.6f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(15.0f, 60f), new Vector2(1.0f, -0.4f), -6.5f, -4.6f, 4.6f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(17.5f, 72f), new Vector2(1.0f, -0.4f), -6.5f, -4.6f, 4.6f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(21.0f, 84f), new Vector2(1.0f, -0.4f), -6.5f, -4.6f, 4.6f, 0.85f, 1.05f, 1.28f)
                    },
                    greenBackdrop: new GreenBackdropSpec(
                        angleStartDeg: -80f,
                        angleEndDeg: 155f,
                        ring0MinR: 17f,
                        ring0MaxR: 22f,
                        ring0Count: 10,
                        ring1MinR: 24f,
                        ring1MaxR: 32f,
                        ring1Count: 12,
                        requiredSd: -5.0f,
                        minSpacing: 5.0f,
                        pineProb: 0.62f,
                        scaleMin: 0.92f,
                        scaleMax: 1.24f)));
        }

        private static CourseHoleDefinition BuildHole2()
        {
            return new CourseHoleDefinition(
                holeNumber: 2,
                holeName: "Timber S-Bend",
                par: 5,
                teePositionXZ: new Vector2(0f, 0f),
                teeAimYawDeg: 0f,
                basketPositionXZ: new Vector2(16f, 200f),
                defaultHalfWidth: 7.6f,
                greenRadiusM: 11.5f,
                circle1RadiusM: 10.0f,
                worldMinX: -92f,
                worldMaxX: 76f,
                worldMinZ: -16f,
                worldMaxZ: 224f,
                maskMinX: -124f,
                maskMaxX: 104f,
                maskMinZ: -36f,
                maskMaxZ: 256f,
                playableMinX: -110f,
                playableMaxX: 90f,
                playableMinZ: -20f,
                playableMaxZ: 240f,
                groundCenterXZ: new Vector2(-10f, 110f),
                groundPlaneScaleXZ: new Vector2(34f, 36f),
                grassFieldCenterXZ: new Vector2(-10f, 110f),
                grassFieldSizeXZ: new Vector2(270f, 320f),
                controlPoints: new[]
                {
                    new FairwayControlPoint(0.0f, -4.0f, 5.5f),
                    new FairwayControlPoint(0.0f, 4.0f, 6.8f),
                    new FairwayControlPoint(3.0f, 38.0f, 7.4f),
                    new FairwayControlPoint(-4.0f, 76.0f, 9.0f),
                    new FairwayControlPoint(-32.0f, 108.0f, 7.2f),
                    new FairwayControlPoint(-50.0f, 142.0f, 9.0f),
                    new FairwayControlPoint(-18.0f, 172.0f, 7.2f),
                    new FairwayControlPoint(16.0f, 200.0f, 11.2f)
                },
                aimWaypoints: new[]
                {
                    new AimWaypoint(56f, new Vector2(-4f, 76f)),
                    new AimWaypoint(138f, new Vector2(-50f, 142f))
                },
                treeLayout: new TreeLayoutConfig(
                    layoutSeed: 2459,
                    sidelineRows: new[]
                    {
                        new SidelineRowSpec(6.0f, 4.1f, 7.2f, -3.8f, 4.5f, 0.68f, 0.88f, 1.18f),
                        new SidelineRowSpec(8.5f, 11.5f, 22.0f, -9.5f, 4.8f, 0.66f, 0.92f, 1.24f)
                    },
                    groves: new[]
                    {
                        // 1. Inside Left Elbow
                        new TreeGroveSpec(-56f, -12f, 22f, 114f, 7.2f, 2.1f, -4.2f, 5.0f, 0.74f, 0.95f, 1.28f),
                        // 2. Backstop #1 past Landing Zone 1
                        new TreeGroveSpec(-12f, 34f, 78f, 128f, 8.2f, 2.2f, -4.8f, 5.2f, 0.64f, 0.94f, 1.25f),
                        // 3. Inside Right Elbow
                        new TreeGroveSpec(-32f, 30f, 118f, 182f, 7.4f, 2.1f, -4.2f, 5.0f, 0.72f, 0.95f, 1.28f),
                        // 4. Backstop #2 past Landing Zone 2
                        new TreeGroveSpec(-86f, -46f, 148f, 198f, 8.4f, 2.2f, -4.8f, 5.2f, 0.65f, 0.94f, 1.25f)
                    },
                    sentinels: new[]
                    {
                        // Inside left elbow sentinels
                        new TreeSentinelSpec(new Vector2(-12f, 46f), new Vector2(-1.0f, -0.35f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(-15f, 58f), new Vector2(-1.0f, -0.35f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(-19f, 70f), new Vector2(-1.0f, -0.35f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(-26f, 82f), new Vector2(-1.0f, -0.35f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f),
                        // Inside right elbow sentinels
                        new TreeSentinelSpec(new Vector2(-28f, 134f), new Vector2(1.0f, -0.4f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(-24f, 146f), new Vector2(1.0f, -0.4f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(-16f, 156f), new Vector2(1.0f, -0.4f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f),
                        new TreeSentinelSpec(new Vector2(-6f, 166f), new Vector2(1.0f, -0.4f), -6.2f, -4.0f, 4.4f, 0.85f, 1.05f, 1.28f)
                    },
                    greenBackdrop: new GreenBackdropSpec(
                        angleStartDeg: -100f,
                        angleEndDeg: 140f,
                        ring0MinR: 16f,
                        ring0MaxR: 21f,
                        ring0Count: 11,
                        ring1MinR: 23f,
                        ring1MaxR: 31f,
                        ring1Count: 13,
                        requiredSd: -4.8f,
                        minSpacing: 5.0f,
                        pineProb: 0.64f,
                        scaleMin: 0.92f,
                        scaleMax: 1.24f)));
        }

        private static CourseHoleDefinition BuildHole3()
        {
            return new CourseHoleDefinition(
                holeNumber: 3,
                holeName: "Creek Island",
                par: 3,
                teePositionXZ: new Vector2(0f, 0f),
                teeAimYawDeg: 0f,
                basketPositionXZ: new Vector2(0f, 82f),
                defaultHalfWidth: 8.2f,
                greenRadiusM: 12.8f,
                circle1RadiusM: 10.0f,
                worldMinX: -45.5f,
                worldMaxX: 45.5f,
                worldMinZ: -12f,
                worldMaxZ: 118f,
                maskMinX: -95f,
                maskMaxX: 95f,
                maskMinZ: -30f,
                maskMaxZ: 160f,
                playableMinX: -75f,
                playableMaxX: 75f,
                playableMinZ: -18f,
                playableMaxZ: 148f,
                groundCenterXZ: new Vector2(0f, 65f),
                groundPlaneScaleXZ: new Vector2(26f, 26f),
                grassFieldCenterXZ: new Vector2(0f, 65f),
                grassFieldSizeXZ: new Vector2(200f, 200f),
                controlPoints: new[]
                {
                    new FairwayControlPoint(0f, -4.0f, 5.5f),
                    new FairwayControlPoint(0f, 4.0f, 7.0f),
                    new FairwayControlPoint(0f, 18.0f, 8.2f),
                    new FairwayControlPoint(0f, 34.5f, 8.2f)
                },
                aimWaypoints: System.Array.Empty<AimWaypoint>(),
                treeLayout: new TreeLayoutConfig(
                    layoutSeed: 3907,
                    sidelineRows: new[]
                    {
                        new SidelineRowSpec(6.5f, 5.5f, 9.0f, -4.5f, 4.8f, 0.64f, 0.88f, 1.18f),
                        new SidelineRowSpec(9.0f, 12.5f, 22.0f, -9.5f, 4.8f, 0.66f, 0.92f, 1.24f)
                    },
                    groves: new[]
                    {
                        // West flank woods
                        new TreeGroveSpec(-58f, -15f, 4f, 126f, 7.4f, 2.2f, -4.5f, 5.0f, 0.68f, 0.94f, 1.26f),
                        // East flank woods
                        new TreeGroveSpec(15f, 58f, 4f, 126f, 7.4f, 2.2f, -4.5f, 5.0f, 0.68f, 0.94f, 1.26f),
                        // Far-bank woodland wall
                        new TreeGroveSpec(-48f, 48f, 108f, 138f, 7.2f, 2.1f, -4.5f, 5.0f, 0.72f, 0.94f, 1.28f)
                    },
                    sentinels: System.Array.Empty<TreeSentinelSpec>(),
                    greenBackdrop: new GreenBackdropSpec(
                        angleStartDeg: -55f,
                        angleEndDeg: 55f,
                        ring0MinR: 28f,
                        ring0MaxR: 34f,
                        ring0Count: 10,
                        ring1MinR: 36f,
                        ring1MaxR: 45f,
                        ring1Count: 12,
                        requiredSd: -5.0f,
                        minSpacing: 5.0f,
                        pineProb: 0.66f,
                        scaleMin: 0.92f,
                        scaleMax: 1.24f)),
                waterLayout: new WaterLayoutConfig(
                    streamPoints: new[]
                    {
                        new StreamControlPoint(-110f, 54f, 8.5f),
                        new StreamControlPoint(-60f, 57f, 9.5f),
                        new StreamControlPoint(-28f, 62f, 10.5f),
                        new StreamControlPoint(0f, 58f, 11.5f),
                        new StreamControlPoint(28f, 61f, 10.5f),
                        new StreamControlPoint(60f, 56f, 9.5f),
                        new StreamControlPoint(110f, 52f, 8.5f)
                    },
                    hasBasin: true,
                    basinCenterXZ: new Vector2(0f, 80f),
                    basinRadiiXZ: new Vector2(24.5f, 23.5f),
                    basinSmoothBlendM: 6.5f,
                    hasIsland: true,
                    islandCenterXZ: new Vector2(0f, 82f),
                    islandRadiiXZ: new Vector2(13.8f, 13.8f),
                    obLineOffsetM: 0.55f,
                    obStakeSpacingM: 4.6f,
                    bankObSpanMinX: -40f,
                    bankObSpanMaxX: 40f,
                    decorSeed: 3907));
        }

        private static CourseHoleDefinition BuildHole4()
        {
            return new CourseHoleDefinition(
                holeNumber: 4,
                holeName: "Pine Tunnel",
                par: 4,
                teePositionXZ: new Vector2(0f, 0f),
                teeAimYawDeg: 0f,
                basketPositionXZ: new Vector2(44f, 138f),
                defaultHalfWidth: 5.2f,
                greenRadiusM: 11.2f,
                circle1RadiusM: 10.0f,
                worldMinX: -32f,
                worldMaxX: 76f,
                worldMinZ: -14f,
                worldMaxZ: 166f,
                maskMinX: -64f,
                maskMaxX: 108f,
                maskMinZ: -32f,
                maskMaxZ: 196f,
                playableMinX: -75f,
                playableMaxX: 120f,
                playableMinZ: -20f,
                playableMaxZ: 190f,
                groundCenterXZ: new Vector2(22f, 78f),
                groundPlaneScaleXZ: new Vector2(28f, 28f),
                grassFieldCenterXZ: new Vector2(22f, 78f),
                grassFieldSizeXZ: new Vector2(240f, 250f),
                controlPoints: new[]
                {
                    new FairwayControlPoint(0.0f, -4.0f, 5.0f),
                    new FairwayControlPoint(0.0f, 4.0f, 5.5f),
                    new FairwayControlPoint(0.0f, 36.0f, 5.0f),
                    new FairwayControlPoint(0.0f, 70.0f, 5.0f),
                    new FairwayControlPoint(2.0f, 98.0f, 6.4f),
                    new FairwayControlPoint(18.0f, 124.0f, 6.2f),
                    new FairwayControlPoint(44.0f, 138.0f, 11.2f)
                },
                aimWaypoints: new[]
                {
                    new AimWaypoint(82f, new Vector2(2f, 98f))
                },
                treeLayout: new TreeLayoutConfig(
                    layoutSeed: 4817,
                    sidelineRows: new[]
                    {
                        new SidelineRowSpec(4.8f, 2.6f, 4.4f, -2.4f, 4.0f, 0.78f, 0.92f, 1.24f),
                        new SidelineRowSpec(6.8f, 8.5f, 16.5f, -7.2f, 4.4f, 0.72f, 0.95f, 1.28f),
                        new SidelineRowSpec(9.5f, 18.0f, 28.0f, -15.0f, 5.0f, 0.68f, 0.96f, 1.30f)
                    },
                    groves: new[]
                    {
                        // Left tunnel forest
                        new TreeGroveSpec(-36f, -6f, 8f, 116f, 6.4f, 2.0f, -2.8f, 4.4f, 0.74f, 0.94f, 1.28f),
                        // Right tunnel & inside-corner sightline-blocker forest
                        new TreeGroveSpec(6f, 54f, 8f, 126f, 6.2f, 2.0f, -2.8f, 4.4f, 0.76f, 0.96f, 1.30f),
                        // Outside-curve backstop woods past the tunnel exit
                        new TreeGroveSpec(-22f, 26f, 114f, 162f, 6.8f, 2.1f, -3.2f, 4.6f, 0.70f, 0.94f, 1.28f)
                    },
                    sentinels: new[]
                    {
                        // Inside right-bend sentinels guarding the corner cut
                        new TreeSentinelSpec(new Vector2(9.5f, 82f), new Vector2(1.0f, -0.35f), -4.8f, -2.6f, 4.0f, 0.85f, 1.05f, 1.30f),
                        new TreeSentinelSpec(new Vector2(12.5f, 94f), new Vector2(1.0f, -0.45f), -4.8f, -2.6f, 4.0f, 0.85f, 1.05f, 1.30f),
                        new TreeSentinelSpec(new Vector2(19.0f, 106f), new Vector2(0.85f, -0.65f), -4.8f, -2.6f, 4.0f, 0.85f, 1.05f, 1.30f),
                        new TreeSentinelSpec(new Vector2(28.0f, 117f), new Vector2(0.65f, -0.85f), -4.8f, -2.6f, 4.0f, 0.85f, 1.05f, 1.30f)
                    },
                    greenBackdrop: new GreenBackdropSpec(
                        angleStartDeg: -45f,
                        angleEndDeg: 185f,
                        ring0MinR: 15.5f,
                        ring0MaxR: 20.5f,
                        ring0Count: 11,
                        ring1MinR: 22.5f,
                        ring1MaxR: 31.0f,
                        ring1Count: 13,
                        requiredSd: -4.2f,
                        minSpacing: 4.8f,
                        pineProb: 0.72f,
                        scaleMin: 0.92f,
                        scaleMax: 1.26f)));
        }

        private static CourseHoleDefinition BuildHole5()
        {
            return new CourseHoleDefinition(
                holeNumber: 5,
                holeName: "Valley Crossing",
                par: 3,
                teePositionXZ: new Vector2(0f, 0f),
                teeAimYawDeg: 0f,
                basketPositionXZ: new Vector2(0f, 96f),
                defaultHalfWidth: 9.5f,
                greenRadiusM: 12.0f,
                circle1RadiusM: 10.0f,
                worldMinX: -48f,
                worldMaxX: 48f,
                worldMinZ: -14f,
                worldMaxZ: 126f,
                maskMinX: -96f,
                maskMaxX: 96f,
                maskMinZ: -32f,
                maskMaxZ: 164f,
                playableMinX: -75f,
                playableMaxX: 75f,
                playableMinZ: -18f,
                playableMaxZ: 150f,
                groundCenterXZ: new Vector2(0f, 66f),
                groundPlaneScaleXZ: new Vector2(26f, 26f),
                grassFieldCenterXZ: new Vector2(0f, 66f),
                grassFieldSizeXZ: new Vector2(190f, 195f),
                controlPoints: new[]
                {
                    new FairwayControlPoint(0f, -4.0f, 6.0f),
                    new FairwayControlPoint(0f, 4.0f, 7.5f),
                    new FairwayControlPoint(0f, 46.0f, 10.5f),
                    new FairwayControlPoint(0f, 96.0f, 12.0f)
                },
                aimWaypoints: System.Array.Empty<AimWaypoint>(),
                treeLayout: new TreeLayoutConfig(
                    layoutSeed: 5231,
                    sidelineRows: new[]
                    {
                        new SidelineRowSpec(6.4f, 5.5f, 9.2f, -4.8f, 4.8f, 0.66f, 0.90f, 1.22f),
                        new SidelineRowSpec(8.8f, 13.0f, 23.0f, -10.0f, 5.0f, 0.68f, 0.94f, 1.26f)
                    },
                    groves: new[]
                    {
                        // West valley slope woods
                        new TreeGroveSpec(-58f, -16f, 6f, 122f, 7.2f, 2.2f, -4.8f, 5.0f, 0.68f, 0.94f, 1.28f),
                        // East valley slope woods
                        new TreeGroveSpec(16f, 58f, 6f, 122f, 7.2f, 2.2f, -4.8f, 5.0f, 0.68f, 0.94f, 1.28f),
                        // Far ridge backdrop woods
                        new TreeGroveSpec(-48f, 48f, 114f, 146f, 7.2f, 2.1f, -5.0f, 5.0f, 0.72f, 0.94f, 1.28f)
                    },
                    sentinels: System.Array.Empty<TreeSentinelSpec>(),
                    greenBackdrop: new GreenBackdropSpec(
                        angleStartDeg: -70f,
                        angleEndDeg: 70f,
                        ring0MinR: 16.5f,
                        ring0MaxR: 22.0f,
                        ring0Count: 10,
                        ring1MinR: 24.0f,
                        ring1MaxR: 33.0f,
                        ring1Count: 12,
                        requiredSd: -4.8f,
                        minSpacing: 5.0f,
                        pineProb: 0.68f,
                        scaleMin: 0.92f,
                        scaleMax: 1.26f)),
                terrainLayout: new TerrainLayoutConfig(
                    maxHeightM: 28f,
                    heightmapResolution: 257,
                    heightEvaluator: EvaluateHole5ValleyElevation));
        }

        private static float EvaluateHole5ValleyElevation(float x, float z)
        {
            const float teeElevation = 14.0f;
            const float valleyFloor = 3.0f;
            const float greenElevation = 11.5f;

            // Smooth U-shaped valley profile along Z: elevated tee -> 11 m drop -> elevated green ridge
            float downT = SmoothStep01(5f, 46f, z);
            float upT = SmoothStep01(46f, 89f, z);
            float y = Mathf.Lerp(teeElevation, valleyFloor, downT) + (greenElevation - valleyFloor) * upT;

            // Gentle flanking hillsides framing the valley bowl on left and right
            float valleyZone = 1f - SmoothStep01(10f, 46f, Mathf.Abs(z - 46f));
            float flankRise = SmoothStep01(14f, 52f, Mathf.Abs(x)) * 4.8f * valleyZone;
            y += flankRise;

            // Subtle natural slope undulation outside tee and green pads
            float distTee = Vector2.Distance(new Vector2(x, z), new Vector2(0f, 0f));
            float distGreen = Vector2.Distance(new Vector2(x, z), new Vector2(0f, 96f));
            float padClear = SmoothStep01(8f, 16f, distTee) * SmoothStep01(10f, 18f, distGreen);
            float undulation = (Mathf.Sin(x * 0.085f + z * 0.045f) * 0.42f + Mathf.Cos(x * 0.055f - z * 0.075f) * 0.30f) * padClear;
            y += undulation;

            // Level tee plateau and gentle putting green plateau
            float teeFlatT = 1f - SmoothStep01(7.5f, 15.0f, distTee);
            y = Mathf.Lerp(y, teeElevation, teeFlatT);

            float greenFlatT = 1f - SmoothStep01(9.5f, 17.5f, distGreen);
            y = Mathf.Lerp(y, greenElevation, greenFlatT);

            return y;
        }

        private static float SmoothStep01(float edge0, float edge1, float value)
        {
            float t = Mathf.Clamp01((value - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
