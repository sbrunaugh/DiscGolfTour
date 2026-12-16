using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DiscGolfTour.Editor
{
    /// <summary>
    /// Builds and self-verifies the Humanoid standstill address clip (<c>Standstill_Idle.anim</c>)
    /// and the RHBH coil-to-reach-back clip (<c>RHBH_Throw.anim</c>) against <c>Armature.fbx</c>.
    ///
    /// Compass convention (when Aim Yaw = 0):
    ///   North (Target, +Z) =   0 deg
    ///   East  (+X, right)  = +90 deg
    ///   West  (-X, left)   = -90 deg
    ///   South (-Z)         = +/-180 deg
    ///   10 deg West of Due South = -170 deg
    ///
    /// Closed RHBH Stance (looking North from behind tee):
    ///   Right (front, +Z) foot is further Left/West (-X) than Left (back, -Z) foot,
    ///   and both feet remain planted as the hips and torso coil around the closed front-hip pivot.
    /// </summary>
    public static class RhbhAnimationBuilder
    {
        public const string AnimationsDir = "Assets/Animations";
        public const string StandstillClipPath = "Assets/Animations/Standstill_Idle.anim";
        public const string ThrowClipPath = "Assets/Animations/RHBH_Throw.anim";
        public const string ControllerPath = "Assets/Animations/GolferAnimator.controller";
        public const string IdleFbxPath = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/Stand--Idle.anim.fbx";
        public const string ArmatureFbxPath = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Models/Armature.fbx";

        public const string ThrowStateName = "RHBH_Throw";
        public const string IdleStateName = "Idle";
        public const string ThrowTriggerParam = "Throw";

        private const float T0_Address = 0.00f;
        public const float T1_ReachBackPeak = 0.60f;

        private const float TargetWestDeg = -90f;          // Pose 1: Right hip North, Hips & Chest Due West
        private const float TargetReachHipsDeg = -138f;    // Pose 2: Pelvis rotated left & back (South-West, past closed foot line)
        private const float TargetReachChestDeg = -158f;   // Pose 2: Chest coiled further back (~22 deg shy of squaring Due South)
        private const float TargetReachBackDeg = -170f;    // Pose 2: Extended reach-back arm 10 deg West of Due South

        // Target closed-stance foot coordinates on the tee pad (meters, relative to golfer origin):
        // Looking North (+Z): -X is Left (West, where chest faces), +X is Right (East, behind heels).
        // Front (Right) foot is ~26 cm further Left/West (-0.15m) than Back (Left) foot (+0.11m).
        private static readonly Vector2 TargetRightFootXZ = new Vector2(-0.14f, 0.22f);
        private static readonly Vector2 TargetLeftFootXZ = new Vector2(0.10f, -0.21f);

        private struct CalibratedPose
        {
            public float RootTx;
            public float RootTy;
            public float RootTz;
            public float RootYawDeg;

            public float TorsoTwist;
            public float SpineFrontBack;
            public float NeckTurn;
            public float HeadTurn;

            public float RightShoulderFrontBack;
            public float RightArmDownUp;
            public float RightArmFrontBack;
            public float RightForearmStretch;

            public float LeftArmDownUp;
            public float LeftArmFrontBack;
            public float LeftForearmStretch;

            public float RightLegFrontBack;
            public float RightLegInOut;
            public float RightLegTwist;
            public float RightKneeStretch;
            public float RightFootUpDown;
            public float RightFootTwist;

            public float LeftLegFrontBack;
            public float LeftLegInOut;
            public float LeftLegTwist;
            public float LeftKneeStretch;
            public float LeftFootUpDown;
            public float LeftFootTwist;
        }

        [MenuItem("Disc Golf Tour/Rebuild RHBH Throw Animation")]
        public static AnimatorController BuildAnimatorAndThrowClip()
        {
            EnsureAnimationsFolder();

            AnimationClip sourceIdle = LoadIdleClip();
            Dictionary<string, float> baselines = ExtractCleanMuscleBaselines(sourceIdle);

            CalibrateClosedStancePoses(
                sourceIdle,
                baselines,
                out CalibratedPose pose1,
                out CalibratedPose pose2);

            AnimationClip standstillClip = WriteStandstillClip(baselines, pose1);
            AnimationClip reachBackClip = WriteReachBackClip(baselines, pose1, pose2);
            AnimatorController controller = BuildOrUpdateController(standstillClip, reachBackClip);

            LogVerificationSummary(standstillClip, reachBackClip);

            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null)
            {
                Animator sceneAnimator = playerObj.GetComponentInChildren<Animator>();
                if (sceneAnimator != null)
                {
                    sceneAnimator.runtimeAnimatorController = controller;
                }
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.SetPositionAndRotation(new Vector3(0f, 2.15f, -3.1f), Quaternion.Euler(9f, 0f, 0f));
                EditorUtility.SetDirty(mainCam.transform);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return controller;
        }

        private static Dictionary<string, float> ExtractCleanMuscleBaselines(AnimationClip idleClip)
        {
            var baselines = new Dictionary<string, float>();
            if (idleClip == null)
            {
                return baselines;
            }

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(idleClip))
            {
                if (binding.type != typeof(Animator) || !string.IsNullOrEmpty(binding.path))
                {
                    continue;
                }

                string prop = binding.propertyName;
                if (IsExcludedIkOrTdofProperty(prop))
                {
                    continue;
                }

                AnimationCurve curve = AnimationUtility.GetEditorCurve(idleClip, binding);
                if (curve != null && curve.length > 0)
                {
                    baselines[prop] = curve.Evaluate(0f);
                }
            }

            return baselines;
        }

        private static bool IsExcludedIkOrTdofProperty(string prop)
        {
            return prop.StartsWith("LeftFootT") ||
                   prop.StartsWith("LeftFootQ") ||
                   prop.StartsWith("RightFootT") ||
                   prop.StartsWith("RightFootQ") ||
                   prop.StartsWith("LeftHandT") ||
                   prop.StartsWith("LeftHandQ") ||
                   prop.StartsWith("RightHandT") ||
                   prop.StartsWith("RightHandQ") ||
                   prop.Contains("TDOF");
        }

        private static void CalibrateClosedStancePoses(
            AnimationClip sourceIdle,
            Dictionary<string, float> baselines,
            out CalibratedPose pose1,
            out CalibratedPose pose2)
        {
            float baseTx = GetBase(baselines, "RootT.x", 0f);
            float baseTy = GetBase(baselines, "RootT.y", 0.95f);
            float baseTz = GetBase(baselines, "RootT.z", 0f);

            // Note: In Unity HumanTrait, muscle names are "Negative-Positive":
            //   "Front-Back" -> negative (-) is Front (in front of chest), positive (+) is Back.
            //   "Left-Right" -> negative (-) is Left (away from target), positive (+) is Right (toward target).
            pose1 = new CalibratedPose
            {
                RootTx = baseTx,
                RootTy = baseTy - 0.02f,
                RootTz = baseTz,
                RootYawDeg = -90f,
                TorsoTwist = 0f,
                SpineFrontBack = -0.04f,
                NeckTurn = 0.35f,
                HeadTurn = 0.45f,
                RightShoulderFrontBack = -0.12f,
                RightArmDownUp = -0.35f,
                RightArmFrontBack = -0.32f,
                RightForearmStretch = -0.35f,
                LeftArmDownUp = -0.58f,
                LeftArmFrontBack = -0.15f,
                LeftForearmStretch = -0.20f,
                RightLegFrontBack = 0.22f,
                RightLegInOut = 0.16f,
                RightLegTwist = -0.10f,
                RightKneeStretch = 0.84f,
                RightFootUpDown = 0f,
                LeftLegFrontBack = -0.16f,
                LeftLegInOut = 0.16f,
                LeftLegTwist = 0.05f,
                LeftKneeStretch = 0.86f,
                LeftFootUpDown = 0f
            };

            pose2 = pose1;
            pose2.RootYawDeg = -110f;
            pose2.TorsoTwist = -0.68f;
            pose2.SpineFrontBack = -0.06f;
            pose2.NeckTurn = 0.10f;
            pose2.HeadTurn = 0.15f;
            pose2.RightShoulderFrontBack = 0.45f;
            pose2.RightArmDownUp = -0.03f;
            pose2.RightArmFrontBack = 0.65f;
            pose2.RightForearmStretch = 0.85f;
            pose2.LeftArmDownUp = -0.62f;
            pose2.LeftArmFrontBack = 0.22f;
            pose2.LeftForearmStretch = -0.35f;

            GameObject armaturePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmatureFbxPath);
            if (armaturePrefab == null)
            {
                return;
            }

            GameObject tempGo = Object.Instantiate(armaturePrefab, Vector3.zero, Quaternion.identity);
            tempGo.hideFlags = HideFlags.HideAndDontSave;
            AnimationClip scratchClip = new AnimationClip { hideFlags = HideFlags.HideAndDontSave };

            try
            {
                Animator anim = tempGo.GetComponentInChildren<Animator>();
                if (anim == null || !anim.isHuman)
                {
                    return;
                }

                // Measure reference shoe ground clearance from Stand--Idle so feet sit flush on Y=0.
                float refLowestFootY = 0.02f;
                float refRightToeDeltaY = -0.05f;
                float refLeftToeDeltaY = -0.05f;
                if (sourceIdle != null)
                {
                    SampleClean(sourceIdle, tempGo, 0f);
                    refLowestFootY = GetLowestFootOrToeY(anim);
                    refRightToeDeltaY = GetToeMinusAnkleY(anim, isRight: true);
                    refLeftToeDeltaY = GetToeMinusAnkleY(anim, isRight: false);
                }

                // --- POSE 1: Standstill Closed Stance (Right hip North, Chest Due West, Right foot West of Left foot) ---

                // 1a. Calibrate RootYawDeg so Hips face Due West (-90 deg).
                PopulatePoseClip(scratchClip, baselines, pose1);
                SampleClean(scratchClip, tempGo, 0f);
                pose1.RootYawDeg += Mathf.DeltaAngle(GetHipsCompassDeg(anim), TargetWestDeg);

                // 1b. Use nearly-straight standing knees (+1.0 = locked straight, 0.0 = ~80 deg squat; ~0.84 = very slight athletic flex).
                pose1.RightKneeStretch = FindStraightKneeValue(scratchClip, tempGo, anim, baselines, pose1, isRight: true, targetMag: 0.84f);
                pose1.LeftKneeStretch = FindStraightKneeValue(scratchClip, tempGo, anim, baselines, pose1, isRight: false, targetMag: 0.86f);

                // 1c. Solve Pose 1 Right & Left leg hip angles so Right (front) foot plants at (-0.15, +0.24)
                //     and Left (back) foot plants at (+0.11, -0.23) -> ~26 cm closed stagger!
                SolveLegForTargetFootXZ(scratchClip, tempGo, anim, baselines, ref pose1, isRight: true, TargetRightFootXZ);
                SolveLegForTargetFootXZ(scratchClip, tempGo, anim, baselines, ref pose1, isRight: false, TargetLeftFootXZ);

                // 1d. Level both ankles flat with the ground and set RootTy so soles rest flush on Y=0.
                pose1.RightFootUpDown = SolveFlatAnkle(scratchClip, tempGo, anim, baselines, pose1, isRight: true, refRightToeDeltaY);
                pose1.LeftFootUpDown = SolveFlatAnkle(scratchClip, tempGo, anim, baselines, pose1, isRight: false, refLeftToeDeltaY);

                PopulatePoseClip(scratchClip, baselines, pose1);
                SampleClean(scratchClip, tempGo, 0f);
                pose1.RootTy += (refLowestFootY - GetLowestFootOrToeY(anim));

                // 1e. Trim Pose 1 torso twist so Chest faces Due West (-90.0 deg).
                pose1.TorsoTwist = SolveChestTargetYaw(scratchClip, tempGo, anim, baselines, pose1, TargetWestDeg);

                // Record exact planted Pose 1 foot positions & toe headings so Pose 2 keeps both feet pinned!
                PopulatePoseClip(scratchClip, baselines, pose1);
                SampleClean(scratchClip, tempGo, 0f);
                Vector2 plantedRightXZ = GetFootXZ(anim, isRight: true);
                Vector2 plantedLeftXZ = GetFootXZ(anim, isRight: false);
                float plantedRightHeadingDeg = GetFootHeadingCompassDeg(anim, isRight: true);
                float plantedLeftHeadingDeg = GetFootHeadingCompassDeg(anim, isRight: false);

                // --- POSE 2: Reach-Back Peak (Pelvis rotates back to -138 deg SW, Chest to -158 deg SSW, Arm to -170 deg S10W) ---

                // 2a. Determine which torso twist sign coils Chest from West (-90) toward South (-170).
                CalibratedPose testPos = pose1;
                testPos.TorsoTwist = 0.45f;
                PopulatePoseClip(scratchClip, baselines, testPos);
                SampleClean(scratchClip, tempGo, 0f);
                float chestPos = GetChestCompassDeg(anim);

                CalibratedPose testNeg = pose1;
                testNeg.TorsoTwist = -0.45f;
                PopulatePoseClip(scratchClip, baselines, testNeg);
                SampleClean(scratchClip, tempGo, 0f);
                float chestNeg = GetChestCompassDeg(anim);

                float southTwistSign = Mathf.Abs(Mathf.DeltaAngle(chestNeg, TargetReachBackDeg)) <=
                                       Mathf.Abs(Mathf.DeltaAngle(chestPos, TargetReachBackDeg))
                    ? -1f
                    : 1f;

                // Rotate pelvis left & back to TargetReachHipsDeg (-138 deg South-West, well past the ~-119 deg closed foot line).
                pose2 = pose1;
                pose2.RootYawDeg = pose1.RootYawDeg + Mathf.DeltaAngle(TargetWestDeg, TargetReachHipsDeg);
                PopulatePoseClip(scratchClip, baselines, pose2);
                SampleClean(scratchClip, tempGo, 0f);
                pose2.RootYawDeg += Mathf.DeltaAngle(GetHipsCompassDeg(anim), TargetReachHipsDeg);

                pose2.RootTy = pose1.RootTy - 0.010f;
                pose2.RightKneeStretch = Mathf.Sign(pose1.RightKneeStretch) * 0.80f;
                pose2.LeftKneeStretch = Mathf.Sign(pose1.LeftKneeStretch) * 0.82f;
                pose2.SpineFrontBack = -0.06f;
                pose2.NeckTurn = southTwistSign * 0.25f;
                pose2.HeadTurn = southTwistSign * 0.30f;
                pose2.LeftArmDownUp = -0.60f;
                pose2.LeftArmFrontBack = -0.22f;
                pose2.LeftForearmStretch = -0.35f;

                // 2b. Re-solve Pose 2 leg angles & leg/foot twist so BOTH feet stay pinned on their closed Pose 1 spots
                //     and don't spin on the tee pad as the pelvis rotates back above them.
                SolveLegForTargetFootXZ(scratchClip, tempGo, anim, baselines, ref pose2, isRight: true, plantedRightXZ);
                SolveLegForTargetFootXZ(scratchClip, tempGo, anim, baselines, ref pose2, isRight: false, plantedLeftXZ);

                SolvePlantedFootHeading(scratchClip, tempGo, anim, baselines, ref pose2, isRight: true, plantedRightHeadingDeg);
                SolvePlantedFootHeading(scratchClip, tempGo, anim, baselines, ref pose2, isRight: false, plantedLeftHeadingDeg - 10f);

                // Re-pin foot XZ after twist adjustment so the front pivot has zero drift.
                SolveLegForTargetFootXZ(scratchClip, tempGo, anim, baselines, ref pose2, isRight: true, plantedRightXZ);
                SolveLegForTargetFootXZ(scratchClip, tempGo, anim, baselines, ref pose2, isRight: false, plantedLeftXZ);

                pose2.RightFootUpDown = SolveFlatAnkle(scratchClip, tempGo, anim, baselines, pose2, isRight: true, refRightToeDeltaY);
                pose2.LeftFootUpDown = SolveFlatAnkle(scratchClip, tempGo, anim, baselines, pose2, isRight: false, refLeftToeDeltaY);

                PopulatePoseClip(scratchClip, baselines, pose2);
                SampleClean(scratchClip, tempGo, 0f);
                pose2.RootTy += (refLowestFootY - GetLowestFootOrToeY(anim));

                // 2c. Solve spine/chest twist so Chest reaches TargetReachChestDeg (-158 deg: rotated away from target
                //     with the pelvis, ~22 deg shy of squaring Due South).
                pose2.TorsoTwist = SolveChestTargetYaw(scratchClip, tempGo, anim, baselines, pose2, TargetReachChestDeg);

                // 2c. Verify straight right elbow sign, calibrate RightArmDownUp so the hand sits at mid-chest height
                //     (rather than shoulder height), and sweep Right Shoulder/Arm Front-Back to hit -170 deg (S10W).
                pose2.RightArmDownUp = -0.25f;

                pose2.RightForearmStretch = 0.85f;
                PopulatePoseClip(scratchClip, baselines, pose2);
                SampleClean(scratchClip, tempGo, 0f);
                float armExtPos = GetRightArmExtensionMeters(anim);

                pose2.RightForearmStretch = -0.85f;
                PopulatePoseClip(scratchClip, baselines, pose2);
                SampleClean(scratchClip, tempGo, 0f);
                float armExtNeg = GetRightArmExtensionMeters(anim);

                pose2.RightForearmStretch = armExtPos >= armExtNeg ? 0.85f : -0.85f;

                float targetMidChestY = GetMidChestHeightY(anim);
                pose2.RightArmDownUp = SolveRightHandHeightY(scratchClip, tempGo, anim, baselines, pose2, targetMidChestY);

                float bestArmErr = float.MaxValue;
                float bestArmFb = pose2.RightArmFrontBack;
                float bestShoulderFb = pose2.RightShoulderFrontBack;

                for (float shoulderFb = -0.50f; shoulderFb <= 0.70f; shoulderFb += 0.15f)
                {
                    for (float armFb = -0.90f; armFb <= 0.95f; armFb += 0.05f)
                    {
                        pose2.RightShoulderFrontBack = shoulderFb;
                        pose2.RightArmFrontBack = armFb;
                        PopulatePoseClip(scratchClip, baselines, pose2);
                        SampleClean(scratchClip, tempGo, 0f);

                        float err = Mathf.Abs(Mathf.DeltaAngle(GetRightArmCompassDeg(anim), TargetReachBackDeg));
                        if (err < bestArmErr)
                        {
                            bestArmErr = err;
                            bestArmFb = armFb;
                            bestShoulderFb = shoulderFb;
                        }
                    }
                }

                pose2.RightArmFrontBack = bestArmFb;
                pose2.RightShoulderFrontBack = bestShoulderFb;

                // Fine-trim RightArmDownUp after horizontal alignment so hand height stays right at mid-chest.
                pose2.RightArmDownUp = SolveRightHandHeightY(scratchClip, tempGo, anim, baselines, pose2, targetMidChestY);
            }
            finally
            {
                Object.DestroyImmediate(scratchClip);
                Object.DestroyImmediate(tempGo);
            }
        }

        private static float FindStraightKneeValue(
            AnimationClip scratchClip,
            GameObject tempGo,
            Animator anim,
            Dictionary<string, float> baselines,
            CalibratedPose basePose,
            bool isRight,
            float targetMag)
        {
            HumanBodyBones hipBone = isRight ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg;
            HumanBodyBones footBone = isRight ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot;

            CalibratedPose pPos = basePose;
            if (isRight) pPos.RightKneeStretch = targetMag; else pPos.LeftKneeStretch = targetMag;
            PopulatePoseClip(scratchClip, baselines, pPos);
            SampleClean(scratchClip, tempGo, 0f);
            float distPos = Vector3.Distance(anim.GetBoneTransform(hipBone).position, anim.GetBoneTransform(footBone).position);

            CalibratedPose pNeg = basePose;
            if (isRight) pNeg.RightKneeStretch = -targetMag; else pNeg.LeftKneeStretch = -targetMag;
            PopulatePoseClip(scratchClip, baselines, pNeg);
            SampleClean(scratchClip, tempGo, 0f);
            float distNeg = Vector3.Distance(anim.GetBoneTransform(hipBone).position, anim.GetBoneTransform(footBone).position);

            return distPos >= distNeg ? targetMag : -targetMag;
        }

        private static void SolveLegForTargetFootXZ(
            AnimationClip scratchClip,
            GameObject tempGo,
            Animator anim,
            Dictionary<string, float> baselines,
            ref CalibratedPose pose,
            bool isRight,
            Vector2 targetXZ)
        {
            float bestErrSq = float.MaxValue;
            float bestFb = isRight ? pose.RightLegFrontBack : pose.LeftLegFrontBack;
            float bestIo = isRight ? pose.RightLegInOut : pose.LeftLegInOut;

            // Coarse pass across [-0.75, +0.75]
            for (float fb = -0.75f; fb <= 0.75f; fb += 0.15f)
            {
                for (float io = -0.60f; io <= 0.75f; io += 0.15f)
                {
                    if (isRight) { pose.RightLegFrontBack = fb; pose.RightLegInOut = io; }
                    else { pose.LeftLegFrontBack = fb; pose.LeftLegInOut = io; }

                    PopulatePoseClip(scratchClip, baselines, pose);
                    SampleClean(scratchClip, tempGo, 0f);
                    float errSq = (GetFootXZ(anim, isRight) - targetXZ).sqrMagnitude;
                    if (errSq < bestErrSq)
                    {
                        bestErrSq = errSq;
                        bestFb = fb;
                        bestIo = io;
                    }
                }
            }

            // Fine pass around the coarse winner
            float centerFb = bestFb;
            float centerIo = bestIo;
            for (float fb = centerFb - 0.15f; fb <= centerFb + 0.15f; fb += 0.03f)
            {
                for (float io = centerIo - 0.15f; io <= centerIo + 0.15f; io += 0.03f)
                {
                    if (isRight) { pose.RightLegFrontBack = fb; pose.RightLegInOut = io; }
                    else { pose.LeftLegFrontBack = fb; pose.LeftLegInOut = io; }

                    PopulatePoseClip(scratchClip, baselines, pose);
                    SampleClean(scratchClip, tempGo, 0f);
                    float errSq = (GetFootXZ(anim, isRight) - targetXZ).sqrMagnitude;
                    if (errSq < bestErrSq)
                    {
                        bestErrSq = errSq;
                        bestFb = fb;
                        bestIo = io;
                    }
                }
            }

            if (isRight) { pose.RightLegFrontBack = bestFb; pose.RightLegInOut = bestIo; }
            else { pose.LeftLegFrontBack = bestFb; pose.LeftLegInOut = bestIo; }
        }

        private static float SolveFlatAnkle(
            AnimationClip scratchClip,
            GameObject tempGo,
            Animator anim,
            Dictionary<string, float> baselines,
            CalibratedPose pose,
            bool isRight,
            float targetToeMinusAnkleY)
        {
            float bestVal = 0f;
            float bestErr = float.MaxValue;
            for (float val = -0.60f; val <= 0.60f; val += 0.08f)
            {
                if (isRight) pose.RightFootUpDown = val; else pose.LeftFootUpDown = val;
                PopulatePoseClip(scratchClip, baselines, pose);
                SampleClean(scratchClip, tempGo, 0f);

                float err = Mathf.Abs(GetToeMinusAnkleY(anim, isRight) - targetToeMinusAnkleY);
                if (err < bestErr)
                {
                    bestErr = err;
                    bestVal = val;
                }
            }

            return bestVal;
        }

        private static float SolveChestTargetYaw(
            AnimationClip scratchClip,
            GameObject tempGo,
            Animator anim,
            Dictionary<string, float> baselines,
            CalibratedPose pose,
            float targetCompassDeg)
        {
            float bestTrim = 0f;
            float bestErr = float.MaxValue;
            for (float trim = -0.95f; trim <= 0.95f; trim += 0.025f)
            {
                pose.TorsoTwist = trim;
                PopulatePoseClip(scratchClip, baselines, pose);
                SampleClean(scratchClip, tempGo, 0f);

                float err = Mathf.Abs(Mathf.DeltaAngle(GetChestCompassDeg(anim), targetCompassDeg));
                if (err < bestErr)
                {
                    bestErr = err;
                    bestTrim = trim;
                }
            }

            return bestTrim;
        }

        private static void SolvePlantedFootHeading(
            AnimationClip scratchClip,
            GameObject tempGo,
            Animator anim,
            Dictionary<string, float> baselines,
            ref CalibratedPose pose,
            bool isRight,
            float targetHeadingDeg)
        {
            float bestLegTwist = isRight ? pose.RightLegTwist : pose.LeftLegTwist;
            float bestFootTwist = isRight ? pose.RightFootTwist : pose.LeftFootTwist;
            float bestErr = float.MaxValue;

            for (float legTw = -0.75f; legTw <= 0.75f; legTw += 0.15f)
            {
                for (float footTw = -0.50f; footTw <= 0.50f; footTw += 0.25f)
                {
                    if (isRight) { pose.RightLegTwist = legTw; pose.RightFootTwist = footTw; }
                    else { pose.LeftLegTwist = legTw; pose.LeftFootTwist = footTw; }

                    PopulatePoseClip(scratchClip, baselines, pose);
                    SampleClean(scratchClip, tempGo, 0f);

                    float err = Mathf.Abs(Mathf.DeltaAngle(GetFootHeadingCompassDeg(anim, isRight), targetHeadingDeg));
                    if (err < bestErr)
                    {
                        bestErr = err;
                        bestLegTwist = legTw;
                        bestFootTwist = footTw;
                    }
                }
            }

            if (isRight) { pose.RightLegTwist = bestLegTwist; pose.RightFootTwist = bestFootTwist; }
            else { pose.LeftLegTwist = bestLegTwist; pose.LeftFootTwist = bestFootTwist; }
        }

        private static float GetFootHeadingCompassDeg(Animator anim, bool isRight)
        {
            Transform foot = anim.GetBoneTransform(isRight ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            Transform toes = anim.GetBoneTransform(isRight ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            if (foot == null || toes == null)
            {
                return TargetWestDeg;
            }

            Vector3 dir = toes.position - foot.position;
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        private static float GetMidChestHeightY(Animator anim)
        {
            Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            Transform shoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (spine != null && shoulder != null)
            {
                return Mathf.Lerp(spine.position.y, shoulder.position.y, 0.42f);
            }

            Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            return chest != null ? chest.position.y : 1.20f;
        }

        private static float SolveRightHandHeightY(
            AnimationClip scratchClip,
            GameObject tempGo,
            Animator anim,
            Dictionary<string, float> baselines,
            CalibratedPose pose,
            float targetHandY)
        {
            float bestDownUp = pose.RightArmDownUp;
            float bestErr = float.MaxValue;

            for (float downUp = -0.65f; downUp <= 0.05f; downUp += 0.025f)
            {
                pose.RightArmDownUp = downUp;
                PopulatePoseClip(scratchClip, baselines, pose);
                SampleClean(scratchClip, tempGo, 0f);

                Transform hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                if (hand == null)
                {
                    break;
                }

                float err = Mathf.Abs(hand.position.y - targetHandY);
                if (err < bestErr)
                {
                    bestErr = err;
                    bestDownUp = downUp;
                }
            }

            return bestDownUp;
        }

        private static Dictionary<string, float> BuildPoseDictionary(
            Dictionary<string, float> baselines,
            CalibratedPose p,
            Quaternion rootQ)
        {
            return new Dictionary<string, float>
            {
                ["RootT.x"] = p.RootTx,
                ["RootT.y"] = p.RootTy,
                ["RootT.z"] = p.RootTz,
                ["RootQ.x"] = rootQ.x,
                ["RootQ.y"] = rootQ.y,
                ["RootQ.z"] = rootQ.z,
                ["RootQ.w"] = rootQ.w,

                ["Spine Twist Left-Right"] = p.TorsoTwist,
                ["Chest Twist Left-Right"] = p.TorsoTwist,
                ["UpperChest Twist Left-Right"] = p.TorsoTwist,
                ["Spine Left-Right"] = 0f,
                ["Chest Left-Right"] = 0f,
                ["Spine Front-Back"] = p.SpineFrontBack,

                ["Neck Turn Left-Right"] = p.NeckTurn,
                ["Head Turn Left-Right"] = p.HeadTurn,

                ["Right Shoulder Down-Up"] = 0f,
                ["Right Shoulder Front-Back"] = p.RightShoulderFrontBack,
                ["Right Arm Down-Up"] = p.RightArmDownUp,
                ["Right Arm Front-Back"] = p.RightArmFrontBack,
                ["Right Arm Twist In-Out"] = 0f,
                ["Right Forearm Stretch"] = p.RightForearmStretch,
                ["Right Forearm Twist In-Out"] = 0f,
                ["Right Hand Down-Up"] = 0f,
                ["Right Hand In-Out"] = 0f,

                ["Left Arm Down-Up"] = p.LeftArmDownUp,
                ["Left Arm Front-Back"] = p.LeftArmFrontBack,
                ["Left Forearm Stretch"] = p.LeftForearmStretch,

                ["Right Upper Leg Front-Back"] = p.RightLegFrontBack,
                ["Right Upper Leg In-Out"] = p.RightLegInOut,
                ["Right Upper Leg Twist In-Out"] = p.RightLegTwist,
                ["Right Lower Leg Stretch"] = p.RightKneeStretch,
                ["Right Foot Up-Down"] = p.RightFootUpDown,
                ["Right Foot Twist In-Out"] = p.RightFootTwist,

                ["Left Upper Leg Front-Back"] = p.LeftLegFrontBack,
                ["Left Upper Leg In-Out"] = p.LeftLegInOut,
                ["Left Upper Leg Twist In-Out"] = p.LeftLegTwist,
                ["Left Lower Leg Stretch"] = p.LeftKneeStretch,
                ["Left Foot Up-Down"] = p.LeftFootUpDown,
                ["Left Foot Twist In-Out"] = p.LeftFootTwist
            };
        }

        private static void PopulatePoseClip(
            AnimationClip clip,
            Dictionary<string, float> baselines,
            CalibratedPose p)
        {
            clip.ClearCurves();

            Quaternion baseQ = GetBaseRootQ(baselines);
            Quaternion q = Quaternion.Normalize(Quaternion.Euler(0f, p.RootYawDeg, 0f) * baseQ);
            Dictionary<string, float> overrides = BuildPoseDictionary(baselines, p, q);

            foreach (KeyValuePair<string, float> kvp in baselines)
            {
                if (!overrides.ContainsKey(kvp.Key))
                {
                    SetConstant(clip, kvp.Key, 0.1f, kvp.Value);
                }
            }

            foreach (KeyValuePair<string, float> kvp in overrides)
            {
                SetConstant(clip, kvp.Key, 0.1f, kvp.Value);
            }

            ApplyBakedPoseSettings(clip, loopTime: false);
        }

        private static AnimationClip WriteStandstillClip(
            Dictionary<string, float> baselines,
            CalibratedPose pose1)
        {
            AnimationClip clip = LoadOrCreateClip(StandstillClipPath, "Standstill_Idle");
            clip.ClearCurves();
            clip.frameRate = 60f;

            const float duration = 1.0f;
            Quaternion baseQ = GetBaseRootQ(baselines);
            Quaternion q1 = Quaternion.Normalize(Quaternion.Euler(0f, pose1.RootYawDeg, 0f) * baseQ);
            Dictionary<string, float> p1Dict = BuildPoseDictionary(baselines, pose1, q1);

            foreach (KeyValuePair<string, float> kvp in baselines)
            {
                if (!p1Dict.ContainsKey(kvp.Key))
                {
                    SetConstant(clip, kvp.Key, duration, kvp.Value);
                }
            }

            foreach (KeyValuePair<string, float> kvp in p1Dict)
            {
                SetConstant(clip, kvp.Key, duration, kvp.Value);
            }

            ApplyBakedPoseSettings(clip, loopTime: true);
            SaveOrDirtyClip(clip, StandstillClipPath);
            return clip;
        }

        private static AnimationClip WriteReachBackClip(
            Dictionary<string, float> baselines,
            CalibratedPose pose1,
            CalibratedPose pose2)
        {
            AnimationClip clip = LoadOrCreateClip(ThrowClipPath, "RHBH_Throw");
            clip.ClearCurves();
            clip.frameRate = 60f;

            Quaternion baseQ = GetBaseRootQ(baselines);
            Quaternion q1 = Quaternion.Normalize(Quaternion.Euler(0f, pose1.RootYawDeg, 0f) * baseQ);
            Quaternion q2 = Quaternion.Normalize(Quaternion.Euler(0f, pose2.RootYawDeg, 0f) * baseQ);
            if (Quaternion.Dot(q1, q2) < 0f)
            {
                q2 = new Quaternion(-q2.x, -q2.y, -q2.z, -q2.w);
            }

            Dictionary<string, float> p1Dict = BuildPoseDictionary(baselines, pose1, q1);
            Dictionary<string, float> p2Dict = BuildPoseDictionary(baselines, pose2, q2);

            var allKeys = new HashSet<string>(baselines.Keys);
            allKeys.UnionWith(p1Dict.Keys);
            allKeys.UnionWith(p2Dict.Keys);

            foreach (string prop in allKeys)
            {
                float v1 = p1Dict.TryGetValue(prop, out float p1Val) ? p1Val : GetBase(baselines, prop, 0f);
                float v2 = p2Dict.TryGetValue(prop, out float p2Val) ? p2Val : v1;

                var k0 = new Keyframe(T0_Address, v1, 0f, 0f);
                var k1 = new Keyframe(T1_ReachBackPeak, v2, 0f, 0f);
                var curve = new AnimationCurve(k0, k1);

                var binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), prop);
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }

            AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);

            ApplyBakedPoseSettings(clip, loopTime: false);
            SaveOrDirtyClip(clip, ThrowClipPath);
            return clip;
        }

        private static AnimatorController BuildOrUpdateController(AnimationClip standstillClip, AnimationClip reachBackClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }
            else
            {
                for (int i = controller.parameters.Length - 1; i >= 0; i--)
                {
                    controller.RemoveParameter(i);
                }

                AnimatorStateMachine existingSm = controller.layers[0].stateMachine;
                ChildAnimatorState[] existingStates = existingSm.states;
                for (int i = 0; i < existingStates.Length; i++)
                {
                    existingSm.RemoveState(existingStates[i].state);
                }
            }

            controller.AddParameter(ThrowTriggerParam, AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idleState = sm.AddState(IdleStateName, new Vector3(260f, 110f, 0f));
            idleState.motion = standstillClip;
            sm.defaultState = idleState;

            AnimatorState throwState = sm.AddState(ThrowStateName, new Vector3(530f, 110f, 0f));
            throwState.motion = reachBackClip;

            AnimatorStateTransition toThrow = idleState.AddTransition(throwState);
            toThrow.hasExitTime = false;
            toThrow.duration = 0.05f;
            toThrow.AddCondition(AnimatorConditionMode.If, 0f, ThrowTriggerParam);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void LogVerificationSummary(AnimationClip standstillClip, AnimationClip reachBackClip)
        {
            GameObject armaturePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmatureFbxPath);
            if (armaturePrefab == null)
            {
                return;
            }

            GameObject tempGo = Object.Instantiate(armaturePrefab, Vector3.zero, Quaternion.identity);
            tempGo.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Animator anim = tempGo.GetComponentInChildren<Animator>();
                if (anim == null || !anim.isHuman)
                {
                    return;
                }

                SampleClean(standstillClip, tempGo, 0f);
                float p1Hips = GetHipsCompassDeg(anim);
                float p1Chest = GetChestCompassDeg(anim);
                Vector2 p1RightFoot = GetFootXZ(anim, isRight: true);
                Vector2 p1LeftFoot = GetFootXZ(anim, isRight: false);

                SampleClean(reachBackClip, tempGo, T1_ReachBackPeak);
                float p2Hips = GetHipsCompassDeg(anim);
                float p2Chest = GetChestCompassDeg(anim);
                float p2Arm = GetRightArmCompassDeg(anim);
                Vector2 p2RightFoot = GetFootXZ(anim, isRight: true);
                Vector2 p2LeftFoot = GetFootXZ(anim, isRight: false);
                float p2HandY = anim.GetBoneTransform(HumanBodyBones.RightHand).position.y;
                float p2ShoulderY = anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position.y;

                Debug.Log(
                    $"[RhbhAnimationBuilder] Verified Closed-Stance RHBH Poses (-X=Left/West, +Z=North/Target):\n" +
                    $"  Pose 1 (Rest):       Hips={p1Hips:0.0} deg, Chest={p1Chest:0.0} deg | RightFoot=({p1RightFoot.x:+0.00;-0.00}, {p1RightFoot.y:+0.00;-0.00}), LeftFoot=({p1LeftFoot.x:+0.00;-0.00}, {p1LeftFoot.y:+0.00;-0.00}) [ClosedOffset={p1LeftFoot.x - p1RightFoot.x:0.00}m]\n" +
                    $"  Pose 2 (Reach-Back): Hips={p2Hips:0.0} deg, Chest={p2Chest:0.0} deg, ReachArm={p2Arm:0.0} deg, HandY={p2HandY:0.00}m (ShoulderY={p2ShoulderY:0.00}m) | RightFoot=({p2RightFoot.x:+0.00;-0.00}, {p2RightFoot.y:+0.00;-0.00}), LeftFoot=({p2LeftFoot.x:+0.00;-0.00}, {p2LeftFoot.y:+0.00;-0.00}) [PivotDrift={(p2RightFoot - p1RightFoot).magnitude:0.00}m]");
            }
            finally
            {
                Object.DestroyImmediate(tempGo);
            }
        }

        private static void SampleClean(AnimationClip clip, GameObject go, float time)
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            clip.SampleAnimation(go, time);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private static Vector2 GetFootXZ(Animator anim, bool isRight)
        {
            Transform foot = anim.GetBoneTransform(isRight ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            return foot != null ? new Vector2(foot.position.x, foot.position.z) : Vector2.zero;
        }

        private static float GetLowestFootOrToeY(Animator anim)
        {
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
                Transform t = anim.GetBoneTransform(b);
                if (t != null && t.position.y < minY)
                {
                    minY = t.position.y;
                }
            }

            return minY < float.MaxValue ? minY : 0f;
        }

        private static float GetToeMinusAnkleY(Animator anim, bool isRight)
        {
            Transform foot = anim.GetBoneTransform(isRight ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            Transform toes = anim.GetBoneTransform(isRight ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            if (foot == null || toes == null)
            {
                return 0f;
            }

            return toes.position.y - foot.position.y;
        }

        private static float GetHipsCompassDeg(Animator anim)
        {
            Transform leftLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform rightLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Vector3 leftToRight = rightLeg.position - leftLeg.position;
            leftToRight.y = 0f;
            Vector3 facing = Vector3.Cross(leftToRight, Vector3.up);
            return Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
        }

        private static float GetChestCompassDeg(Animator anim)
        {
            Transform leftArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 leftToRight = rightArm.position - leftArm.position;
            leftToRight.y = 0f;
            Vector3 facing = Vector3.Cross(leftToRight, Vector3.up);
            return Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
        }

        private static float GetRightArmCompassDeg(Animator anim)
        {
            Transform shoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 dir = hand.position - shoulder.position;
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        private static float GetRightArmExtensionMeters(Animator anim)
        {
            Transform shoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            return Vector3.Distance(shoulder.position, hand.position);
        }

        private static Quaternion GetBaseRootQ(Dictionary<string, float> baselines)
        {
            Quaternion q = new Quaternion(
                GetBase(baselines, "RootQ.x", 0f),
                GetBase(baselines, "RootQ.y", 0f),
                GetBase(baselines, "RootQ.z", 0f),
                GetBase(baselines, "RootQ.w", 1f));

            if (q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f)
            {
                return Quaternion.identity;
            }

            return Quaternion.Normalize(q);
        }

        private static AnimationClip LoadOrCreateClip(string path, string clipName)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = clipName };
            }

            return clip;
        }

        private static void SaveOrDirtyClip(AnimationClip clip, string path)
        {
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(clip)))
            {
                AssetDatabase.CreateAsset(clip, path);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }
        }

        private static void ApplyBakedPoseSettings(AnimationClip clip, bool loopTime)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loopTime;
            settings.loopBlend = loopTime;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        private static void SetConstant(AnimationClip clip, string propertyName, float duration, float value)
        {
            var curve = AnimationCurve.Constant(0f, duration, value);
            var binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), propertyName);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static AnimationClip LoadIdleClip()
        {
            AnimationClip direct = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleFbxPath);
            if (direct != null && !direct.name.StartsWith("__preview__"))
            {
                return direct;
            }

            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(IdleFbxPath);
            foreach (Object asset in allAssets)
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            return direct;
        }

        private static void EnsureAnimationsFolder()
        {
            if (!AssetDatabase.IsValidFolder(AnimationsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Animations");
            }
        }

        private static float GetBase(Dictionary<string, float> baselines, string key, float fallback)
        {
            return baselines.TryGetValue(key, out float val) ? val : fallback;
        }
    }
}
