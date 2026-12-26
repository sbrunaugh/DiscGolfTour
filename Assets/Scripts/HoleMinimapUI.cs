using UnityEngine;
using UnityEngine.UI;

namespace DiscGolfTour
{
    /// <summary>
    /// Top-right PGA-style hole minimap displaying the Par 4 dogleg fairway outline,
    /// tee origin, target bullseye, top-down perfect-release flight preview path, and live disc flight path.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class HoleMinimapUI : MonoBehaviour
    {
        private const int FairwayTexWidth = 448;
        private const int FairwayTexHeight = 640;
        private const int MarkerTexSize = 64;
        private const int MaxFlightPathPoints = 96;
        private const int MaxPreviewPathPoints = 72;

        [Header("Scene References")]
        [SerializeField] private ThrowTestController throwController;
        [SerializeField] private Transform targetTransform;
        [SerializeField] private CourseTreeField treeField;
        [SerializeField] private FlightPreviewRenderer flightPreview;

        [Header("UI Elements")]
        [SerializeField] private RectTransform mapViewport;
        [SerializeField] private RawImage fairwayMapImage;
        [SerializeField] private RawImage playerMarker;
        [SerializeField] private RawImage targetMarker;
        [SerializeField] private RawImage discMarker;
        [SerializeField] private MinimapPolylineGraphic aimLine;
        [SerializeField] private MinimapPolylineGraphic flightTrail;
        [SerializeField] private Text headerText;
        [SerializeField] private Text legendText;
        [SerializeField] private Button prevHoleButton;
        [SerializeField] private Button nextHoleButton;

        [Header("World Bounds Mapped")]
        [SerializeField] private float worldMinX = FairwayContour.WorldMinX;
        [SerializeField] private float worldMaxX = FairwayContour.WorldMaxX;
        [SerializeField] private float worldMinZ = FairwayContour.WorldMinZ;
        [SerializeField] private float worldMaxZ = FairwayContour.WorldMaxZ;
        [SerializeField] private float fairwayHalfWidth = FairwayContour.DefaultHalfWidth;

        private readonly Vector2[] _aimPoints = new Vector2[2];
        private readonly Vector2[] _previewWorldBuffer = new Vector2[MaxPreviewPathPoints];
        private readonly Vector2[] _previewUiBuffer = new Vector2[MaxPreviewPathPoints + 1];
        private readonly Vector2[] _flightWorldBuffer = new Vector2[MaxFlightPathPoints];
        private readonly Vector2[] _flightUiBuffer = new Vector2[MaxFlightPathPoints];

        private Texture2D _fairwayTex;
        private Texture2D _playerDotTex;
        private Texture2D _targetPinTex;
        private Texture2D _discDotTex;

        private Vector2 _bakedThrowXZ = new Vector2(float.NaN, float.NaN);
        private Vector2 _bakedTargetXZ = new Vector2(float.NaN, float.NaN);
        private float _bakedHalfWidth = -1f;
        private int _bakedTreeCount = -1;
        private int _bakedHoleRevision = -1;
        private int _lastHeaderDistMeters = -1;
        private int _lastHeaderHoleNumber = -1;

        private void OnEnable()
        {
            EnsureReferences();
            RegisterHoleButtons();
            EnsureTextures();
            RefreshImmediate();
        }

        private void OnDisable()
        {
            UnregisterHoleButtons();
            DestroyTextureSafe(ref _fairwayTex);
            DestroyTextureSafe(ref _playerDotTex);
            DestroyTextureSafe(ref _targetPinTex);
            DestroyTextureSafe(ref _discDotTex);
            _bakedThrowXZ = new Vector2(float.NaN, float.NaN);
            _bakedTargetXZ = new Vector2(float.NaN, float.NaN);
            _bakedHalfWidth = -1f;
            _bakedTreeCount = -1;
            _bakedHoleRevision = -1;
            _lastHeaderDistMeters = -1;
            _lastHeaderHoleNumber = -1;
        }

        public void ForceRebuildMap()
        {
            _bakedTreeCount = -1;
            _bakedHoleRevision = -1;
            _lastHeaderHoleNumber = -1;
            RefreshImmediate();
        }

        private void RegisterHoleButtons()
        {
            UnregisterHoleButtons();
            if (prevHoleButton != null) prevHoleButton.onClick.AddListener(OnPrevHoleClicked);
            if (nextHoleButton != null) nextHoleButton.onClick.AddListener(OnNextHoleClicked);
        }

        private void UnregisterHoleButtons()
        {
            if (prevHoleButton != null) prevHoleButton.onClick.RemoveListener(OnPrevHoleClicked);
            if (nextHoleButton != null) nextHoleButton.onClick.RemoveListener(OnNextHoleClicked);
        }

        private void OnPrevHoleClicked() => throwController?.CycleHole(-1);
        private void OnNextHoleClicked() => throwController?.CycleHole(1);

        private void LateUpdate()
        {
            RefreshImmediate();
        }

        public void RefreshImmediate()
        {
            EnsureReferences();
            if (mapViewport == null)
            {
                return;
            }

            if (!Application.isPlaying && throwController != null && FairwayContour.ActiveHoleIndex != throwController.ActiveHoleIndex)
            {
                FairwayContour.SetActiveHole(throwController.ActiveHoleIndex, forceRebuild: true);
            }

            ApplyActiveHoleBounds();

            Vector2 throwXZ = GetThrowOriginXZ();
            Vector2 targetXZ = GetTargetXZ();
            EnsureTextures(throwXZ, targetXZ);

            if (playerMarker != null)
            {
                playerMarker.rectTransform.anchoredPosition = WorldToViewportLocal(throwXZ);
            }

            if (targetMarker != null)
            {
                targetMarker.rectTransform.anchoredPosition = WorldToViewportLocal(targetXZ);
            }

            if (headerText != null)
            {
                int distMeters = Mathf.RoundToInt(Vector2.Distance(throwXZ, targetXZ));
                int holeNum = FairwayContour.HoleNumber;
                if (distMeters != _lastHeaderDistMeters || holeNum != _lastHeaderHoleNumber)
                {
                    _lastHeaderDistMeters = distMeters;
                    _lastHeaderHoleNumber = holeNum;
                    headerText.text = $"HOLE {holeNum}  \u2022  PAR {FairwayContour.HolePar}  \u2022  {distMeters} M";

                    if (legendText != null)
                    {
                        legendText.text = FairwayContour.HasWater
                            ? "<color=#2EBDFC>\u25CF</color> TEE   <color=#F24233>\u25CE</color> TARGET   <color=#38A3E8>\u25A0</color> OB"
                            : "<color=#2EBDFC>\u25CF</color> TEE     <color=#F24233>\u25CE</color> TARGET";
                    }
                }
            }

            bool showDisc = throwController != null && throwController.IsDiscVisibleOnMinimap;

            if (aimLine != null)
            {
                if (flightPreview != null && flightPreview.HasPreviewPath)
                {
                    int previewCount = flightPreview.CopyPreviewPathXZ(_previewWorldBuffer);
                    if (previewCount >= 2)
                    {
                        _previewUiBuffer[0] = WorldToViewportLocal(throwXZ);
                        for (int i = 0; i < previewCount; i++)
                        {
                            _previewUiBuffer[i + 1] = WorldToViewportLocal(_previewWorldBuffer[i]);
                        }

                        Color targetAimColor = showDisc
                            ? new Color(0.58f, 0.94f, 1.0f, 0.34f)
                            : new Color(0.58f, 0.94f, 1.0f, 0.78f);

                        if (ColorDiff(aimLine.color, targetAimColor) > 1e-3f)
                        {
                            aimLine.color = targetAimColor;
                        }

                        aimLine.SetPoints(_previewUiBuffer, previewCount + 1, 2.1f, showEndMarker: true, endMarkerRadius: 4.8f);
                    }
                    else
                    {
                        SetStraightAimLine(throwXZ);
                    }
                }
                else
                {
                    SetStraightAimLine(throwXZ);
                }
            }

            if (showDisc)
            {
                int count = throwController.CopyActiveFlightPathXZ(_flightWorldBuffer);
                if (flightTrail != null)
                {
                    if (count >= 2)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            _flightUiBuffer[i] = WorldToViewportLocal(_flightWorldBuffer[i]);
                        }

                        flightTrail.enabled = true;
                        flightTrail.SetPoints(_flightUiBuffer, count, 2.4f);
                    }
                    else
                    {
                        flightTrail.Clear();
                        flightTrail.enabled = false;
                    }
                }

                if (discMarker != null)
                {
                    Vector3 discWorld = throwController.CurrentDiscWorld;
                    discMarker.enabled = true;
                    discMarker.rectTransform.anchoredPosition = WorldToViewportLocal(new Vector2(discWorld.x, discWorld.z));
                }
            }
            else
            {
                if (flightTrail != null)
                {
                    flightTrail.Clear();
                    flightTrail.enabled = false;
                }

                if (discMarker != null)
                {
                    discMarker.enabled = false;
                }
            }
        }

        private void SetStraightAimLine(Vector2 throwXZ)
        {
            float aimYawDeg = throwController != null ? throwController.ActiveAimYawDeg : 0f;
            float yawRad = aimYawDeg * Mathf.Deg2Rad;
            Vector2 aimDirXZ = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
            _aimPoints[0] = WorldToViewportLocal(throwXZ);
            _aimPoints[1] = WorldToViewportLocal(throwXZ + aimDirXZ * 65f);

            Color fallbackColor = new Color(0.65f, 0.92f, 1.0f, 0.42f);
            if (ColorDiff(aimLine.color, fallbackColor) > 1e-3f)
            {
                aimLine.color = fallbackColor;
            }

            aimLine.SetPoints(_aimPoints, 2, 1.8f, showEndMarker: false);
        }

        private static float ColorDiff(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a);
        }

        private Vector2 GetThrowOriginXZ()
        {
            if (throwController != null)
            {
                Vector3 p = throwController.ThrowOriginWorld;
                return new Vector2(p.x, p.z);
            }

            return Vector2.zero;
        }

        private Vector2 GetTargetXZ()
        {
            if (throwController != null)
            {
                Vector3 t = throwController.TargetWorld;
                return new Vector2(t.x, t.z);
            }

            if (targetTransform != null)
            {
                Vector3 t = targetTransform.position;
                return new Vector2(t.x, t.z);
            }

            return FairwayContour.BasketPositionXZ;
        }

        private void ApplyActiveHoleBounds()
        {
            CourseHoleDefinition hole = FairwayContour.ActiveHole;
            float minX = hole.WorldMinX;
            float maxX = hole.WorldMaxX;
            float minZ = hole.WorldMinZ;
            float maxZ = hole.WorldMaxZ;

            Rect r = mapViewport != null ? mapViewport.rect : new Rect(0f, 0f, 224f, 320f);
            float viewAspect = r.height > 1e-3f ? r.width / r.height : 0.7f;
            float spanX = Mathf.Max(1f, maxX - minX);
            float spanZ = Mathf.Max(1f, maxZ - minZ);
            float worldAspect = spanX / spanZ;

            if (Mathf.Abs(worldAspect - viewAspect) > 0.005f)
            {
                if (worldAspect < viewAspect)
                {
                    float targetSpanX = spanZ * viewAspect;
                    float padX = (targetSpanX - spanX) * 0.5f;
                    minX -= padX;
                    maxX += padX;
                }
                else
                {
                    float targetSpanZ = spanX / viewAspect;
                    float padZ = (targetSpanZ - spanZ) * 0.5f;
                    minZ -= padZ;
                    maxZ += padZ;
                }
            }

            worldMinX = minX;
            worldMaxX = maxX;
            worldMinZ = minZ;
            worldMaxZ = maxZ;
            fairwayHalfWidth = hole.DefaultHalfWidth;
        }

        private Vector2 WorldToViewportLocal(Vector2 worldXZ)
        {
            float u = Mathf.InverseLerp(worldMinX, worldMaxX, worldXZ.x);
            float v = Mathf.InverseLerp(worldMinZ, worldMaxZ, worldXZ.y);
            Rect r = mapViewport.rect;
            return new Vector2(Mathf.Lerp(r.xMin, r.xMax, u), Mathf.Lerp(r.yMin, r.yMax, v));
        }

        private void EnsureReferences()
        {
            if (throwController == null)
            {
                throwController = FindAnyObjectByType<ThrowTestController>();
            }

            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("Target");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                }
            }

            if (treeField == null)
            {
                treeField = FindAnyObjectByType<CourseTreeField>();
            }

            if (flightPreview == null)
            {
                flightPreview = FindAnyObjectByType<FlightPreviewRenderer>();
            }

            if (mapViewport == null)
            {
                Transform child = transform.Find("MapViewport");
                if (child != null)
                {
                    mapViewport = child as RectTransform;
                }
            }

            if (headerText == null)
            {
                Transform child = transform.Find("HeaderText");
                if (child != null)
                {
                    headerText = child.GetComponent<Text>();
                }
            }

            if (legendText == null)
            {
                Transform child = transform.Find("LegendFooter");
                if (child != null)
                {
                    legendText = child.GetComponent<Text>();
                }
            }

            if (prevHoleButton == null)
            {
                prevHoleButton = transform.Find("PrevHoleBtn")?.GetComponent<Button>();
            }

            if (nextHoleButton == null)
            {
                nextHoleButton = transform.Find("NextHoleBtn")?.GetComponent<Button>();
            }

            if (mapViewport != null)
            {
                if (fairwayMapImage == null) fairwayMapImage = mapViewport.Find("FairwayMap")?.GetComponent<RawImage>();
                if (playerMarker == null) playerMarker = mapViewport.Find("PlayerMarker")?.GetComponent<RawImage>();
                if (targetMarker == null) targetMarker = mapViewport.Find("TargetMarker")?.GetComponent<RawImage>();
                if (discMarker == null) discMarker = mapViewport.Find("DiscMarker")?.GetComponent<RawImage>();
                if (aimLine == null) aimLine = mapViewport.Find("AimLine")?.GetComponent<MinimapPolylineGraphic>();
                if (flightTrail == null) flightTrail = mapViewport.Find("FlightTrail")?.GetComponent<MinimapPolylineGraphic>();
            }
        }

        private void EnsureTextures()
        {
            EnsureTextures(GetThrowOriginXZ(), GetTargetXZ());
        }

        private void EnsureTextures(Vector2 throwXZ, Vector2 targetXZ)
        {
            if (_playerDotTex == null)
            {
                _playerDotTex = BuildDotTexture(
                    coreColor: new Color(0.18f, 0.74f, 1.0f, 1f),
                    ringColor: Color.white,
                    bullseyeCenter: false);
            }

            if (_targetPinTex == null)
            {
                _targetPinTex = BuildDotTexture(
                    coreColor: new Color(0.95f, 0.26f, 0.20f, 1f),
                    ringColor: Color.white,
                    bullseyeCenter: true);
            }

            if (_discDotTex == null)
            {
                _discDotTex = BuildDotTexture(
                    coreColor: new Color(1.0f, 0.65f, 0.10f, 1f),
                    ringColor: Color.white,
                    bullseyeCenter: false);
            }

            int currentTreeCount = treeField != null && treeField.Placements != null ? treeField.Placements.Count : 0;
            bool needsFairwayRebuild =
                _fairwayTex == null ||
                _bakedHoleRevision != FairwayContour.Revision ||
                (_bakedTargetXZ - targetXZ).sqrMagnitude > 0.01f ||
                Mathf.Abs(_bakedHalfWidth - fairwayHalfWidth) > 0.01f ||
                currentTreeCount != _bakedTreeCount;

            if (needsFairwayRebuild)
            {
                RebuildFairwayTexture(throwXZ, targetXZ);
            }

            if (fairwayMapImage != null && fairwayMapImage.texture != _fairwayTex)
            {
                fairwayMapImage.texture = _fairwayTex;
            }

            if (playerMarker != null && playerMarker.texture != _playerDotTex)
            {
                playerMarker.texture = _playerDotTex;
            }

            if (targetMarker != null && targetMarker.texture != _targetPinTex)
            {
                targetMarker.texture = _targetPinTex;
            }

            if (discMarker != null && discMarker.texture != _discDotTex)
            {
                discMarker.texture = _discDotTex;
            }
        }

        private void RebuildFairwayTexture(Vector2 throwXZ, Vector2 targetXZ)
        {
            if (_fairwayTex == null)
            {
                _fairwayTex = new Texture2D(FairwayTexWidth, FairwayTexHeight, TextureFormat.RGBA32, false)
                {
                    name = "MinimapFairwayTex",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            Color32[] pixels = new Color32[FairwayTexWidth * FairwayTexHeight];

            Color roughCol = new Color(0.08f, 0.17f, 0.08f, 0.96f);
            Color apronCol = new Color(0.13f, 0.27f, 0.12f, 0.97f);
            Color greenCol = new Color(0.29f, 0.58f, 0.23f, 0.99f);
            Color circle1RingCol = new Color(0.86f, 0.98f, 0.84f, 0.95f);
            Color darkRimCol = new Color(0.03f, 0.07f, 0.04f, 0.98f);
            Color outlineCol = new Color(0.84f, 0.97f, 0.80f, 0.96f);
            Color pineCanopyCol = new Color(0.13f, 0.32f, 0.14f, 0.98f);
            Color hardwoodCanopyCol = new Color(0.18f, 0.39f, 0.16f, 0.98f);
            Color treeShadowCol = new Color(0.03f, 0.08f, 0.04f, 0.98f);
            Color waterShallowCol = new Color(0.18f, 0.58f, 0.76f, 0.98f);
            Color waterDeepCol = new Color(0.07f, 0.33f, 0.56f, 0.99f);
            Color waterShoreCol = new Color(0.10f, 0.14f, 0.12f, 0.98f);
            Color obWhiteCol = new Color(0.95f, 0.96f, 0.97f, 0.98f);
            Color obRedCol = new Color(0.90f, 0.24f, 0.20f, 0.98f);
            Color teeConcreteCol = new Color(0.75f, 0.76f, 0.73f, 0.95f);
            Color frameCol = new Color(0.76f, 0.88f, 0.78f, 0.90f);

            int totalTrees = treeField != null && treeField.Placements != null ? treeField.Placements.Count : 0;
            System.Collections.Generic.List<Vector4> visibleTrees = new System.Collections.Generic.List<Vector4>(totalTrees);
            for (int t = 0; t < totalTrees; t++)
            {
                CourseTreeField.TreePlacement tp = treeField.Placements[t];
                if (tp.positionXZ.x >= worldMinX - 5f && tp.positionXZ.x <= worldMaxX + 5f &&
                    tp.positionXZ.y >= worldMinZ - 5f && tp.positionXZ.y <= worldMaxZ + 5f)
                {
                    visibleTrees.Add(new Vector4(tp.positionXZ.x, tp.positionXZ.y, Mathf.Max(1.6f, tp.canopyRadiusM), (float)tp.species));
                }
            }

            Vector2 teeXZ = FairwayContour.TeePositionXZ;
            for (int py = 0; py < FairwayTexHeight; py++)
            {
                float v = (py + 0.5f) / FairwayTexHeight;
                float wz = Mathf.Lerp(worldMinZ, worldMaxZ, v);
                float distGridZ = Mathf.Abs(wz - Mathf.Round(wz / 25f) * 25f);
                bool onGridZ = distGridZ < 0.28f;

                for (int px = 0; px < FairwayTexWidth; px++)
                {
                    float u = (px + 0.5f) / FairwayTexWidth;
                    float wx = Mathf.Lerp(worldMinX, worldMaxX, u);
                    float distGridX = Mathf.Abs(wx - Mathf.Round(wx / 25f) * 25f);
                    bool onYardageGrid = onGridZ || distGridX < 0.28f;

                    FairwayContour.FairwaySample sample = FairwayContour.EvaluatePoint(wx, wz);
                    float sd = sample.SignedDistance;
                    float waterSd = sample.WaterSignedDistance;
                    Color c = roughCol;

                    if (onYardageGrid)
                    {
                        c = Color.Lerp(c, Color.white, 0.045f);
                    }

                    float apronT = Mathf.SmoothStep(-3.0f, 0.0f, sd);
                    c = Color.Lerp(c, apronCol, apronT);

                    float stripe = 1f + 0.048f * Mathf.Sin(sample.ProgressM * (Mathf.PI / 4.5f));
                    Color fwStripeCol = new Color(0.22f * stripe, 0.48f * stripe, 0.18f * stripe, 0.98f);
                    float fwT = Mathf.SmoothStep(-0.18f, 0.18f, sd);
                    c = Color.Lerp(c, fwStripeCol, fwT);

                    float distToTarget = Vector2.Distance(new Vector2(wx, wz), targetXZ);
                    if (distToTarget <= FairwayContour.Circle1RadiusM + 0.6f)
                    {
                        float greenT = 1f - Mathf.SmoothStep(FairwayContour.Circle1RadiusM - 0.22f, FairwayContour.Circle1RadiusM + 0.22f, distToTarget);
                        c = Color.Lerp(c, greenCol, greenT);

                        float ringT = 1f - Mathf.SmoothStep(0.14f, 0.34f, Mathf.Abs(distToTarget - FairwayContour.Circle1RadiusM));
                        c = Color.Lerp(c, circle1RingCol, ringT * 0.42f);
                    }

                    if (sd < 0f && sd > -1.25f && waterSd < -0.5f)
                    {
                        float outerRimT = 1f - Mathf.SmoothStep(0.55f, 1.15f, -sd);
                        c = Color.Lerp(c, darkRimCol, outerRimT * 0.55f);
                    }

                    float absSd = Mathf.Abs(sd);
                    if (absSd < 0.78f && waterSd < -0.45f)
                    {
                        float outlineT = 1f - Mathf.SmoothStep(0.46f, 0.72f, absSd);
                        c = Color.Lerp(c, outlineCol, outlineT * 0.94f);
                    }

                    if (FairwayContour.HasWater && waterSd > -1.35f)
                    {
                        float obDist = Mathf.Abs(waterSd + FairwayContour.ObLineOffsetM);
                        if (obDist < 0.34f)
                        {
                            float obT = 1f - Mathf.SmoothStep(0.16f, 0.34f, obDist);
                            bool isWhiteDash = (Mathf.FloorToInt((wx + wz) * 0.9f) & 1) == 0;
                            c = Color.Lerp(c, isWhiteDash ? obWhiteCol : obRedCol, obT * 0.94f);
                        }

                        if (waterSd > -0.40f && waterSd <= 0.05f)
                        {
                            float rimT = 1f - Mathf.SmoothStep(0.05f, 0.35f, Mathf.Abs(waterSd + 0.08f));
                            c = Color.Lerp(c, waterShoreCol, rimT * 0.65f);
                        }

                        if (waterSd > -0.15f)
                        {
                            float waterT = Mathf.SmoothStep(-0.15f, 0.25f, waterSd);
                            float depthT = Mathf.SmoothStep(0.0f, 3.2f, waterSd);
                            Color wCol = Color.Lerp(waterShallowCol, waterDeepCol, depthT);
                            float currentBand = 0.06f * Mathf.Sin(waterSd * 2.2f + wx * 0.18f);
                            wCol = new Color(
                                Mathf.Clamp01(wCol.r + currentBand),
                                Mathf.Clamp01(wCol.g + currentBand),
                                Mathf.Clamp01(wCol.b + currentBand),
                                wCol.a);
                            c = Color.Lerp(c, wCol, waterT);
                        }
                    }

                    if (sd < -0.75f && waterSd < -0.45f && visibleTrees.Count > 0)
                    {
                        for (int t = 0; t < visibleTrees.Count; t++)
                        {
                            Vector4 tr = visibleTrees[t];
                            float dxT = wx - tr.x;
                            float dzT = wz - tr.y;
                            float rT = tr.z;
                            if (Mathf.Abs(dxT) > rT + 0.8f || Mathf.Abs(dzT) > rT + 0.8f)
                            {
                                continue;
                            }

                            float dShadow = Mathf.Sqrt((dxT - 0.45f) * (dxT - 0.45f) + (dzT + 0.45f) * (dzT + 0.45f));
                            if (dShadow < rT * 0.98f)
                            {
                                float shT = 1f - Mathf.SmoothStep(rT * 0.72f, rT * 0.98f, dShadow);
                                c = Color.Lerp(c, treeShadowCol, shT * 0.45f);
                            }

                            float dTree = Mathf.Sqrt(dxT * dxT + dzT * dzT);
                            if (dTree < rT + 0.35f)
                            {
                                Color baseCrown = tr.w < 0.5f ? pineCanopyCol : hardwoodCanopyCol;
                                float highlight = Mathf.Clamp01(0.5f + (-dxT + dzT) / (2.2f * rT));
                                Color shadedCrown = Color.Lerp(baseCrown * 0.82f, baseCrown * 1.18f, highlight);
                                shadedCrown.a = baseCrown.a;

                                float bodyT = 1f - Mathf.SmoothStep(rT - 0.20f, rT + 0.20f, dTree);
                                c = Color.Lerp(c, shadedCrown, bodyT);

                                float rimT = 1f - Mathf.SmoothStep(0.12f, 0.40f, Mathf.Abs(dTree - rT));
                                c = Color.Lerp(c, treeShadowCol, rimT * 0.48f);
                            }
                        }
                    }

                    if (Mathf.Abs(wx - teeXZ.x) <= 1.15f && wz >= teeXZ.y - 1.65f && wz <= teeXZ.y + 2.05f)
                    {
                        c = teeConcreteCol;
                    }

                    if (px < 2 || px >= FairwayTexWidth - 2 || py < 2 || py >= FairwayTexHeight - 2)
                    {
                        c = Color.Lerp(c, frameCol, 0.30f);
                    }

                    pixels[py * FairwayTexWidth + px] = c;
                }
            }

            _fairwayTex.SetPixels32(pixels);
            _fairwayTex.Apply(false, false);

            _bakedThrowXZ = throwXZ;
            _bakedTargetXZ = targetXZ;
            _bakedHalfWidth = fairwayHalfWidth;
            _bakedTreeCount = totalTrees;
            _bakedHoleRevision = FairwayContour.Revision;
        }

        private static Texture2D BuildDotTexture(Color coreColor, Color ringColor, bool bullseyeCenter)
        {
            Texture2D tex = new Texture2D(MarkerTexSize, MarkerTexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[MarkerTexSize * MarkerTexSize];
            float half = MarkerTexSize * 0.5f;

            for (int y = 0; y < MarkerTexSize; y++)
            {
                for (int x = 0; x < MarkerTexSize; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (r < 0.96f)
                    {
                        float haloAlpha = (1f - Mathf.SmoothStep(0.72f, 0.96f, r)) * 0.55f;
                        c = new Color(0f, 0f, 0f, haloAlpha);

                        float ringT = 1f - Mathf.SmoothStep(0.70f, 0.80f, r);
                        if (ringT > 0f)
                        {
                            c = Color.Lerp(c, ringColor, ringT);
                        }

                        float coreT = 1f - Mathf.SmoothStep(0.50f, 0.60f, r);
                        if (coreT > 0f)
                        {
                            c = Color.Lerp(c, coreColor, coreT);
                        }

                        if (bullseyeCenter)
                        {
                            float centerDotT = 1f - Mathf.SmoothStep(0.16f, 0.24f, r);
                            if (centerDotT > 0f)
                            {
                                c = Color.Lerp(c, Color.white, centerDotT);
                            }
                        }
                    }

                    pixels[y * MarkerTexSize + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyTextureSafe(ref Texture2D tex)
        {
            if (tex == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(tex);
            }
            else
            {
                DestroyImmediate(tex);
            }

            tex = null;
        }
    }
}
