using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DiscGolfTour.Editor
{
    public static class TeePadSetup
    {
        private const string ShaderName = "DiscGolfTour/TeePadConcrete";
        private const string MaterialsDir = "Assets/Materials";
        private const string ModelsDir = "Assets/Models";
        private const string MaterialPath = "Assets/Materials/ConcreteTeePadSurface.mat";
        private const string MeshAssetPath = "Assets/Models/ConcreteTeePad.asset";
        private const string ConcreteTeePadObjectName = "ConcreteTeePad";
        private const string LegacyTeePadObjectName = "TeePad";

        [MenuItem("Disc Golf Tour/Setup Concrete Tee Pad")]
        public static void SetupConcreteTeePadMenu()
        {
            Shader concreteShader = Shader.Find(ShaderName);
            if (concreteShader == null)
            {
                Debug.LogError($"[TeePadSetup] Missing shader '{ShaderName}'. Ensure TeePadConcrete.shader compiled cleanly.");
                return;
            }

            if (!AssetDatabase.IsValidFolder(MaterialsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }

            if (!AssetDatabase.IsValidFolder(ModelsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Models");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(concreteShader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else if (mat.shader != concreteShader)
            {
                mat.shader = concreteShader;
            }

            ApplyDefaultMaterialProperties(mat);
            EditorUtility.SetDirty(mat);

            Mesh generatedMesh = ConcreteTeePad.BuildConcreteSlabMesh(
                width: 1.60f,
                length: 3.40f,
                topHeight: 0.015f,
                embedDepth: 0.040f,
                bevelWidth: 0.040f,
                edgeIrregularity: 0.0045f,
                surfaceUndulation: 0.0012f,
                controlJointCount: 2,
                jointWidth: 0.012f,
                jointDepth: 0.0035f);
            generatedMesh.name = "ConcreteTeePad";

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

            GameObject teePad = GameObject.Find(ConcreteTeePadObjectName);
            if (teePad == null)
            {
                teePad = new GameObject(ConcreteTeePadObjectName);
            }

            Collider[] colliders = teePad.GetComponents<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                Object.DestroyImmediate(colliders[i]);
            }

            MeshFilter mf = teePad.GetComponent<MeshFilter>();
            if (mf == null)
            {
                mf = teePad.AddComponent<MeshFilter>();
            }

            MeshRenderer mr = teePad.GetComponent<MeshRenderer>();
            if (mr == null)
            {
                mr = teePad.AddComponent<MeshRenderer>();
            }

            ConcreteTeePad component = teePad.GetComponent<ConcreteTeePad>();
            if (component == null)
            {
                component = teePad.AddComponent<ConcreteTeePad>();
            }

            teePad.transform.SetPositionAndRotation(new Vector3(0f, 0f, 0.20f), Quaternion.identity);
            teePad.transform.localScale = Vector3.one;

            mf.sharedMesh = savedMesh;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            SerializedObject padSo = new SerializedObject(component);
            padSo.FindProperty("width").floatValue = 1.60f;
            padSo.FindProperty("length").floatValue = 3.40f;
            padSo.FindProperty("topHeight").floatValue = 0.015f;
            padSo.FindProperty("embedDepth").floatValue = 0.040f;
            padSo.FindProperty("bevelWidth").floatValue = 0.040f;
            padSo.FindProperty("edgeIrregularity").floatValue = 0.0045f;
            padSo.FindProperty("surfaceUndulation").floatValue = 0.0012f;
            padSo.FindProperty("controlJointCount").intValue = 2;
            padSo.FindProperty("jointWidth").floatValue = 0.012f;
            padSo.FindProperty("jointDepth").floatValue = 0.0035f;
            padSo.FindProperty("concreteMaterial").objectReferenceValue = mat;
            padSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(teePad);

            // Clean up and hide the legacy placeholder cube without deleting it
            // so GreyboxSceneSetup can still find "TeePad" if re-run.
            GameObject legacyPad = GameObject.Find(LegacyTeePadObjectName);
            if (legacyPad != null)
            {
                ConcreteTeePad legacyComp = legacyPad.GetComponent<ConcreteTeePad>();
                if (legacyComp != null)
                {
                    Object.DestroyImmediate(legacyComp);
                }

                MeshFilter legacyMf = legacyPad.GetComponent<MeshFilter>();
                Mesh cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                if (legacyMf != null && cubeMesh != null)
                {
                    legacyMf.sharedMesh = cubeMesh;
                }

                MeshRenderer legacyMr = legacyPad.GetComponent<MeshRenderer>();
                if (legacyMr != null)
                {
                    legacyMr.enabled = false;
                }

                EditorUtility.SetDirty(legacyPad);
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[TeePadSetup] Configured concrete TeePad mesh, shader, and material.");
        }

        private static void ApplyDefaultMaterialProperties(Material mat)
        {
            mat.SetColor("_ConcreteLight", new Color(0.58f, 0.57f, 0.54f, 1f));
            mat.SetColor("_ConcreteMid", new Color(0.47f, 0.46f, 0.43f, 1f));
            mat.SetColor("_ConcreteDark", new Color(0.33f, 0.32f, 0.30f, 1f));
            mat.SetColor("_CreviceColor", new Color(0.19f, 0.19f, 0.17f, 1f));
            mat.SetColor("_EdgeDirtColor", new Color(0.27f, 0.25f, 0.20f, 1f));
            mat.SetColor("_FoulLineColor", new Color(0.82f, 0.81f, 0.76f, 1f));
            mat.SetFloat("_FoulLineStrength", 0.42f);
            mat.SetFloat("_BroomStrength", 0.28f);
            mat.SetFloat("_GrainStrength", 0.50f);
            mat.SetFloat("_WearStrength", 0.40f);
            mat.SetFloat("_CrackStrength", 0.30f);
            mat.SetFloat("_NormalStrength", 0.38f);
            mat.SetFloat("_BaseSmoothness", 0.14f);
            mat.SetVector("_PadSize", new Vector4(1.60f, 3.40f, 0f, 0f));
        }
    }
}
