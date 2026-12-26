using UnityEngine;

namespace DiscGolfTour
{
    /// <summary>
    /// Visual controller for the procedural PDGA-proportioned Disc Golf Basket.
    /// Supports runtime/editor mesh generation and a swappable custom prefab override.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DiscGolfBasket : MonoBehaviour
    {
        [Header("Basket Configuration")]
        [SerializeField] private BasketBaseStyle baseStyle = BasketBaseStyle.PortableRing;
        [SerializeField, Range(6, 24)] private int outerChainCount = 12;
        [SerializeField, Range(0, 18)] private int innerChainCount = 12;

        [Header("Materials (0: Band, 1: Frame, 2: Chains)")]
        [SerializeField] private Material bandMaterial;
        [SerializeField] private Material frameMaterial;
        [SerializeField] private Material chainMaterial;

        [Header("Swappable Art")]
        [SerializeField] private GameObject customBasketPrefab;

        private const string CustomVisualName = "CustomBasketVisual";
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

        public DiscGolfBasketSpec BuildSpec()
        {
            DiscGolfBasketSpec spec = DiscGolfBasketSpec.Default;
            spec.BaseStyle = baseStyle;
            spec.OuterChainCount = Mathf.Clamp(outerChainCount, 6, 24);
            spec.InnerChainCount = Mathf.Clamp(innerChainCount, 0, 18);
            return spec;
        }

        [ContextMenu("Rebuild Basket Mesh")]
        public void RebuildRuntimeMesh()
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

            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null)
            {
                mf.sharedMesh = null;
            }

            EnsureVisual();
        }

        public void EnsureVisual()
        {
            MeshRenderer mr = GetComponent<MeshRenderer>();
            MeshFilter mf = GetComponent<MeshFilter>();

            if (customBasketPrefab != null)
            {
                if (mr != null)
                {
                    mr.enabled = false;
                }

                Transform existingCustom = transform.Find(CustomVisualName);
                if (existingCustom == null)
                {
                    GameObject instance = Instantiate(customBasketPrefab, transform);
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
                ApplyMaterials(mr);
            }

            if (mf != null && mf.sharedMesh == null)
            {
                if (_runtimeMesh == null)
                {
                    _runtimeMesh = DiscGolfBasketMeshBuilder.BuildMesh(BuildSpec());
                    _runtimeMesh.name = "DiscGolfBasket_Runtime";
                }

                mf.sharedMesh = _runtimeMesh;
            }
        }

        private void ApplyMaterials(MeshRenderer mr)
        {
            if (bandMaterial == null && frameMaterial == null && chainMaterial == null)
            {
                return;
            }

            Material[] current = mr.sharedMaterials;
            bool needsUpdate = current == null || current.Length != 3 ||
                               current[0] != bandMaterial ||
                               current[1] != frameMaterial ||
                               current[2] != chainMaterial;

            if (needsUpdate)
            {
                mr.sharedMaterials = new[] { bandMaterial, frameMaterial, chainMaterial };
            }
        }
    }
}
