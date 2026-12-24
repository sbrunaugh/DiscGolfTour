using System.Collections.Generic;
using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Generates collision-ready 3D Pine and Hardwood tree archetypes with separate Wood and
    /// Foliage meshes plus Trunk, Branch, and Foliage collider descriptors.
    /// </summary>
    public static class ProceduralTreeBuilder
    {
        public struct OrientedCapsuleSpec
        {
            public Vector3 Start;
            public Vector3 End;
            public float Radius;
        }

        public struct SphereSpec
        {
            public Vector3 Center;
            public float Radius;
        }

        public sealed class TreeArchetype
        {
            public Mesh WoodMesh;
            public Mesh FoliageMesh;
            public TreeSpecies Species;
            public float TrunkHeight;
            public float TrunkRadius;
            public List<OrientedCapsuleSpec> BranchColliders;
            public List<SphereSpec> FoliageColliders;
            public float CanopyRadius;
        }

        private struct SeededRng
        {
            private uint _state;

            public SeededRng(int seed)
            {
                unchecked
                {
                    _state = (uint)seed * 747796405u + 2891336453u;
                    if (_state == 0u)
                    {
                        _state = 0x9E3779B9u;
                    }
                }
            }

            public float Next01()
            {
                unchecked
                {
                    uint x = _state;
                    x ^= x << 13;
                    x ^= x >> 17;
                    x ^= x << 5;
                    _state = x;
                    return (x & 0x00FFFFFFu) / 16777215f;
                }
            }

            public float Range(float min, float max)
            {
                return Mathf.Lerp(min, max, Next01());
            }
        }

        private sealed class MeshAccumulator
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(1024);
            public readonly List<Vector3> Normals = new List<Vector3>(1024);
            public readonly List<Vector2> UVs = new List<Vector2>(1024);
            public readonly List<Color> Colors = new List<Color>(1024);
            public readonly List<int> Triangles = new List<int>(2048);

            public Mesh ToMesh(string meshName)
            {
                Mesh mesh = new Mesh
                {
                    name = meshName,
                    hideFlags = HideFlags.HideAndDontSave
                };
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, UVs);
                mesh.SetColors(Colors);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static TreeArchetype BuildArchetype(TreeSpecies species, int variantSeed)
        {
            return species == TreeSpecies.Pine
                ? BuildPine(variantSeed)
                : BuildHardwood(variantSeed);
        }

        private static TreeArchetype BuildPine(int variantSeed)
        {
            SeededRng rng = new SeededRng(variantSeed * 9173 + 17);
            MeshAccumulator wood = new MeshAccumulator();
            MeshAccumulator foliage = new MeshAccumulator();

            float totalHeight = rng.Range(13.0f, 16.0f);
            float baseRadius = rng.Range(0.28f, 0.33f);
            float treeTint = rng.Next01();

            // 1. Tapered pine trunk (9 rings, subtle organic wander)
            const int trunkRings = 9;
            Vector3[] trunkSpine = new Vector3[trunkRings];
            float[] trunkRadii = new float[trunkRings];
            float leanX = rng.Range(-0.18f, 0.18f);
            float leanZ = rng.Range(-0.18f, 0.18f);

            for (int i = 0; i < trunkRings; i++)
            {
                float t = i / (float)(trunkRings - 1);
                float y = t * totalHeight * 0.96f;
                float wanderX = Mathf.Sin(t * Mathf.PI * 1.6f + variantSeed) * 0.10f + leanX * t;
                float wanderZ = Mathf.Cos(t * Mathf.PI * 1.3f + variantSeed * 0.7f) * 0.10f + leanZ * t;
                trunkSpine[i] = new Vector3(wanderX, y, wanderZ);
                trunkRadii[i] = Mathf.Lerp(baseRadius, 0.04f, Mathf.Pow(t, 0.75f));
            }

            AppendTaperedTube(wood, trunkSpine, trunkRadii, sides: 9, speciesVal: 0f, aoStart: 0.55f, aoEnd: 0.85f, rootFluting: true);

            // 2. Three short exposed lower deadwood stub limbs (y = 2.0m .. 3.3m)
            List<OrientedCapsuleSpec> branchCapsules = new List<OrientedCapsuleSpec>(4);
            for (int s = 0; s < 3; s++)
            {
                float stubY = rng.Range(2.0f, 3.3f);
                float yaw = (s * 120f + rng.Range(-25f, 25f)) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(yaw), rng.Range(-0.12f, 0.18f), Mathf.Sin(yaw)).normalized;
                float len = rng.Range(0.8f, 1.2f);
                Vector3 p0 = SampleSpine(trunkSpine, stubY / (totalHeight * 0.96f));
                Vector3 p1 = p0 + dir * (len * 0.55f) + Vector3.up * 0.06f;
                Vector3 p2 = p0 + dir * len;

                AppendTaperedTube(
                    wood,
                    new[] { p0, p1, p2 },
                    new[] { 0.065f, 0.045f, 0.018f },
                    sides: 5,
                    speciesVal: 0f,
                    aoStart: 0.45f,
                    aoEnd: 0.72f,
                    rootFluting: false);

                branchCapsules.Add(new OrientedCapsuleSpec
                {
                    Start = p0,
                    End = p2,
                    Radius = 0.07f
                });
            }

            // 3. Thirteen tiered bough whorls x 8 arched drooping needle plumes for lush evergreen silhouette
            const int whorlCount = 13;
            const int plumesPerWhorl = 8;
            Vector3 crownCenter = new Vector3(leanX * 0.6f, totalHeight * 0.60f, leanZ * 0.6f);

            for (int w = 0; w < whorlCount; w++)
            {
                float wt = w / (float)(whorlCount - 1);
                float whorlY = Mathf.Lerp(0.26f * totalHeight, 0.94f * totalHeight, wt);
                float maxLen = Mathf.Lerp(2.85f, 0.62f, Mathf.Pow(wt, 0.88f));
                float maxWidth = Mathf.Lerp(1.35f, 0.42f, wt);
                float whorlYawOffset = w * 0.43f;

                Vector3 centerAtWhorl = SampleSpine(trunkSpine, whorlY / (totalHeight * 0.96f));

                for (int p = 0; p < plumesPerWhorl; p++)
                {
                    float yaw = whorlYawOffset + (p / (float)plumesPerWhorl) * Mathf.PI * 2f + rng.Range(-0.14f, 0.14f);
                    float len = maxLen * rng.Range(0.86f, 1.14f);
                    float width = maxWidth * rng.Range(0.88f, 1.15f);
                    float droop = Mathf.Lerp(0.75f, 0.22f, wt) * rng.Range(0.85f, 1.15f);

                    Vector3 radialDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    AppendPineBoughPlume(
                        foliage,
                        centerAtWhorl,
                        radialDir,
                        crownCenter,
                        length: len,
                        halfWidth: width * 0.5f,
                        droopMeters: droop,
                        treeTint: treeTint);
                }
            }

            // 4. Pointed top leader spire (0.91*H .. 1.03*H)
            Vector3 spireBase = SampleSpine(trunkSpine, 0.92f);
            for (int p = 0; p < 5; p++)
            {
                float yaw = p * (Mathf.PI * 2f / 5f) + 0.3f;
                Vector3 radialDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                AppendPineLeaderFin(foliage, spireBase, radialDir, crownCenter, totalHeight * 0.14f, 0.52f, treeTint);
            }

            // 5. Three stacked crown foliage spheres for trigger collider volume
            List<SphereSpec> foliageSpheres = new List<SphereSpec>
            {
                new SphereSpec { Center = new Vector3(leanX * 0.4f, totalHeight * 0.38f, leanZ * 0.4f), Radius = 2.18f },
                new SphereSpec { Center = new Vector3(leanX * 0.6f, totalHeight * 0.58f, leanZ * 0.6f), Radius = 1.62f },
                new SphereSpec { Center = new Vector3(leanX * 0.8f, totalHeight * 0.80f, leanZ * 0.8f), Radius = 1.00f }
            };

            return new TreeArchetype
            {
                WoodMesh = wood.ToMesh($"Pine_Wood_{variantSeed}"),
                FoliageMesh = foliage.ToMesh($"Pine_Foliage_{variantSeed}"),
                Species = TreeSpecies.Pine,
                TrunkHeight = totalHeight * 0.92f,
                TrunkRadius = baseRadius * 0.72f,
                BranchColliders = branchCapsules,
                FoliageColliders = foliageSpheres,
                CanopyRadius = 2.8f
            };
        }

        private static TreeArchetype BuildHardwood(int variantSeed)
        {
            SeededRng rng = new SeededRng(variantSeed * 6547 + 41);
            MeshAccumulator wood = new MeshAccumulator();
            MeshAccumulator foliage = new MeshAccumulator();

            float totalHeight = rng.Range(10.0f, 13.0f);
            float baseRadius = rng.Range(0.30f, 0.36f);
            float forkY = totalHeight * 0.31f;
            float forkRadius = baseRadius * 0.64f;
            float treeTint = rng.Next01();

            // 1. Sturdy flared trunk up to main fork
            const int trunkRings = 6;
            Vector3[] trunkSpine = new Vector3[trunkRings];
            float[] trunkRadii = new float[trunkRings];
            float trunkTopX = rng.Range(-0.15f, 0.15f);
            float trunkTopZ = rng.Range(-0.15f, 0.15f);

            for (int i = 0; i < trunkRings; i++)
            {
                float t = i / (float)(trunkRings - 1);
                trunkSpine[i] = new Vector3(trunkTopX * t, t * forkY, trunkTopZ * t);
                trunkRadii[i] = Mathf.Lerp(baseRadius, forkRadius, Mathf.Pow(t, 0.70f));
            }

            AppendTaperedTube(wood, trunkSpine, trunkRadii, sides: 10, speciesVal: 1f, aoStart: 0.52f, aoEnd: 0.80f, rootFluting: true);
            Vector3 forkOrigin = trunkSpine[trunkRings - 1];

            // 2. Four spreading primary limbs, each spawning 2 secondary branches
            List<OrientedCapsuleSpec> branchCapsules = new List<OrientedCapsuleSpec>(4);
            List<Vector3> clusterCenters = new List<Vector3>(17);
            Vector3 crownCenter = new Vector3(trunkTopX, totalHeight * 0.64f, trunkTopZ);

            for (int p = 0; p < 4; p++)
            {
                float yaw = (p * 90f + rng.Range(-22f, 22f)) * Mathf.Deg2Rad;
                float tiltFromUp = rng.Range(34f, 52f) * Mathf.Deg2Rad;
                Vector3 primaryDir = new Vector3(
                    Mathf.Sin(tiltFromUp) * Mathf.Cos(yaw),
                    Mathf.Cos(tiltFromUp),
                    Mathf.Sin(tiltFromUp) * Mathf.Sin(yaw)).normalized;

                float primaryLen = rng.Range(2.7f, 3.6f);
                const int pRings = 5;
                Vector3[] pSpine = new Vector3[pRings];
                float[] pRadii = new float[pRings];
                for (int i = 0; i < pRings; i++)
                {
                    float t = i / (float)(pRings - 1);
                    Vector3 curveLift = Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.25f);
                    pSpine[i] = forkOrigin + primaryDir * (primaryLen * t) + curveLift;
                    pRadii[i] = Mathf.Lerp(forkRadius * 0.68f, 0.085f, t);
                }

                AppendTaperedTube(wood, pSpine, pRadii, sides: 7, speciesVal: 1f, aoStart: 0.72f, aoEnd: 0.90f, rootFluting: false);

                branchCapsules.Add(new OrientedCapsuleSpec
                {
                    Start = forkOrigin,
                    End = pSpine[pRings - 1],
                    Radius = forkRadius * 0.55f
                });

                // Mid-limb cluster center
                clusterCenters.Add(pSpine[2] + Vector3.up * 0.65f);

                Vector3 limbStart = pSpine[pRings - 2];
                for (int s = 0; s < 2; s++)
                {
                    float subYaw = yaw + (s == 0 ? -0.58f : 0.58f) + rng.Range(-0.18f, 0.18f);
                    float subTilt = Mathf.Clamp(tiltFromUp + rng.Range(-0.18f, 0.22f), 0.25f, 1.05f);
                    Vector3 subDir = new Vector3(
                        Mathf.Sin(subTilt) * Mathf.Cos(subYaw),
                        Mathf.Cos(subTilt),
                        Mathf.Sin(subTilt) * Mathf.Sin(subYaw)).normalized;
                    float subLen = rng.Range(1.6f, 2.3f);

                    Vector3 s0 = limbStart;
                    Vector3 s1 = s0 + subDir * (subLen * 0.55f) + Vector3.up * 0.12f;
                    Vector3 s2 = s0 + subDir * subLen;

                    AppendTaperedTube(
                        wood,
                        new[] { s0, s1, s2 },
                        new[] { 0.095f, 0.060f, 0.025f },
                        sides: 5,
                        speciesVal: 1f,
                        aoStart: 0.80f,
                        aoEnd: 0.95f,
                        rootFluting: false);

                    clusterCenters.Add(s2);
                }
            }

            // Add 5 upper/central canopy clusters to round out the crown (total 17 clusters)
            clusterCenters.Add(crownCenter + new Vector3(0f, totalHeight * 0.24f, 0f));
            clusterCenters.Add(crownCenter + new Vector3(0.95f, totalHeight * 0.14f, 0.75f));
            clusterCenters.Add(crownCenter + new Vector3(-0.95f, totalHeight * 0.14f, -0.75f));
            clusterCenters.Add(crownCenter + new Vector3(-0.75f, totalHeight * 0.16f, 0.95f));
            clusterCenters.Add(crownCenter + new Vector3(0.75f, totalHeight * 0.16f, -0.95f));

            // 3. Generate organic displaced icosphere foliage clusters
            for (int c = 0; c < clusterCenters.Count; c++)
            {
                float radius = rng.Range(1.20f, 1.65f);
                AppendLeafCluster(foliage, clusterCenters[c], crownCenter, radius, scaleY: 0.68f, seed: variantSeed * 131 + c * 29, treeTint: treeTint);
            }

            // 4. Five foliage trigger spheres covering crown breadth
            List<SphereSpec> foliageSpheres = new List<SphereSpec>
            {
                new SphereSpec { Center = crownCenter + Vector3.up * (totalHeight * 0.12f), Radius = 2.10f },
                new SphereSpec { Center = crownCenter + new Vector3(1.40f, 0f, 0f), Radius = 1.52f },
                new SphereSpec { Center = crownCenter + new Vector3(-1.40f, 0f, 0f), Radius = 1.52f },
                new SphereSpec { Center = crownCenter + new Vector3(0f, 0f, 1.40f), Radius = 1.52f },
                new SphereSpec { Center = crownCenter + new Vector3(0f, 0f, -1.40f), Radius = 1.52f }
            };

            return new TreeArchetype
            {
                WoodMesh = wood.ToMesh($"Hardwood_Wood_{variantSeed}"),
                FoliageMesh = foliage.ToMesh($"Hardwood_Foliage_{variantSeed}"),
                Species = TreeSpecies.Hardwood,
                TrunkHeight = forkY + 0.4f,
                TrunkRadius = baseRadius * 0.80f,
                BranchColliders = branchCapsules,
                FoliageColliders = foliageSpheres,
                CanopyRadius = 3.6f
            };
        }

        private static Vector3 SampleSpine(Vector3[] spine, float t)
        {
            t = Mathf.Clamp01(t);
            float fIdx = t * (spine.Length - 1);
            int i0 = Mathf.FloorToInt(fIdx);
            int i1 = Mathf.Min(i0 + 1, spine.Length - 1);
            return Vector3.Lerp(spine[i0], spine[i1], fIdx - i0);
        }

        private static void AppendTaperedTube(
            MeshAccumulator acc,
            Vector3[] spine,
            float[] radii,
            int sides,
            float speciesVal,
            float aoStart,
            float aoEnd,
            bool rootFluting)
        {
            int ringStride = sides + 1;
            int baseVert = acc.Vertices.Count;
            float arcLen = 0f;

            Vector3 prevTangent = Vector3.up;
            Vector3 right = Vector3.right;

            for (int r = 0; r < spine.Length; r++)
            {
                Vector3 pos = spine[r];
                Vector3 tangent;
                if (r == 0)
                {
                    tangent = (spine[1] - spine[0]).normalized;
                }
                else
                {
                    arcLen += Vector3.Distance(spine[r], spine[r - 1]);
                    tangent = r < spine.Length - 1
                        ? (spine[r + 1] - spine[r - 1]).normalized
                        : (spine[r] - spine[r - 1]).normalized;
                }

                if (tangent.sqrMagnitude < 1e-6f)
                {
                    tangent = prevTangent;
                }

                if (r == 0)
                {
                    Vector3 refAxis = Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.forward;
                    right = Vector3.Cross(refAxis, tangent).normalized;
                }
                else
                {
                    Quaternion deltaRot = Quaternion.FromToRotation(prevTangent, tangent);
                    right = (deltaRot * right).normalized;
                }

                prevTangent = tangent;
                Vector3 forward = Vector3.Cross(tangent, right).normalized;

                float rt = r / (float)(spine.Length - 1);
                float ao = Mathf.Lerp(aoStart, aoEnd, rt);
                float rootWeight = rootFluting ? Mathf.Clamp01(1f - rt * 3.5f) : 0f;

                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float angle = u * Mathf.PI * 2f;
                    Vector3 radial = Mathf.Cos(angle) * right + Mathf.Sin(angle) * forward;

                    float fluteMul = 1f + 0.14f * Mathf.Sin(angle * 5f) * rootWeight;
                    float rad = radii[r] * fluteMul;

                    acc.Vertices.Add(pos + radial * rad);
                    acc.Normals.Add(radial.normalized);
                    acc.UVs.Add(new Vector2(u, arcLen));
                    acc.Colors.Add(new Color(ao, speciesVal, pos.y, 1f));
                }
            }

            for (int r = 0; r < spine.Length - 1; r++)
            {
                int row0 = baseVert + r * ringStride;
                int row1 = row0 + ringStride;

                for (int s = 0; s < sides; s++)
                {
                    int a = row0 + s;
                    int b = row0 + s + 1;
                    int c = row1 + s;
                    int d = row1 + s + 1;

                    acc.Triangles.Add(a);
                    acc.Triangles.Add(c);
                    acc.Triangles.Add(b);

                    acc.Triangles.Add(b);
                    acc.Triangles.Add(c);
                    acc.Triangles.Add(d);
                }
            }
        }

        private static void AppendPineBoughPlume(
            MeshAccumulator acc,
            Vector3 origin,
            Vector3 radialDir,
            Vector3 crownCenter,
            float length,
            float halfWidth,
            float droopMeters,
            float treeTint)
        {
            Vector3 side = new Vector3(-radialDir.z, 0f, radialDir.x);
            const int stations = 4; // 0, 1, 2, 3 -> 4 verts per station except tip
            int baseVert = acc.Vertices.Count;

            for (int st = 0; st < stations; st++)
            {
                float t = st / (float)stations;
                float dist = length * t;
                float yOffset = -droopMeters * (t * t) + (t > 0.65f ? 0.08f * ((t - 0.65f) / 0.35f) : 0f);
                Vector3 center = origin + radialDir * dist + Vector3.up * yOffset;

                float widthProfile = Mathf.Sin(Mathf.Lerp(0.18f, 0.92f, t) * Mathf.PI);
                float hw = halfWidth * widthProfile;
                float thickness = halfWidth * 0.48f * (1f - t * 0.55f);

                float ao = Mathf.Lerp(0.42f, 0.96f, t);
                float flutter = 0.12f + 0.88f * t;

                Vector3[] diamond =
                {
                    center + Vector3.up * thickness,          // 0 top ridge
                    center + side * hw - Vector3.up * (thickness * 0.2f), // 1 right edge
                    center - Vector3.up * (thickness * 0.85f), // 2 bottom ridge
                    center - side * hw - Vector3.up * (thickness * 0.2f)  // 3 left edge
                };

                Vector3[] localNorms =
                {
                    Vector3.up,
                    side,
                    Vector3.down,
                    -side
                };

                for (int k = 0; k < 4; k++)
                {
                    Vector3 vPos = diamond[k];
                    Vector3 outNorm = (vPos - crownCenter).normalized;
                    Vector3 blendedNorm = Vector3.Lerp(localNorms[k], outNorm, 0.55f).normalized;

                    acc.Vertices.Add(vPos);
                    acc.Normals.Add(blendedNorm);
                    acc.UVs.Add(new Vector2(0f, treeTint));
                    acc.Colors.Add(new Color(k == 2 ? ao * 0.78f : ao, t, flutter, 1f));
                }
            }

            // Tip vertex
            Vector3 tipPos = origin + radialDir * length + Vector3.up * (-droopMeters + 0.08f);
            Vector3 tipNorm = Vector3.Lerp(radialDir + Vector3.up * 0.35f, (tipPos - crownCenter).normalized, 0.6f).normalized;
            int tipVert = acc.Vertices.Count;
            acc.Vertices.Add(tipPos);
            acc.Normals.Add(tipNorm);
            acc.UVs.Add(new Vector2(0f, treeTint));
            acc.Colors.Add(new Color(1.0f, 1.0f, 1.0f, 1f));

            for (int st = 0; st < stations - 1; st++)
            {
                int r0 = baseVert + st * 4;
                int r1 = r0 + 4;
                for (int k = 0; k < 4; k++)
                {
                    int kNext = (k + 1) % 4;
                    acc.Triangles.Add(r0 + k);
                    acc.Triangles.Add(r0 + kNext);
                    acc.Triangles.Add(r1 + k);

                    acc.Triangles.Add(r0 + kNext);
                    acc.Triangles.Add(r1 + kNext);
                    acc.Triangles.Add(r1 + k);
                }
            }

            int lastRing = baseVert + (stations - 1) * 4;
            for (int k = 0; k < 4; k++)
            {
                int kNext = (k + 1) % 4;
                acc.Triangles.Add(lastRing + k);
                acc.Triangles.Add(lastRing + kNext);
                acc.Triangles.Add(tipVert);
            }
        }

        private static void AppendPineLeaderFin(
            MeshAccumulator acc,
            Vector3 basePos,
            Vector3 radialDir,
            Vector3 crownCenter,
            float height,
            float baseHalfWidth,
            float treeTint)
        {
            Vector3 side = new Vector3(-radialDir.z, 0f, radialDir.x);
            int start = acc.Vertices.Count;

            Vector3 v0 = basePos + radialDir * (baseHalfWidth * 0.9f) + side * (baseHalfWidth * 0.35f);
            Vector3 v1 = basePos + radialDir * (baseHalfWidth * 0.9f) - side * (baseHalfWidth * 0.35f);
            Vector3 v2 = basePos + Vector3.up * height;

            Vector3 norm = Vector3.Lerp(radialDir, (v2 - crownCenter).normalized, 0.5f).normalized;
            acc.Vertices.Add(v0);
            acc.Vertices.Add(v1);
            acc.Vertices.Add(v2);

            acc.Normals.Add(norm);
            acc.Normals.Add(norm);
            acc.Normals.Add(Vector3.up);

            acc.UVs.Add(new Vector2(0f, treeTint));
            acc.UVs.Add(new Vector2(0f, treeTint));
            acc.UVs.Add(new Vector2(0f, treeTint));

            acc.Colors.Add(new Color(0.75f, 0.5f, 0.4f, 1f));
            acc.Colors.Add(new Color(0.75f, 0.5f, 0.4f, 1f));
            acc.Colors.Add(new Color(1.0f, 1.0f, 1.0f, 1f));

            acc.Triangles.Add(start + 0);
            acc.Triangles.Add(start + 2);
            acc.Triangles.Add(start + 1);
        }

        private static void AppendLeafCluster(
            MeshAccumulator acc,
            Vector3 clusterCenter,
            Vector3 crownCenter,
            float radius,
            float scaleY,
            int seed,
            float treeTint)
        {
            // Build 1-subdivision unit icosahedron (42 vertices, 80 triangles)
            float phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
            List<Vector3> verts = new List<Vector3>(42)
            {
                new Vector3(-1f,  phi, 0f).normalized, new Vector3( 1f,  phi, 0f).normalized,
                new Vector3(-1f, -phi, 0f).normalized, new Vector3( 1f, -phi, 0f).normalized,
                new Vector3( 0f, -1f,  phi).normalized, new Vector3( 0f,  1f,  phi).normalized,
                new Vector3( 0f, -1f, -phi).normalized, new Vector3( 0f,  1f, -phi).normalized,
                new Vector3( phi, 0f, -1f).normalized, new Vector3( phi, 0f,  1f).normalized,
                new Vector3(-phi, 0f, -1f).normalized, new Vector3(-phi, 0f,  1f).normalized
            };

            int[] baseTris =
            {
                0,11,5,  0,5,1,  0,1,7,  0,7,10, 0,10,11,
                1,5,9,   5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4,   3,4,2,  3,2,6,  3,6,8,  3,8,9,
                4,9,5,   2,4,11, 6,2,10, 8,6,7,  9,8,1
            };

            Dictionary<long, int> midpointCache = new Dictionary<long, int>(30);
            List<int> subTris = new List<int>(80 * 3);

            for (int i = 0; i < baseTris.Length; i += 3)
            {
                int i0 = baseTris[i + 0];
                int i1 = baseTris[i + 1];
                int i2 = baseTris[i + 2];

                int m01 = GetMidpointVertex(i0, i1, verts, midpointCache);
                int m12 = GetMidpointVertex(i1, i2, verts, midpointCache);
                int m20 = GetMidpointVertex(i2, i0, verts, midpointCache);

                subTris.Add(i0); subTris.Add(m01); subTris.Add(m20);
                subTris.Add(i1); subTris.Add(m12); subTris.Add(m01);
                subTris.Add(i2); subTris.Add(m20); subTris.Add(m12);
                subTris.Add(m01); subTris.Add(m12); subTris.Add(m20);
            }

            int vertOffset = acc.Vertices.Count;
            float phase = seed * 0.73f;

            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 dir = verts[i];
                float disp = 1f + 0.20f * Mathf.Sin(dir.x * 3.7f + phase) * Mathf.Cos(dir.y * 4.1f - phase * 0.6f)
                                + 0.10f * Mathf.Sin(dir.z * 5.2f + phase * 1.3f);

                Vector3 localOffset = new Vector3(dir.x, dir.y * scaleY, dir.z) * (radius * disp);
                Vector3 vPos = clusterCenter + localOffset;

                Vector3 crownOut = (vPos - crownCenter).normalized;
                Vector3 blendedNorm = Vector3.Lerp(dir, crownOut, 0.50f).normalized;

                float crownDistRatio = Mathf.Clamp01((vPos - crownCenter).magnitude / 4.2f);
                float heightBias = Mathf.Clamp01((vPos.y - (crownCenter.y - 2.6f)) / 5.4f);
                float ao = Mathf.Lerp(0.38f, 1.0f, Mathf.Clamp01(crownDistRatio * 0.55f + heightBias * 0.45f));
                float tipGrad = Mathf.Clamp01(disp * 0.5f + heightBias * 0.35f);
                float flutter = Mathf.Clamp01(0.35f + crownDistRatio * 0.65f);

                acc.Vertices.Add(vPos);
                acc.Normals.Add(blendedNorm);
                acc.UVs.Add(new Vector2(1f, treeTint));
                acc.Colors.Add(new Color(ao, tipGrad, flutter, 1f));
            }

            for (int i = 0; i < subTris.Count; i++)
            {
                acc.Triangles.Add(vertOffset + subTris[i]);
            }
        }

        private static int GetMidpointVertex(int a, int b, List<Vector3> verts, Dictionary<long, int> cache)
        {
            int min = Mathf.Min(a, b);
            int max = Mathf.Max(a, b);
            long key = (((long)min) << 32) | (uint)max;
            if (cache.TryGetValue(key, out int existing))
            {
                return existing;
            }

            Vector3 mid = ((verts[a] + verts[b]) * 0.5f).normalized;
            int idx = verts.Count;
            verts.Add(mid);
            cache[key] = idx;
            return idx;
        }
    }
}
