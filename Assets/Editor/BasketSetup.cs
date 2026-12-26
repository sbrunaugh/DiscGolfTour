using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DiscGolfTour.Editor
{
    public static class BasketSetup
    {
        private const string MaterialsDir = "Assets/Materials";
        private const string ModelsDir = "Assets/Models";
        private const string PrefabsDir = "Assets/Prefabs";

        private const string BandMatPath = "Assets/Materials/BasketBand.mat";
        private const string FrameMatPath = "Assets/Materials/BasketFrame.mat";
        private const string ChainMatPath = "Assets/Materials/BasketChains.mat";
        private const string MeshAssetPath = "Assets/Models/DiscGolfBasket.asset";
        private const string PrefabAssetPath = "Assets/Prefabs/DiscGolfBasket.prefab";
        private const string BasketChildName = "DiscGolfBasket";

        [MenuItem("Disc Golf Tour/Setup Disc Golf Basket")]
        public static void SetupDiscGolfBasketMenu()
        {
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets", "Models");
            EnsureFolder("Assets", "Prefabs");

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (litShader == null)
            {
                Debug.LogError("[BasketSetup] Could not find Universal Render Pipeline/Lit or Standard shader.");
                return;
            }

            Material bandMat = LoadOrCreateLitMaterial(BandMatPath, litShader, new Color(0.05f, 0.21f, 0.58f, 1f), metallic: 0.25f, smoothness: 0.58f);
            Material frameMat = LoadOrCreateLitMaterial(FrameMatPath, litShader, new Color(0.05f, 0.20f, 0.55f, 1f), metallic: 0.35f, smoothness: 0.52f);
            Material chainMat = LoadOrCreateLitMaterial(ChainMatPath, litShader, new Color(0.84f, 0.87f, 0.90f, 1f), metallic: 0.92f, smoothness: 0.78f);

            Mesh generatedMesh = DiscGolfBasketMeshBuilder.BuildMesh(DiscGolfBasketSpec.Default);
            generatedMesh.name = "DiscGolfBasket";

            Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
            Mesh savedMesh;
            if (existingMesh != null)
            {
                EditorUtility.CopySerialized(generatedMesh, existingMesh);
                Object.DestroyImmediate(generatedMesh);
                savedMesh = existingMesh;
            }
            else
            {
                AssetDatabase.CreateAsset(generatedMesh, MeshAssetPath);
                savedMesh = generatedMesh;
            }

            EditorUtility.SetDirty(savedMesh);

            GameObject prefab = BuildOrUpdatePrefab(savedMesh, bandMat, frameMat, chainMat);
            AttachBasketToTargetInActiveScene(prefab);

            AssetDatabase.SaveAssets();
            Debug.Log("[BasketSetup] Created DiscGolfBasket mesh, materials, prefab, and replaced Target visual.");
        }

        private static GameObject BuildOrUpdatePrefab(Mesh mesh, Material bandMat, Material frameMat, Material chainMat)
        {
            GameObject tempRoot = new GameObject("DiscGolfBasket");
            tempRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            tempRoot.transform.localScale = Vector3.one;

            MeshFilter mf = tempRoot.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = tempRoot.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { bandMat, frameMat, chainMat };
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            DiscGolfBasket basketComp = tempRoot.AddComponent<DiscGolfBasket>();
            SerializedObject so = new SerializedObject(basketComp);
            so.FindProperty("baseStyle").enumValueIndex = (int)BasketBaseStyle.PortableRing;
            so.FindProperty("outerChainCount").intValue = 12;
            so.FindProperty("innerChainCount").intValue = 12;
            so.FindProperty("bandMaterial").objectReferenceValue = bandMat;
            so.FindProperty("frameMaterial").objectReferenceValue = frameMat;
            so.FindProperty("chainMaterial").objectReferenceValue = chainMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, PrefabAssetPath);
            Object.DestroyImmediate(tempRoot);
            EditorUtility.SetDirty(savedPrefab);
            return savedPrefab;
        }

        private static void AttachBasketToTargetInActiveScene(GameObject prefab)
        {
            GameObject targetObj = GameObject.Find("Target");
            if (targetObj == null)
            {
                Debug.LogWarning("[BasketSetup] Could not find 'Target' in the active scene. Prefab and mesh were still created.");
                return;
            }

            // Hide the red cylinder visual without altering Target's position, scale, or collider
            MeshRenderer targetRenderer = targetObj.GetComponent<MeshRenderer>();
            if (targetRenderer != null)
            {
                targetRenderer.enabled = false;
            }

            EditorUtility.SetDirty(targetObj);

            Transform existingChild = targetObj.transform.Find(BasketChildName);
            if (existingChild != null)
            {
                Object.DestroyImmediate(existingChild.gameObject);
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, targetObj.transform) as GameObject;
            if (instance == null)
            {
                Debug.LogError("[BasketSetup] Failed to instantiate DiscGolfBasket prefab under Target.");
                return;
            }

            instance.name = BasketChildName;

            Vector3 parentScale = targetObj.transform.lossyScale;
            float sx = Mathf.Abs(parentScale.x) > 1e-4f ? parentScale.x : 1f;
            float sy = Mathf.Abs(parentScale.y) > 1e-4f ? parentScale.y : 1f;
            float sz = Mathf.Abs(parentScale.z) > 1e-4f ? parentScale.z : 1f;

            // Target is centered at groundY + 1m; offset -1m in world Y so basket base sits flush at groundY
            instance.transform.localPosition = new Vector3(0f, -1f / sy, 0f);
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = new Vector3(1f / sx, 1f / sy, 1f / sz);

            EditorUtility.SetDirty(instance);

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
            }
        }

        private static Material LoadOrCreateLitMaterial(string assetPath, Shader shader, Color color, float metallic, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }

            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", metallic);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string fullPath = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
