using System.Collections.Generic;
using DiscFlightEngine;
using UnityEngine;
using UnityEngine.InputSystem;
using SysVec3 = System.Numerics.Vector3;
using SysQuat = System.Numerics.Quaternion;

namespace DiscGolfTour
{
    /// <summary>
    /// Controls pre-throw shot setup, 3D trajectory foreshadowing, the 2-tap see-saw +
    /// oscillating puck meter, golfer throw animation release timing, and disc flight playback.
    /// </summary>
    public class ThrowTestController : MonoBehaviour
    {
        public enum GameplayPhase
        {
            PreThrow = 0,
            MeterSeeSaw = 1,
            MeterTiming = 2,
            WindingUp = 3,
            Flying = 4,
            Landed = 5
        }

        public const float MaxAimYawDeg = 52f;
        public const float MinLaunchAngleDeg = -4f;
        public const float MaxLaunchAngleDeg = 22f;
        public const float MinHyzerAngleDeg = -70f;
        public const float MaxHyzerAngleDeg = 55f;
        public const float AnimMinHyzerAngleDeg = -35f;
        public const float AnimMaxHyzerAngleDeg = 35f;
        public const float PuttRangeMeters = ThrowErrorModel.PuttRangeMeters;
        public const float DefaultPuttLaunchAngleDeg = 7f;
        public static readonly Vector3 ThrowReleasePreviewOffset = new Vector3(-0.15f, 1.38f, 0.35f);
        public static readonly Vector3 ThrowAnhyzerReleasePreviewOffset = ThrowReleasePreviewOffset + new Vector3(0.0693f, -0.0253f, 0f);
        public static readonly Vector3 ThrowMidHyzerReleasePreviewOffset = ThrowReleasePreviewOffset + new Vector3(-0.0218f, -0.1036f, 0f);
        public static readonly Vector3 ThrowHyzerReleasePreviewOffset = ThrowReleasePreviewOffset + new Vector3(-0.0521f, -0.2267f, 0f);
        public static readonly Vector3 PuttReleasePreviewOffset = new Vector3(0.034f, 1.205f, 0.731f);

        private const string ThrowStateName = "RHBH_Throw";
        private const string PuttStateName = "Putt";
        private const string PuttIdleStateName = "Putt_Idle";
        private const string IdleStateName = "Idle";
        private const string IsPuttingAnimParam = "IsPutting";
        private const string HyzerBlendAnimParam = "HyzerBlend";
        private const float HyzerBlendDampRate = 16f;
        private const float WindupFallbackTimeoutSec = 1.2f;

        [Header("Scene References")]
        [SerializeField] private Transform discVisual;
        [SerializeField] private TrailRenderer trailRenderer;
        [SerializeField] private FollowCamController followCam;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Animator playerAnimator;
        [SerializeField] private Transform targetTransform;
        [SerializeField] private FlightPreviewRenderer flightPreview;
        [SerializeField] private ThrowMeterUI throwMeter;
        [SerializeField] private AfterShotSummaryUI afterShotSummary;
        [SerializeField] private CourseAudioController courseAudio;
        [SerializeField] private float visualScaleMultiplier = 2.6f;

        [Header("Course & Hole")]
        [SerializeField] private int activeHoleIndex = 0;
        [SerializeField] private Transform groundTransform;
        [SerializeField] private GrassFieldRenderer grassField;
        [SerializeField] private CourseTreeField treeField;
        [SerializeField] private CourseWaterFeature waterFeature;
        [SerializeField] private CourseTerrainController terrainController;
        [SerializeField] private HoleMinimapUI holeMinimap;
        [SerializeField] private Transform teePadTransform;

        [Header("Pre-Throw Defaults")]
        [SerializeField] private int selectedDiscIndex = DiscBagCatalog.DefaultIndex;
        [SerializeField] private float intendedAimYawDeg = 0f;
        [SerializeField] private float intendedLaunchAngleDeg = 9f;
        [SerializeField] private float intendedPowerPercent = 85f;
        [SerializeField] private float intendedHyzerAngleDeg = 0f;

        [Header("Hand Grip Attachment")]
        [SerializeField] private Vector3 handGripLocalPosition = new Vector3(0.064f, -0.158f, 0.003f);
        [SerializeField] private Vector3 handGripLocalEuler = new Vector3(-94f, 0f, -3f);
        [SerializeField] private float discMeshReferenceDiameterM = 0.212f;

        private const float AdvanceLieDelaySec = 0.65f;
        private const float TargetHitResetDelaySec = 1.85f;

        private GolferAnimationEvents _animEvents;
        private Renderer _discRenderer;
        private MaterialPropertyBlock _discPropBlock;

        private GameplayPhase _phase = GameplayPhase.PreThrow;
        private int _lastActionFrame = -1;
        private float _windupElapsedSec;
        private const float AnimSpeed = 1.0f;

        private readonly RaycastHit[] _sphereCastHits = new RaycastHit[16];

        private Vector3 _teeOriginWorld = Vector3.zero;
        private Vector3 _currentLieWorld = Vector3.zero;
        private Vector3 _shotStartLieWorld = Vector3.zero;
        private float _baseLieYawDeg;
        private int _activeCameraPreset;
        private int _shotsTakenThisHole;
        private bool _flightHitsTarget;
        private bool _flightHitTree;
        private TreeZoneType _lastTreeHitZone;
        private float _lastToPinM;
        private float _postLandTimerSec;
        private bool _lieAdvancePending;

        private ThrowErrorModel.MeterDifficultyParams _activeDifficulty;
        private float _lockedTiltDeg;

        private int _lastPutterDiscIndex = DiscBagCatalog.DefaultPutterIndex;
        private int _lastNonPutterDiscIndex = DiscBagCatalog.DefaultIndex;
        private float _lastThrowPowerPercent = 85f;
        private bool _wasPuttingMode;
        private bool _queuedIsPutt;
        private bool _hasIsPuttingAnimParam;
        private bool _hasHyzerBlendAnimParam;
        private float _currentAnimHyzerBlend;
        private float _lockedShotHyzerDeg;

        private DiscProperties _queuedDisc;
        private float _queuedAimYawDeg;
        private float _queuedLaunchAngleDeg;
        private float _queuedHyzerAngleDeg;
        private float _queuedNoseAngleDeg;
        private float _queuedThrowSpeedMps;
        private float _queuedSpinRateRadPerSec;

        private IReadOnlyList<FlightPoint> _flightLine;
        private int _currentIndex;
        private float _flightElapsedSec;

        private float _lastDistanceM;
        private float _lastLateralM;
        private float _lastApexM;

        public GameplayPhase Phase => _phase;
        public int ActiveHoleIndex => CourseHoleCatalog.WrapHoleIndex(activeHoleIndex);
        public int HoleCount => CourseHoleCatalog.HoleCount;
        public bool IsPuttingMode => CurrentDistanceToPinM <= PuttRangeMeters;

        public static Vector3 GetPreviewReleaseLocalOffset(bool isPutt, float hyzerAngleDeg = 0f)
        {
            if (isPutt)
            {
                return PuttReleasePreviewOffset;
            }

            float blend = HyzerAngleToBlend(hyzerAngleDeg);
            if (blend < 0f)
            {
                return Vector3.Lerp(ThrowReleasePreviewOffset, ThrowAnhyzerReleasePreviewOffset, -blend);
            }

            if (blend <= 0.5f)
            {
                return Vector3.Lerp(ThrowReleasePreviewOffset, ThrowMidHyzerReleasePreviewOffset, blend / 0.5f);
            }

            return Vector3.Lerp(ThrowMidHyzerReleasePreviewOffset, ThrowHyzerReleasePreviewOffset, (blend - 0.5f) / 0.5f);
        }

        public static float HyzerAngleToBlend(float hyzerAngleDeg)
        {
            if (hyzerAngleDeg < 0f)
            {
                return -Mathf.Clamp01(hyzerAngleDeg / AnimMinHyzerAngleDeg);
            }

            return Mathf.Clamp01(hyzerAngleDeg / AnimMaxHyzerAngleDeg);
        }

        public int SelectedDiscIndex
        {
            get => selectedDiscIndex;
            set
            {
                int wrapped = ((value % DiscBagCatalog.Count) + DiscBagCatalog.Count) % DiscBagCatalog.Count;
                if (IsPuttingMode && !DiscBagCatalog.IsPutter(wrapped))
                {
                    wrapped = _lastPutterDiscIndex;
                }

                if (DiscBagCatalog.IsPutter(wrapped))
                {
                    _lastPutterDiscIndex = wrapped;
                }
                else
                {
                    _lastNonPutterDiscIndex = wrapped;
                }

                if (selectedDiscIndex != wrapped)
                {
                    selectedDiscIndex = wrapped;
                    ApplySelectedDiscVisuals();
                    RefreshPreThrowVisuals();
                }
            }
        }

        public DiscPreset SelectedDisc => DiscBagCatalog.GetPreset(selectedDiscIndex);

        public float IntendedAimYawDeg
        {
            get => intendedAimYawDeg;
            set
            {
                float clamped = Mathf.Clamp(value, -MaxAimYawDeg, MaxAimYawDeg);
                if (Mathf.Abs(intendedAimYawDeg - clamped) > 1e-4f)
                {
                    intendedAimYawDeg = clamped;
                    RefreshPreThrowVisuals();
                }
            }
        }

        public float IntendedLaunchAngleDeg
        {
            get => intendedLaunchAngleDeg;
            set
            {
                float clamped = Mathf.Clamp(value, MinLaunchAngleDeg, MaxLaunchAngleDeg);
                if (Mathf.Abs(intendedLaunchAngleDeg - clamped) > 1e-4f)
                {
                    intendedLaunchAngleDeg = clamped;
                    RefreshPreThrowVisuals();
                }
            }
        }

        public float IntendedPowerPercent
        {
            get => intendedPowerPercent;
            set
            {
                float clamped = Mathf.Clamp(value, ThrowErrorModel.MinPowerPercent, ThrowErrorModel.MaxPowerPercent);
                if (!IsPuttingMode)
                {
                    _lastThrowPowerPercent = clamped;
                }

                if (Mathf.Abs(intendedPowerPercent - clamped) > 1e-4f)
                {
                    intendedPowerPercent = clamped;
                    RefreshPreThrowVisuals();
                }
            }
        }

        public float IntendedHyzerAngleDeg
        {
            get => intendedHyzerAngleDeg;
            set
            {
                float clamped = Mathf.Clamp(value, MinHyzerAngleDeg, MaxHyzerAngleDeg);
                if (Mathf.Abs(intendedHyzerAngleDeg - clamped) > 1e-4f)
                {
                    intendedHyzerAngleDeg = clamped;
                    RefreshPreThrowVisuals();
                }
            }
        }

        public Vector3 ThrowOriginWorld => playerTransform != null ? playerTransform.position : transform.position;
        public Vector3 TargetWorld => targetTransform != null
            ? targetTransform.position
            : new Vector3(FairwayContour.BasketPositionXZ.x, 1f, FairwayContour.BasketPositionXZ.y);
        public float BaseLieYawDeg => _baseLieYawDeg;
        public int ActiveCameraPreset => _activeCameraPreset;
        public float ActiveAimYawDeg => _phase == GameplayPhase.PreThrow ? _baseLieYawDeg + intendedAimYawDeg : _queuedAimYawDeg;
        public bool IsDiscVisibleOnMinimap => (_phase == GameplayPhase.Flying || _phase == GameplayPhase.Landed) && _flightLine != null && _flightLine.Count > 0;
        public Vector3 CurrentDiscWorld => discVisual != null ? discVisual.position : ThrowOriginWorld;

        public float CurrentDistanceToPinM
        {
            get
            {
                Vector3 origin = ThrowOriginWorld;
                Vector3 target = TargetWorld;
                return Vector2.Distance(new Vector2(origin.x, origin.z), new Vector2(target.x, target.z));
            }
        }

        public bool HasFlightSummary => _flightLine != null && _flightLine.Count > 0 && (_phase == GameplayPhase.Flying || _phase == GameplayPhase.Landed);
        public float LastDistanceM => _lastDistanceM;
        public float LastLateralM => _lastLateralM;
        public float LastApexM => _lastApexM;
        public float LastToPinM => _lastToPinM;
        public int ShotsTakenThisHole => _shotsTakenThisHole;
        public bool DidLastThrowHitTarget => _flightHitsTarget;
        public bool DidLastThrowHitTree => _flightHitTree;
        public TreeZoneType LastTreeHitZone => _lastTreeHitZone;
        public float QueuedSpeedMps => _queuedThrowSpeedMps;
        public DiscProperties QueuedDiscProperties => _queuedDisc;

        private void Start()
        {
            EnsureSceneReferences();
            EnsureFollowCam();
            EnsureTrailOnHiddenLayer();

            _activeCameraPreset = 0;
            ApplySelectedDiscVisuals();
            LoadHole(activeHoleIndex);
        }

        public void CycleHole(int delta)
        {
            if (CourseHoleCatalog.HoleCount <= 1)
            {
                return;
            }

            LoadHole(activeHoleIndex + delta);
        }

        public void LoadHole(int holeIndex)
        {
            EnsureSceneReferences();
            activeHoleIndex = CourseHoleCatalog.WrapHoleIndex(holeIndex);
            FairwayContour.SetActiveHole(activeHoleIndex, forceRebuild: true);

            CourseHoleDefinition hole = FairwayContour.ActiveHole;

            if (groundTransform != null)
            {
                groundTransform.SetPositionAndRotation(
                    new Vector3(hole.GroundCenterXZ.x, 0f, hole.GroundCenterXZ.y),
                    Quaternion.identity);
                groundTransform.localScale = new Vector3(hole.GroundPlaneScaleXZ.x, 1f, hole.GroundPlaneScaleXZ.y);
            }

            if (terrainController != null)
            {
                terrainController.RebuildForActiveHole();
            }

            float teeGroundY = SampleGroundHeight(hole.TeePositionXZ.x, hole.TeePositionXZ.y);
            Vector3 teeWorld = new Vector3(hole.TeePositionXZ.x, teeGroundY, hole.TeePositionXZ.y);

            if (teePadTransform != null)
            {
                teePadTransform.SetPositionAndRotation(
                    new Vector3(hole.TeePositionXZ.x, teeGroundY, hole.TeePositionXZ.y + 0.20f),
                    Quaternion.identity);
            }

            GameObject legacyPad = GameObject.Find("TeePad");
            if (legacyPad != null && legacyPad.transform != teePadTransform)
            {
                legacyPad.transform.SetPositionAndRotation(
                    new Vector3(hole.TeePositionXZ.x, teeGroundY + 0.002f, hole.TeePositionXZ.y + 0.20f),
                    Quaternion.identity);
            }

            if (targetTransform != null)
            {
                float basketGroundY = SampleGroundHeight(hole.BasketPositionXZ.x, hole.BasketPositionXZ.y);
                targetTransform.position = new Vector3(hole.BasketPositionXZ.x, basketGroundY + 1f, hole.BasketPositionXZ.y);
            }

            if (grassField != null)
            {
                grassField.ApplyActiveHoleLayout();
            }

            if (treeField != null)
            {
                treeField.GenerateForActiveHole();
                treeField.RebuildTrees();
            }

            if (waterFeature != null)
            {
                waterFeature.RebuildForActiveHole();
            }

            Physics.SyncTransforms();

            _teeOriginWorld = teeWorld;
            _currentLieWorld = teeWorld;
            _shotStartLieWorld = teeWorld;
            _baseLieYawDeg = ComputeYawTowardTargetDeg(_currentLieWorld, isTeeShot: true);

            ResetDisc();

            if (holeMinimap != null)
            {
                holeMinimap.ForceRebuildMap();
            }
        }

        private void OnDestroy()
        {
            if (_animEvents != null)
            {
                _animEvents.ThrowReleaseReached -= HandleThrowReleaseKeyframe;
            }
        }

        private void Update()
        {
            HandleInputs();

            if (throwMeter != null)
            {
                throwMeter.Tick(Time.deltaTime);
            }

            if (afterShotSummary != null)
            {
                afterShotSummary.Tick(Time.deltaTime);
            }

            if (playerAnimator != null)
            {
                playerAnimator.speed = AnimSpeed;
            }

            UpdateAnimatorHyzerBlend(immediate: false);

            if (playerTransform != null)
            {
                float activeYaw = ActiveAimYawDeg;
                playerTransform.rotation = Quaternion.Euler(0f, activeYaw, 0f);
            }

            if (_phase == GameplayPhase.Landed)
            {
                _postLandTimerSec += Time.deltaTime;
                if (_flightHitsTarget)
                {
                    if (_postLandTimerSec >= TargetHitResetDelaySec)
                    {
                        if (CourseHoleCatalog.HoleCount > 1)
                        {
                            CycleHole(1);
                        }
                        else
                        {
                            ResetDisc();
                        }
                    }
                }
                else if (_lieAdvancePending && _postLandTimerSec >= AdvanceLieDelaySec)
                {
                    _lieAdvancePending = false;
                    AdvanceLieToLandedDisc();
                }

                return;
            }

            if (_phase == GameplayPhase.WindingUp)
            {
                _windupElapsedSec += Time.deltaTime * AnimSpeed;
                if (_windupElapsedSec >= WindupFallbackTimeoutSec)
                {
                    ExecuteRelease();
                }

                return;
            }

            if (_phase != GameplayPhase.Flying || _flightLine == null || _flightLine.Count == 0)
            {
                return;
            }

            _flightElapsedSec += Time.deltaTime;

            while (_currentIndex < _flightLine.Count - 1 &&
                   _flightLine[_currentIndex + 1].TimeSec <= _flightElapsedSec)
            {
                _currentIndex++;
            }

            if (_currentIndex >= _flightLine.Count - 1)
            {
                EnterLandedPhase();
                return;
            }

            FlightPoint a = _flightLine[_currentIndex];
            FlightPoint b = _flightLine[_currentIndex + 1];
            float segmentDuration = b.TimeSec - a.TimeSec;
            float t = segmentDuration > 1e-6f
                ? Mathf.Clamp01((_flightElapsedSec - a.TimeSec) / segmentDuration)
                : 0f;

            Vector3 pos = Vector3.Lerp(ToUnity(a.State.Position), ToUnity(b.State.Position), t);
            Quaternion rot = Quaternion.Slerp(ToUnity(a.State.Orientation), ToUnity(b.State.Orientation), t);

            if (discVisual != null)
            {
                discVisual.SetPositionAndRotation(pos, rot);
            }

            if (followCam != null)
            {
                followCam.UpdateFollow(pos);
            }
        }

        private void LateUpdate()
        {
            if (discVisual == null)
            {
                return;
            }

            bool heldInHand =
                _phase == GameplayPhase.PreThrow ||
                _phase == GameplayPhase.MeterSeeSaw ||
                _phase == GameplayPhase.MeterTiming ||
                _phase == GameplayPhase.WindingUp;

            float scaleMult = heldInHand ? 1.0f : visualScaleMultiplier;
            DiscProperties discProps = SelectedDisc.Properties;
            float referenceDiameter = discMeshReferenceDiameterM > 1e-4f ? discMeshReferenceDiameterM : 0.212f;
            float uniformScale = (discProps.DiameterM / referenceDiameter) * scaleMult;
            discVisual.localScale = Vector3.one * uniformScale;

            if (heldInHand)
            {
                UpdateHeldDiscPosition();
            }
        }

        public void CycleDisc(int delta)
        {
            if (_phase != GameplayPhase.PreThrow)
            {
                return;
            }

            SelectedDiscIndex = DiscBagCatalog.GetNextDiscIndex(selectedDiscIndex, delta, IsPuttingMode);
        }

        public void SetCameraPreset(int index)
        {
            _activeCameraPreset = index;
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Quaternion lieRot = Quaternion.Euler(0f, _baseLieYawDeg, 0f);
            switch (index)
            {
                case 1:
                    cam.transform.SetPositionAndRotation(
                        _currentLieWorld + lieRot * new Vector3(-2.6f, 1.35f, 0f),
                        lieRot * Quaternion.Euler(6f, 90f, 0f));
                    break;
                case 2:
                    cam.transform.SetPositionAndRotation(
                        _currentLieWorld + lieRot * new Vector3(0f, 3.6f, 0f),
                        Quaternion.Euler(90f, _baseLieYawDeg, 0f));
                    break;
                default:
                    cam.transform.SetPositionAndRotation(
                        _currentLieWorld + lieRot * new Vector3(0f, 2.15f, -3.1f),
                        lieRot * Quaternion.Euler(9f, 0f, 0f));
                    break;
            }
        }

        public void AdvanceThrowAction()
        {
            if (_lastActionFrame == Time.frameCount)
            {
                return;
            }

            _lastActionFrame = Time.frameCount;

            if (_phase == GameplayPhase.PreThrow)
            {
                if (IsPuttingMode)
                {
                    BeginPuttTiming();
                }
                else
                {
                    BeginMeterStage1();
                }
            }
            else if (_phase == GameplayPhase.MeterSeeSaw)
            {
                LockStage1BeginStage2();
            }
            else if (_phase == GameplayPhase.MeterTiming)
            {
                LockStage2AndThrow();
            }
        }

        public void ResetDisc()
        {
            _phase = GameplayPhase.PreThrow;
            _flightLine = null;
            _currentIndex = 0;
            _flightElapsedSec = 0f;
            _windupElapsedSec = 0f;
            _shotsTakenThisHole = 0;
            _flightHitsTarget = false;
            _flightHitTree = false;
            _lastToPinM = 0f;
            _postLandTimerSec = 0f;
            _lieAdvancePending = false;

            _currentLieWorld = _teeOriginWorld;
            _shotStartLieWorld = _teeOriginWorld;
            _baseLieYawDeg = ComputeYawTowardTargetDeg(_currentLieWorld, isTeeShot: true);
            intendedAimYawDeg = 0f;
            _queuedAimYawDeg = _baseLieYawDeg;

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
                trailRenderer.Clear();
            }

            if (playerTransform != null)
            {
                playerTransform.SetPositionAndRotation(
                    _currentLieWorld,
                    Quaternion.Euler(0f, _baseLieYawDeg, 0f));
            }

            SyncShotModeForCurrentLie(resetToTee: true);
            SetCameraPreset(_activeCameraPreset);

            if (afterShotSummary != null)
            {
                afterShotSummary.HideImmediate();
            }

            PlayCurrentIdleAnimation();

            UpdateHeldDiscPosition();

            if (followCam != null)
            {
                followCam.Hide();
            }

            if (flightPreview != null)
            {
                flightPreview.SetVisible(true);
            }

            RefreshPreThrowVisuals();
        }

        public int CopyActiveFlightPathXZ(Vector2[] buffer)
        {
            if (!IsDiscVisibleOnMinimap || buffer == null || buffer.Length < 2)
            {
                return 0;
            }

            int maxFlightSamples = buffer.Length - 1;
            int lastIdx = Mathf.Clamp(_currentIndex, 0, _flightLine.Count - 1);
            int sampleCount = 0;

            if (lastIdx + 1 <= maxFlightSamples)
            {
                for (int i = 0; i <= lastIdx; i++)
                {
                    SysVec3 pos = _flightLine[i].State.Position;
                    buffer[sampleCount++] = new Vector2(pos.X, pos.Z);
                }
            }
            else
            {
                for (int s = 0; s < maxFlightSamples; s++)
                {
                    int idx = Mathf.RoundToInt(s * (lastIdx / (float)(maxFlightSamples - 1)));
                    SysVec3 pos = _flightLine[idx].State.Position;
                    buffer[sampleCount++] = new Vector2(pos.X, pos.Z);
                }
            }

            Vector3 discPos = CurrentDiscWorld;
            buffer[sampleCount++] = new Vector2(discPos.x, discPos.z);
            return sampleCount;
        }

        private void HandleInputs()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;

            bool resetPressed =
                (keyboard != null && keyboard.rKey.wasPressedThisFrame) ||
                (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);

            if (resetPressed)
            {
                ResetDisc();
                return;
            }

            if (keyboard != null)
            {
                if (keyboard.pageUpKey.wasPressedThisFrame)
                {
                    CycleHole(-1);
                    return;
                }

                if (keyboard.pageDownKey.wasPressedThisFrame)
                {
                    CycleHole(1);
                    return;
                }
            }

            bool actionPressed =
                (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) ||
                (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);

            if (actionPressed)
            {
                AdvanceThrowAction();
                return;
            }

            if (_phase != GameplayPhase.PreThrow)
            {
                return;
            }

            float dt = Time.deltaTime;
            float yawDelta = 0f;
            float launchDelta = 0f;
            float hyzerDelta = 0f;

            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) yawDelta -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) yawDelta += 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) launchDelta += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) launchDelta -= 1f;
                if (keyboard.qKey.isPressed) hyzerDelta += 1f;
                if (keyboard.eKey.isPressed) hyzerDelta -= 1f;
                if (keyboard.leftBracketKey.wasPressedThisFrame) CycleDisc(-1);
                if (keyboard.rightBracketKey.wasPressedThisFrame) CycleDisc(1);
            }

            if (gamepad != null)
            {
                Vector2 stick = gamepad.leftStick.ReadValue();
                if (Mathf.Abs(stick.x) > 0.15f) yawDelta += stick.x;
                if (Mathf.Abs(stick.y) > 0.15f) launchDelta += stick.y;
                if (gamepad.leftShoulder.isPressed) hyzerDelta += 1f;
                if (gamepad.rightShoulder.isPressed) hyzerDelta -= 1f;
                if (gamepad.dpad.left.wasPressedThisFrame) CycleDisc(-1);
                if (gamepad.dpad.right.wasPressedThisFrame) CycleDisc(1);
            }

            if (Mathf.Abs(yawDelta) > 1e-4f) IntendedAimYawDeg += yawDelta * 32f * dt;
            if (Mathf.Abs(launchDelta) > 1e-4f) IntendedLaunchAngleDeg += launchDelta * 22f * dt;
            if (Mathf.Abs(hyzerDelta) > 1e-4f) IntendedHyzerAngleDeg += hyzerDelta * 30f * dt;
        }

        public void MoveLieToWorldPosition(Vector3 worldPos)
        {
            float clampedX = Mathf.Clamp(worldPos.x, FairwayContour.PlayableMinX, FairwayContour.PlayableMaxX);
            float clampedZ = Mathf.Clamp(worldPos.z, FairwayContour.PlayableMinZ, FairwayContour.PlayableMaxZ);
            float groundY = SampleGroundHeight(clampedX, clampedZ);

            _currentLieWorld = new Vector3(clampedX, groundY, clampedZ);
            _baseLieYawDeg = ComputeYawTowardTargetDeg(_currentLieWorld, isTeeShot: false);
            intendedAimYawDeg = 0f;
            _queuedAimYawDeg = _baseLieYawDeg;

            _flightLine = null;
            _currentIndex = 0;
            _flightElapsedSec = 0f;
            _windupElapsedSec = 0f;
            _phase = GameplayPhase.PreThrow;

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
                trailRenderer.Clear();
            }

            if (followCam != null)
            {
                followCam.Hide();
            }

            if (playerTransform != null)
            {
                playerTransform.SetPositionAndRotation(
                    _currentLieWorld,
                    Quaternion.Euler(0f, _baseLieYawDeg, 0f));
            }

            SyncShotModeForCurrentLie(resetToTee: false);
            SetCameraPreset(_activeCameraPreset);

            PlayCurrentIdleAnimation();

            UpdateHeldDiscPosition();

            if (flightPreview != null)
            {
                flightPreview.SetVisible(true);
            }

            RefreshPreThrowVisuals();
        }

        private void BeginMeterStage1()
        {
            _queuedIsPutt = false;
            _lockedShotHyzerDeg = intendedHyzerAngleDeg;
            UpdateAnimatorHyzerBlend(immediate: true);
            DiscPreset preset = SelectedDisc;
            _activeDifficulty = ThrowErrorModel.ComputeDifficulty(intendedPowerPercent, preset.Properties.Speed);
            _queuedAimYawDeg = _baseLieYawDeg + intendedAimYawDeg;

            if (afterShotSummary != null)
            {
                afterShotSummary.FadeOut();
            }

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
                trailRenderer.Clear();
            }

            if (followCam != null)
            {
                followCam.Hide();
            }

            if (throwMeter != null)
            {
                throwMeter.BeginStage1SeeSaw(intendedHyzerAngleDeg, _activeDifficulty);
                _phase = GameplayPhase.MeterSeeSaw;
            }
            else
            {
                _lockedTiltDeg = intendedHyzerAngleDeg;
                CommitThrowWithErrors(0f);
            }
        }

        private void BeginPuttTiming()
        {
            if (!DiscBagCatalog.IsPutter(selectedDiscIndex))
            {
                selectedDiscIndex = _lastPutterDiscIndex;
                ApplySelectedDiscVisuals();
            }

            _queuedIsPutt = true;
            _activeDifficulty = ThrowErrorModel.ComputePuttDifficulty(intendedPowerPercent, CurrentDistanceToPinM);
            _queuedAimYawDeg = _baseLieYawDeg + intendedAimYawDeg;
            _lockedTiltDeg = intendedHyzerAngleDeg;

            if (afterShotSummary != null)
            {
                afterShotSummary.FadeOut();
            }

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
                trailRenderer.Clear();
            }

            if (followCam != null)
            {
                followCam.Hide();
            }

            if (throwMeter != null)
            {
                throwMeter.BeginPuttTiming(intendedHyzerAngleDeg, _activeDifficulty);
                _phase = GameplayPhase.MeterTiming;
            }
            else
            {
                CommitThrowWithErrors(0f);
            }
        }

        private void LockStage1BeginStage2()
        {
            if (throwMeter != null)
            {
                _lockedTiltDeg = throwMeter.LockStage1AndBeginStage2();
                _phase = GameplayPhase.MeterTiming;
            }
            else
            {
                _lockedTiltDeg = intendedHyzerAngleDeg;
                CommitThrowWithErrors(0f);
            }
        }

        private void LockStage2AndThrow()
        {
            float lockedPuckNorm = throwMeter != null ? throwMeter.LockStage2AndBeginFadeOut() : 0f;
            CommitThrowWithErrors(lockedPuckNorm);
        }

        private void CommitThrowWithErrors(float lockedPuckNorm)
        {
            DiscPreset preset = SelectedDisc;
            _queuedDisc = preset.Properties;

            float speedMps;
            float spinRate;
            ThrowErrorModel.PerturbedThrowAngles perturbed;

            if (_queuedIsPutt)
            {
                ThrowErrorModel.PowerToPuttSpeedAndSpin(intendedPowerPercent, out speedMps, out spinRate);
                perturbed = ThrowErrorModel.EvaluatePutt(
                    intendedAimYawDeg,
                    intendedLaunchAngleDeg,
                    intendedHyzerAngleDeg,
                    lockedPuckNorm,
                    _activeDifficulty);
            }
            else
            {
                ThrowErrorModel.PowerToSpeedAndSpin(intendedPowerPercent, out speedMps, out spinRate);
                perturbed = ThrowErrorModel.Evaluate(
                    intendedAimYawDeg,
                    intendedLaunchAngleDeg,
                    intendedHyzerAngleDeg,
                    _lockedTiltDeg,
                    lockedPuckNorm,
                    _activeDifficulty);
            }

            _queuedAimYawDeg = _baseLieYawDeg + perturbed.FinalAimYawDeg;
            _queuedLaunchAngleDeg = perturbed.FinalLaunchAngleDeg;
            _queuedHyzerAngleDeg = perturbed.FinalHyzerAngleDeg;
            _queuedNoseAngleDeg = perturbed.FinalNoseAngleDeg;
            _queuedThrowSpeedMps = speedMps;
            _queuedSpinRateRadPerSec = spinRate;

            if (flightPreview != null)
            {
                flightPreview.SetVisible(false);
            }

            BeginAnimatedThrow();
        }

        private void BeginAnimatedThrow()
        {
            _flightLine = null;
            _currentIndex = 0;
            _flightElapsedSec = 0f;
            _windupElapsedSec = 0f;

            if (playerTransform != null)
            {
                playerTransform.rotation = Quaternion.Euler(0f, _queuedAimYawDeg, 0f);
            }

            UpdateAnimatorHyzerBlend(immediate: true);

            string stateName = _queuedIsPutt ? PuttStateName : ThrowStateName;
            if (playerAnimator != null &&
                playerAnimator.runtimeAnimatorController != null &&
                playerAnimator.HasState(0, Animator.StringToHash(stateName)))
            {
                playerAnimator.enabled = true;
                _phase = GameplayPhase.WindingUp;
                UpdateHeldDiscPosition();
                playerAnimator.CrossFadeInFixedTime(stateName, 0.05f, 0, 0f);
            }
            else
            {
                ExecuteRelease();
            }
        }

        private void HandleThrowReleaseKeyframe()
        {
            if (_phase == GameplayPhase.WindingUp)
            {
                ExecuteRelease();
            }
        }

        private void ExecuteRelease()
        {
            _shotStartLieWorld = _currentLieWorld;
            _flightHitsTarget = false;
            _flightHitTree = false;
            Vector3 worldRelease = GetReleaseWorldPosition();

            if (courseAudio != null)
            {
                float powerNorm = Mathf.InverseLerp(
                    ThrowErrorModel.MinPowerPercent,
                    ThrowErrorModel.MaxPowerPercent,
                    intendedPowerPercent);
                courseAudio.PlayDiscReleaseSnap(worldRelease, powerNorm, _queuedIsPutt);
            }

            var throwParams = new ThrowParameters(
                releasePosition: ToSystem(worldRelease),
                aimYawRad: _queuedAimYawDeg * Mathf.Deg2Rad,
                launchAngleRad: _queuedLaunchAngleDeg * Mathf.Deg2Rad,
                hyzerAngleRad: _queuedHyzerAngleDeg * Mathf.Deg2Rad,
                noseAngleRad: _queuedNoseAngleDeg * Mathf.Deg2Rad,
                speedMps: _queuedThrowSpeedMps,
                spinRateRadPerSec: _queuedSpinRateRadPerSec);

            _flightLine = FlightSimulator.CalculateLaunch(
                throwParams,
                _queuedDisc,
                UnityTerrainGroundSurface.Shared,
                includeGroundPlay: true);
            ResolveFlightCollisions();
            _currentIndex = 0;
            _flightElapsedSec = 0f;

            ComputeFlightSummary();

            if (trailRenderer != null)
            {
                trailRenderer.Clear();
                trailRenderer.emitting = true;
            }

            if (followCam != null && _flightLine.Count > 0)
            {
                Vector3 initialDir = ToUnity(_flightLine[0].State.Velocity);
                followCam.StartFollow(worldRelease, initialDir);
            }

            if (_flightLine.Count > 1)
            {
                _phase = GameplayPhase.Flying;
                ApplyState(_flightLine[0].State);
            }
            else
            {
                EnterLandedPhase();
            }
        }

        private void SyncShotModeForCurrentLie(bool resetToTee)
        {
            bool putting = IsPuttingMode;
            if (putting)
            {
                if (!DiscBagCatalog.IsPutter(selectedDiscIndex))
                {
                    _lastNonPutterDiscIndex = selectedDiscIndex;
                    selectedDiscIndex = _lastPutterDiscIndex;
                    ApplySelectedDiscVisuals();
                }

                intendedLaunchAngleDeg = DefaultPuttLaunchAngleDeg;
                intendedHyzerAngleDeg = 0f;
                intendedPowerPercent = ThrowErrorModel.RecommendPuttPowerPercent(CurrentDistanceToPinM);
            }
            else
            {
                if (_wasPuttingMode || resetToTee)
                {
                    if (DiscBagCatalog.IsPutter(selectedDiscIndex) && _wasPuttingMode)
                    {
                        selectedDiscIndex = _lastNonPutterDiscIndex;
                        ApplySelectedDiscVisuals();
                    }

                    intendedPowerPercent = _lastThrowPowerPercent;
                }

                intendedLaunchAngleDeg = 9f;
            }

            _wasPuttingMode = putting;
            SetAnimatorPuttingFlag(putting);
        }

        private void SetAnimatorPuttingFlag(bool isPutting)
        {
            if (playerAnimator != null && _hasIsPuttingAnimParam)
            {
                playerAnimator.SetBool(IsPuttingAnimParam, isPutting);
            }
        }

        private void UpdateAnimatorHyzerBlend(bool immediate)
        {
            float targetBlend;
            if (_phase == GameplayPhase.PreThrow)
            {
                targetBlend = IsPuttingMode ? 0f : HyzerAngleToBlend(intendedHyzerAngleDeg);
            }
            else
            {
                targetBlend = _queuedIsPutt ? 0f : HyzerAngleToBlend(_lockedShotHyzerDeg);
            }

            if (immediate || Time.deltaTime <= 0f)
            {
                _currentAnimHyzerBlend = targetBlend;
            }
            else
            {
                float t = 1f - Mathf.Exp(-HyzerBlendDampRate * Time.deltaTime);
                _currentAnimHyzerBlend = Mathf.Lerp(_currentAnimHyzerBlend, targetBlend, t);
            }

            if (playerAnimator != null && _hasHyzerBlendAnimParam)
            {
                playerAnimator.SetFloat(HyzerBlendAnimParam, _currentAnimHyzerBlend);
            }
        }

        private void PlayCurrentIdleAnimation()
        {
            bool putting = IsPuttingMode;
            SetAnimatorPuttingFlag(putting);
            UpdateAnimatorHyzerBlend(immediate: true);

            if (playerAnimator == null || playerAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            string idleState = putting && playerAnimator.HasState(0, Animator.StringToHash(PuttIdleStateName))
                ? PuttIdleStateName
                : IdleStateName;

            if (playerAnimator.HasState(0, Animator.StringToHash(idleState)))
            {
                playerAnimator.enabled = true;
                playerAnimator.Play(idleState, 0, 0f);
                playerAnimator.Update(0f);
            }
        }

        private void RefreshPreThrowVisuals()
        {
            if (_phase != GameplayPhase.PreThrow)
            {
                return;
            }

            bool putting = IsPuttingMode;
            SetAnimatorPuttingFlag(putting);
            if (putting && !DiscBagCatalog.IsPutter(selectedDiscIndex))
            {
                _lastNonPutterDiscIndex = selectedDiscIndex;
                selectedDiscIndex = _lastPutterDiscIndex;
                ApplySelectedDiscVisuals();
            }

            DiscPreset preset = SelectedDisc;
            ThrowErrorModel.MeterDifficultyParams diff = putting
                ? ThrowErrorModel.ComputePuttDifficulty(intendedPowerPercent, CurrentDistanceToPinM)
                : ThrowErrorModel.ComputeDifficulty(intendedPowerPercent, preset.Properties.Speed);

            if (throwMeter != null)
            {
                if (putting)
                {
                    throwMeter.ConfigurePreThrowPutt(intendedHyzerAngleDeg, diff);
                }
                else
                {
                    throwMeter.ConfigurePreThrow(intendedHyzerAngleDeg, diff);
                }
            }

            if (flightPreview != null)
            {
                flightPreview.SetVisible(true);
                flightPreview.UpdatePreview(
                    ThrowOriginWorld,
                    preset.Properties,
                    _baseLieYawDeg + intendedAimYawDeg,
                    intendedLaunchAngleDeg,
                    intendedHyzerAngleDeg,
                    intendedPowerPercent,
                    isPutt: putting);
            }
        }

        private void ApplySelectedDiscVisuals()
        {
            if (discVisual == null)
            {
                return;
            }

            if (_discRenderer == null)
            {
                _discRenderer = discVisual.GetComponent<Renderer>() ?? discVisual.GetComponentInChildren<Renderer>();
            }

            if (_discRenderer == null)
            {
                return;
            }

            if (_discPropBlock == null)
            {
                _discPropBlock = new MaterialPropertyBlock();
            }

            Color discColor = SelectedDisc.DiscColor;
            _discRenderer.GetPropertyBlock(_discPropBlock);
            _discPropBlock.SetColor("_BaseColor", discColor);
            _discPropBlock.SetColor("_Color", discColor);
            _discRenderer.SetPropertyBlock(_discPropBlock);
        }

        private void ComputeFlightSummary()
        {
            if (_flightLine == null || _flightLine.Count == 0)
            {
                return;
            }

            Vector3 endPos = ToUnity(_flightLine[_flightLine.Count - 1].State.Position);
            Vector2 startXZ = new Vector2(_shotStartLieWorld.x, _shotStartLieWorld.z);
            Vector2 endXZ = new Vector2(endPos.x, endPos.z);
            Vector2 deltaXZ = endXZ - startXZ;

            _lastDistanceM = deltaXZ.magnitude;

            float baseRad = _baseLieYawDeg * Mathf.Deg2Rad;
            Vector2 rightXZ = new Vector2(Mathf.Cos(baseRad), -Mathf.Sin(baseRad));
            _lastLateralM = Vector2.Dot(deltaXZ, rightXZ);

            Vector3 target = TargetWorld;
            Vector2 targetXZ = new Vector2(target.x, target.z);
            _lastToPinM = _flightHitsTarget ? 0f : Vector2.Distance(endXZ, targetXZ);

            float apex = float.MinValue;
            for (int i = 0; i < _flightLine.Count; i++)
            {
                if (_flightLine[i].State.Position.Y > apex)
                {
                    apex = _flightLine[i].State.Position.Y;
                }
            }

            _lastApexM = apex;
        }

        private void EnterLandedPhase()
        {
            if (_flightLine != null && _flightLine.Count > 0)
            {
                ApplyState(_flightLine[_flightLine.Count - 1].State);
            }

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
            }

            _phase = GameplayPhase.Landed;
            _shotsTakenThisHole++;
            _postLandTimerSec = 0f;
            _lieAdvancePending = !_flightHitsTarget;

            ComputeFlightSummary();

            if (afterShotSummary != null)
            {
                string hitTitle = null;
                if (_flightHitsTarget && CourseHoleCatalog.HoleCount > 1)
                {
                    CourseHoleDefinition nextHole = CourseHoleCatalog.GetHole(activeHoleIndex + 1);
                    hitTitle = $"HOLE {FairwayContour.HoleNumber} COMPLETE!  \u2022  NEXT: HOLE {nextHole.HoleNumber}";
                }

                afterShotSummary.ShowSummary(_shotsTakenThisHole, _lastDistanceM, _lastToPinM, _flightHitsTarget, _flightHitTree, hitTitle);
            }
        }

        private void AdvanceLieToLandedDisc()
        {
            Vector3 landedPos = _currentLieWorld;
            if (_flightLine != null && _flightLine.Count > 0)
            {
                landedPos = ToUnity(_flightLine[_flightLine.Count - 1].State.Position);
            }

            float clampedX = Mathf.Clamp(landedPos.x, FairwayContour.PlayableMinX, FairwayContour.PlayableMaxX);
            float clampedZ = Mathf.Clamp(landedPos.z, FairwayContour.PlayableMinZ, FairwayContour.PlayableMaxZ);
            float groundY = SampleGroundHeight(clampedX, clampedZ);

            _currentLieWorld = new Vector3(clampedX, groundY, clampedZ);
            _baseLieYawDeg = ComputeYawTowardTargetDeg(_currentLieWorld, isTeeShot: false);
            intendedAimYawDeg = 0f;
            _queuedAimYawDeg = _baseLieYawDeg;

            _flightLine = null;
            _currentIndex = 0;
            _flightElapsedSec = 0f;
            _windupElapsedSec = 0f;
            _phase = GameplayPhase.PreThrow;

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
                trailRenderer.Clear();
            }

            if (followCam != null)
            {
                followCam.Hide();
            }

            if (playerTransform != null)
            {
                playerTransform.SetPositionAndRotation(
                    _currentLieWorld,
                    Quaternion.Euler(0f, _baseLieYawDeg, 0f));
            }

            SyncShotModeForCurrentLie(resetToTee: false);
            SetCameraPreset(_activeCameraPreset);

            PlayCurrentIdleAnimation();

            UpdateHeldDiscPosition();

            if (flightPreview != null)
            {
                flightPreview.SetVisible(true);
            }

            RefreshPreThrowVisuals();
        }

        private void ResolveFlightCollisions()
        {
            _flightHitsTarget = false;
            _flightHitTree = false;
            if (_flightLine == null || _flightLine.Count < 2)
            {
                return;
            }

            Physics.SyncTransforms();

            Vector3 targetCenter = TargetWorld;
            Vector2 centerXZ = new Vector2(targetCenter.x, targetCenter.z);

            float cylinderRadius = targetTransform != null
                ? Mathf.Max(targetTransform.lossyScale.x, targetTransform.lossyScale.z) * 0.5f
                : 0.40f;
            float discRadius = _queuedDisc.DiameterM > 0f ? Mathf.Max(0.105f, _queuedDisc.DiameterM * 0.5f) : 0.105f;
            float hitRadiusSq = (cylinderRadius + discRadius) * (cylinderRadius + discRadius);
            float treeCastRadius = discRadius + 0.03f;

            float halfHeight = targetTransform != null ? Mathf.Max(0.5f, targetTransform.lossyScale.y) : 1.0f;
            float yMin = targetCenter.y - halfHeight - 0.06f;
            float yMax = targetCenter.y + halfHeight + 0.06f;

            for (int i = 0; i < _flightLine.Count - 1; i++)
            {
                FlightPoint aPt = _flightLine[i];
                FlightPoint bPt = _flightLine[i + 1];
                Vector3 p0 = ToUnity(aPt.State.Position);
                Vector3 p1 = ToUnity(bPt.State.Position);

                float targetT = TryIntersectTargetSegment(p0, p1, centerXZ, hitRadiusSq, yMin, yMax);
                bool hasTreeHit = TryCastTreeSegment(p0, p1, treeCastRadius, i, out float treeT, out RaycastHit treeHit, out TreePartZone treeZone);

                if (targetT < 0f && !hasTreeHit)
                {
                    continue;
                }

                if (targetT >= 0f && (!hasTreeHit || targetT <= treeT))
                {
                    var trimmed = new List<FlightPoint>(i + 2);
                    for (int k = 0; k <= i; k++)
                    {
                        trimmed.Add(_flightLine[k]);
                    }

                    float hitTime = Mathf.Lerp(aPt.TimeSec, bPt.TimeSec, targetT);
                    Vector3 hitPosUnity = Vector3.Lerp(p0, p1, targetT);
                    Quaternion hitRotUnity = Quaternion.Slerp(ToUnity(aPt.State.Orientation), ToUnity(bPt.State.Orientation), targetT);
                    var hitState = new DiscState(
                        ToSystem(hitPosUnity),
                        SysVec3.Zero,
                        new SysQuat(hitRotUnity.x, hitRotUnity.y, hitRotUnity.z, hitRotUnity.w),
                        SysVec3.Zero,
                        0f);

                    trimmed.Add(new FlightPoint(hitTime, hitState));
                    _flightLine = trimmed;
                    _flightHitsTarget = true;
                    _flightHitTree = false;
                    return;
                }

                _flightHitTree = true;
                _flightHitsTarget = false;
                _lastTreeHitZone = treeZone.ZoneType;

                var tumbled = new List<FlightPoint>(i + 140);
                for (int k = 0; k <= i; k++)
                {
                    tumbled.Add(_flightLine[k]);
                }

                AppendTreeTumblePoints(tumbled, aPt, bPt, treeT, treeHit, treeZone, isGroundHit: aPt.Phase == FlightPhase.Rolling || aPt.Phase == FlightPhase.Sliding);
                _flightLine = tumbled;
                return;
            }
        }

        private static float TryIntersectTargetSegment(
            Vector3 p0,
            Vector3 p1,
            Vector2 centerXZ,
            float hitRadiusSq,
            float yMin,
            float yMax)
        {
            Vector2 p0XZ = new Vector2(p0.x, p0.z);
            Vector2 p1XZ = new Vector2(p1.x, p1.z);
            Vector2 d = p1XZ - p0XZ;
            Vector2 f = p0XZ - centerXZ;

            if (f.sqrMagnitude <= hitRadiusSq)
            {
                return p0.y >= yMin && p0.y <= yMax ? 0f : -1f;
            }

            float a = Vector2.Dot(d, d);
            if (a <= 1e-8f)
            {
                return -1f;
            }

            float b = 2f * Vector2.Dot(f, d);
            float c = f.sqrMagnitude - hitRadiusSq;
            float discriminant = b * b - 4f * a * c;
            if (discriminant < 0f)
            {
                return -1f;
            }

            float sqrtDisc = Mathf.Sqrt(discriminant);
            float t0 = (-b - sqrtDisc) / (2f * a);
            float t1 = (-b + sqrtDisc) / (2f * a);
            if (t0 > 1f || t1 < 0f)
            {
                return -1f;
            }

            float candidate = Mathf.Clamp01(t0);
            float yHit = Mathf.Lerp(p0.y, p1.y, candidate);
            return yHit >= yMin && yHit <= yMax ? candidate : -1f;
        }

        private bool TryCastTreeSegment(
            Vector3 p0,
            Vector3 p1,
            float castRadius,
            int segmentIndex,
            out float hitT,
            out RaycastHit bestHit,
            out TreePartZone bestZone)
        {
            hitT = 0f;
            bestHit = default;
            bestZone = null;

            Vector3 delta = p1 - p0;
            float segLen = delta.magnitude;
            if (segLen <= 1e-5f)
            {
                return false;
            }

            Vector3 segDir = delta / segLen;
            int hitCount = Physics.SphereCastNonAlloc(
                p0,
                castRadius,
                segDir,
                _sphereCastHits,
                segLen,
                ~0,
                QueryTriggerInteraction.Collide);

            if (hitCount <= 0)
            {
                return false;
            }

            float bestDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit candidate = _sphereCastHits[i];
                if (candidate.collider == null)
                {
                    continue;
                }

                TreePartZone zone = candidate.collider.GetComponent<TreePartZone>();
                if (zone == null)
                {
                    continue;
                }

                // Ignore overlapping canopy/branch colliders when throwing outward away from tree on release
                if (candidate.distance <= 1e-4f && segmentIndex <= 3)
                {
                    Vector3 toColliderCenter = candidate.collider.bounds.center - p0;
                    if (Vector3.Dot(segDir, toColliderCenter) <= 0f)
                    {
                        continue;
                    }
                }

                if (candidate.distance < bestDistance)
                {
                    bestDistance = candidate.distance;
                    bestHit = candidate;
                    bestZone = zone;
                }
            }

            if (bestZone == null)
            {
                return false;
            }

            hitT = Mathf.Clamp01(bestDistance / segLen);
            return true;
        }

        private void AppendTreeTumblePoints(
            List<FlightPoint> trimmed,
            FlightPoint aPt,
            FlightPoint bPt,
            float treeT,
            RaycastHit treeHit,
            TreePartZone treeZone,
            bool isGroundHit = false)
        {
            float curTime = Mathf.Lerp(aPt.TimeSec, bPt.TimeSec, treeT);
            Vector3 pos = Vector3.Lerp(ToUnity(aPt.State.Position), ToUnity(bPt.State.Position), treeT);
            Quaternion rot = Quaternion.Slerp(ToUnity(aPt.State.Orientation), ToUnity(bPt.State.Orientation), treeT);
            Vector3 incomingVel = Vector3.Lerp(ToUnity(aPt.State.Velocity), ToUnity(bPt.State.Velocity), treeT);
            float incomingSpeed = incomingVel.magnitude;

            if (treeT > 1e-4f)
            {
                trimmed.Add(new FlightPoint(
                    curTime,
                    new DiscState(
                        ToSystem(pos),
                        ToSystem(incomingVel),
                        new SysQuat(rot.x, rot.y, rot.z, rot.w),
                        SysVec3.Zero,
                        0f)));
            }

            Transform treeRoot = treeHit.collider.transform;
            while (treeRoot.parent != null &&
                   treeRoot.parent.name != "_GeneratedTreesRoot" &&
                   treeRoot.GetComponent<CourseTreeField>() == null)
            {
                treeRoot = treeRoot.parent;
            }

            Transform trunkChild = treeRoot.Find("TrunkZone");
            CapsuleCollider trunkCol = trunkChild != null ? trunkChild.GetComponent<CapsuleCollider>() : null;
            float trunkWorldRadius = (trunkCol != null ? trunkCol.radius : 0.30f) * Mathf.Abs(treeRoot.lossyScale.x);
            Vector2 treeXZ = new Vector2(treeRoot.position.x, treeRoot.position.z);

            Vector2 radialDelta = new Vector2(pos.x, pos.z) - treeXZ;
            Vector2 inHoriz = new Vector2(incomingVel.x, incomingVel.z);
            Vector2 outwardXZ = radialDelta.sqrMagnitude > 1e-4f
                ? radialDelta.normalized
                : (inHoriz.sqrMagnitude > 1e-4f ? -inHoriz.normalized : Vector2.down);

            Vector2 dropDirXZ = outwardXZ;
            if (treeHit.distance > 1e-4f)
            {
                Vector2 normalXZ = new Vector2(treeHit.normal.x, treeHit.normal.z);
                if (normalXZ.sqrMagnitude > 1e-4f)
                {
                    normalXZ.Normalize();
                    Vector2 blended = outwardXZ * 0.65f + normalXZ * 0.35f;
                    if (blended.sqrMagnitude > 1e-4f)
                    {
                        blended.Normalize();
                        if (Vector2.Dot(blended, outwardXZ) >= 0.25f)
                        {
                            dropDirXZ = blended;
                        }
                    }
                }
            }

            bool isFoliage = treeZone.ZoneType == TreeZoneType.Foliage;
            float horizSpeed = isFoliage
                ? Mathf.Clamp(incomingSpeed * 0.055f, 0.50f, 1.25f)
                : Mathf.Clamp(incomingSpeed * 0.08f, 0.75f, 1.75f);
            float horizDrag = isFoliage ? 4.2f : 3.6f;

            Vector2 velXZ = dropDirXZ * horizSpeed;
            float velY = isGroundHit
                ? Mathf.Min(0f, incomingVel.y * 0.12f)
                : Mathf.Clamp(incomingVel.y * 0.12f, -1.5f, 0.30f) - 0.35f;

            Vector3 inDir = incomingSpeed > 0.05f ? incomingVel / incomingSpeed : Vector3.forward;
            Vector3 tumbleAxis = Vector3.Cross(Vector3.up, inDir);
            if (tumbleAxis.sqrMagnitude < 1e-4f)
            {
                tumbleAxis = Vector3.right;
            }
            else
            {
                tumbleAxis.Normalize();
            }

            float pitchTumbleDegPerSec = Mathf.Lerp(390f, 620f, Mathf.Clamp01(incomingSpeed / 24f));
            const float rollWobbleDegPerSec = 195f;
            float minFallRadius = trunkWorldRadius + 0.24f;
            float minLieRadius = trunkWorldRadius + 0.92f;
            const float dt = 1f / 75f;

            Vector2 lastRDir = outwardXZ;

            for (int step = 0; step < 300; step++)
            {
                curTime += dt;
                float groundY = SampleGroundHeight(pos.x, pos.z);
                float vertDrag = (isFoliage && pos.y > groundY + 2.2f) ? 1.15f : 0.35f;

                velY -= 9.81f * dt;
                velY *= Mathf.Exp(-vertDrag * dt);
                velXZ *= Mathf.Exp(-horizDrag * dt);
                pos += new Vector3(velXZ.x, velY, velXZ.y) * dt;

                Vector2 curRadial = new Vector2(pos.x, pos.z) - treeXZ;
                float rDist = curRadial.magnitude;
                Vector2 rDir = rDist > 1e-4f ? curRadial / rDist : outwardXZ;
                lastRDir = rDir;

                if (rDist < minFallRadius)
                {
                    rDist = minFallRadius;
                }

                if (rDist < minLieRadius)
                {
                    rDist = Mathf.MoveTowards(rDist, minLieRadius, 2.6f * dt);
                }

                pos.x = treeXZ.x + rDir.x * rDist;
                pos.z = treeXZ.y + rDir.y * rDist;

                rot = Quaternion.AngleAxis(pitchTumbleDegPerSec * dt, tumbleAxis) * rot;
                rot = rot * Quaternion.AngleAxis(rollWobbleDegPerSec * dt, Vector3.right);

                groundY = SampleGroundHeight(pos.x, pos.z);
                float restY = groundY + 0.025f;

                if (pos.y <= restY)
                {
                    pos.y = restY;
                    Vector2 landRadial = new Vector2(pos.x, pos.z) - treeXZ;
                    float landDist = landRadial.magnitude;
                    Vector2 landDir = landDist > 1e-4f ? landRadial / landDist : lastRDir;
                    if (landDist < minLieRadius)
                    {
                        pos.x = treeXZ.x + landDir.x * minLieRadius;
                        pos.z = treeXZ.y + landDir.y * minLieRadius;
                    }

                    trimmed.Add(new FlightPoint(
                        curTime,
                        new DiscState(
                            ToSystem(pos),
                            new SysVec3(velXZ.x * 0.25f, 0f, velXZ.y * 0.25f),
                            new SysQuat(rot.x, rot.y, rot.z, rot.w),
                            SysVec3.Zero,
                            0f)));

                    Quaternion startRot = rot;
                    float flatYaw = startRot.eulerAngles.y;
                    bool faceUp = (startRot * Vector3.up).y >= 0f;
                    Quaternion targetFlatRot = faceUp
                        ? Quaternion.Euler(0f, flatYaw, 0f)
                        : Quaternion.Euler(180f, flatYaw, 0f);
                    Vector3 landPos = pos;

                    const int flopSteps = 8;
                    for (int f = 1; f <= flopSteps; f++)
                    {
                        float u = f / (float)flopSteps;
                        curTime += dt;
                        float flopX = landPos.x + landDir.x * (0.06f * u);
                        float flopZ = landPos.z + landDir.y * (0.06f * u);
                        float flopY = SampleGroundHeight(flopX, flopZ) + 0.025f + Mathf.Sin(u * Mathf.PI) * 0.04f;
                        Quaternion flopRot = Quaternion.Slerp(startRot, targetFlatRot, u);
                        SysVec3 flopVel = f == flopSteps
                            ? SysVec3.Zero
                            : new SysVec3(landDir.x * 0.4f * (1f - u), 0f, landDir.y * 0.4f * (1f - u));

                        trimmed.Add(new FlightPoint(
                            curTime,
                            new DiscState(
                                new SysVec3(flopX, flopY, flopZ),
                                flopVel,
                                new SysQuat(flopRot.x, flopRot.y, flopRot.z, flopRot.w),
                                SysVec3.Zero,
                                0f)));
                    }

                    return;
                }

                trimmed.Add(new FlightPoint(
                    curTime,
                    new DiscState(
                        ToSystem(pos),
                        new SysVec3(velXZ.x, velY, velXZ.y),
                        new SysQuat(rot.x, rot.y, rot.z, rot.w),
                        SysVec3.Zero,
                        0f)));
            }

            // Fallback safeguard if fall exceeded max steps
            float fallbackY = SampleGroundHeight(pos.x, pos.z) + 0.025f;
            pos.y = fallbackY;
            trimmed.Add(new FlightPoint(
                curTime,
                new DiscState(
                    ToSystem(pos),
                    SysVec3.Zero,
                    new SysQuat(rot.x, rot.y, rot.z, rot.w),
                    SysVec3.Zero,
                    0f)));
        }

        private float ComputeYawTowardTargetDeg(Vector3 originWorld, bool isTeeShot)
        {
            Vector3 target = TargetWorld;
            return FairwayContour.ComputeRecommendedAimYawDeg(
                new Vector2(originWorld.x, originWorld.z),
                new Vector2(target.x, target.z),
                isTeeShot);
        }

        private static float SampleGroundHeight(float x, float z)
        {
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null)
            {
                return activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + activeTerrain.GetPosition().y;
            }

            return 0f;
        }

        private void ApplyState(DiscState state)
        {
            Vector3 pos = ToUnity(state.Position);
            if (discVisual != null)
            {
                discVisual.SetPositionAndRotation(pos, ToUnity(state.Orientation));
            }

            if (followCam != null)
            {
                followCam.UpdateFollow(pos);
            }
        }

        private bool TryGetHeldDiscPose(out Vector3 worldPos, out Quaternion worldRot)
        {
            if (playerAnimator != null && playerAnimator.isHuman)
            {
                Transform rightHand = playerAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                if (rightHand != null)
                {
                    worldPos = rightHand.TransformPoint(handGripLocalPosition);
                    worldRot = rightHand.rotation * Quaternion.Euler(handGripLocalEuler);
                    return true;
                }
            }

            worldPos = transform.position + new Vector3(0f, 1.5f, 0f);
            worldRot = Quaternion.identity;
            return false;
        }

        private Vector3 GetReleaseWorldPosition()
        {
            TryGetHeldDiscPose(out Vector3 releasePos, out _);
            return releasePos;
        }

        private void UpdateHeldDiscPosition()
        {
            if (discVisual == null)
            {
                return;
            }

            TryGetHeldDiscPose(out Vector3 holdPos, out Quaternion holdRot);
            discVisual.SetPositionAndRotation(holdPos, holdRot);
        }

        private void EnsureSceneReferences()
        {
            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.Find("Player");
                if (playerObj != null)
                {
                    playerTransform = playerObj.transform;
                }
            }

            if (playerAnimator == null && playerTransform != null)
            {
                playerAnimator = playerTransform.GetComponentInChildren<Animator>();
            }

            if (playerAnimator != null)
            {
                playerAnimator.enabled = true;
                _hasIsPuttingAnimParam = false;
                _hasHyzerBlendAnimParam = false;
                AnimatorControllerParameter[] animParams = playerAnimator.parameters;
                for (int i = 0; i < animParams.Length; i++)
                {
                    if (animParams[i].name == IsPuttingAnimParam &&
                        animParams[i].type == AnimatorControllerParameterType.Bool)
                    {
                        _hasIsPuttingAnimParam = true;
                    }
                    else if (animParams[i].name == HyzerBlendAnimParam &&
                             animParams[i].type == AnimatorControllerParameterType.Float)
                    {
                        _hasHyzerBlendAnimParam = true;
                    }
                }

                _animEvents = playerAnimator.GetComponent<GolferAnimationEvents>();
                if (_animEvents == null)
                {
                    _animEvents = playerAnimator.gameObject.AddComponent<GolferAnimationEvents>();
                }

                _animEvents.ThrowReleaseReached -= HandleThrowReleaseKeyframe;
                _animEvents.ThrowReleaseReached += HandleThrowReleaseKeyframe;
            }

            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("Target");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                }
            }

            if (flightPreview == null)
            {
                flightPreview = FindAnyObjectByType<FlightPreviewRenderer>();
            }

            if (throwMeter == null)
            {
                throwMeter = FindAnyObjectByType<ThrowMeterUI>();
            }

            if (afterShotSummary == null)
            {
                afterShotSummary = FindAnyObjectByType<AfterShotSummaryUI>();
            }

            if (courseAudio == null)
            {
                courseAudio = FindAnyObjectByType<CourseAudioController>();
            }

            if (groundTransform == null)
            {
                GameObject groundObj = GameObject.Find("Ground");
                if (groundObj != null)
                {
                    groundTransform = groundObj.transform;
                }
            }

            if (grassField == null)
            {
                grassField = FindAnyObjectByType<GrassFieldRenderer>();
            }

            if (treeField == null)
            {
                treeField = FindAnyObjectByType<CourseTreeField>();
            }

            if (waterFeature == null)
            {
                waterFeature = FindAnyObjectByType<CourseWaterFeature>();
            }

            if (terrainController == null)
            {
                terrainController = FindAnyObjectByType<CourseTerrainController>();
            }

            if (holeMinimap == null)
            {
                holeMinimap = FindAnyObjectByType<HoleMinimapUI>();
            }

            if (teePadTransform == null)
            {
                ConcreteTeePad concretePad = FindAnyObjectByType<ConcreteTeePad>();
                if (concretePad != null)
                {
                    teePadTransform = concretePad.transform;
                }
            }
        }

        private void EnsureFollowCam()
        {
            if (followCam != null)
            {
                return;
            }

            followCam = FindAnyObjectByType<FollowCamController>();
            if (followCam != null)
            {
                return;
            }

            GameObject followCamObj = new GameObject("FollowCam");
            followCamObj.AddComponent<Camera>();
            followCam = followCamObj.AddComponent<FollowCamController>();
        }

        private void EnsureTrailOnHiddenLayer()
        {
            if (trailRenderer == null)
            {
                return;
            }

            if (discVisual != null && trailRenderer.gameObject == discVisual.gameObject)
            {
                GameObject trailObj = new GameObject("DiscTrail");
                trailObj.transform.SetParent(discVisual, false);
                trailObj.layer = FollowCamController.HiddenTrailLayer;

                TrailRenderer childTrail = trailObj.AddComponent<TrailRenderer>();
                childTrail.time = trailRenderer.time;
                childTrail.startWidth = trailRenderer.startWidth;
                childTrail.endWidth = trailRenderer.endWidth;
                childTrail.sharedMaterial = trailRenderer.sharedMaterial;
                childTrail.emitting = false;

                Destroy(trailRenderer);
                trailRenderer = childTrail;
            }
            else
            {
                trailRenderer.gameObject.layer = FollowCamController.HiddenTrailLayer;
            }
        }

        private static SysVec3 ToSystem(Vector3 v) => new SysVec3(v.x, v.y, v.z);
        private static Vector3 ToUnity(SysVec3 v) => new Vector3(v.X, v.Y, v.Z);
        private static Quaternion ToUnity(SysQuat q) => new Quaternion(q.X, q.Y, q.Z, q.W);
    }
}
