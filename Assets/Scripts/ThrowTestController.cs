using System;
using System.Collections.Generic;
using DiscFlightEngine;
using UnityEngine;
using SysVec3 = System.Numerics.Vector3;
using SysQuat = System.Numerics.Quaternion;

namespace DiscGolfTour
{
    /// <summary>
    /// Greybox test controller that calls <see cref="FlightSimulator.CalculateLaunch"/>
    /// and plays back the resulting flight line on a disc visual, with a temporary OnGUI switchboard.
    /// </summary>
    public class ThrowTestController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Transform discVisual;
        [SerializeField] private TrailRenderer trailRenderer;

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

        private IReadOnlyList<FlightPoint> _flightLine;
        private int _currentIndex;
        private float _flightElapsedSec;
        private bool _isFlying;

        private float _lastDistanceM;
        private float _lastLateralM;
        private float _lastApexM;
        private float _lastFlightTimeSec;

        private void Start()
        {
            ResetDisc();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                Launch();
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                ResetDisc();
            }

            if (!_isFlying || _flightLine == null || _flightLine.Count == 0)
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
                _isFlying = false;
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
        }

        private void OnGUI()
        {
            const float panelWidth = 310f;
            GUILayout.BeginArea(new Rect(12f, 12f, panelWidth, Screen.height - 24f), GUI.skin.box);
            GUILayout.Label("<b>Disc Golf Tour - Temp Switchboard</b>");

            GUILayout.Space(4f);
            GUILayout.Label("<b>Disc Numbers</b>");
            speed = DrawSlider("Speed", speed, 1f, 14f, "0.0");
            glide = DrawSlider("Glide", glide, 1f, 7f, "0.0");
            turn = DrawSlider("Turn", turn, -5f, 1f, "0.0");
            fade = DrawSlider("Fade", fade, 0f, 5f, "0.0");

            GUILayout.Space(6f);
            GUILayout.Label("<b>Throw</b>");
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
                Launch();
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

            GUILayout.EndArea();
        }

        private static float DrawSlider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {value.ToString(format)}", GUILayout.Width(135f));
            float next = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return next;
        }

        public void Launch()
        {
            var disc = new DiscProperties(speed, glide, turn, fade, massKg, diameterM);
            Vector3 worldRelease = transform.position + releaseOffset;

            var throwParams = new ThrowParameters(
                releasePosition: ToSystem(worldRelease),
                aimYawRad: aimYawDeg * Mathf.Deg2Rad,
                launchAngleRad: launchAngleDeg * Mathf.Deg2Rad,
                hyzerAngleRad: hyzerAngleDeg * Mathf.Deg2Rad,
                noseAngleRad: noseAngleDeg * Mathf.Deg2Rad,
                speedMps: throwSpeedMps,
                spinRateRadPerSec: spinRateRadPerSec);

            _flightLine = FlightSimulator.CalculateLaunch(throwParams, disc);
            _currentIndex = 0;
            _flightElapsedSec = 0f;
            _isFlying = _flightLine.Count > 1;

            ComputeFlightSummary();

            if (trailRenderer != null)
            {
                trailRenderer.Clear();
                trailRenderer.emitting = true;
            }

            if (_flightLine.Count > 0)
            {
                ApplyState(_flightLine[0].State);
            }
        }

        public void ResetDisc()
        {
            _isFlying = false;
            _flightLine = null;
            _currentIndex = 0;
            _flightElapsedSec = 0f;

            if (trailRenderer != null)
            {
                trailRenderer.emitting = false;
                trailRenderer.Clear();
            }

            if (discVisual != null)
            {
                discVisual.SetPositionAndRotation(transform.position + releaseOffset, Quaternion.identity);
            }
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
            if (discVisual != null)
            {
                discVisual.SetPositionAndRotation(ToUnity(state.Position), ToUnity(state.Orientation));
            }
        }

        private static SysVec3 ToSystem(Vector3 v) => new SysVec3(v.x, v.y, v.z);
        private static Vector3 ToUnity(SysVec3 v) => new Vector3(v.X, v.Y, v.Z);
        private static Quaternion ToUnity(SysQuat q) => new Quaternion(q.X, q.Y, q.Z, q.W);
    }
}
