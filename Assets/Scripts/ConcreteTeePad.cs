using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Procedural concrete tee pad slab with beveled hand-troweled edges,
    /// subtle pour irregularity, control joints, and optional swappable prefab override.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class ConcreteTeePad : MonoBehaviour
    {
        [Header("Dimensions (meters)")]
        [SerializeField] private float width = 1.60f;
        [SerializeField] private float length = 3.40f;
        [SerializeField] private float topHeight = 0.015f;
        [SerializeField] private float embedDepth = 0.040f;
        [SerializeField] private float bevelWidth = 0.040f;

        [Header("Concrete Surface & Joints")]
        [SerializeField] private float edgeIrregularity = 0.0045f;
        [SerializeField] private float surfaceUndulation = 0.0012f;
        [SerializeField] private int controlJointCount = 2;
        [SerializeField] private float jointWidth = 0.012f;
        [SerializeField] private float jointDepth = 0.0035f;

        [Header("Rendering & Swappable Art")]
        [SerializeField] private Material concreteMaterial;
        [SerializeField] private GameObject customTeePadPrefab;

        private const string CustomVisualName = "CustomTeePadVisual";
        private Mesh _runtimeMesh;

        private void OnEnable()
        {
            EnsureVisual();
        }

        private void OnDestroy()
        {
            if (_runtimeMesh != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_runtimeMesh);
                }
                else
                {
                    DestroyImmediate(_runtimeMesh);
                }

                _runtimeMesh = null;
            }
        }

        public void ApplyMesh(Mesh mesh)
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf == null)
            {
                mf = gameObject.AddComponent<MeshFilter>();
            }

            mf.sharedMesh = mesh;
        }

        public void EnsureVisual()
        {
            RemoveColliders();

            if (gameObject.name != "TeePad")
            {
                GameObject legacyPad = GameObject.Find("TeePad");
                if (legacyPad != null)
                {
                    MeshRenderer legacyMr = legacyPad.GetComponent<MeshRenderer>();
                    if (legacyMr != null && legacyMr.enabled)
                    {
                        legacyMr.enabled = false;
                    }
                }
            }

            MeshRenderer mr = GetComponent<MeshRenderer>();
            MeshFilter mf = GetComponent<MeshFilter>();

            if (customTeePadPrefab != null)
            {
                if (mr != null)
                {
                    mr.enabled = false;
                }

                Transform existingCustom = transform.Find(CustomVisualName);
                if (existingCustom == null)
                {
                    GameObject instance = Instantiate(customTeePadPrefab, transform);
                    instance.name = CustomVisualName;
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                }

                return;
            }

            Transform staleCustom = transform.Find(CustomVisualName);
            if (staleCustom != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(staleCustom.gameObject);
                }
                else
                {
                    DestroyImmediate(staleCustom.gameObject);
                }
            }

            if (mr != null)
            {
                mr.enabled = true;
                if (concreteMaterial != null && mr.sharedMaterial != concreteMaterial)
                {
                    mr.sharedMaterial = concreteMaterial;
                }
            }

            if (mf != null && mf.sharedMesh == null)
            {
                if (_runtimeMesh == null)
                {
                    _runtimeMesh = BuildConcreteSlabMesh(
                        width,
                        length,
                        topHeight,
                        embedDepth,
                        bevelWidth,
                        edgeIrregularity,
                        surfaceUndulation,
                        controlJointCount,
                        jointWidth,
                        jointDepth);
                    _runtimeMesh.name = "ConcreteTeePad_Runtime";
                }

                mf.sharedMesh = _runtimeMesh;
            }
        }

        private void RemoveColliders()
        {
            Collider[] colliders = GetComponents<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                if (Application.isPlaying)
                {
                    Destroy(colliders[i]);
                }
                else
                {
                    DestroyImmediate(colliders[i]);
                }
            }
        }

        /// <summary>
        /// Builds a watertight concrete tee pad mesh centered at local (0, 0, 0)
        /// with top deck, control joints, rounded bevel lip, and buried skirt.
        /// Vertex color channels: R = baked AO, G = bevel/side mask, B = control-joint mask.
        /// </summary>
        public static Mesh BuildConcreteSlabMesh(
            float width,
            float length,
            float topHeight,
            float embedDepth,
            float bevelWidth,
            float edgeIrregularity,
            float surfaceUndulation,
            int controlJointCount,
            float jointWidth,
            float jointDepth)
        {
            width = Mathf.Max(0.4f, width);
            length = Mathf.Max(0.8f, length);
            topHeight = Mathf.Max(0.004f, topHeight);
            embedDepth = Mathf.Max(0.01f, embedDepth);
            bevelWidth = Mathf.Clamp(bevelWidth, 0.01f, 0.15f);
            jointWidth = Mathf.Clamp(jointWidth, 0.004f, 0.04f);
            jointDepth = Mathf.Clamp(jointDepth, 0f, topHeight * 0.6f);

            float halfW = width * 0.5f;
            float halfL = length * 0.5f;

            // Compute control joint Z positions (evenly dividing the pad into bays)
            float[] jointZs = Array.Empty<float>();
            if (controlJointCount > 0)
            {
                jointZs = new float[controlJointCount];
                for (int i = 0; i < controlJointCount; i++)
                {
                    float t = (i + 1f) / (controlJointCount + 1f);
                    jointZs[i] = Mathf.Lerp(-halfL, halfL, t);
                }
            }

            float[] xCoords = BuildXGrid(halfW, 26);
            float[] zCoords = BuildZGrid(halfL, 56, jointZs, jointWidth);

            int nx = xCoords.Length;
            int nz = zCoords.Length;

            var vertices = new List<Vector3>(nx * nz + (nx + nz) * 8);
            var uvs = new List<Vector2>(nx * nz + (nx + nz) * 8);
            var colors = new List<Color>(nx * nz + (nx + nz) * 8);
            var triangles = new List<int>((nx - 1) * (nz - 1) * 6 + (nx + nz) * 24);

            // 1. Top deck vertices
            for (int iz = 0; iz < nz; iz++)
            {
                float z = zCoords[iz];
                float jointMask = EvaluateJointMask(z, jointZs, jointWidth);

                for (int ix = 0; ix < nx; ix++)
                {
                    float x = xCoords[ix];
                    Vector2 wobble = EvaluateEdgeWobble(x, z, halfW, halfL, edgeIrregularity);
                    float px = x + wobble.x;
                    float pz = z + wobble.y;

                    float undul = EvaluateSurfaceUndulation(px, pz, surfaceUndulation);
                    float py = topHeight + undul - jointMask * jointDepth;

                    float u = (px + halfW) / width;
                    float v = (pz + halfL) / length;
                    float ao = Mathf.Lerp(1.0f, 0.42f, jointMask);

                    vertices.Add(new Vector3(px, py, pz));
                    uvs.Add(new Vector2(u, v));
                    colors.Add(new Color(ao, 0f, jointMask, 1f));
                }
            }

            for (int iz = 0; iz < nz - 1; iz++)
            {
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int v00 = iz * nx + ix;
                    int v10 = v00 + 1;
                    int v01 = v00 + nx;
                    int v11 = v01 + 1;

                    // +Y up winding in Unity (clockwise looking down -Y)
                    triangles.Add(v00);
                    triangles.Add(v01);
                    triangles.Add(v11);

                    triangles.Add(v00);
                    triangles.Add(v11);
                    triangles.Add(v10);
                }
            }

            // 2. Perimeter ring indices (CCW around pad when viewed from above:
            // front-to-back or starting at (-halfW, -halfL) -> +X -> +Z -> -X -> -Z)
            var ringBaseIndices = new List<int>((nx + nz) * 2);
            var ringNormalsXZ = new List<Vector2>((nx + nz) * 2);

            // Bottom edge (z = -halfL, x from -halfW to +halfW)
            for (int ix = 0; ix < nx; ix++)
            {
                ringBaseIndices.Add(ix);
                ringNormalsXZ.Add(ix == 0 ? new Vector2(-1f, -1f).normalized :
                                  ix == nx - 1 ? new Vector2(1f, -1f).normalized :
                                  new Vector2(0f, -1f));
            }

            // Right edge (x = +halfW, z from second row to +halfL)
            for (int iz = 1; iz < nz; iz++)
            {
                ringBaseIndices.Add(iz * nx + (nx - 1));
                ringNormalsXZ.Add(iz == nz - 1 ? new Vector2(1f, 1f).normalized : new Vector2(1f, 0f));
            }

            // Top edge (z = +halfL, x from nx-2 down to 0)
            for (int ix = nx - 2; ix >= 0; ix--)
            {
                ringBaseIndices.Add((nz - 1) * nx + ix);
                ringNormalsXZ.Add(ix == 0 ? new Vector2(-1f, 1f).normalized : new Vector2(0f, 1f));
            }

            // Left edge (x = -halfW, z from nz-2 down to 1)
            for (int iz = nz - 2; iz >= 1; iz--)
            {
                ringBaseIndices.Add(iz * nx);
                ringNormalsXZ.Add(new Vector2(-1f, 0f));
            }

            int ringCount = ringBaseIndices.Count;

            // Three concentric outer rings:
            // Ring 0: top deck edge (already in vertices)
            // Ring 1: rounded outer bevel lip
            // Ring 2: lower bevel shoulder (at turf level)
            // Ring 3: buried skirt bottom (embedded below ground)
            float[] ringOutsets =
            {
                bevelWidth * 0.50f,
                bevelWidth,
                bevelWidth + 0.008f
            };
            float[] ringHeights =
            {
                topHeight - 0.0035f,
                0.0035f,
                -embedDepth
            };
            float[] ringAo = { 0.88f, 0.72f, 0.55f };
            float[] ringBevel = { 0.55f, 0.92f, 1.00f };

            int[] prevRingStart = ringBaseIndices.ToArray();

            for (int r = 0; r < 3; r++)
            {
                int currentRingStart = vertices.Count;
                float outset = ringOutsets[r];
                float targetY = ringHeights[r];

                for (int i = 0; i < ringCount; i++)
                {
                    Vector3 basePos = vertices[ringBaseIndices[i]];
                    Color baseCol = colors[ringBaseIndices[i]];
                    Vector2 outDir = ringNormalsXZ[i];

                    float px = basePos.x + outDir.x * outset;
                    float pz = basePos.z + outDir.y * outset;
                    float py = r == 0 ? Mathf.Min(targetY, basePos.y - 0.002f) : targetY;

                    float u = (px + halfW) / width;
                    float v = (pz + halfL) / length;

                    vertices.Add(new Vector3(px, py, pz));
                    uvs.Add(new Vector2(u, v));
                    colors.Add(new Color(ringAo[r] * baseCol.r, ringBevel[r], baseCol.b * (r == 0 ? 0.4f : 0f), 1f));
                }

                for (int i = 0; i < ringCount; i++)
                {
                    int next = (i + 1) % ringCount;
                    int a = prevRingStart[i];
                    int b = prevRingStart[next];
                    int c = currentRingStart + next;
                    int d = currentRingStart + i;

                    // Outward-facing quad winding
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);

                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(d);
                }

                for (int i = 0; i < ringCount; i++)
                {
                    prevRingStart[i] = currentRingStart + i;
                }
            }

            Mesh mesh = new Mesh
            {
                name = "ConcreteTeePad"
            };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float[] BuildXGrid(float halfW, int segments)
        {
            float[] coords = new float[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                coords[i] = Mathf.Lerp(-halfW, halfW, i / (float)segments);
            }

            return coords;
        }

        private static float[] BuildZGrid(float halfL, int baseSegments, float[] jointZs, float jointWidth)
        {
            var points = new List<float>(baseSegments + 1 + jointZs.Length * 3);
            for (int i = 0; i <= baseSegments; i++)
            {
                points.Add(Mathf.Lerp(-halfL, halfL, i / (float)baseSegments));
            }

            float halfJoint = jointWidth * 0.5f;
            for (int i = 0; i < jointZs.Length; i++)
            {
                float jz = jointZs[i];
                points.Add(jz - halfJoint);
                points.Add(jz);
                points.Add(jz + halfJoint);
            }

            points.Sort();

            // Deduplicate nearly coincident Z rows so zero-area triangles are never generated
            var merged = new List<float>(points.Count);
            const float minSpacing = 0.0025f;
            for (int i = 0; i < points.Count; i++)
            {
                if (merged.Count == 0 || points[i] - merged[merged.Count - 1] >= minSpacing)
                {
                    merged.Add(points[i]);
                }
                else if (IsJointKeyRow(points[i], jointZs, halfJoint))
                {
                    merged[merged.Count - 1] = points[i];
                }
            }

            return merged.ToArray();
        }

        private static bool IsJointKeyRow(float z, float[] jointZs, float halfJoint)
        {
            for (int i = 0; i < jointZs.Length; i++)
            {
                float d = Mathf.Abs(z - jointZs[i]);
                if (d < 0.0005f || Mathf.Abs(d - halfJoint) < 0.0005f)
                {
                    return true;
                }
            }

            return false;
        }

        private static float EvaluateJointMask(float z, float[] jointZs, float jointWidth)
        {
            float halfJoint = jointWidth * 0.5f;
            float maxMask = 0f;
            for (int i = 0; i < jointZs.Length; i++)
            {
                float d = Mathf.Abs(z - jointZs[i]);
                if (d < halfJoint)
                {
                    float m = 1f - (d / halfJoint);
                    if (m > maxMask)
                    {
                        maxMask = m;
                    }
                }
            }

            return maxMask;
        }

        private static Vector2 EvaluateEdgeWobble(float x, float z, float halfW, float halfL, float amplitude)
        {
            if (amplitude <= 1e-6f)
            {
                return Vector2.zero;
            }

            float edgeFactorX = Mathf.SmoothStep(0.65f, 1.0f, Mathf.Abs(x) / halfW);
            float edgeFactorZ = Mathf.SmoothStep(0.65f, 1.0f, Mathf.Abs(z) / halfL);

            float wx = (SmoothNoise1D(z * 3.1f + 11.7f) - 0.5f) * 2.0f * amplitude * edgeFactorX;
            float wz = (SmoothNoise1D(x * 3.7f - 5.3f) - 0.5f) * 2.0f * amplitude * edgeFactorZ;
            return new Vector2(wx, wz);
        }

        private static float EvaluateSurfaceUndulation(float x, float z, float amplitude)
        {
            if (amplitude <= 1e-6f)
            {
                return 0f;
            }

            // Keep golfer stance center very flat; allow subtle hand-screeded variation elsewhere
            float centerDamp = Mathf.SmoothStep(0.15f, 0.85f, Mathf.Sqrt(x * x + z * z));
            float wave = Mathf.Sin(x * 2.6f + 0.7f) * Mathf.Cos(z * 1.9f - 0.4f);
            return wave * amplitude * centerDamp;
        }

        private static float SmoothNoise1D(float t)
        {
            int i0 = Mathf.FloorToInt(t);
            float f = t - i0;
            float u = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash1D(i0), Hash1D(i0 + 1), u);
        }

        private static float Hash1D(int n)
        {
            float s = Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }
    }
}
