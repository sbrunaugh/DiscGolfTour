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

        public void GenerateSidelinePlacements(float fairwayHalfWidth = 10.5f, int layoutSeed = 1337)
        {
            GenerateForActiveHole();
        }

        public void GenerateForActiveHole()
        {
            EnsureArchetypes();
            placements.Clear();

            CourseHoleDefinition hole = FairwayContour.ActiveHole;
            TreeLayoutConfig config = hole.TreeLayout;
            if (config == null)
            {
                return;
            }

            IReadOnlyList<FairwayContour.CenterlineSample> samples = FairwayContour.Samples;
            uint rngState = unchecked((uint)config.LayoutSeed * 747796405u + 2891336453u);

            // 1. Curved Left & Right Sidelines
            if (config.SidelineRows != null)
            {
                for (int r = 0; r < config.SidelineRows.Length; r++)
                {
                    SidelineRowSpec row = config.SidelineRows[r];
                    GenerateSidelineRow(
                        samples,
                        ref rngState,
                        arcIntervalM: row.ArcIntervalM,
                        offsetMin: row.OffsetMin,
                        offsetMax: row.OffsetMax,
                        requiredSd: row.RequiredSd,
                        minSpacing: row.MinSpacing,
                        pineProb: row.PineProb,
                        scaleMin: row.ScaleMin,
                        scaleMax: row.ScaleMax);
                }
            }

            // 2. Woodland Groves (inside-corner blockers & landing-zone backstops)
            if (config.Groves != null)
            {
                for (int g = 0; g < config.Groves.Length; g++)
                {
                    TreeGroveSpec grove = config.Groves[g];
                    for (float z = grove.MinZ; z <= grove.MaxZ; z += grove.Step)
                    {
                        for (float x = grove.MinX; x <= grove.MaxX; x += grove.Step)
                        {
                            float px = x + NextRange(ref rngState, -grove.Jitter, grove.Jitter);
                            float pz = z + NextRange(ref rngState, -grove.Jitter, grove.Jitter);
                            TryAddTree(
                                new Vector2(px, pz),
                                requiredSd: grove.RequiredSd,
                                minSpacing: grove.MinSpacing,
                                pineProb: grove.PineProb,
                                scaleMin: grove.ScaleMin,
                                scaleMax: grove.ScaleMax,
                                ref rngState);
                        }
                    }
                }
            }

            // 3. Sentinel trees hugging inside dogleg elbows
            if (config.Sentinels != null)
            {
                for (int i = 0; i < config.Sentinels.Length; i++)
                {
                    TreeSentinelSpec sentinel = config.Sentinels[i];
                    Vector2 candidate = sentinel.StartXZ;
                    for (int step = 0; step < 12; step++)
                    {
                        float sd = FairwayContour.SignedDistanceToBoundary(candidate.x, candidate.y);
                        if (sd <= sentinel.RequiredSdMax && sd >= sentinel.RequiredSdMin)
                        {
                            TryAddTree(
                                candidate,
                                requiredSd: sentinel.RequiredSdMax,
                                minSpacing: sentinel.MinSpacing,
                                pineProb: sentinel.PineProb,
                                scaleMin: sentinel.ScaleMin,
                                scaleMax: sentinel.ScaleMax,
                                ref rngState);
                            break;
                        }

                        candidate += sentinel.StepDirXZ;
                    }
                }
            }

            // 4. Green Backdrop Woods behind/around the basket
            GreenBackdropSpec backdrop = config.GreenBackdrop;
            Vector2 basketXZ = FairwayContour.BasketPositionXZ;
            for (int ring = 0; ring < 2; ring++)
            {
                float rMin = ring == 0 ? backdrop.Ring0MinR : backdrop.Ring1MinR;
                float rMax = ring == 0 ? backdrop.Ring0MaxR : backdrop.Ring1MaxR;
                int count = ring == 0 ? backdrop.Ring0Count : backdrop.Ring1Count;
                if (count <= 0)
                {
                    continue;
                }

                for (int i = 0; i < count; i++)
                {
                    float t = count > 1 ? i / (float)(count - 1) : 0.5f;
                    float angleDeg = Mathf.Lerp(backdrop.AngleStartDeg, backdrop.AngleEndDeg, t) + NextRange(ref rngState, -7f, 7f);
                    float rad = angleDeg * Mathf.Deg2Rad;
                    float dist = NextRange(ref rngState, rMin, rMax);
                    Vector2 pos = basketXZ + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * dist;
                    TryAddTree(
                        pos,
                        requiredSd: backdrop.RequiredSd,
                        minSpacing: backdrop.MinSpacing,
                        pineProb: backdrop.PineProb,
                        scaleMin: backdrop.ScaleMin,
                        scaleMax: backdrop.ScaleMax,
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

            if (FairwayContour.HasWater && FairwayContour.EvaluateWaterSignedDistance(candidateXZ.x, candidateXZ.y) > -3.2f)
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
