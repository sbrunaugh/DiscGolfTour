using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Converts intended power/disc choices into meter difficulty and transforms 2-tap meter
    /// results into correlated throw angle errors + bounded RNG dispersion without altering
    /// intended power or disc choice.
    /// </summary>
    public static class ThrowErrorModel
    {
        public const float MinPowerPercent = 30f;
        public const float MaxPowerPercent = 100f;
        public const float MaxArmSpeedMps = 28.0f;
        public const float SeeSawSweepDeg = 32f;

        public const float MinPuttSpeedMps = 4.0f;
        public const float MaxPuttSpeedMps = 18.5f;
        public const float PuttRangeMeters = 25f;

        public readonly struct MeterDifficultyParams
        {
            public float Difficulty01 { get; }
            public float HyzerSweetSpotHalfDeg { get; }
            public float TimingSweetSpotHalfNorm { get; }
            public float SeeSawFreqHz { get; }
            public float PuckFreqHz { get; }

            public MeterDifficultyParams(
                float difficulty01,
                float hyzerSweetSpotHalfDeg,
                float timingSweetSpotHalfNorm,
                float seeSawFreqHz,
                float puckFreqHz)
            {
                Difficulty01 = difficulty01;
                HyzerSweetSpotHalfDeg = hyzerSweetSpotHalfDeg;
                TimingSweetSpotHalfNorm = timingSweetSpotHalfNorm;
                SeeSawFreqHz = seeSawFreqHz;
                PuckFreqHz = puckFreqHz;
            }
        }

        public readonly struct PerturbedThrowAngles
        {
            public float FinalAimYawDeg { get; }
            public float FinalLaunchAngleDeg { get; }
            public float FinalHyzerAngleDeg { get; }
            public float FinalNoseAngleDeg { get; }
            public bool HitBothSweetSpots { get; }

            public PerturbedThrowAngles(
                float finalAimYawDeg,
                float finalLaunchAngleDeg,
                float finalHyzerAngleDeg,
                float finalNoseAngleDeg,
                bool hitBothSweetSpots)
            {
                FinalAimYawDeg = finalAimYawDeg;
                FinalLaunchAngleDeg = finalLaunchAngleDeg;
                FinalHyzerAngleDeg = finalHyzerAngleDeg;
                FinalNoseAngleDeg = finalNoseAngleDeg;
                HitBothSweetSpots = hitBothSweetSpots;
            }
        }

        public static MeterDifficultyParams ComputeDifficulty(float powerPercent, float discSpeed)
        {
            float pNorm = Mathf.InverseLerp(MinPowerPercent, MaxPowerPercent, powerPercent);
            float sNorm = Mathf.InverseLerp(2f, 12f, discSpeed);
            float diff = Mathf.Clamp01(pNorm * 0.82f + sNorm * 0.18f);

            return new MeterDifficultyParams(
                difficulty01: diff,
                hyzerSweetSpotHalfDeg: Mathf.Lerp(6.0f, 2.1f, diff),
                timingSweetSpotHalfNorm: Mathf.Lerp(0.22f, 0.075f, diff),
                seeSawFreqHz: Mathf.Lerp(0.68f, 1.55f, diff),
                puckFreqHz: Mathf.Lerp(0.72f, 1.65f, diff));
        }

        public static void PowerToSpeedAndSpin(float powerPercent, out float speedMps, out float spinRateRadPerSec)
        {
            float power01 = Mathf.Clamp(powerPercent, MinPowerPercent, MaxPowerPercent) / 100f;
            speedMps = power01 * MaxArmSpeedMps;
            spinRateRadPerSec = -Mathf.Clamp(speedMps * 3.85f, 32f, 125f);
        }

        public static MeterDifficultyParams ComputePuttDifficulty(float powerPercent, float distanceToPinM)
        {
            float pNorm = Mathf.InverseLerp(MinPowerPercent, MaxPowerPercent, powerPercent);
            float dNorm = Mathf.Clamp01(distanceToPinM / PuttRangeMeters);
            float diff = Mathf.Clamp01(pNorm * 0.55f + dNorm * 0.45f);

            return new MeterDifficultyParams(
                difficulty01: diff,
                hyzerSweetSpotHalfDeg: 6.0f,
                timingSweetSpotHalfNorm: Mathf.Lerp(0.28f, 0.09f, diff),
                seeSawFreqHz: 0.68f,
                puckFreqHz: Mathf.Lerp(0.62f, 1.38f, diff));
        }

        public static void PowerToPuttSpeedAndSpin(float powerPercent, out float speedMps, out float spinRateRadPerSec)
        {
            float pNorm = Mathf.InverseLerp(MinPowerPercent, MaxPowerPercent, Mathf.Clamp(powerPercent, MinPowerPercent, MaxPowerPercent));
            speedMps = Mathf.Lerp(MinPuttSpeedMps, MaxPuttSpeedMps, pNorm);
            spinRateRadPerSec = -Mathf.Clamp(speedMps * 3.2f, 18f, 65f);
        }

        public static float RecommendPuttPowerPercent(float distanceToPinM)
        {
            float distNorm = Mathf.Clamp01(distanceToPinM / PuttRangeMeters);
            float targetSpeed = Mathf.Lerp(MinPuttSpeedMps, MaxPuttSpeedMps, Mathf.Pow(distNorm, 0.72f));
            float pNorm = Mathf.InverseLerp(MinPuttSpeedMps, MaxPuttSpeedMps, targetSpeed);
            return Mathf.Clamp(Mathf.Lerp(MinPowerPercent, MaxPowerPercent, pNorm), MinPowerPercent, MaxPowerPercent);
        }

        public static PerturbedThrowAngles EvaluatePutt(
            float intendedAimYawDeg,
            float intendedLaunchDeg,
            float intendedHyzerDeg,
            float lockedPuckNorm,
            MeterDifficultyParams diff)
        {
            float clampedPuck = Mathf.Clamp(lockedPuckNorm, -1f, 1f);
            float absPuck = Mathf.Abs(clampedPuck);
            bool hitTiming = absPuck <= diff.TimingSweetSpotHalfNorm;
            float timingExcess01 = Mathf.Clamp01(
                Mathf.Max(0f, absPuck - diff.TimingSweetSpotHalfNorm) /
                Mathf.Max(0.05f, 1f - diff.TimingSweetSpotHalfNorm));
            float signedTimingExcess = Mathf.Sign(clampedPuck) * timingExcess01;

            float yawBias = signedTimingExcess * Mathf.Lerp(4.5f, 10.5f, diff.Difficulty01) + clampedPuck * 0.25f;
            float yawRng = NextGaussian() * (Mathf.Lerp(0.20f, 0.55f, diff.Difficulty01) + timingExcess01 * 1.6f);
            float finalAimYaw = intendedAimYawDeg + yawBias + yawRng;

            float launchBias = -signedTimingExcess * 1.4f;
            float launchRng = NextGaussian() * (Mathf.Lerp(0.20f, 0.50f, diff.Difficulty01) + timingExcess01 * 2.0f);
            float finalLaunch = Mathf.Clamp(intendedLaunchDeg + launchBias + launchRng, -6f, 36f);

            float finalHyzer = Mathf.Clamp(intendedHyzerDeg + NextGaussian() * (0.35f + timingExcess01 * 1.4f), -45f, 45f);
            float finalNose = Mathf.Clamp(0.25f + timingExcess01 * 1.6f + NextGaussian() * (0.30f + timingExcess01 * 1.4f), -5f, 10f);

            return new PerturbedThrowAngles(
                finalAimYawDeg: finalAimYaw,
                finalLaunchAngleDeg: finalLaunch,
                finalHyzerAngleDeg: finalHyzer,
                finalNoseAngleDeg: finalNose,
                hitBothSweetSpots: hitTiming);
        }

        public static PerturbedThrowAngles Evaluate(
            float intendedAimYawDeg,
            float intendedLaunchDeg,
            float intendedHyzerDeg,
            float lockedTiltDeg,
            float lockedPuckNorm,
            MeterDifficultyParams diff)
        {
            // Stage 1: See-saw tilt miss -> hyzer error
            float rawTiltDelta = lockedTiltDeg - intendedHyzerDeg;
            float absTilt = Mathf.Abs(rawTiltDelta);
            bool hitHyzer = absTilt <= diff.HyzerSweetSpotHalfDeg;
            float tiltExcess01 = Mathf.Clamp01(
                Mathf.Max(0f, absTilt - diff.HyzerSweetSpotHalfDeg) /
                Mathf.Max(1f, SeeSawSweepDeg - diff.HyzerSweetSpotHalfDeg));

            float hyzerBias = hitHyzer
                ? rawTiltDelta * 0.25f
                : Mathf.Sign(rawTiltDelta) * (diff.HyzerSweetSpotHalfDeg * 0.25f + (absTilt - diff.HyzerSweetSpotHalfDeg) * 0.80f);
            float hyzerRng = NextGaussian() * (Mathf.Lerp(0.55f, 0.95f, diff.Difficulty01) + tiltExcess01 * 3.4f);
            float finalHyzer = Mathf.Clamp(intendedHyzerDeg + hyzerBias + hyzerRng, -82f, 75f);

            // Stage 2: Oscillating puck along tilted bar -> aim yaw, launch angle, and nose angle
            float clampedPuck = Mathf.Clamp(lockedPuckNorm, -1f, 1f);
            float absPuck = Mathf.Abs(clampedPuck);
            bool hitTiming = absPuck <= diff.TimingSweetSpotHalfNorm;
            float timingExcess01 = Mathf.Clamp01(
                Mathf.Max(0f, absPuck - diff.TimingSweetSpotHalfNorm) /
                Mathf.Max(0.05f, 1f - diff.TimingSweetSpotHalfNorm));
            float signedTimingExcess = Mathf.Sign(clampedPuck) * timingExcess01;
            float totalMiss01 = Mathf.Clamp01(timingExcess01 * 0.72f + tiltExcess01 * 0.38f);

            float yawBias = signedTimingExcess * Mathf.Lerp(9f, 16f, diff.Difficulty01) + clampedPuck * 0.35f;
            float yawRng = NextGaussian() * (Mathf.Lerp(0.45f, 0.85f, diff.Difficulty01) + timingExcess01 * 3.0f);
            float finalAimYaw = intendedAimYawDeg + yawBias + yawRng;

            float launchBias = signedTimingExcess < 0f
                ? -signedTimingExcess * 2.4f
                : -signedTimingExcess * 0.9f;
            float launchRng = NextGaussian() * (Mathf.Lerp(0.40f, 0.75f, diff.Difficulty01) + totalMiss01 * 4.0f);
            float finalLaunch = Mathf.Clamp(intendedLaunchDeg + launchBias + launchRng, -8f, 42f);

            // Intended nose angle is tied cleanly to launch (0 deg); error + RNG allow divergence
            float baseNoseLoss = Mathf.Lerp(0.30f, 0.65f, diff.Difficulty01);
            float earlyNosePop = Mathf.Max(0f, -signedTimingExcess) * 4.8f;
            float noseRng = NextGaussian() * (0.55f + totalMiss01 * 3.8f);
            float finalNose = Mathf.Clamp(baseNoseLoss + earlyNosePop + 2.6f * totalMiss01 + noseRng, -8f, 16f);

            return new PerturbedThrowAngles(
                finalAimYawDeg: finalAimYaw,
                finalLaunchAngleDeg: finalLaunch,
                finalHyzerAngleDeg: finalHyzer,
                finalNoseAngleDeg: finalNose,
                hitBothSweetSpots: hitHyzer && hitTiming);
        }

        private static float NextGaussian()
        {
            return (Random.Range(-1f, 1f) + Random.Range(-1f, 1f) + Random.Range(-1f, 1f)) * 0.58f;
        }
    }
}
