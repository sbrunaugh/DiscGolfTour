using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Evaluates <see cref="ThrowKeyframePose"/> keyframes directly on the golfer's Humanoid Avatar
    /// via <see cref="HumanPoseHandler"/> for 1-to-1 live slider feedback, automatic ground foot-pinning,
    /// and exact release-keyframe callback timing.
    /// </summary>
    public class GolferPoseController : MonoBehaviour
    {
        private enum PlaybackMode
        {
            StaticPose,
            PlayingRange,
            Scrubbing
        }

        public event Action ReleaseFrameReached;

        private Animator _animator;
        private HumanPoseHandler _poseHandler;
        private HumanPose _baselinePose;
        private HumanPose _workingPose;
        private Dictionary<string, int> _muscleIndexByName;

        private float _humanScale = 1f;
        private float _baselineBodyY = 1f;
        private float _groundRefFootLocalY = 0.02f;
        private bool _initialized;

        private ThrowAnimationSequence _sequence;
        private PlaybackMode _mode = PlaybackMode.StaticPose;
        private int _selectedPoseIndex = 0;

        private int _playStartIndex = 0;
        private int _playEndIndex = 1;
        private bool _returnToRestAfterPlay = false;
        private float _playElapsedSec = 0f;
        private float _playbackSpeed = 1f;
        private bool _releaseFiredThisPlay = false;
        private float _scrubNormalized = 0f;

        // Live measured telemetry for UI readout
        public float LiveHipsCompassDeg { get; private set; }
        public float LiveChestCompassDeg { get; private set; }
        public float LiveArmCompassDeg { get; private set; }
        public float LiveRightFootX { get; private set; }
        public float LiveLeftFootX { get; private set; }

        public ThrowAnimationSequence Sequence => _sequence;
        public int SelectedPoseIndex => _selectedPoseIndex;
        public float ScrubNormalized => _scrubNormalized;

        public float PlaybackSpeed
        {
            get => _playbackSpeed;
            set => _playbackSpeed = Mathf.Clamp(value, 0.1f, 2f);
        }

        public void Initialize(Animator animator)
        {
            if (_initialized && _animator == animator)
            {
                return;
            }

            DisposeHandler();
            _animator = animator;
            _sequence = ThrowAnimationSequence.LoadOrCreateDefault();

            if (_animator == null || !_animator.isHuman || _animator.avatar == null)
            {
                return;
            }

            BuildMuscleLookup();

            // Sample one frame so fingers/face have a relaxed baseline, then take direct HumanPose control.
            _animator.Update(0f);
            _humanScale = Mathf.Max(0.1f, _animator.humanScale);

            _poseHandler = new HumanPoseHandler(_animator.avatar, _animator.transform);
            _poseHandler.GetHumanPose(ref _baselinePose);

            _baselineBodyY = _baselinePose.bodyPosition.y > 0.2f ? _baselinePose.bodyPosition.y : 0.98f;
            _workingPose.muscles = new float[_baselinePose.muscles.Length];

            // Measure shoe sole thickness offset in neutral standing pose.
            Array.Copy(_baselinePose.muscles, _workingPose.muscles, _baselinePose.muscles.Length);
            _workingPose.bodyPosition = new Vector3(0f, _baselineBodyY, 0f);
            _workingPose.bodyRotation = Quaternion.identity;
            _animator.transform.localPosition = Vector3.zero;
            _poseHandler.SetHumanPose(ref _workingPose);
            _groundRefFootLocalY = GetLowestFootLocalY();

            // Disable Animator state-machine evaluation so it never fights live HumanPoseHandler bone control.
            _animator.enabled = false;
            _initialized = true;

            SelectPose(0);
        }

        private void OnDestroy()
        {
            DisposeHandler();
        }

        private void DisposeHandler()
        {
            if (_poseHandler != null)
            {
                _poseHandler.Dispose();
                _poseHandler = null;
            }

            _initialized = false;
        }

        public void SelectPose(int index)
        {
            if (_sequence == null || _sequence.poses.Count == 0)
            {
                return;
            }

            _selectedPoseIndex = Mathf.Clamp(index, 0, _sequence.poses.Count - 1);
            _mode = PlaybackMode.StaticPose;

            float totalDuration = GetTotalDuration();
            _scrubNormalized = totalDuration > 1e-4f
                ? Mathf.Clamp01(_sequence.poses[_selectedPoseIndex].timeSec / totalDuration)
                : 0f;
        }

        public void PlayRestToReachBack()
        {
            if (_sequence == null || _sequence.poses.Count < 2)
            {
                return;
            }

            EnsureSortedTimestamps();
            _playStartIndex = 0;
            _playEndIndex = 1;
            _returnToRestAfterPlay = false;
            _playElapsedSec = _sequence.poses[0].timeSec;
            _releaseFiredThisPlay = true; // Preview only; don't launch disc
            _mode = PlaybackMode.PlayingRange;
        }

        public void PlayFullThrow()
        {
            if (_sequence == null || _sequence.poses.Count < 2)
            {
                ReleaseFrameReached?.Invoke();
                return;
            }

            EnsureSortedTimestamps();
            _playStartIndex = 0;
            _playEndIndex = _sequence.poses.Count - 1;
            _returnToRestAfterPlay = true;
            _playElapsedSec = _sequence.poses[0].timeSec;
            _releaseFiredThisPlay = false;
            _mode = PlaybackMode.PlayingRange;
        }

        public void ScrubTimeline(float normalizedTime)
        {
            if (_sequence == null || _sequence.poses.Count == 0)
            {
                return;
            }

            EnsureSortedTimestamps();
            _scrubNormalized = Mathf.Clamp01(normalizedTime);
            _mode = PlaybackMode.Scrubbing;
        }

        public void ResetToDefaultPoses()
        {
            _sequence = ThrowAnimationSequence.CreateDefaultRhbhSequence();
            _sequence.SaveToJson();
            SelectPose(Mathf.Clamp(_selectedPoseIndex, 0, _sequence.poses.Count - 1));
        }

        public void EvaluatePoseNow()
        {
            if (!_initialized || _poseHandler == null || _sequence == null || _sequence.poses.Count == 0)
            {
                return;
            }

            ThrowKeyframePose poseToApply = ResolveCurrentPose();
            ApplyHumanPose(poseToApply);
            UpdateLiveTelemetry();
        }

        private ThrowKeyframePose ResolveCurrentPose()
        {
            List<ThrowKeyframePose> poses = _sequence.poses;
            if (_mode == PlaybackMode.StaticPose)
            {
                return poses[Mathf.Clamp(_selectedPoseIndex, 0, poses.Count - 1)];
            }

            if (_mode == PlaybackMode.Scrubbing)
            {
                float tSec = _scrubNormalized * GetTotalDuration();
                return SampleSequenceAtTime(tSec);
            }

            // PlayingRange
            float startSec = poses[_playStartIndex].timeSec;
            float endSec = poses[_playEndIndex].timeSec;
            const float recoveryBlendSec = 0.30f;
            float maxSec = _returnToRestAfterPlay ? endSec + recoveryBlendSec : endSec;

            float prevTime = _playElapsedSec;
            _playElapsedSec += Time.deltaTime * _playbackSpeed;

            // Fire release event on the exact frame we cross the release pose timestamp!
            if (!_releaseFiredThisPlay)
            {
                float releaseSec = GetReleaseTimestampSec();
                if (prevTime <= releaseSec && _playElapsedSec >= releaseSec)
                {
                    _releaseFiredThisPlay = true;
                    // Apply the exact release pose before notifying so RightHand is at the exact release position!
                    ApplyHumanPose(SampleSequenceAtTime(releaseSec));
                    ReleaseFrameReached?.Invoke();
                }
            }

            float totalDur = GetTotalDuration();
            _scrubNormalized = totalDur > 1e-4f ? Mathf.Clamp01(_playElapsedSec / totalDur) : 0f;

            if (_playElapsedSec >= maxSec)
            {
                if (!_releaseFiredThisPlay)
                {
                    _releaseFiredThisPlay = true;
                    ReleaseFrameReached?.Invoke();
                }

                if (_returnToRestAfterPlay)
                {
                    _selectedPoseIndex = 0;
                    _scrubNormalized = 0f;
                    _mode = PlaybackMode.StaticPose;
                    return poses[0];
                }

                _selectedPoseIndex = _playEndIndex;
                _mode = PlaybackMode.StaticPose;
                return poses[_playEndIndex];
            }

            if (_returnToRestAfterPlay && _playElapsedSec > endSec)
            {
                float blendBackT = (_playElapsedSec - endSec) / recoveryBlendSec;
                return ThrowKeyframePose.Interpolate(poses[_playEndIndex], poses[0], blendBackT);
            }

            return SampleSequenceAtTime(Mathf.Clamp(_playElapsedSec, startSec, endSec));
        }

        private ThrowKeyframePose SampleSequenceAtTime(float timeSec)
        {
            List<ThrowKeyframePose> poses = _sequence.poses;
            if (timeSec <= poses[0].timeSec)
            {
                return poses[0];
            }

            int last = poses.Count - 1;
            if (timeSec >= poses[last].timeSec)
            {
                return poses[last];
            }

            for (int i = 0; i < last; i++)
            {
                ThrowKeyframePose a = poses[i];
                ThrowKeyframePose b = poses[i + 1];
                if (timeSec >= a.timeSec && timeSec <= b.timeSec)
                {
                    float seg = b.timeSec - a.timeSec;
                    float t = seg > 1e-5f ? (timeSec - a.timeSec) / seg : 0f;
                    return ThrowKeyframePose.Interpolate(a, b, t);
                }
            }

            return poses[last];
        }

        private float GetReleaseTimestampSec()
        {
            foreach (ThrowKeyframePose p in _sequence.poses)
            {
                if (p.isReleaseFrame)
                {
                    return p.timeSec;
                }
            }

            return _sequence.poses[_sequence.poses.Count - 1].timeSec;
        }

        private float GetTotalDuration()
        {
            if (_sequence == null || _sequence.poses.Count == 0)
            {
                return 1f;
            }

            return Mathf.Max(0.05f, _sequence.poses[_sequence.poses.Count - 1].timeSec);
        }

        private void EnsureSortedTimestamps()
        {
            float minTime = 0f;
            for (int i = 0; i < _sequence.poses.Count; i++)
            {
                if (i == 0)
                {
                    _sequence.poses[i].timeSec = 0f;
                }
                else if (_sequence.poses[i].timeSec <= minTime + 0.03f)
                {
                    _sequence.poses[i].timeSec = minTime + 0.05f;
                }

                minTime = _sequence.poses[i].timeSec;
            }
        }

        private void ApplyHumanPose(ThrowKeyframePose p)
        {
            Array.Copy(_baselinePose.muscles, _workingPose.muscles, _baselinePose.muscles.Length);

            _workingPose.bodyPosition = new Vector3(
                p.hipsShiftX / _humanScale,
                _baselineBodyY,
                p.hipsShiftZ / _humanScale);
            _workingPose.bodyRotation = Quaternion.Euler(0f, p.hipsYawDeg, 0f);

            // Torso & Head (note: Spine/Chest Front-Back are kept at 0 inside HumanPoseHandler
            // so Mecanim's Center-of-Mass solver doesn't counter-tilt the pelvis and kick the legs out;
            // pure waist bend & tilt are applied directly to Spine/Chest bones below after SetHumanPose).
            SetMuscle("Spine Twist Left-Right", p.spineTwist);
            SetMuscle("Chest Twist Left-Right", p.spineTwist);
            SetMuscle("UpperChest Twist Left-Right", p.spineTwist);
            SetMuscle("Spine Front-Back", 0f);
            SetMuscle("Chest Front-Back", 0f);
            SetMuscle("Spine Left-Right", 0f);
            SetMuscle("Chest Left-Right", 0f);
            SetMuscle("Neck Turn Left-Right", p.headTurn * 0.85f);
            SetMuscle("Head Turn Left-Right", p.headTurn);

            // Right Throwing Arm
            SetMuscle("Right Shoulder Down-Up", 0f);
            SetMuscle("Right Shoulder Front-Back", p.rightShoulderFB);
            SetMuscle("Right Arm Down-Up", p.rightArmUpDown);
            SetMuscle("Right Arm Front-Back", p.rightArmAcrossOpen);
            SetMuscle("Right Arm Twist In-Out", p.rightArmTwist);
            SetMuscle("Right Forearm Stretch", p.rightElbowStraight);
            SetMuscle("Right Forearm Twist In-Out", 0f);
            SetMuscle("Right Hand Down-Up", 0f);
            SetMuscle("Right Hand In-Out", p.rightWristSnap);

            // Left Off-Arm
            SetMuscle("Left Arm Down-Up", p.leftArmUpDown);
            SetMuscle("Left Arm Front-Back", p.leftArmAcrossOpen);
            SetMuscle("Left Forearm Stretch", p.leftElbowStraight);

            // Legs
            SetMuscle("Right Upper Leg Front-Back", p.rightLegFB);
            SetMuscle("Right Upper Leg In-Out", p.rightLegSpread);
            SetMuscle("Right Upper Leg Twist In-Out", p.rightLegTwist);
            SetMuscle("Right Lower Leg Stretch", p.rightKneeStraight);

            SetMuscle("Left Upper Leg Front-Back", p.leftLegFB);
            SetMuscle("Left Upper Leg In-Out", p.leftLegSpread);
            SetMuscle("Left Upper Leg Twist In-Out", p.leftLegTwist);
            SetMuscle("Left Lower Leg Stretch", p.leftKneeStraight);

            _animator.transform.localPosition = Vector3.zero;
            _poseHandler.SetHumanPose(ref _workingPose);

            // Pin lowest shoe sole flush to Y=0 automatically regardless of knee bend or leg spread.
            float footErrY = GetLowestFootLocalY() - _groundRefFootLocalY;
            _animator.transform.localPosition = new Vector3(0f, -footErrY, 0f);

            // Apply pure waist bend & side tilt directly to Spine/Chest transforms so pelvis & legs never kick out.
            ApplyIsolatedWaistHinge(p);
        }

        private void ApplyIsolatedWaistHinge(ThrowKeyframePose p)
        {
            float waistBendForwardDeg = -p.spineLean * 55f;
            float waistTiltRightDeg = p.waistTiltLR * 35f;
            if (Mathf.Abs(waistBendForwardDeg) < 1e-3f && Mathf.Abs(waistTiltRightDeg) < 1e-3f)
            {
                return;
            }

            Transform spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
            Transform chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            Transform leftLeg = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform rightLeg = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform leftArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);

            if (spine != null && leftLeg != null && rightLeg != null)
            {
                Vector3 hipsRight = rightLeg.position - leftLeg.position;
                hipsRight.y = 0f;
                if (hipsRight.sqrMagnitude > 1e-6f)
                {
                    hipsRight.Normalize();
                    Vector3 hipsForward = Vector3.Cross(hipsRight, Vector3.up).normalized;

                    if (Mathf.Abs(waistBendForwardDeg) > 1e-3f)
                    {
                        spine.rotation = Quaternion.AngleAxis(waistBendForwardDeg * 0.60f, hipsRight) * spine.rotation;
                    }

                    if (Mathf.Abs(waistTiltRightDeg) > 1e-3f)
                    {
                        spine.rotation = Quaternion.AngleAxis(-waistTiltRightDeg * 0.60f, hipsForward) * spine.rotation;
                    }
                }
            }

            if (chest != null && leftArm != null && rightArm != null)
            {
                Vector3 chestRight = rightArm.position - leftArm.position;
                chestRight.y = 0f;
                if (chestRight.sqrMagnitude > 1e-6f)
                {
                    chestRight.Normalize();
                    Vector3 chestForward = Vector3.Cross(chestRight, Vector3.up).normalized;

                    if (Mathf.Abs(waistBendForwardDeg) > 1e-3f)
                    {
                        chest.rotation = Quaternion.AngleAxis(waistBendForwardDeg * 0.40f, chestRight) * chest.rotation;
                    }

                    if (Mathf.Abs(waistTiltRightDeg) > 1e-3f)
                    {
                        chest.rotation = Quaternion.AngleAxis(-waistTiltRightDeg * 0.40f, chestForward) * chest.rotation;
                    }
                }
            }
        }

        private float GetLowestFootLocalY()
        {
            Transform root = _animator.transform.parent != null ? _animator.transform.parent : _animator.transform;
            float minY = float.MaxValue;
            HumanBodyBones[] bones =
            {
                HumanBodyBones.RightFoot,
                HumanBodyBones.LeftFoot,
                HumanBodyBones.RightToes,
                HumanBodyBones.LeftToes
            };

            foreach (HumanBodyBones b in bones)
            {
                Transform t = _animator.GetBoneTransform(b);
                if (t != null)
                {
                    float localY = t.position.y - root.position.y;
                    if (localY < minY)
                    {
                        minY = localY;
                    }
                }
            }

            return minY < float.MaxValue ? minY : 0f;
        }

        private void UpdateLiveTelemetry()
        {
            Quaternion invPlayerYaw = _animator.transform.parent != null
                ? Quaternion.Inverse(_animator.transform.parent.rotation)
                : Quaternion.Inverse(_animator.transform.rotation);

            Transform leftLeg = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform rightLeg = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (leftLeg != null && rightLeg != null)
            {
                Vector3 lr = invPlayerYaw * (rightLeg.position - leftLeg.position);
                lr.y = 0f;
                Vector3 facing = Vector3.Cross(lr, Vector3.up);
                LiveHipsCompassDeg = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            }

            Transform leftArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (leftArm != null && rightArm != null)
            {
                Vector3 lr = invPlayerYaw * (rightArm.position - leftArm.position);
                lr.y = 0f;
                Vector3 facing = Vector3.Cross(lr, Vector3.up);
                LiveChestCompassDeg = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            }

            Transform hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightArm != null && hand != null)
            {
                Vector3 dir = invPlayerYaw * (hand.position - rightArm.position);
                LiveArmCompassDeg = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            }

            Vector3 origin = _animator.transform.position;
            Transform rFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (rFoot != null) LiveRightFootX = (invPlayerYaw * (rFoot.position - origin)).x;
            if (lFoot != null) LiveLeftFootX = (invPlayerYaw * (lFoot.position - origin)).x;
        }

        private void BuildMuscleLookup()
        {
            string[] names = HumanTrait.MuscleName;
            _muscleIndexByName = new Dictionary<string, int>(names.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < names.Length; i++)
            {
                _muscleIndexByName[names[i]] = i;
            }
        }

        private void SetMuscle(string muscleName, float value)
        {
            if (_muscleIndexByName != null && _muscleIndexByName.TryGetValue(muscleName, out int idx))
            {
                _workingPose.muscles[idx] = Mathf.Clamp(value, -1f, 1f);
            }
        }
    }
}
