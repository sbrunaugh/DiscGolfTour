using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DiscGolfTour.Editor
{
    public static class GreyboxSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/GreyboxRange.unity";
        private const string SettingsDir = "Assets/Settings";
        private const string UrpAssetPath = "Assets/Settings/DiscGolfTour_URP.asset";
        private const string UrpRendererPath = "Assets/Settings/DiscGolfTour_Renderer.asset";
        private const string ArmaturePath = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Models/Armature.fbx";

        [MenuItem("Disc Golf Tour/Create Greybox Scene (URP)")]
        public static void CreateSceneBatch()
        {
            ConfigureUrp();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Ground plane (200m x 200m) centered downrange at Z = 80m.
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, 0f, 80f);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            SetUrpColor(ground, new Color(0.28f, 0.48f, 0.28f));

            // Humanoid golfer at the tee (0, 0, 0), facing +Z.
            GameObject player = CreatePlayerObject(out Animator playerAnimator);

            // Target marker 80m downrange.
            GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            target.name = "Target";
            target.transform.position = new Vector3(0f, 1f, 80f);
            target.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            SetUrpColor(target, new Color(0.9f, 0.25f, 0.2f));

            // Disc cylinder + trail renderer (scaled up visually for readability).
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Disc";
            disc.transform.position = new Vector3(0f, 1.5f, 0f);
            disc.transform.localScale = new Vector3(0.55f, 0.039f, 0.55f);
            SetUrpColor(disc, new Color(1f, 0.65f, 0.1f));

            GameObject trailObj = new GameObject("DiscTrail");
            trailObj.transform.SetParent(disc.transform, false);
            trailObj.layer = FollowCamController.HiddenTrailLayer;

            TrailRenderer trail = trailObj.AddComponent<TrailRenderer>();
            trail.time = 8f;
            trail.startWidth = 0.12f;
            trail.endWidth = 0.02f;
            trail.emitting = false;
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (unlitShader != null)
            {
                Material trailMat = new Material(unlitShader);
                trailMat.color = new Color(1f, 0.85f, 0.2f);
                trail.sharedMaterial = trailMat;
            }

            // Follow-cam in the bottom-right corner.
            GameObject followCamObj = new GameObject("FollowCam");
            followCamObj.AddComponent<Camera>();
            FollowCamController followCam = followCamObj.AddComponent<FollowCamController>();

            // Throw controller on a dedicated Tee object at (0, 0, 0).
            GameObject tee = new GameObject("TeeController");
            tee.transform.position = Vector3.zero;
            ThrowTestController controller = tee.AddComponent<ThrowTestController>();

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("discVisual").objectReferenceValue = disc.transform;
            so.FindProperty("trailRenderer").objectReferenceValue = trail;
            so.FindProperty("followCam").objectReferenceValue = followCam;
            so.FindProperty("playerTransform").objectReferenceValue = player.transform;
            so.FindProperty("playerAnimator").objectReferenceValue = playerAnimator;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Position Main Camera close behind the golfer (PGA-style third-person framing) keeping natural FOV depth.
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.position = new Vector3(0f, 2.15f, -3.1f);
                mainCam.transform.rotation = Quaternion.Euler(9f, 0f, 0f);
            }

            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            {
                AssetDatabase.CreateFolder("Assets", "Scenes");
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureUrp()
        {
            if (!AssetDatabase.IsValidFolder(SettingsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Settings");
            }

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
            }

            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            int qualityCount = QualitySettings.names.Length;
            for (int i = 0; i < qualityCount; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urpAsset;
            }

            AssetDatabase.SaveAssets();
        }

        private static void SetUrpColor(GameObject go, Color color)
        {
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = color;
            renderer.sharedMaterial = mat;
        }

        private static GameObject CreatePlayerObject(out Animator playerAnimator)
        {
            GameObject armaturePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArmaturePath);
            if (armaturePrefab != null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(armaturePrefab);
                instance.name = "Player";
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;

                playerAnimator = instance.GetComponentInChildren<Animator>();
                if (playerAnimator != null)
                {
                    playerAnimator.runtimeAnimatorController = RhbhAnimationBuilder.BuildAnimatorAndThrowClip();
                    playerAnimator.applyRootMotion = false;
                    if (playerAnimator.GetComponent<GolferAnimationEvents>() == null)
                    {
                        playerAnimator.gameObject.AddComponent<GolferAnimationEvents>();
                    }
                }

                return instance;
            }

            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = "Player";
            fallback.transform.position = new Vector3(0f, 1f, 0f);
            SetUrpColor(fallback, new Color(0.22f, 0.45f, 0.85f));
            playerAnimator = null;
            return fallback;
        }
    }
}
