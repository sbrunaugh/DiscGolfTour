using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Serializable keyframe pose for the Humanoid golfer, editable live via sliders
    /// and persisted to <c>Assets/Animations/RhbhThrowPoses.json</c>.
    /// </summary>
    [Serializable]
    public class ThrowKeyframePose
    {
        public string poseName = "Pose";
        public float timeSec = 0f;
        public bool isReleaseFrame = false;

        // Pelvis & Torso
        public float hipsYawDeg = -90f;
        public float hipsShiftX = 0f;
        public float hipsShiftZ = 0f;
        public float spineTwist = 0f;
        public float spineLean = -0.04f;
        public float waistTiltLR = 0f;
        public float headTurn = 0.40f;

        // Right Throwing Arm
        public float rightShoulderFB = -0.10f;
        public float rightArmUpDown = -0.35f;
        public float rightArmAcrossOpen = -0.30f;
        public float rightArmTwist = 0f;
        public float rightElbowStraight = -0.35f;
        public float rightWristSnap = 0f;

        // Left Off-Arm
        public float leftArmUpDown = -0.58f;
        public float leftArmAcrossOpen = -0.15f;
        public float leftElbowStraight = -0.25f;

        // Stance & Legs
        public float rightLegFB = 0.06f;
        public float rightLegSpread = 0.18f;
        public float rightLegTwist = -0.10f;
        public float rightKneeStraight = 0.85f;

        public float leftLegFB = 0.50f;
        public float leftLegSpread = 0.16f;
        public float leftLegTwist = 0.05f;
        public float leftKneeStraight = 0.87f;

        public ThrowKeyframePose Clone()
        {
            return (ThrowKeyframePose)MemberwiseClone();
        }

        public static ThrowKeyframePose Interpolate(ThrowKeyframePose a, ThrowKeyframePose b, float t)
        {
            // Smooth cubic Hermite easing between adjacent key poses for natural acceleration/deceleration.
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

            return new ThrowKeyframePose
            {
                poseName = "Interpolated",
                timeSec = Mathf.Lerp(a.timeSec, b.timeSec, t),
                isReleaseFrame = false,

                hipsYawDeg = Mathf.LerpAngle(a.hipsYawDeg, b.hipsYawDeg, s),
                hipsShiftX = Mathf.Lerp(a.hipsShiftX, b.hipsShiftX, s),
                hipsShiftZ = Mathf.Lerp(a.hipsShiftZ, b.hipsShiftZ, s),
                spineTwist = Mathf.Lerp(a.spineTwist, b.spineTwist, s),
                spineLean = Mathf.Lerp(a.spineLean, b.spineLean, s),
                waistTiltLR = Mathf.Lerp(a.waistTiltLR, b.waistTiltLR, s),
                headTurn = Mathf.Lerp(a.headTurn, b.headTurn, s),

                rightShoulderFB = Mathf.Lerp(a.rightShoulderFB, b.rightShoulderFB, s),
                rightArmUpDown = Mathf.Lerp(a.rightArmUpDown, b.rightArmUpDown, s),
                rightArmAcrossOpen = Mathf.Lerp(a.rightArmAcrossOpen, b.rightArmAcrossOpen, s),
                rightArmTwist = Mathf.Lerp(a.rightArmTwist, b.rightArmTwist, s),
                rightElbowStraight = Mathf.Lerp(a.rightElbowStraight, b.rightElbowStraight, s),
                rightWristSnap = Mathf.Lerp(a.rightWristSnap, b.rightWristSnap, s),

                leftArmUpDown = Mathf.Lerp(a.leftArmUpDown, b.leftArmUpDown, s),
                leftArmAcrossOpen = Mathf.Lerp(a.leftArmAcrossOpen, b.leftArmAcrossOpen, s),
                leftElbowStraight = Mathf.Lerp(a.leftElbowStraight, b.leftElbowStraight, s),

                rightLegFB = Mathf.Lerp(a.rightLegFB, b.rightLegFB, s),
                rightLegSpread = Mathf.Lerp(a.rightLegSpread, b.rightLegSpread, s),
                rightLegTwist = Mathf.Lerp(a.rightLegTwist, b.rightLegTwist, s),
                rightKneeStraight = Mathf.Lerp(a.rightKneeStraight, b.rightKneeStraight, s),

                leftLegFB = Mathf.Lerp(a.leftLegFB, b.leftLegFB, s),
                leftLegSpread = Mathf.Lerp(a.leftLegSpread, b.leftLegSpread, s),
                leftLegTwist = Mathf.Lerp(a.leftLegTwist, b.leftLegTwist, s),
                leftKneeStraight = Mathf.Lerp(a.leftKneeStraight, b.leftKneeStraight, s)
            };
        }
    }

    [Serializable]
    public class ThrowAnimationSequence
    {
        public List<ThrowKeyframePose> poses = new List<ThrowKeyframePose>();

        public static string GetJsonFilePath()
        {
            return Path.Combine(Application.dataPath, "Animations", "RhbhThrowPoses.json");
        }

        public static ThrowAnimationSequence LoadOrCreateDefault()
        {
            string path = GetJsonFilePath();
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    ThrowAnimationSequence loaded = JsonUtility.FromJson<ThrowAnimationSequence>(json);
                    if (loaded != null && loaded.poses != null && loaded.poses.Count >= 2)
                    {
                        return loaded;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[ThrowAnimationSequence] Failed to load {path}, using defaults: {ex.Message}");
                }
            }

            ThrowAnimationSequence seq = CreateDefaultRhbhSequence();
            seq.SaveToJson();
            return seq;
        }

        public void SaveToJson()
        {
            string path = GetJsonFilePath();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(this, prettyPrint: true);
            File.WriteAllText(path, json);
        }

        public static ThrowAnimationSequence CreateDefaultRhbhSequence()
        {
            return new ThrowAnimationSequence
            {
                poses = new List<ThrowKeyframePose>
                {
                    // 1. Standstill Address (Right hip North, Chest Due West -90 deg, closed foot stance)
                    new ThrowKeyframePose
                    {
                        poseName = "1: Rest",
                        timeSec = 0.00f,
                        isReleaseFrame = false,
                        hipsYawDeg = -90f,
                        hipsShiftX = 0.00f,
                        hipsShiftZ = 0.00f,
                        spineTwist = 0.00f,
                        spineLean = -0.04f,
                        headTurn = 0.42f,
                        rightShoulderFB = -0.12f,
                        rightArmUpDown = -0.35f,
                        rightArmAcrossOpen = -0.32f,
                        rightArmTwist = 0.00f,
                        rightElbowStraight = -0.35f,
                        rightWristSnap = 0.00f,
                        leftArmUpDown = -0.58f,
                        leftArmAcrossOpen = -0.15f,
                        leftElbowStraight = -0.22f,
                        rightLegFB = 0.05f,
                        rightLegSpread = 0.18f,
                        rightLegTwist = -0.10f,
                        rightKneeStraight = 0.85f,
                        leftLegFB = 0.52f,
                        leftLegSpread = 0.16f,
                        leftLegTwist = 0.05f,
                        leftKneeStraight = 0.87f
                    },

                    // 2. Reach-Back Peak (Pelvis coiled SW -132 deg around front hip, Chest ~-155 deg, Arm S10W mid-chest)
                    new ThrowKeyframePose
                    {
                        poseName = "2: Reach",
                        timeSec = 0.45f,
                        isReleaseFrame = false,
                        hipsYawDeg = -132f,
                        hipsShiftX = -0.06f,
                        hipsShiftZ = -0.02f,
                        spineTwist = -0.55f,
                        spineLean = -0.06f,
                        headTurn = -0.28f,
                        rightShoulderFB = -0.35f,
                        rightArmUpDown = -0.22f,
                        rightArmAcrossOpen = -0.42f,
                        rightArmTwist = -0.10f,
                        rightElbowStraight = 0.85f,
                        rightWristSnap = -0.15f,
                        leftArmUpDown = -0.60f,
                        leftArmAcrossOpen = -0.22f,
                        leftElbowStraight = -0.35f,
                        rightLegFB = 0.18f,
                        rightLegSpread = 0.36f,
                        rightLegTwist = 0.25f,
                        rightKneeStraight = 0.81f,
                        leftLegFB = 0.55f,
                        leftLegSpread = 0.26f,
                        leftLegTwist = -0.10f,
                        leftKneeStraight = 0.83f
                    },

                    // 3. Power Pocket (Hips drive open first while right elbow bends tightly across mid-chest)
                    new ThrowKeyframePose
                    {
                        poseName = "3: Pocket",
                        timeSec = 0.58f,
                        isReleaseFrame = false,
                        hipsYawDeg = -55f,
                        hipsShiftX = -0.03f,
                        hipsShiftZ = 0.05f,
                        spineTwist = -0.15f,
                        spineLean = -0.08f,
                        headTurn = 0.10f,
                        rightShoulderFB = -0.25f,
                        rightArmUpDown = -0.18f,
                        rightArmAcrossOpen = -0.30f,
                        rightArmTwist = -0.15f,
                        rightElbowStraight = -0.78f,
                        rightWristSnap = -0.35f,
                        leftArmUpDown = -0.70f,
                        leftArmAcrossOpen = -0.28f,
                        leftElbowStraight = -0.45f,
                        rightLegFB = 0.22f,
                        rightLegSpread = 0.16f,
                        rightLegTwist = -0.15f,
                        rightKneeStraight = 0.84f,
                        leftLegFB = 0.40f,
                        leftLegSpread = 0.14f,
                        leftLegTwist = 0.15f,
                        leftKneeStraight = 0.78f
                    },

                    // 4. Release Keyframe (Chest & forearm whip open toward North target; disc launches here!)
                    new ThrowKeyframePose
                    {
                        poseName = "4: Rel*",
                        timeSec = 0.66f,
                        isReleaseFrame = true,
                        hipsYawDeg = -8f,
                        hipsShiftX = 0.00f,
                        hipsShiftZ = 0.09f,
                        spineTwist = 0.25f,
                        spineLean = -0.05f,
                        headTurn = 0.05f,
                        rightShoulderFB = 0.10f,
                        rightArmUpDown = -0.14f,
                        rightArmAcrossOpen = 0.18f,
                        rightArmTwist = 0.10f,
                        rightElbowStraight = 0.88f,
                        rightWristSnap = 0.40f,
                        leftArmUpDown = -0.62f,
                        leftArmAcrossOpen = -0.15f,
                        leftElbowStraight = -0.40f,
                        rightLegFB = 0.28f,
                        rightLegSpread = 0.10f,
                        rightLegTwist = -0.20f,
                        rightKneeStraight = 0.90f,
                        leftLegFB = 0.45f,
                        leftLegSpread = 0.15f,
                        leftLegTwist = 0.25f,
                        leftKneeStraight = 0.76f
                    },

                    // 5. Follow-Through (Body rotates past North target while arm swings wide behind)
                    new ThrowKeyframePose
                    {
                        poseName = "5: Follow",
                        timeSec = 0.98f,
                        isReleaseFrame = false,
                        hipsYawDeg = 42f,
                        hipsShiftX = 0.02f,
                        hipsShiftZ = 0.11f,
                        spineTwist = 0.55f,
                        spineLean = 0.04f,
                        headTurn = -0.25f,
                        rightShoulderFB = 0.40f,
                        rightArmUpDown = 0.06f,
                        rightArmAcrossOpen = 0.72f,
                        rightArmTwist = 0.25f,
                        rightElbowStraight = 0.35f,
                        rightWristSnap = 0.15f,
                        leftArmUpDown = -0.35f,
                        leftArmAcrossOpen = 0.25f,
                        leftElbowStraight = -0.15f,
                        rightLegFB = 0.30f,
                        rightLegSpread = 0.10f,
                        rightLegTwist = -0.30f,
                        rightKneeStraight = 0.92f,
                        leftLegFB = 0.22f,
                        leftLegSpread = 0.18f,
                        leftLegTwist = 0.20f,
                        leftKneeStraight = 0.74f
                    }
                }
            };
        }
    }
}
