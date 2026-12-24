using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiscGolfTour
{
    /// <summary>
    /// Spawns and manages data-driven woodland course trees outside the Par 4 fairway contour,
    /// including curved sidelines, an inside-corner sightline-blocking grove, landing-zone backstop,
    /// and green backdrop woods with Trunk/Branch/Foliage collision zones.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class CourseTreeField : MonoBehaviour
    {
        [Serializable]
        public struct TreePlacement
        {
            public Vector2 positionXZ;
            public TreeSpecies species;
            public float scale;
            public float yawDeg;
            public int variantIndex;
            public float canopyRadiusM;
        }

        private const int PineVariantCount = 6;
        private const int HardwoodVariantCount = 4;
        private const string GeneratedRootName = "_GeneratedTreesRoot";

        [Header("Rendering")]
        [SerializeField] private Material barkMaterial;
        [SerializeField] private Material foliageMaterial;
        [SerializeField] private Transform groundTransform;

        [Header("Optional Prefab Overrides")]
        [SerializeField] private GameObject pinePrefabOverride;
        [SerializeField] private GameObject hardwoodPrefabOverride;

        [Header("Serialized Placement Data")]
        [SerializeField] private List<TreePlacement> placements = new List<TreePlacement>();

        private readonly List<ProceduralTreeBuilder.TreeArchetype> _pineArchetypes = new List<ProceduralTreeBuilder.TreeArchetype>();
        private readonly List<ProceduralTreeBuilder.TreeArchetype> _hardwoodArchetypes = new List<ProceduralTreeBuilder.TreeArchetype>();

        public IReadOnlyList<TreePlacement> Placements => placements;

        private void OnEnable()
        {
            RebuildTrees();
        }

        private void OnDisable()
        {
            ClearGenerated();
            DestroyArchetypes();
        }

        public void GenerateSidelinePlacements(float fairwayHalfWidth = FairwayContour.DefaultHalfWidth, int layoutSeed = 1337)
        {
            EnsureArchetypes();
            placements.Clear();

            IReadOnlyList<FairwayContour.CenterlineSample> samples = FairwayContour.Samples;
            uint rngState = unchecked((uint)layoutSeed * 747796405u + 2891336453u);

            // 1. Curved Left & Right Sidelines (Row 1 inner rough, Row 2 outer woods)
            GenerateSidelineRow(samples, ref rngState, arcIntervalM: 6.8f, offsetMin: 5.2f, offsetMax: 8.5f, requiredSd: -4.8f, minSpacing: 4.8f, pineProb: 0.62f, scaleMin: 0.88f, scaleMax: 1.18f);
            GenerateSidelineRow(samples, ref rngState, arcIntervalM: 9.0f, offsetMin: 13.0f, offsetMax: 24.0f, requiredSd: -10.5f, minSpacing: 4.8f, pineProb: 0.65f, scaleMin: 0.92f, scaleMax: 1.24f);

            // 2. Dense Inside-Corner Sightline-Blocker Grove (Dogleg Elbow Woods)
            for (float z = 16f; z <= 106f; z += 7.2f)
            {
                for (float x = 10f; x <= 58f; x += 7.2f)
                {
                    float px = x + NextRange(ref rngState, -2.2f, 2.2f);
                    float pz = z + NextRange(ref rngState, -2.2f, 2.2f);
                    TryAddTree(
                        new Vector2(px, pz),
                        requiredSd: -4.6f,
                        minSpacing: 5.2f,
                        pineProb: 0.72f,
                        scaleMin: 0.95f,
                        scaleMax: 1.28f,
                        ref rngState);
                }
            }

            // Sentinel trees hugging the inside dogleg elbow to block tee-to-basket sightline
            Vector2[] sentinels =
            {
                new Vector2(12.5f, 48f),
                new Vector2(15.0f, 60f),
                new Vector2(17.5f, 72f),
                new Vector2(21.0f, 84f)
            };

            for (int i = 0; i < sentinels.Length; i++)
            {
                Vector2 candidate = sentinels[i];
                for (int step = 0; step < 12; step++)
                {
                    float sd = FairwayContour.SignedDistanceToBoundary(candidate.x, candidate.y);
                    if (sd <= -4.6f && sd >= -6.5f)
                    {
                        TryAddTree(candidate, requiredSd: -4.6f, minSpacing: 4.6f, pineProb: 0.85f, scaleMin: 1.05f, scaleMax: 1.28f, ref rngState);
                        break;
                    }

                    candidate.x += 1.0f;
                    candidate.y -= 0.4f;
                }
            }

            // 3. Landing-Zone Backstop Woods (punishes blasting straight past the elbow)
            for (float z = 94f; z <= 122f; z += 8.5f)
            {
                for (float x = -24f; x <= 22f; x += 8.5f)
                {
                    float px = x + NextRange(ref rngState, -2.3f, 2.3f);
                    float pz = z + NextRange(ref rngState, -2.3f, 2.3f);
                    TryAddTree(
                        new Vector2(px, pz),
                        requiredSd: -5.2f,
                        minSpacing: 5.2f,
                        pineProb: 0.65f,
                        scaleMin: 0.94f,
                        scaleMax: 1.25f,
                        ref rngState);
                }
            }

            // 4. Green Backdrop Woods behind/around the basket
            Vector2 basketXZ = FairwayContour.BasketPositionXZ;
            for (int ring = 0; ring < 2; ring++)
            {
                float rMin = ring == 0 ? 17f : 24f;
                float rMax = ring == 0 ? 22f : 32f;
                int count = ring == 0 ? 10 : 12;

                for (int i = 0; i < count; i++)
                {
                    float angleDeg = Mathf.Lerp(-80f, 155f, i / (float)(count - 1)) + NextRange(ref rngState, -7f, 7f);
                    float rad = angleDeg * Mathf.Deg2Rad;
                    float dist = NextRange(ref rngState, rMin, rMax);
                    Vector2 pos = basketXZ + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * dist;
                    TryAddTree(
                        pos,
                        requiredSd: -5.0f,
                        minSpacing: 5.0f,
                        pineProb: 0.62f,
                        scaleMin: 0.92f,
                        scaleMax: 1.24f,
                        ref rngState);
                }
            }
        }

        private void GenerateSidelineRow(
            IReadOnlyList<FairwayContour.CenterlineSample> samples,
            ref uint rngState,
            float arcIntervalM,
            float offsetMin,
            float offsetMax,
            float requiredSd,
            float minSpacing,
            float pineProb,
            float scaleMin,
            float scaleMax)
        {
            if (samples == null || samples.Count == 0)
            {
                return;
            }

            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                float side = sideIdx == 0 ? -1f : 1f;
                float nextArc = sideIdx == 0 ? 2.5f : 5.5f;

                for (int i = 0; i < samples.Count; i++)
                {
                    FairwayContour.CenterlineSample s = samples[i];
                    if (s.ArcLengthM < nextArc)
                    {
                        continue;
                    }

                    nextArc = s.ArcLengthM + arcIntervalM + NextRange(ref rngState, -1.2f, 1.2f);
                    float lateralOffset = s.HalfWidthM + NextRange(ref rngState, offsetMin, offsetMax);
                    Vector2 candidate = s.PositionXZ + s.RightNormalXZ * (side * lateralOffset)
                        + s.TangentXZ * NextRange(ref rngState, -1.6f, 1.6f);

                    for (int guard = 0; guard < 12; guard++)
                    {
                        if (FairwayContour.SignedDistanceToBoundary(candidate.x, candidate.y) <= requiredSd)
                        {
                            break;
                        }

                        candidate += s.RightNormalXZ * (side * 1.1f);
                    }

                    TryAddTree(candidate, requiredSd, minSpacing, pineProb, scaleMin, scaleMax, ref rngState);
                }
            }
        }

        private void TryAddTree(
            Vector2 candidateXZ,
            float requiredSd,
            float minSpacing,
            float pineProb,
            float scaleMin,
            float scaleMax,
            ref uint rngState)
        {
            if (Vector2.Distance(candidateXZ, FairwayContour.TeePositionXZ) < 10.5f)
            {
                return;
            }

            if (FairwayContour.SignedDistanceToBoundary(candidateXZ.x, candidateXZ.y) > requiredSd)
            {
                return;
            }

            float minSpacingSq = minSpacing * minSpacing;
            for (int i = 0; i < placements.Count; i++)
            {
                if ((placements[i].positionXZ - candidateXZ).sqrMagnitude < minSpacingSq)
                {
                    return;
                }
            }

            TreeSpecies species = Next01(ref rngState) < pineProb ? TreeSpecies.Pine : TreeSpecies.Hardwood;
            int variantCount = species == TreeSpecies.Pine ? PineVariantCount : HardwoodVariantCount;
            int variantIdx = Mathf.FloorToInt(Next01(ref rngState) * variantCount) % variantCount;
            float scale = NextRange(ref rngState, scaleMin, scaleMax);
            float yawDeg = NextRange(ref rngState, 0f, 360f);
            ProceduralTreeBuilder.TreeArchetype arch = GetArchetype(species, variantIdx);

            placements.Add(new TreePlacement
            {
                positionXZ = candidateXZ,
                species = species,
                scale = scale,
                yawDeg = yawDeg,
                variantIndex = variantIdx,
                canopyRadiusM = arch.CanopyRadius * scale
            });
        }

        public void RebuildTrees()
        {
            ClearGenerated();
            if (placements == null || placements.Count == 0)
            {
                return;
            }

            EnsureArchetypes();

            GameObject root = new GameObject(GeneratedRootName)
            {
                hideFlags = HideFlags.DontSave
            };
            root.transform.SetParent(transform, false);

            for (int i = 0; i < placements.Count; i++)
            {
                TreePlacement p = placements[i];
                float groundY = SampleGroundHeight(p.positionXZ.x, p.positionXZ.y);
                Vector3 worldPos = new Vector3(p.positionXZ.x, groundY, p.positionXZ.y);
                Quaternion rot = Quaternion.Euler(0f, p.yawDeg, 0f);

                GameObject prefabOverride = p.species == TreeSpecies.Pine ? pinePrefabOverride : hardwoodPrefabOverride;
                if (prefabOverride != null)
                {
                    GameObject inst = Instantiate(prefabOverride, worldPos, rot, root.transform);
                    inst.name = $"Tree_{i}_{p.species}";
                    inst.transform.localScale = Vector3.one * p.scale;
                    SetHideFlagsRecursive(inst, HideFlags.DontSave);
                    continue;
                }

                ProceduralTreeBuilder.TreeArchetype arch = GetArchetype(p.species, p.variantIndex);
                SpawnProceduralTree(root.transform, i, worldPos, rot, p.scale, arch);
            }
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
        }

        private void SpawnProceduralTree(
            Transform parent,
            int index,
            Vector3 worldPos,
            Quaternion rot,
            float scale,
            ProceduralTreeBuilder.TreeArchetype arch)
        {
            GameObject treeObj = new GameObject($"Tree_{index}_{arch.Species}");
            treeObj.transform.SetParent(parent, false);
            treeObj.transform.SetPositionAndRotation(worldPos, rot);
            treeObj.transform.localScale = Vector3.one * scale;

            // Wood renderer
            GameObject woodObj = new GameObject("Wood");
            woodObj.transform.SetParent(treeObj.transform, false);
            MeshFilter woodMf = woodObj.AddComponent<MeshFilter>();
            woodMf.sharedMesh = arch.WoodMesh;
            MeshRenderer woodMr = woodObj.AddComponent<MeshRenderer>();
            woodMr.sharedMaterial = barkMaterial;
            woodMr.shadowCastingMode = ShadowCastingMode.On;
            woodMr.receiveShadows = true;

            // Foliage renderer
            GameObject foliageObj = new GameObject("Foliage");
            foliageObj.transform.SetParent(treeObj.transform, false);
            MeshFilter foliageMf = foliageObj.AddComponent<MeshFilter>();
            foliageMf.sharedMesh = arch.FoliageMesh;
            MeshRenderer foliageMr = foliageObj.AddComponent<MeshRenderer>();
            foliageMr.sharedMaterial = foliageMaterial;
            foliageMr.shadowCastingMode = ShadowCastingMode.On;
            foliageMr.receiveShadows = true;

            // Trunk collider zone
            GameObject trunkZoneObj = new GameObject("TrunkZone");
            trunkZoneObj.transform.SetParent(treeObj.transform, false);
            CapsuleCollider trunkCol = trunkZoneObj.AddComponent<CapsuleCollider>();
            trunkCol.isTrigger = false;
            trunkCol.radius = arch.TrunkRadius;
            trunkCol.height = arch.TrunkHeight;
            trunkCol.center = new Vector3(0f, arch.TrunkHeight * 0.5f, 0f);
            trunkZoneObj.AddComponent<TreePartZone>().SetZoneType(TreeZoneType.Trunk);

            // Branch collider zones
            if (arch.BranchColliders != null)
            {
                for (int b = 0; b < arch.BranchColliders.Count; b++)
                {
                    ProceduralTreeBuilder.OrientedCapsuleSpec spec = arch.BranchColliders[b];
                    Vector3 delta = spec.End - spec.Start;
                    float len = delta.magnitude;
                    if (len < 0.05f)
                    {
                        continue;
                    }

                    GameObject branchZoneObj = new GameObject($"BranchZone_{b}");
                    branchZoneObj.transform.SetParent(treeObj.transform, false);
                    branchZoneObj.transform.localPosition = (spec.Start + spec.End) * 0.5f;
                    branchZoneObj.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta / len);

                    CapsuleCollider branchCol = branchZoneObj.AddComponent<CapsuleCollider>();
                    branchCol.isTrigger = false;
                    branchCol.radius = spec.Radius;
                    branchCol.height = len + spec.Radius * 2f;
                    branchZoneObj.AddComponent<TreePartZone>().SetZoneType(TreeZoneType.Branch);
                }
            }

            // Foliage trigger zones
            if (arch.FoliageColliders != null)
            {
                for (int f = 0; f < arch.FoliageColliders.Count; f++)
                {
                    ProceduralTreeBuilder.SphereSpec spec = arch.FoliageColliders[f];
                    GameObject foliageZoneObj = new GameObject($"FoliageZone_{f}");
                    foliageZoneObj.transform.SetParent(treeObj.transform, false);
                    foliageZoneObj.transform.localPosition = spec.Center;

                    SphereCollider foliageCol = foliageZoneObj.AddComponent<SphereCollider>();
                    foliageCol.isTrigger = true;
                    foliageCol.radius = spec.Radius;
                    foliageZoneObj.AddComponent<TreePartZone>().SetZoneType(TreeZoneType.Foliage);
                }
            }

            SetHideFlagsRecursive(treeObj, HideFlags.DontSave);
        }

        private float SampleGroundHeight(float x, float z)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.terrainData != null)
            {
                Vector3 terrainPos = terrain.transform.position;
                Vector3 terrainSize = terrain.terrainData.size;
                if (x >= terrainPos.x && x <= terrainPos.x + terrainSize.x &&
                    z >= terrainPos.z && z <= terrainPos.z + terrainSize.z)
                {
                    return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrainPos.y;
                }
            }

            return groundTransform != null ? groundTransform.position.y : 0f;
        }

        private void EnsureArchetypes()
        {
            if (_pineArchetypes.Count == 0)
            {
                for (int i = 0; i < PineVariantCount; i++)
                {
                    _pineArchetypes.Add(ProceduralTreeBuilder.BuildArchetype(TreeSpecies.Pine, i + 1));
                }
            }

            if (_hardwoodArchetypes.Count == 0)
            {
                for (int i = 0; i < HardwoodVariantCount; i++)
                {
                    _hardwoodArchetypes.Add(ProceduralTreeBuilder.BuildArchetype(TreeSpecies.Hardwood, i + 101));
                }
            }
        }

        private ProceduralTreeBuilder.TreeArchetype GetArchetype(TreeSpecies species, int variantIndex)
        {
            EnsureArchetypes();
            List<ProceduralTreeBuilder.TreeArchetype> list = species == TreeSpecies.Pine ? _pineArchetypes : _hardwoodArchetypes;
            int safeIdx = ((variantIndex % list.Count) + list.Count) % list.Count;
            return list[safeIdx];
        }

        private void DestroyArchetypes()
        {
            DestroyArchetypeList(_pineArchetypes);
            DestroyArchetypeList(_hardwoodArchetypes);
        }

        private static void DestroyArchetypeList(List<ProceduralTreeBuilder.TreeArchetype> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].WoodMesh != null)
                {
                    DestroyObjectSafe(list[i].WoodMesh);
                    list[i].WoodMesh = null;
                }

                if (list[i].FoliageMesh != null)
                {
                    DestroyObjectSafe(list[i].FoliageMesh);
                    list[i].FoliageMesh = null;
                }
            }

            list.Clear();
        }

        private static void SetHideFlagsRecursive(GameObject root, HideFlags flags)
        {
            root.hideFlags = flags;
            Transform t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetHideFlagsRecursive(t.GetChild(i).gameObject, flags);
            }
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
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

            obj = null;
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
