using System.Collections.Generic;
using DiscFlightEngine;
using UnityEngine;
using SysVec3 = System.Numerics.Vector3;
using SysQuat = System.Numerics.Quaternion;

namespace DiscGolfTour
{
    /// <summary>
    /// Renders the full perfect-release 3D trajectory ribbon, terminal arrowhead,
    /// and ground landing ring from release to touchdown.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FlightPreviewRenderer : MonoBehaviour
    {
        private const int MinBodySamples = 24;
        private const int MaxBodySamples = 150;
        private const float TargetSampleSpacingM = 0.9f;
        private const int ArrowSamples = 5;
        private const int LandingRingSegments = 24;
        private const int LandingDotSegments = 16;
        private const float GroundClearanceM = 0.06f;
        private const float LandingRingClearanceM = 0.09f;

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _previewMesh;

        private bool _hasLastParams;
        private Vector3 _lastOrigin;
        private float _lastSpeed;
        private float _lastGlide;
        private float _lastTurn;
        private float _lastFade;
        private float _lastMass;
        private float _lastDiameter;
        private float _lastYaw;
        private float _lastLaunch;
        private float _lastHyzer;
        private float _lastPower;
        private bool _lastIsPutt;

        private readonly List<Vector3> _simPositions = new List<Vector3>(1024);
        private readonly List<Quaternion> _simOrientations = new List<Quaternion>(1024);
        private readonly List<float> _cumArc = new List<float>(1024);
        private readonly List<float> _sampledArcs = new List<float>(160);
        private readonly List<Quaternion> _sampledOrientations = new List<Quaternion>(160);
        private readonly List<Vector3> _sampledPoints = new List<Vector3>(160);
        private readonly List<Vector3> _sampledRights = new List<Vector3>(160);
        private readonly List<Vector3> _vertices = new List<Vector3>(420);
        private readonly List<Color> _colors = new List<Color>(420);
        private readonly List<int> _triangles = new List<int>(1200);

        private void OnEnable()
        {
            gameObject.layer = FollowCamController.HiddenTrailLayer;
            EnsureComponents();
            _hasLastParams = false;
            _simPositions.Clear();
            _simOrientations.Clear();
            _cumArc.Clear();
        }

        private void OnDisable()
        {
            if (_previewMesh != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_previewMesh);
                }
                else
                {
                    DestroyImmediate(_previewMesh);
                }

                _previewMesh = null;
            }

            _hasLastParams = false;
            _simPositions.Clear();
            _simOrientations.Clear();
            _cumArc.Clear();
        }

        public bool HasPreviewPath => _simPositions.Count >= 2;

        public int CopyPreviewPathXZ(Vector2[] buffer)
        {
            if (buffer == null || buffer.Length < 2 || _simPositions.Count < 2)
            {
                return 0;
            }

            int srcCount = _simPositions.Count;
            if (srcCount <= buffer.Length)
            {
                for (int i = 0; i < srcCount; i++)
                {
                    Vector3 p = _simPositions[i];
                    buffer[i] = new Vector2(p.x, p.z);
                }

                return srcCount;
            }

            int dstCount = buffer.Length;
            float stepScale = (srcCount - 1) / (float)(dstCount - 1);
            for (int s = 0; s < dstCount; s++)
            {
                int idx = Mathf.RoundToInt(s * stepScale);
                Vector3 p = _simPositions[idx];
                buffer[s] = new Vector2(p.x, p.z);
            }

            return dstCount;
        }

        public void SetVisible(bool visible)
        {
            EnsureComponents();
            if (_meshRenderer != null && _meshRenderer.enabled != visible)
            {
                _meshRenderer.enabled = visible;
            }
        }

        public void UpdatePreview(
            Vector3 throwOriginWorld,
            DiscProperties disc,
            float aimYawDeg,
            float launchDeg,
            float hyzerDeg,
            float powerPercent,
            bool isPutt = false)
        {
            EnsureComponents();
            if (gameObject.layer != FollowCamController.HiddenTrailLayer)
            {
                gameObject.layer = FollowCamController.HiddenTrailLayer;
            }

            if (_hasLastParams &&
                (throwOriginWorld - _lastOrigin).sqrMagnitude < 1e-6f &&
                Mathf.Abs(disc.Speed - _lastSpeed) < 1e-3f &&
                Mathf.Abs(disc.Glide - _lastGlide) < 1e-3f &&
                Mathf.Abs(disc.Turn - _lastTurn) < 1e-3f &&
                Mathf.Abs(disc.Fade - _lastFade) < 1e-3f &&
                Mathf.Abs(disc.MassKg - _lastMass) < 1e-4f &&
                Mathf.Abs(disc.DiameterM - _lastDiameter) < 1e-4f &&
                Mathf.Abs(aimYawDeg - _lastYaw) < 1e-3f &&
                Mathf.Abs(launchDeg - _lastLaunch) < 1e-3f &&
                Mathf.Abs(hyzerDeg - _lastHyzer) < 1e-3f &&
                Mathf.Abs(powerPercent - _lastPower) < 1e-3f &&
                isPutt == _lastIsPutt)
            {
                return;
            }

            _hasLastParams = true;
            _lastOrigin = throwOriginWorld;
            _lastSpeed = disc.Speed;
            _lastGlide = disc.Glide;
            _lastTurn = disc.Turn;
            _lastFade = disc.Fade;
            _lastMass = disc.MassKg;
            _lastDiameter = disc.DiameterM;
            _lastYaw = aimYawDeg;
            _lastLaunch = launchDeg;
            _lastHyzer = hyzerDeg;
            _lastPower = powerPercent;
            _lastIsPutt = isPutt;

            Vector3 origin = throwOriginWorld + Quaternion.Euler(0f, aimYawDeg, 0f) * ThrowTestController.GetPreviewReleaseLocalOffset(isPutt, hyzerDeg);
            float speedMps;
            float spinRate;
            if (isPutt)
            {
                ThrowErrorModel.PowerToPuttSpeedAndSpin(powerPercent, out speedMps, out spinRate);
            }
            else
            {
                ThrowErrorModel.PowerToSpeedAndSpin(powerPercent, out speedMps, out spinRate);
            }

            var throwParams = new ThrowParameters(
                releasePosition: new SysVec3(origin.x, origin.y, origin.z),
                aimYawRad: aimYawDeg * Mathf.Deg2Rad,
                launchAngleRad: launchDeg * Mathf.Deg2Rad,
                hyzerAngleRad: hyzerDeg * Mathf.Deg2Rad,
                noseAngleRad: 0f,
                speedMps: speedMps,
                spinRateRadPerSec: spinRate);

            IReadOnlyList<FlightPoint> line = FlightSimulator.CalculateLaunch(
                throwParams,
                disc,
                UnityTerrainGroundSurface.Shared,
                includeGroundPlay: false,
                stepIntervalSec: 1f / 120f,
                maxDurationSec: 15f);

            if (line == null || line.Count < 2)
            {
                _simPositions.Clear();
                _simOrientations.Clear();
                _cumArc.Clear();
                _previewMesh.Clear();
                return;
            }

            _simPositions.Clear();
            _simOrientations.Clear();
            _cumArc.Clear();

            Vector3 prevPos = ToUnity(line[0].State.Position);
            Quaternion prevRot = ToUnity(line[0].State.Orientation);
            float totalArc = 0f;

            _simPositions.Add(prevPos);
            _simOrientations.Add(prevRot);
            _cumArc.Add(0f);

            for (int i = 1; i < line.Count; i++)
            {
                Vector3 pos = ToUnity(line[i].State.Position);
                Quaternion rot = ToUnity(line[i].State.Orientation);
                float groundY = SampleGroundHeight(pos.x, pos.z) + GroundClearanceM;
                float prevGroundY = SampleGroundHeight(prevPos.x, prevPos.z) + GroundClearanceM;

                if (pos.y <= groundY)
                {
                    float abovePrev = prevPos.y - prevGroundY;
                    float belowCurr = groundY - pos.y;
                    float crossT = Mathf.Clamp01(abovePrev / Mathf.Max(1e-5f, abovePrev + belowCurr));

                    Vector3 landPos = Vector3.Lerp(prevPos, pos, crossT);
                    landPos.y = SampleGroundHeight(landPos.x, landPos.z) + GroundClearanceM;
                    Quaternion landRot = Quaternion.Slerp(prevRot, rot, crossT);

                    totalArc += Vector3.Distance(prevPos, landPos);
                    _simPositions.Add(landPos);
                    _simOrientations.Add(landRot);
                    _cumArc.Add(totalArc);
                    break;
                }

                totalArc += Vector3.Distance(prevPos, pos);
                _simPositions.Add(pos);
                _simOrientations.Add(rot);
                _cumArc.Add(totalArc);

                prevPos = pos;
                prevRot = rot;
            }

            float usedLength = _cumArc[_cumArc.Count - 1];
            Vector3 lastWorldPos = _simPositions[_simPositions.Count - 1];
            float landingGroundY = SampleGroundHeight(lastWorldPos.x, lastWorldPos.z);

            if (usedLength < 0.5f || _simPositions.Count < 2)
            {
                _simPositions.Clear();
                _simOrientations.Clear();
                _cumArc.Clear();
                _previewMesh.Clear();
                return;
            }

            float arrowLength = Mathf.Clamp(1.2f + usedLength * 0.03f, 1.3f, 4.2f);
            arrowLength = Mathf.Min(arrowLength, usedLength * 0.28f);
            float bodyLength = Mathf.Max(0.25f, usedLength - arrowLength);
            int bodySamples = Mathf.Clamp(
                Mathf.CeilToInt(bodyLength / TargetSampleSpacingM) + 1,
                MinBodySamples,
                MaxBodySamples);
            int totalSamples = bodySamples + ArrowSamples;

            _sampledPoints.Clear();
            _sampledOrientations.Clear();
            _sampledArcs.Clear();
            _sampledRights.Clear();

            int maxIdx = _simPositions.Count - 1;
            int cursor = 0;
            for (int s = 0; s < totalSamples; s++)
            {
                float targetArc = s < bodySamples
                    ? Mathf.Lerp(0f, bodyLength, s / (float)(bodySamples - 1))
                    : Mathf.Lerp(bodyLength, usedLength, (s - bodySamples + 1) / (float)ArrowSamples);

                while (cursor < maxIdx - 1 && _cumArc[cursor + 1] < targetArc)
                {
                    cursor++;
                }

                float segStart = _cumArc[cursor];
                float segEnd = _cumArc[cursor + 1];
                float segT = segEnd - segStart > 1e-5f
                    ? Mathf.Clamp01((targetArc - segStart) / (segEnd - segStart))
                    : 0f;

                Vector3 worldPos = Vector3.Lerp(_simPositions[cursor], _simPositions[cursor + 1], segT);
                Quaternion worldRot = Quaternion.Slerp(_simOrientations[cursor], _simOrientations[cursor + 1], segT);

                _sampledPoints.Add(worldPos - transform.position);
                _sampledOrientations.Add(worldRot);
                _sampledArcs.Add(targetArc);
            }

            for (int s = 0; s < totalSamples; s++)
            {
                int prevIdx = Mathf.Max(0, s - 1);
                int nextIdx = Mathf.Min(totalSamples - 1, s + 1);
                Vector3 tangent = _sampledPoints[nextIdx] - _sampledPoints[prevIdx];
                if (tangent.sqrMagnitude > 1e-8f)
                {
                    tangent.Normalize();
                }
                else
                {
                    tangent = Vector3.forward;
                }

                Vector3 discUp = (_sampledOrientations[s] * Vector3.up).normalized;
                Vector3 bankedRight = Vector3.Cross(discUp, tangent);

                if (bankedRight.sqrMagnitude <= 1e-6f)
                {
                    bankedRight = Vector3.Cross(Vector3.up, tangent);
                }

                if (bankedRight.sqrMagnitude <= 1e-6f)
                {
                    bankedRight = s > 0 ? _sampledRights[s - 1] : Vector3.right;
                }
                else
                {
                    bankedRight.Normalize();
                }

                if (s > 0 && Vector3.Dot(bankedRight, _sampledRights[s - 1]) < 0f)
                {
                    bankedRight = -bankedRight;
                }

                _sampledRights.Add(bankedRight);
            }

            BuildRibbonMesh(bodySamples, bodyLength, usedLength, landingGroundY);
        }

        private void BuildRibbonMesh(int bodySamples, float bodyLength, float usedLength, float landingGroundY)
        {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();

            int totalSamples = _sampledPoints.Count;
            if (totalSamples < 2)
            {
                _previewMesh.Clear();
                return;
            }

            float bodyEndHalfWidth = Mathf.Lerp(0.13f, 0.42f, Mathf.Clamp01(bodyLength / 115f));
            float arrowShoulderHalfWidth = bodyEndHalfWidth * 2.35f;

            for (int s = 0; s < totalSamples; s++)
            {
                float halfWidth;
                float alpha;

                if (s < bodySamples)
                {
                    float arcDist = _sampledArcs[s];
                    float distFactor = Mathf.Clamp01(arcDist / 115f);
                    halfWidth = Mathf.Lerp(0.13f, 0.42f, distFactor);
                    float fadeIn = Smooth01(0f, Mathf.Min(2.4f, usedLength * 0.2f), arcDist);
                    float u = arcDist / usedLength;
                    alpha = fadeIn * Mathf.Lerp(0.72f, 0.54f, u);
                }
                else
                {
                    float arrowT = (s - bodySamples + 1) / (float)ArrowSamples;
                    halfWidth = Mathf.Lerp(arrowShoulderHalfWidth, 0.0f, arrowT);
                    alpha = Mathf.Lerp(0.80f, 0.48f, arrowT);
                }

                Vector3 center = _sampledPoints[s];
                Vector3 right = _sampledRights[s];
                Color c = new Color(1f, 1f, 1f, alpha);

                _vertices.Add(center - right * halfWidth);
                _vertices.Add(center + right * halfWidth);
                _colors.Add(c);
                _colors.Add(c);
            }

            // Connect body segments cleanly (0 .. bodySamples - 2)
            for (int s = 0; s < bodySamples - 1; s++)
            {
                AddQuadTriangles(s * 2, (s + 1) * 2);
            }

            // Arrowhead starts at bodySamples - 1's position with flared shoulder width
            int arrowBaseStartVert = _vertices.Count;
            Vector3 shoulderCenter = _sampledPoints[bodySamples - 1];
            Vector3 shoulderRight = _sampledRights[bodySamples - 1];
            Color shoulderCol = new Color(1f, 1f, 1f, 0.80f);
            _vertices.Add(shoulderCenter - shoulderRight * arrowShoulderHalfWidth);
            _vertices.Add(shoulderCenter + shoulderRight * arrowShoulderHalfWidth);
            _colors.Add(shoulderCol);
            _colors.Add(shoulderCol);

            AddQuadTriangles(arrowBaseStartVert, bodySamples * 2);
            for (int s = bodySamples; s < totalSamples - 1; s++)
            {
                AddQuadTriangles(s * 2, (s + 1) * 2);
            }

            // Ground landing ring + center dot at touchdown
            Vector3 lastPt = _sampledPoints[totalSamples - 1];
            Vector3 ringCenter = new Vector3(
                lastPt.x,
                landingGroundY + LandingRingClearanceM - transform.position.y,
                lastPt.z);

            float landingFactor = Mathf.Clamp01(usedLength / 115f);
            float outerR = Mathf.Lerp(0.42f, 1.35f, landingFactor);
            float innerR = outerR * 0.68f;
            float dotR = outerR * 0.24f;

            int ringVertStart = _vertices.Count;
            Color ringColor = new Color(1f, 1f, 1f, 0.82f);
            for (int i = 0; i < LandingRingSegments; i++)
            {
                float angle = (i / (float)LandingRingSegments) * (Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                _vertices.Add(ringCenter + dir * innerR);
                _vertices.Add(ringCenter + dir * outerR);
                _colors.Add(ringColor);
                _colors.Add(ringColor);
            }

            for (int i = 0; i < LandingRingSegments; i++)
            {
                int next = (i + 1) % LandingRingSegments;
                AddQuadTriangles(ringVertStart + i * 2, ringVertStart + next * 2);
            }

            int dotCenterVert = _vertices.Count;
            Color dotColor = new Color(1f, 1f, 1f, 0.90f);
            _vertices.Add(ringCenter);
            _colors.Add(dotColor);

            int dotRimStart = _vertices.Count;
            for (int i = 0; i < LandingDotSegments; i++)
            {
                float angle = (i / (float)LandingDotSegments) * (Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                _vertices.Add(ringCenter + dir * dotR);
                _colors.Add(dotColor);
            }

            for (int i = 0; i < LandingDotSegments; i++)
            {
                int next = (i + 1) % LandingDotSegments;
                _triangles.Add(dotCenterVert);
                _triangles.Add(dotRimStart + i);
                _triangles.Add(dotRimStart + next);
            }

            _previewMesh.Clear();
            _previewMesh.SetVertices(_vertices);
            _previewMesh.SetColors(_colors);
            _previewMesh.SetTriangles(_triangles, 0);
            _previewMesh.RecalculateBounds();
        }

        private void AddQuadTriangles(int baseA, int baseB)
        {
            _triangles.Add(baseA + 0);
            _triangles.Add(baseA + 1);
            _triangles.Add(baseB + 0);

            _triangles.Add(baseA + 1);
            _triangles.Add(baseB + 1);
            _triangles.Add(baseB + 0);
        }

        private void EnsureComponents()
        {
            if (_meshFilter == null)
            {
                _meshFilter = GetComponent<MeshFilter>();
            }

            if (_meshRenderer == null)
            {
                _meshRenderer = GetComponent<MeshRenderer>();
            }

            if (_previewMesh == null)
            {
                _previewMesh = new Mesh
                {
                    name = "FlightPreviewRibbon",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _meshFilter.sharedMesh = _previewMesh;
            }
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

        private static float Smooth01(float edge0, float edge1, float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));
        }

        private static Vector3 ToUnity(SysVec3 v) => new Vector3(v.X, v.Y, v.Z);
        private static Quaternion ToUnity(SysQuat q) => new Quaternion(q.X, q.Y, q.Z, q.W);
    }
}
