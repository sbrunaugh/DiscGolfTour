using UnityEngine;
using UnityEngine.Rendering;

namespace DiscGolfTour
{
    /// <summary>
    /// Generates and manages a data-driven Unity <see cref="Terrain"/> for holes that define
    /// a <see cref="TerrainLayoutConfig"/>, and falls back to the flat ground plane on flat holes.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CourseTerrainController : MonoBehaviour
    {
        private const string GeneratedTerrainName = "_GeneratedTerrain";

        [Header("References")]
        [SerializeField] private Material turfMaterial;
        [SerializeField] private GameObject flatGroundObject;

        private TerrainData _runtimeTerrainData;
        private int _lastBuiltRevision = -1;

        private void OnEnable()
        {
            SyncHoleAndRebuildIfNeeded();
        }

        private void OnDisable()
        {
            ClearGenerated();
            if (flatGroundObject != null)
            {
                flatGroundObject.SetActive(true);
            }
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

            CourseHoleDefinition hole = FairwayContour.ActiveHole;
            TerrainLayoutConfig cfg = hole.TerrainLayout;
            if (cfg == null || cfg.HeightEvaluator == null)
            {
                if (flatGroundObject != null)
                {
                    flatGroundObject.SetActive(true);
                }

                return;
            }

            if (flatGroundObject != null)
            {
                flatGroundObject.SetActive(false);
            }

            float sizeX = Mathf.Max(20f, hole.MaskMaxX - hole.MaskMinX);
            float sizeZ = Mathf.Max(20f, hole.MaskMaxZ - hole.MaskMinZ);
            float maxHeight = Mathf.Max(1f, cfg.MaxHeightM);
            int res = Mathf.Clamp(cfg.HeightmapResolution, 65, 513);

            TerrainData data = new TerrainData
            {
                name = $"Hole{hole.HoleNumber}_TerrainData",
                hideFlags = HideFlags.DontSave,
                heightmapResolution = res,
                size = new Vector3(sizeX, maxHeight, sizeZ)
            };

            int actualRes = data.heightmapResolution;
            float[,] heights = new float[actualRes, actualRes];
            float invRes = 1f / (actualRes - 1);

            for (int iz = 0; iz < actualRes; iz++)
            {
                float wz = hole.MaskMinZ + iz * invRes * sizeZ;
                for (int ix = 0; ix < actualRes; ix++)
                {
                    float wx = hole.MaskMinX + ix * invRes * sizeX;
                    float h = cfg.HeightEvaluator(wx, wz);
                    heights[iz, ix] = Mathf.Clamp01(h / maxHeight);
                }
            }

            data.SetHeights(0, 0, heights);
            _runtimeTerrainData = data;

            GameObject terrainObj = new GameObject(GeneratedTerrainName)
            {
                hideFlags = HideFlags.DontSave
            };
            terrainObj.transform.SetParent(transform, false);
            terrainObj.transform.SetPositionAndRotation(
                new Vector3(hole.MaskMinX, 0f, hole.MaskMinZ),
                Quaternion.identity);

            Terrain terrain = terrainObj.AddComponent<Terrain>();
            terrain.terrainData = data;
            terrain.drawInstanced = false;
            terrain.heightmapPixelError = 2f;
            terrain.shadowCastingMode = ShadowCastingMode.On;
            terrain.allowAutoConnect = false;
            if (turfMaterial != null)
            {
                terrain.materialTemplate = turfMaterial;
            }

            TerrainCollider collider = terrainObj.AddComponent<TerrainCollider>();
            collider.terrainData = data;

            terrain.Flush();
        }

        public void ClearGenerated()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == GeneratedTerrainName)
                {
                    DestroyObjectSafe(child.gameObject);
                }
            }

            if (_runtimeTerrainData != null)
            {
                DestroyObjectSafe(_runtimeTerrainData);
                _runtimeTerrainData = null;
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
    }
}
