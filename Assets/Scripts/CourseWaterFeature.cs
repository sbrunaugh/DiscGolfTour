using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiscGolfTour
{
    /// <summary>
    /// Generates and manages 3D stream-edge OB markers (white/red OB stakes + taut rope)
    /// and shoreline rocks/cobbles for holes with a <see cref="WaterLayoutConfig"/>.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CourseWaterFeature : MonoBehaviour
    {
        private const string GeneratedRootName = "_GeneratedWaterRoot";

        [Header("Materials")]
        [SerializeField] private Material obStakeWhiteMaterial;
        [SerializeField] private Material obStakeRedMaterial;
        [SerializeField] private Material shoreRockMaterial;

        [Header("Optional Swappable Prefab Overrides")]
        [SerializeField] private GameObject obStakePrefabOverride;
        [SerializeField] private GameObject shoreRockPrefabOverride;

        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private int _lastBuiltRevision = -1;

        private void OnEnable()
        {
            SyncHoleAndRebuildIfNeeded();
        }

        private void OnDisable()
        {
            ClearGenerated();
        }

        private void Update()
        {
            SyncHoleAndRebuildIfNeeded();
        }

        private void SyncHoleAndRebuildIfNeeded()
        {
            if (!Application.isPlaying)
            {
                ThrowTestController ctrl = FindAnyObjectByType<ThrowTestController>();
                if (ctrl != null && FairwayContour.ActiveHoleIndex != ctrl.ActiveHoleIndex)
                {
                    FairwayContour.SetActiveHole(ctrl.ActiveHoleIndex, forceRebuild: true);
                }
            }

            if (_lastBuiltRevision != FairwayContour.Revision)
            {
                RebuildForActiveHole();
            }
        }

        public void RebuildForActiveHole()
        {
            ClearGenerated();
            _lastBuiltRevision = FairwayContour.Revision;

            WaterLayoutConfig cfg = FairwayContour.ActiveHole.WaterLayout;
            if (cfg == null)
            {
                return;
            }

            GameObject root = new GameObject(GeneratedRootName)
            {
                hideFlags = HideFlags.DontSave
            };
            root.transform.SetParent(transform, false);

            var stakePositions = new List<Vector3>(96);
            var ropeLoops = new List<List<Vector3>>(4);

            // 1. Island OB ring
            if (cfg.HasIsland)
            {
                float rx = Mathf.Max(2f, cfg.IslandRadiiXZ.x - cfg.ObLineOffsetM);
                float rz = Mathf.Max(2f, cfg.IslandRadiiXZ.y - cfg.ObLineOffsetM);
                float approxCircumference = Mathf.PI * 2f * Mathf.Sqrt(0.5f * (rx * rx + rz * rz));
                int ringCount = Mathf.Max(12, Mathf.RoundToInt(approxCircumference / Mathf.Max(2.0f, cfg.ObStakeSpacingM)));

                var islandLoop = new List<Vector3>(ringCount);
                for (int i = 0; i < ringCount; i++)
                {
                    float angle = (i / (float)ringCount) * Mathf.PI * 2f;
                    float wx = cfg.IslandCenterXZ.x + Mathf.Cos(angle) * rx;
                    float wz = cfg.IslandCenterXZ.y + Mathf.Sin(angle) * rz;
                    Vector3 pos = new Vector3(wx, SampleGroundHeight(wx, wz), wz);
                    islandLoop.Add(pos);
                    stakePositions.Add(pos);
                }

                ropeLoops.Add(islandLoop);
            }

            // 2. Near-bank & far-bank OB polylines
            List<Vector2> nearRaw = SampleBankContour(cfg.BankObSpanMinX, cfg.BankObSpanMaxX, 1.2f, 15f, 72f, 1f, -cfg.ObLineOffsetM);
            List<Vector3> nearResampled = ResamplePolyline3D(nearRaw, cfg.ObStakeSpacingM);
            if (nearResampled.Count >= 2)
            {
                stakePositions.AddRange(nearResampled);
                ropeLoops.Add(nearResampled);
            }

            List<Vector2> farRaw = SampleBankContour(cfg.BankObSpanMinX, cfg.BankObSpanMaxX, 1.2f, 130f, 64f, -1f, -cfg.ObLineOffsetM);
            List<Vector3> farResampled = ResamplePolyline3D(farRaw, cfg.ObStakeSpacingM);
            if (farResampled.Count >= 2)
            {
                stakePositions.AddRange(farResampled);
                ropeLoops.Add(farResampled);
            }

            // 3. Build OB stakes
            if (obStakePrefabOverride != null)
            {
                for (int i = 0; i < stakePositions.Count; i++)
                {
                    GameObject inst = Instantiate(obStakePrefabOverride, stakePositions[i], Quaternion.identity, root.transform);
                    inst.name = $"OBStake_{i}";
                    SetHideFlagsRecursive(inst, HideFlags.DontSave);
                }
            }
            else if (stakePositions.Count > 0)
            {
                Mesh stakesMesh = BuildCombinedStakesMesh(stakePositions);
                _runtimeMeshes.Add(stakesMesh);

                GameObject stakesObj = new GameObject("OBStakes");
                stakesObj.transform.SetParent(root.transform, false);
                stakesObj.AddComponent<MeshFilter>().sharedMesh = stakesMesh;
                MeshRenderer mr = stakesObj.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { obStakeWhiteMaterial, obStakeRedMaterial };
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                stakesObj.hideFlags = HideFlags.DontSave;
            }

            // 4. Build taut OB rope connecting stakes
            if (ropeLoops.Count > 0)
            {
                Mesh ropeMesh = BuildCombinedRopeMesh(ropeLoops, cfg.HasIsland);
                if (ropeMesh != null)
                {
                    _runtimeMeshes.Add(ropeMesh);
                    GameObject ropeObj = new GameObject("OBRope");
                    ropeObj.transform.SetParent(root.transform, false);
                    ropeObj.AddComponent<MeshFilter>().sharedMesh = ropeMesh;
                    MeshRenderer ropeMr = ropeObj.AddComponent<MeshRenderer>();
                    ropeMr.sharedMaterial = obStakeWhiteMaterial;
                    ropeMr.shadowCastingMode = ShadowCastingMode.On;
                    ropeMr.receiveShadows = true;
                    ropeObj.hideFlags = HideFlags.DontSave;
                }
            }

            // 5. Build deterministic shoreline cobbles/rocks
            BuildShorelineRocks(root.transform, cfg);
        }

        public void ClearGenerated()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == GeneratedRootName)
                {
                    DestroyObjectSafe(child.gameObject);
                }
            }

            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                DestroyObjectSafe(_runtimeMeshes[i]);
            }

            _runtimeMeshes.Clear();
        }

        private static List<Vector2> SampleBankContour(
            float minX,
            float maxX,
            float xStep,
            float startZ,
            float endZ,
            float zDir,
            float targetWaterSd)
        {
            var pts = new List<Vector2>(96);
            float marchStep = 0.8f;

            for (float x = minX; x <= maxX + 0.01f; x += xStep)
            {
                float prevZ = startZ;
                float prevSd = FairwayContour.EvaluateWaterSignedDistance(x, prevZ);
                bool found = false;

                for (float z = startZ + zDir * marchStep;
                     zDir > 0f ? z <= endZ : z >= endZ;
                     z += zDir * marchStep)
                {
                    float sd = FairwayContour.EvaluateWaterSignedDistance(x, z);
                    if (prevSd < targetWaterSd && sd >= targetWaterSd)
                    {
                        float lo = prevZ;
                        float hi = z;
                        for (int it = 0; it < 10; it++)
                        {
                            float mid = 0.5f * (lo + hi);
                            if (FairwayContour.EvaluateWaterSignedDistance(x, mid) >= targetWaterSd)
                            {
                                hi = mid;
                            }
                            else
                            {
                                lo = mid;
                            }
                        }

                        pts.Add(new Vector2(x, 0.5f * (lo + hi)));
                        found = true;
                        break;
                    }

                    prevZ = z;
                    prevSd = sd;
                }

                if (!found && pts.Count > 0)
                {
                    break;
                }
            }

            return pts;
        }

        private static List<Vector3> ResamplePolyline3D(List<Vector2> raw, float spacing)
        {
            var result = new List<Vector3>(raw.Count);
            if (raw == null || raw.Count < 2)
            {
                return result;
            }

            float safeSpacing = Mathf.Max(2.0f, spacing);
            Vector2 last = raw[0];
            result.Add(new Vector3(last.x, SampleGroundHeight(last.x, last.y), last.y));
            float accum = 0f;

            for (int i = 1; i < raw.Count; i++)
            {
                Vector2 cur = raw[i];
                float segLen = Vector2.Distance(last, cur);
                if (accum + segLen >= safeSpacing)
                {
                    float t = (safeSpacing - accum) / Mathf.Max(1e-4f, segLen);
                    Vector2 p = Vector2.Lerp(last, cur, t);
                    result.Add(new Vector3(p.x, SampleGroundHeight(p.x, p.y), p.y));
                    accum = 0f;
                    last = p;
                    i--;
                    continue;
                }

                accum += segLen;
                last = cur;
            }

            return result;
        }

        private static Mesh BuildCombinedStakesMesh(List<Vector3> positions)
        {
            var verts = new List<Vector3>(positions.Count * 16);
            var norms = new List<Vector3>(positions.Count * 16);
            var whiteTris = new List<int>(positions.Count * 30);
            var redTris = new List<int>(positions.Count * 30);

            const float halfW = 0.028f;
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 p = positions[i];
                AddBox(verts, norms, whiteTris, p + new Vector3(0f, 0.19f, 0f), new Vector3(halfW, 0.25f, halfW));
                AddBox(verts, norms, redTris, p + new Vector3(0f, 0.51f, 0f), new Vector3(halfW * 1.04f, 0.07f, halfW * 1.04f));
            }

            Mesh mesh = new Mesh { name = "OBStakes_Combined" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(whiteTris, 0);
            mesh.SetTriangles(redTris, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCombinedRopeMesh(List<List<Vector3>> loops, bool firstLoopClosed)
        {
            var verts = new List<Vector3>(2048);
            var norms = new List<Vector3>(2048);
            var tris = new List<int>(4096);

            const int sides = 5;
            const int subSegs = 5;
            const float radius = 0.015f;
            const float ropeHeight = 0.17f;
            const float sag = 0.025f;

            for (int l = 0; l < loops.Count; l++)
            {
                List<Vector3> pts = loops[l];
                if (pts.Count < 2)
                {
                    continue;
                }

                bool closed = l == 0 && firstLoopClosed;
                int spanCount = closed ? pts.Count : pts.Count - 1;

                for (int s = 0; s < spanCount; s++)
                {
                    Vector3 a = pts[s] + Vector3.up * ropeHeight;
                    Vector3 b = pts[(s + 1) % pts.Count] + Vector3.up * ropeHeight;
                    Vector3 forward = b - a;
                    float len = forward.magnitude;
                    if (len < 0.05f)
                    {
                        continue;
                    }

                    Vector3 dir = forward / len;
                    Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                    Vector3 up = Vector3.Cross(dir, right).normalized;

                    int baseVert = verts.Count;
                    for (int k = 0; k <= subSegs; k++)
                    {
                        float t = k / (float)subSegs;
                        Vector3 center = Vector3.Lerp(a, b, t) - Vector3.up * (Mathf.Sin(t * Mathf.PI) * sag);
                        for (int c = 0; c < sides; c++)
                        {
                            float ang = (c / (float)sides) * Mathf.PI * 2f;
                            Vector3 n = right * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                            verts.Add(center + n * radius);
                            norms.Add(n);
                        }
                    }

                    for (int k = 0; k < subSegs; k++)
                    {
                        int r0 = baseVert + k * sides;
                        int r1 = baseVert + (k + 1) * sides;
                        for (int c = 0; c < sides; c++)
                        {
                            int cn = (c + 1) % sides;
                            tris.Add(r0 + c);
                            tris.Add(r1 + c);
                            tris.Add(r1 + cn);

                            tris.Add(r0 + c);
                            tris.Add(r1 + cn);
                            tris.Add(r0 + cn);
                        }
                    }
                }
            }

            if (verts.Count == 0)
            {
                return null;
            }

            Mesh mesh = new Mesh { name = "OBRope_Combined" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildShorelineRocks(Transform parent, WaterLayoutConfig cfg)
        {
            uint rng = unchecked((uint)cfg.DecorSeed * 747796405u + 2891336453u);
            var rockSpecs = new List<(Vector3 pos, float rx, float ry, float rz, float yaw)>(64);

            // Island shore cobbles
            if (cfg.HasIsland)
            {
                int count = 26;
                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f + NextRange(ref rng, -0.08f, 0.08f);
                    float rOff = NextRange(ref rng, -0.25f, 0.20f);
                    float wx = cfg.IslandCenterXZ.x + Mathf.Cos(ang) * (cfg.IslandRadiiXZ.x + rOff);
                    float wz = cfg.IslandCenterXZ.y + Mathf.Sin(ang) * (cfg.IslandRadiiXZ.y + rOff);
                    float s = NextRange(ref rng, 0.16f, 0.36f);
                    rockSpecs.Add((
                        new Vector3(wx, SampleGroundHeight(wx, wz) + s * 0.18f, wz),
                        s * NextRange(ref rng, 0.9f, 1.4f),
                        s * NextRange(ref rng, 0.45f, 0.72f),
                        s * NextRange(ref rng, 0.9f, 1.35f),
                        NextRange(ref rng, 0f, 360f)));
                }
            }

            // Near & far bank cobbles
            List<Vector2> nearShore = SampleBankContour(cfg.BankObSpanMinX, cfg.BankObSpanMaxX, 2.8f, 15f, 72f, 1f, 0.05f);
            AddBankRocks(nearShore, rockSpecs, ref rng);
            List<Vector2> farShore = SampleBankContour(cfg.BankObSpanMinX, cfg.BankObSpanMaxX, 2.8f, 130f, 64f, -1f, 0.05f);
            AddBankRocks(farShore, rockSpecs, ref rng);

            if (shoreRockPrefabOverride != null)
            {
                for (int i = 0; i < rockSpecs.Count; i++)
                {
                    var spec = rockSpecs[i];
                    GameObject inst = Instantiate(shoreRockPrefabOverride, spec.pos, Quaternion.Euler(0f, spec.yaw, 0f), parent);
                    inst.name = $"ShoreRock_{i}";
                    inst.transform.localScale = new Vector3(spec.rx, spec.ry, spec.rz);
                    SetHideFlagsRecursive(inst, HideFlags.DontSave);
                }

                return;
            }

            if (rockSpecs.Count == 0)
            {
                return;
            }

            var verts = new List<Vector3>(rockSpecs.Count * 14);
            var norms = new List<Vector3>(rockSpecs.Count * 14);
            var tris = new List<int>(rockSpecs.Count * 36);

            for (int i = 0; i < rockSpecs.Count; i++)
            {
                var spec = rockSpecs[i];
                AddOctaCobble(verts, norms, tris, spec.pos, new Vector3(spec.rx, spec.ry, spec.rz), spec.yaw);
            }

            Mesh rockMesh = new Mesh { name = "ShoreRocks_Combined" };
            rockMesh.SetVertices(verts);
            rockMesh.SetNormals(norms);
            rockMesh.SetTriangles(tris, 0);
            rockMesh.RecalculateNormals();
            rockMesh.RecalculateBounds();
            _runtimeMeshes.Add(rockMesh);

            GameObject rocksObj = new GameObject("ShoreRocks");
            rocksObj.transform.SetParent(parent, false);
            rocksObj.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            MeshRenderer mr = rocksObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = shoreRockMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            rocksObj.hideFlags = HideFlags.DontSave;
        }

        private static void AddBankRocks(
            List<Vector2> shore,
            List<(Vector3 pos, float rx, float ry, float rz, float yaw)> rockSpecs,
            ref uint rng)
        {
            for (int i = 0; i < shore.Count; i++)
            {
                if (Next01(ref rng) < 0.35f)
                {
                    continue;
                }

                Vector2 p = shore[i] + new Vector2(NextRange(ref rng, -0.55f, 0.55f), NextRange(ref rng, -0.35f, 0.35f));
                float s = NextRange(ref rng, 0.18f, 0.42f);
                rockSpecs.Add((
                    new Vector3(p.x, SampleGroundHeight(p.x, p.y) + s * 0.16f, p.y),
                    s * NextRange(ref rng, 0.9f, 1.45f),
                    s * NextRange(ref rng, 0.42f, 0.70f),
                    s * NextRange(ref rng, 0.85f, 1.35f),
                    NextRange(ref rng, 0f, 360f)));
            }
        }

        private static void AddBox(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 center, Vector3 halfExtents)
        {
            Vector3[] faceNormals =
            {
                Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down
            };
            Vector3[][] faceCorners =
            {
                new[] { new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, 1), new Vector3(-1, 1, 1) },
                new[] { new Vector3(1, -1, -1), new Vector3(-1, -1, -1), new Vector3(-1, 1, -1), new Vector3(1, 1, -1) },
                new[] { new Vector3(1, -1, 1), new Vector3(1, -1, -1), new Vector3(1, 1, -1), new Vector3(1, 1, 1) },
                new[] { new Vector3(-1, -1, -1), new Vector3(-1, -1, 1), new Vector3(-1, 1, 1), new Vector3(-1, 1, -1) },
                new[] { new Vector3(-1, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, -1), new Vector3(-1, 1, -1) },
                new[] { new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(1, -1, 1), new Vector3(-1, -1, 1) }
            };

            for (int f = 0; f < 6; f++)
            {
                int b = verts.Count;
                for (int c = 0; c < 4; c++)
                {
                    verts.Add(center + Vector3.Scale(faceCorners[f][c], halfExtents));
                    norms.Add(faceNormals[f]);
                }

                tris.Add(b);
                tris.Add(b + 2);
                tris.Add(b + 1);
                tris.Add(b);
                tris.Add(b + 3);
                tris.Add(b + 2);
            }
        }

        private static void AddOctaCobble(
            List<Vector3> verts,
            List<Vector3> norms,
            List<int> tris,
            Vector3 center,
            Vector3 radii,
            float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3[] localPts =
            {
                new Vector3(0f, 0.85f, 0f),
                new Vector3(1f, 0.10f, 0f),
                new Vector3(0.45f, 0.12f, 0.90f),
                new Vector3(-0.65f, 0.08f, 0.72f),
                new Vector3(-1f, 0.12f, -0.20f),
                new Vector3(-0.35f, 0.10f, -0.95f),
                new Vector3(0.60f, 0.08f, -0.78f),
                new Vector3(0f, -0.70f, 0f)
            };

            int baseIdx = verts.Count;
            for (int i = 0; i < localPts.Length; i++)
            {
                verts.Add(center + rot * Vector3.Scale(localPts[i], radii));
                norms.Add(Vector3.up);
            }

            const int ringLen = 6;
            for (int i = 0; i < ringLen; i++)
            {
                int a = baseIdx + 1 + i;
                int b = baseIdx + 1 + ((i + 1) % ringLen);
                tris.Add(baseIdx);
                tris.Add(b);
                tris.Add(a);

                tris.Add(baseIdx + 7);
                tris.Add(a);
                tris.Add(b);
            }
        }

        private static float SampleGroundHeight(float x, float z)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.GetPosition().y;
            }

            return 0f;
        }

        private static void SetHideFlagsRecursive(GameObject root, HideFlags flags)
        {
            root.hideFlags = flags;
            for (int i = 0; i < root.transform.childCount; i++)
            {
                SetHideFlagsRecursive(root.transform.GetChild(i).gameObject, flags);
            }
        }

        private static void DestroyObjectSafe(Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        private static float Next01(ref uint state)
        {
            unchecked
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static float NextRange(ref uint state, float min, float max)
        {
            return Mathf.Lerp(min, max, Next01(ref state));
        }
    }
}
