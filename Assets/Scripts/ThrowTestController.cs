using System;
using System.Collections.Generic;
using DiscFlightEngine;
using UnityEngine;
using UnityEngine.InputSystem;
using SysVec3 = System.Numerics.Vector3;
using SysQuat = System.Numerics.Quaternion;

namespace DiscGolfTour
{
    /// <summary>
    /// Greybox test controller featuring a 2-tab switchboard:
    ///   1) Live Pose Tuner (adjust RHBH keyframes with sliders at 60 FPS and save to JSON)
    ///   2) Disc &amp; Throw Parameters (<see cref="FlightSimulator.CalculateLaunch"/>)
    /// </summary>
    public class ThrowTestController : MonoBehaviour
    {
        private enum ActiveTab
        {
            PoseTuner,
            DiscAndThrow
        }

        private enum FlightPhase
        {
            HeldInHand,
            Flying,
            Landed
        }

        private const float HandGripOffsetMeters = 0.14f;

        [Header("Scene References")]
        [SerializeField] private Transform discVisual;
        [SerializeField] private TrailRenderer trailRenderer;
        [SerializeField] private FollowCamController followCam;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Animator playerAnimator;
        [SerializeField] private float visualScaleMultiplier = 2.6f;

        [Header("Disc Properties")]
        [SerializeField] private float speed = 9f;
        [SerializeField] private float glide = 5f;
        [SerializeField] private float turn = -1f;
        [SerializeField] private float fade = 3f;
        [SerializeField] private float massKg = 0.175f;
        [SerializeField] private float diameterM = 0.212f;

        [Header("Throw Parameters")]
        [SerializeField] private Vector3 releaseOffset = new Vector3(0f, 1.5f, 0f);
        [SerializeField] private float aimYawDeg = 0f;
        [SerializeField] private float launchAngleDeg = 10f;
        [SerializeField] private float hyzerAngleDeg = 0f;
        [SerializeField] private float noseAngleDeg = 0f;
        [SerializeField] private float throwSpeedMps = 25f;
        [SerializeField] private float spinRateRadPerSec = -90f;

        private GolferPoseController _poseController;
        private ActiveTab _activeTab = ActiveTab.PoseTuner;
        private FlightPhase _flightPhase = FlightPhase.HeldInHand;
        private bool _showDisc = false;
        private Vector2 _scrollPos;
        private float _savedBannerTimerSec = 0f;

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
        private float _lastFlightTimeSec;

        private void Start()
        {
            if (discVisual != null)
            {
                discVisual.localScale = new Vector3(
                    diameterM * visualScaleMultiplier,
                    0.015f * visualScaleMultiplier,
                    diameterM * visualScaleMultiplier);
            }

            EnsurePlayerReferences();
            EnsureFollowCam();
            EnsureTrailOnHiddenLayer();
            SetMainCameraView(new Vector3(0f, 2.15f, -3.1f), new Vector3(9f, 0f, 0f));
            ResetDisc();
        }

        private void OnDestroy()
        {
            if (_poseController != null)
            {
                _poseController.ReleaseFrameReached -= ExecuteRelease;
            }
        }

        private void Update()
        {
            if (_savedBannerTimerSec > 0f)
            {
                _savedBannerTimerSec -= Time.deltaTime;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame)
                {
                    StartFullAnimatedThrow();
                }
                else if (keyboard.rKey.wasPressedThisFrame)
                {
                    ResetDisc();
                }
            }

            if (playerTransform != null)
            {
                float activeYaw = _flightPhase == FlightPhase.Flying ? _queuedAimYawDeg : aimYawDeg;
                playerTransform.rotation = Quaternion.Euler(0f, activeYaw, 0f);
            }

            if (_flightPhase != FlightPhase.Flying || _flightLine == null || _flightLine.Count == 0)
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
                ApplyState(_flightLine[_flightLine.Count - 1].State);
                _flightPhase = FlightPhase.Landed;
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
            // Evaluate golfer skeleton first, then attach held disc to RightHand so there is zero 1-frame lag.
            if (_poseController != null)
            {
                _poseController.EvaluatePoseNow();
            }

            if (discVisual != null)
            {
                if (discVisual.gameObject.activeSelf != _showDisc)
                {
                    discVisual.gameObject.SetActive(_showDisc);
                }

                float scaleMult = _flightPhase == FlightPhase.HeldInHand ? 1.0f : visualScaleMultiplier;
                discVisual.localScale = new Vector3(
                    diameterM * scaleMult,
                    0.015f * scaleMult,
                    diameterM * scaleMult);
            }

            if (_showDisc && _flightPhase == FlightPhase.HeldInHand)
            {
                UpdateHeldDiscPosition();
            }
        }

        private void OnGUI()
        {
            const float panelWidth = 365f;
            GUILayout.BeginArea(new Rect(10f, 10f, panelWidth, Screen.height - 20f), GUI.skin.box);

            // Top Tab Switcher
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(_activeTab == ActiveTab.PoseTuner, "Pose Tuner", GUI.skin.button, GUILayout.Height(26f)))
            {
                _activeTab = ActiveTab.PoseTuner;
            }
            if (GUILayout.Toggle(_activeTab == ActiveTab.DiscAndThrow, "Disc & Throw", GUI.skin.button, GUILayout.Height(26f)))
            {
                _activeTab = ActiveTab.DiscAndThrow;
            }
            GUILayout.EndHorizontal();

            // Quick Camera Views + Disc visibility toggle
            GUILayout.BeginHorizontal();
            GUILayout.Label("Cam:", GUILayout.Width(34f));
            if (GUILayout.Button("Behind")) SetMainCameraView(new Vector3(0f, 2.15f, -3.1f), new Vector3(9f, 0f, 0f));
            if (GUILayout.Button("West")) SetMainCameraView(new Vector3(-2.6f, 1.35f, 0f), new Vector3(6f, 90f, 0f));
            if (GUILayout.Button("East")) SetMainCameraView(new Vector3(2.6f, 1.35f, 0f), new Vector3(6f, -90f, 0f));
            if (GUILayout.Button("Top")) SetMainCameraView(new Vector3(0f, 3.6f, 0f), new Vector3(90f, 0f, 0f));
            _showDisc = GUILayout.Toggle(_showDisc, "Disc", GUILayout.Width(48f));
            GUILayout.EndHorizontal();

            _scrollPos = GUILayout.BeginScrollView(_scrollPos);

            if (_activeTab == ActiveTab.PoseTuner)
            {
                DrawPoseTunerTab();
            }
            else
            {
                DrawDiscAndThrowTab();
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawPoseTunerTab()
        {
            if (_poseController == null || _poseController.Sequence == null)
            {
                GUILayout.Label("No Humanoid Golfer found in scene.");
                return;
            }

            List<ThrowKeyframePose> poses = _poseController.Sequence.poses;

            // Playback controls
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Play 1->2", GUILayout.Height(24f)))
            {
                ClearFlightVisuals();
                _flightPhase = FlightPhase.HeldInHand;
                _poseController.PlayRestToReachBack();
            }
            if (GUILayout.Button("Full Throw (Space)", GUILayout.Height(24f)))
            {
                StartFullAnimatedThrow();
            }
            if (GUILayout.Button("Reset (R)", GUILayout.Height(24f)))
            {
                ResetDisc();
            }
            GUILayout.EndHorizontal();

            float newScrub = DrawSlider("Scrub All", _poseController.ScrubNormalized, 0f, 1f, "0.00");
            if (!Mathf.Approximately(newScrub, _poseController.ScrubNormalized))
            {
                ClearFlightVisuals();
                _flightPhase = FlightPhase.HeldInHand;
                _poseController.ScrubTimeline(newScrub);
            }

            _poseController.PlaybackSpeed = DrawSlider("Anim Speed", _poseController.PlaybackSpeed, 0.15f, 1.5f, "0.00");

            // Live compass & foot stagger telemetry
            float closedOffset = _poseController.LiveLeftFootX - _poseController.LiveRightFootX;
            GUILayout.Label($"Compass (0=N,-90=W,180=S): Hips {_poseController.LiveHipsCompassDeg:0}° | Chest {_poseController.LiveChestCompassDeg:0}° | Arm {_poseController.LiveArmCompassDeg:0}°");
            GUILayout.Label($"Feet X (-Left/+Right): Front(R) {_poseController.LiveRightFootX:+0.00;-0.00}m | Back(L) {_poseController.LiveLeftFootX:+0.00;-0.00}m [Closed {closedOffset:+0.00;-0.00}m]");

            // Pose selector tabs
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < poses.Count; i++)
            {
                bool isSel = _poseController.SelectedPoseIndex == i;
                if (GUILayout.Toggle(isSel, poses[i].poseName, GUI.skin.button, GUILayout.Height(24f)) && !isSel)
                {
                    ClearFlightVisuals();
                    _flightPhase = FlightPhase.HeldInHand;
                    _poseController.SelectPose(i);
                }
            }
            GUILayout.EndHorizontal();

            // Save / Copy / Defaults row
            GUILayout.BeginHorizontal();
            string saveLabel = _savedBannerTimerSec > 0f ? "Saved to JSON!" : "Save Poses";
            if (GUILayout.Button(saveLabel, GUILayout.Height(24f)))
            {
                _poseController.Sequence.SaveToJson();
                _savedBannerTimerSec = 2.0f;
            }
            if (_poseController.SelectedPoseIndex > 0 && GUILayout.Button("Copy Prev", GUILayout.Height(24f)))
            {
                int idx = _poseController.SelectedPoseIndex;
                ThrowKeyframePose cur = poses[idx];
                ThrowKeyframePose copy = poses[idx - 1].Clone();
                copy.poseName = cur.poseName;
                copy.timeSec = cur.timeSec;
                copy.isReleaseFrame = cur.isReleaseFrame;
                poses[idx] = copy;
                _poseController.SelectPose(idx);
            }
            if (GUILayout.Button("Defaults", GUILayout.Height(24f)))
            {
                _poseController.ResetToDefaultPoses();
            }
            GUILayout.EndHorizontal();

            // Active pose sliders — dragging any slider snaps immediately into static live preview for that pose!
            int sel = _poseController.SelectedPoseIndex;
            ThrowKeyframePose p = poses[sel];

            EditorSliderChangedCheckBegin();

            if (sel > 0)
            {
                p.timeSec = DrawSlider("Key Time (s)", p.timeSec, 0.05f, 1.50f, "0.00");
            }

            GUILayout.Space(4f);
            GUILayout.Label("<b>Pelvis & Torso</b>");
            p.hipsYawDeg = DrawSlider("Hips Yaw (deg)", p.hipsYawDeg, -180f, 110f, "0");
            p.hipsShiftX = DrawSlider("Hips L/R (m)", p.hipsShiftX, -0.25f, 0.25f, "+0.00;-0.00;0.00");
            p.hipsShiftZ = DrawSlider("Hips Back/Fwd", p.hipsShiftZ, -0.25f, 0.25f, "+0.00;-0.00;0.00");
            p.spineTwist = DrawSlider("Spine Twist L/R", p.spineTwist, -1f, 1f, "+0.00;-0.00;0.00");
            p.spineLean = DrawSlider("Waist Bend F/B", p.spineLean, -1f, 1f, "+0.00;-0.00;0.00");
            p.waistTiltLR = DrawSlider("Waist Tilt L/R", p.waistTiltLR, -1f, 1f, "+0.00;-0.00;0.00");
            p.headTurn = DrawSlider("Head Turn L/R", p.headTurn, -1f, 1f, "+0.00;-0.00;0.00");

            GUILayout.Space(4f);
            GUILayout.Label("<b>Right Throwing Arm</b>");
            p.rightShoulderFB = DrawSlider("R Shoulder F/B", p.rightShoulderFB, -1f, 1f, "+0.00;-0.00;0.00");
            p.rightArmUpDown = DrawSlider("R Arm Down/Up", p.rightArmUpDown, -1f, 1f, "+0.00;-0.00;0.00");
            p.rightArmAcrossOpen = DrawSlider("R Arm Across/Open", p.rightArmAcrossOpen, -1f, 1f, "+0.00;-0.00;0.00");
            p.rightArmTwist = DrawSlider("R Arm Twist", p.rightArmTwist, -1f, 1f, "+0.00;-0.00;0.00");
            p.rightElbowStraight = DrawSlider("R Elbow Bent/Str", p.rightElbowStraight, -1f, 1f, "+0.00;-0.00;0.00");
            p.rightWristSnap = DrawSlider("R Wrist Snap", p.rightWristSnap, -1f, 1f, "+0.00;-0.00;0.00");

            GUILayout.Space(4f);
            GUILayout.Label("<b>Stance & Legs</b>");
            p.rightLegFB = DrawSlider("R Leg Fwd/Back", p.rightLegFB, -0.8f, 0.9f, "+0.00;-0.00;0.00");
            p.rightLegSpread = DrawSlider("R Leg Spread", p.rightLegSpread, -0.6f, 0.9f, "+0.00;-0.00;0.00");
            p.rightLegTwist = DrawSlider("R Foot Pivot", p.rightLegTwist, -1f, 1f, "+0.00;-0.00;0.00");
            p.rightKneeStraight = DrawSlider("R Knee Bent/Str", p.rightKneeStraight, 0f, 1f, "0.00");

            p.leftLegFB = DrawSlider("L Leg Fwd/Back", p.leftLegFB, -0.8f, 0.9f, "+0.00;-0.00;0.00");
            p.leftLegSpread = DrawSlider("L Leg Spread", p.leftLegSpread, -0.6f, 0.9f, "+0.00;-0.00;0.00");
            p.leftLegTwist = DrawSlider("L Foot Pivot", p.leftLegTwist, -1f, 1f, "+0.00;-0.00;0.00");
            p.leftKneeStraight = DrawSlider("L Knee Bent/Str", p.leftKneeStraight, 0f, 1f, "0.00");

            GUILayout.Space(4f);
            GUILayout.Label("<b>Left Off-Arm</b>");
            p.leftArmUpDown = DrawSlider("L Arm Down/Up", p.leftArmUpDown, -1f, 1f, "+0.00;-0.00;0.00");
            p.leftArmAcrossOpen = DrawSlider("L Arm Across/Open", p.leftArmAcrossOpen, -1f, 1f, "+0.00;-0.00;0.00");
            p.leftElbowStraight = DrawSlider("L Elbow Bent/Str", p.leftElbowStraight, -1f, 1f, "+0.00;-0.00;0.00");

            if (GUI.changed)
            {
                ClearFlightVisuals();
                _flightPhase = FlightPhase.HeldInHand;
                _poseController.SelectPose(sel);
            }
        }

        private static void EditorSliderChangedCheckBegin()
        {
            GUI.changed = false;
        }

        private void DrawDiscAndThrowTab()
        {
            GUILayout.Space(4f);
            GUILayout.Label("<b>Disc Numbers</b>");
            speed = DrawSlider("Speed", speed, 1f, 14f, "0.0");
            glide = DrawSlider("Glide", glide, 1f, 7f, "0.0");
            turn = DrawSlider("Turn", turn, -5f, 1f, "0.0");
            fade = DrawSlider("Fade", fade, 0f, 5f, "0.0");

            GUILayout.Space(6f);
            GUILayout.Label("<b>Throw Intent</b>");
            aimYawDeg = DrawSlider("Aim Yaw (deg)", aimYawDeg, -45f, 45f, "0.0");
            launchAngleDeg = DrawSlider("Launch (deg)", launchAngleDeg, -10f, 45f, "0.0");
            hyzerAngleDeg = DrawSlider("Hyzer (deg)", hyzerAngleDeg, -45f, 45f, "0.0");
            noseAngleDeg = DrawSlider("Nose (deg)", noseAngleDeg, -20f, 20f, "0.0");
            throwSpeedMps = DrawSlider("Power (m/s)", throwSpeedMps, 5f, 40f, "0.0");
            spinRateRadPerSec = DrawSlider("Spin (rad/s)", spinRateRadPerSec, -150f, 150f, "0");

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Throw (Space)", GUILayout.Height(28f)))
            {
                StartFullAnimatedThrow();
            }
            if (GUILayout.Button("Reset (R)", GUILayout.Height(28f)))
            {
                ResetDisc();
            }
            GUILayout.EndHorizontal();

            if (_flightLine != null && _flightLine.Count > 0)
            {
                GUILayout.Space(6f);
                GUILayout.Label($"Distance: {_lastDistanceM:0.0} m | Lateral: {_lastLateralM:+0.0;-0.0;0.0} m");
                GUILayout.Label($"Apex: {_lastApexM:0.0} m | Time: {_lastFlightTimeSec:0.00} s");
            }
        }

        private static void SetMainCameraView(Vector3 pos, Vector3 eulerDeg)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(eulerDeg));
            }
        }

        private static float DrawSlider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {value.ToString(format)}", GUILayout.Width(145f));
            float next = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return next;
        }

        public void StartFullAnimatedThrow()
        {
            SnapshotQueuedThrow();
            ClearFlightVisuals();
            _flightPhase = FlightPhase.HeldInHand;

            if (playerTransform != null)
            {
                playerTransform.rotation = Quaternion.Euler(0f, _queuedAimYawDeg, 0f);
            }

            if (_poseController != null)
            {
                _poseController.PlayFullThrow();
            }
            else
            {
                ExecuteRelease();
            }
        }

        public void Launch()
        {
            StartFullAnimatedThrow();
        }

        private void SnapshotQueuedThrow()
        {
            _queuedDisc = new DiscProperties(speed, glide, turn, fade, massKg, diameterM);
            _queuedAimYawDeg = aimYawDeg;
            _queuedLaunchAngleDeg = launchAngleDeg;
            _queuedHyzerAngleDeg = hyzerAngleDeg;
            _queuedNoseAngleDeg = noseAngleDeg;
            _queuedThrowSpeedMps = throwSpeedMps;
            _queuedSpinRateRadPerSec = spinRateRadPerSec;
        }

        private void ClearFlightVisuals()
        {
            _flightLine = null;
            _currentIndex = 0;
            _flightElapsedSec = 0f;

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
                trailRenderer.Clear();
            }

            if (followCam != null)
            {
                followCam.Hide();
            }
        }

        private void ExecuteRelease()
        {
            Vector3 worldRelease = GetReleaseWorldPosition();

            var throwParams = new ThrowParameters(
                releasePosition: ToSystem(worldRelease),
                aimYawRad: _queuedAimYawDeg * Mathf.Deg2Rad,
                launchAngleRad: _queuedLaunchAngleDeg * Mathf.Deg2Rad,
                hyzerAngleRad: _queuedHyzerAngleDeg * Mathf.Deg2Rad,
                noseAngleRad: _queuedNoseAngleDeg * Mathf.Deg2Rad,
                speedMps: _queuedThrowSpeedMps,
                spinRateRadPerSec: _queuedSpinRateRadPerSec);

            _flightLine = FlightSimulator.CalculateLaunch(throwParams, _queuedDisc);
            _currentIndex = 0;
            _flightElapsedSec = 0f;
            _flightPhase = _flightLine.Count > 1 ? FlightPhase.Flying : FlightPhase.Landed;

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

            if (_flightLine.Count > 0)
            {
                ApplyState(_flightLine[0].State);
            }
        }

        public void ResetDisc()
        {
            ClearFlightVisuals();
            _flightPhase = FlightPhase.HeldInHand;

            if (_poseController != null)
            {
                _poseController.SelectPose(0);
            }

            UpdateHeldDiscPosition();
        }

        private void ComputeFlightSummary()
        {
            if (_flightLine == null || _flightLine.Count == 0)
            {
                return;
            }

            FlightPoint last = _flightLine[_flightLine.Count - 1];
            _lastDistanceM = last.State.Position.Z;
            _lastLateralM = last.State.Position.X;
            _lastFlightTimeSec = last.TimeSec;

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

        private Vector3 GetReleaseWorldPosition()
        {
            if (playerAnimator != null && playerAnimator.isHuman)
            {
                Transform rightHand = playerAnimator.GetBoneTransform(HumanBodyBones.RightHand);
                if (rightHand != null)
                {
                    Transform rightLowerArm = playerAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    if (rightLowerArm != null)
                    {
                        Vector3 forearmDir = rightHand.position - rightLowerArm.position;
                        if (forearmDir.sqrMagnitude > 1e-6f)
                        {
                            return rightHand.position + forearmDir.normalized * HandGripOffsetMeters;
                        }
                    }

                    return rightHand.position;
                }
            }

            return transform.position + releaseOffset;
        }

        private void UpdateHeldDiscPosition()
        {
            if (discVisual == null)
            {
                return;
            }

            Vector3 holdPos = GetReleaseWorldPosition();
            Quaternion aimRot = Quaternion.Euler(0f, aimYawDeg, 0f);
            Quaternion holdRot = aimRot * Quaternion.Euler(-(launchAngleDeg + noseAngleDeg), 0f, hyzerAngleDeg);
            discVisual.SetPositionAndRotation(holdPos, holdRot);
        }

        private void EnsurePlayerReferences()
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
                _poseController = playerAnimator.GetComponent<GolferPoseController>();
                if (_poseController == null)
                {
                    _poseController = playerAnimator.gameObject.AddComponent<GolferPoseController>();
                }

                _poseController.Initialize(playerAnimator);
                _poseController.ReleaseFrameReached -= ExecuteRelease;
                _poseController.ReleaseFrameReached += ExecuteRelease;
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
