using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DiscGolfTour.Editor
{
    public static class GreyboxSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/GreyboxRange.unity";
        private const string SettingsDir = "Assets/Settings";
        private const string MaterialsDir = "Assets/Materials";
        private const string UrpAssetPath = "Assets/Settings/DiscGolfTour_URP.asset";
        private const string UrpRendererPath = "Assets/Settings/DiscGolfTour_Renderer.asset";
        private const string FairwayTurfMatPath = "Assets/Materials/FairwayTurf.mat";
        private const string GrassBladesMatPath = "Assets/Materials/GrassBlades.mat";
        private const string TeePadMatPath = "Assets/Materials/TeePadConcrete.mat";
        private const string TreeBarkMatPath = "Assets/Materials/TreeBark.mat";
        private const string TreeFoliageMatPath = "Assets/Materials/TreeFoliage.mat";
        private const string ObStakeWhiteMatPath = "Assets/Materials/OBStakeWhite.mat";
        private const string ObStakeRedMatPath = "Assets/Materials/OBStakeRed.mat";
        private const string ShoreRockMatPath = "Assets/Materials/ShoreRock.mat";
        private const string FlightPreviewMatPath = "Assets/Materials/FlightPreview.mat";
        private const string DiscModelPath = "Assets/Models/DiscGolfDisc.fbx";
        private const string DiscPlasticMatPath = "Assets/Materials/DiscPlastic.mat";
        private const string ArmaturePath = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Models/Armature.fbx";

        [MenuItem("Disc Golf Tour/Setup Throw Mechanic HUD")]
        public static void SetupThrowMechanicHudMenu()
        {
            ThrowTestController controller = Object.FindAnyObjectByType<ThrowTestController>();
            GameObject targetObj = GameObject.Find("Target");
            Transform targetTransform = targetObj != null ? targetObj.transform : null;

            FlightPreviewRenderer preview = ConfigureFlightPreview();
            EnsureEventSystem();

            if (controller != null)
            {
                SerializedObject so = new SerializedObject(controller);
                if (targetTransform != null)
                {
                    SerializedProperty targetProp = so.FindProperty("targetTransform");
                    if (targetProp != null && targetProp.objectReferenceValue == null)
                    {
                        targetProp.objectReferenceValue = targetTransform;
                    }
                }

                so.FindProperty("flightPreview").objectReferenceValue = preview;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(controller);
            }

            ConfigureHudCanvas(controller, targetTransform, preview);

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Disc Golf Tour/Apply Par 4 Hole Layout")]
        public static void ApplyPar4HoleLayoutMenu()
        {
            ApplyHoleLayout(0, saveScene: true);
        }

        [MenuItem("Disc Golf Tour/Switch Scene to Hole 1 (Par 4)")]
        public static void SwitchSceneToHole1Menu()
        {
            ApplyHoleLayout(0, saveScene: true);
        }

        [MenuItem("Disc Golf Tour/Switch Scene to Hole 2 (Par 5)")]
        public static void SwitchSceneToHole2Menu()
        {
            ApplyHoleLayout(1, saveScene: true);
        }

        [MenuItem("Disc Golf Tour/Switch Scene to Hole 3 (Par 3)")]
        public static void SwitchSceneToHole3Menu()
        {
            ApplyHoleLayout(2, saveScene: true);
        }

        [MenuItem("Disc Golf Tour/Switch Scene to Hole 4 (Par 4)")]
        public static void SwitchSceneToHole4Menu()
        {
            ApplyHoleLayout(3, saveScene: true);
        }

        [MenuItem("Disc Golf Tour/Switch Scene to Hole 5 (Par 3)")]
        public static void SwitchSceneToHole5Menu()
        {
            ApplyHoleLayout(4, saveScene: true);
        }

        private static void ApplyHoleLayout(int holeIndex, bool saveScene)
        {
            ConfigureUrp();
            FairwayContour.SetActiveHole(holeIndex, forceRebuild: true);
            CourseHoleDefinition hole = FairwayContour.ActiveHole;

            ThrowTestController controller = Object.FindAnyObjectByType<ThrowTestController>();
            if (controller != null)
            {
                SerializedObject preSo = new SerializedObject(controller);
                preSo.FindProperty("activeHoleIndex").intValue = FairwayContour.ActiveHoleIndex;
                preSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(controller);
            }

            GameObject ground = EnsureHoleGround();
            CourseTerrainController terrainController = ConfigureCourseTerrain(ground);

            float teeGroundY = SampleGroundHeight(hole.TeePositionXZ.x, hole.TeePositionXZ.y);
            float basketGroundY = SampleGroundHeight(hole.BasketPositionXZ.x, hole.BasketPositionXZ.y);

            GameObject targetObj = GameObject.Find("Target");
            if (targetObj == null)
            {
                targetObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                targetObj.name = "Target";
                targetObj.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
                SetUrpColor(targetObj, new Color(0.9f, 0.25f, 0.2f));
            }
            targetObj.transform.position = new Vector3(hole.BasketPositionXZ.x, basketGroundY + 1f, hole.BasketPositionXZ.y);
            EditorUtility.SetDirty(targetObj);

            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null)
            {
                playerObj.transform.SetPositionAndRotation(
                    new Vector3(hole.TeePositionXZ.x, teeGroundY, hole.TeePositionXZ.y),
                    Quaternion.Euler(0f, hole.TeeAimYawDeg, 0f));
                EditorUtility.SetDirty(playerObj);
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Quaternion teeRot = Quaternion.Euler(0f, hole.TeeAimYawDeg, 0f);
                Vector3 teePos = new Vector3(hole.TeePositionXZ.x, teeGroundY, hole.TeePositionXZ.y);
                mainCam.transform.SetPositionAndRotation(
                    teePos + teeRot * new Vector3(0f, 2.15f, -3.1f),
                    teeRot * Quaternion.Euler(9f, 0f, 0f));
                EditorUtility.SetDirty(mainCam.transform);
            }

            GrassFieldRenderer grassField = ConfigureGrassAndTeePad(ground);
            CourseTreeField treeField = ConfigureCourseTrees(ground);
            CourseWaterFeature waterFeature = ConfigureWaterFeature();
            FairwayContour.EnsureGlobalShaderMap(forceRebuild: true);

            FlightPreviewRenderer preview = ConfigureFlightPreview();
            EnsureEventSystem();

            ConcreteTeePad concretePad = Object.FindAnyObjectByType<ConcreteTeePad>();
            if (controller != null)
            {
                SerializedObject so = new SerializedObject(controller);
                so.FindProperty("activeHoleIndex").intValue = FairwayContour.ActiveHoleIndex;
                so.FindProperty("targetTransform").objectReferenceValue = targetObj.transform;
                so.FindProperty("flightPreview").objectReferenceValue = preview;
                so.FindProperty("groundTransform").objectReferenceValue = ground.transform;
                so.FindProperty("grassField").objectReferenceValue = grassField;
                so.FindProperty("treeField").objectReferenceValue = treeField;
                so.FindProperty("waterFeature").objectReferenceValue = waterFeature;
                so.FindProperty("terrainController").objectReferenceValue = terrainController;
                if (concretePad != null)
                {
                    so.FindProperty("teePadTransform").objectReferenceValue = concretePad.transform;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(controller);
            }

            HoleMinimapUI minimap = ConfigureHudCanvas(controller, targetObj.transform, preview);
            if (controller != null && minimap != null)
            {
                SerializedObject so = new SerializedObject(controller);
                so.FindProperty("holeMinimap").objectReferenceValue = minimap;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(controller);
            }

            if (Object.FindAnyObjectByType<CourseAudioController>() == null)
            {
                CourseAudioSetup.ConfigureCourseAudio(forceRegenerateClips: false);
            }

            AssetDatabase.SaveAssets();
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                if (saveScene)
                {
                    EditorSceneManager.SaveScene(activeScene);
                }
            }

            Debug.Log($"[GreyboxSceneSetup] Applied Hole {hole.HoleNumber} (Par {hole.Par} - {hole.HoleName}) layout.");
        }

        private static GameObject EnsureHoleGround()
        {
            CourseHoleDefinition hole = FairwayContour.ActiveHole;
            GameObject ground = FindSceneObjectIncludingInactive("Ground");
            if (ground == null)
            {
                ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "Ground";
            }

            ground.transform.SetPositionAndRotation(
                new Vector3(hole.GroundCenterXZ.x, 0f, hole.GroundCenterXZ.y),
                Quaternion.identity);
            ground.transform.localScale = new Vector3(hole.GroundPlaneScaleXZ.x, 1f, hole.GroundPlaneScaleXZ.y);
            EditorUtility.SetDirty(ground);
            return ground;
        }

        private static GameObject FindSceneObjectIncludingInactive(string objectName)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                GameObject[] roots = activeScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i].name == objectName)
                    {
                        return roots[i];
                    }
                }
            }

            return GameObject.Find(objectName);
        }

        private static float SampleGroundHeight(float x, float z)
        {
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null && activeTerrain.terrainData != null)
            {
                return activeTerrain.SampleHeight(new Vector3(x, 0f, z)) + activeTerrain.GetPosition().y;
            }

            return 0f;
        }

        private static CourseTerrainController ConfigureCourseTerrain(GameObject flatGround)
        {
            Shader turfShader = Shader.Find("DiscGolfTour/FairwayTurf");
            Material turfMat = turfShader != null ? LoadOrCreateMaterial(FairwayTurfMatPath, turfShader) : null;
            if (turfMat != null)
            {
                ApplyFairwayTurfMaterialDefaults(turfMat);
            }

            GameObject terrainHost = GameObject.Find("CourseTerrain");
            if (terrainHost == null)
            {
                terrainHost = new GameObject("CourseTerrain");
            }
            terrainHost.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            CourseTerrainController terrainController = terrainHost.GetComponent<CourseTerrainController>();
            if (terrainController == null)
            {
                terrainController = terrainHost.AddComponent<CourseTerrainController>();
            }

            SerializedObject so = new SerializedObject(terrainController);
            so.FindProperty("turfMaterial").objectReferenceValue = turfMat;
            so.FindProperty("flatGroundObject").objectReferenceValue = flatGround;
            so.ApplyModifiedPropertiesWithoutUndo();

            terrainController.RebuildForActiveHole();
            EditorUtility.SetDirty(terrainController);
            return terrainController;
        }

        [MenuItem("Disc Golf Tour/Setup Course Trees")]
        public static void SetupCourseTreesMenu()
        {
            ConfigureUrp();
            GameObject ground = EnsureHoleGround();
            CourseTreeField treeField = ConfigureCourseTrees(ground);

            HoleMinimapUI[] minimaps = Object.FindObjectsByType<HoleMinimapUI>();
            for (int i = 0; i < minimaps.Length; i++)
            {
                if (treeField != null)
                {
                    SerializedObject mmSo = new SerializedObject(minimaps[i]);
                    SerializedProperty treeProp = mmSo.FindProperty("treeField");
                    if (treeProp != null)
                    {
                        treeProp.objectReferenceValue = treeField;
                        mmSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                minimaps[i].ForceRebuildMap();
                EditorUtility.SetDirty(minimaps[i]);
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Disc Golf Tour/Setup Fairway Grass")]
        public static void SetupFairwayGrassMenu()
        {
            ConfigureUrp();
            GameObject ground = EnsureHoleGround();
            ConfigureGrassAndTeePad(ground);

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Disc Golf Tour/Setup Hole Minimap")]
        public static void SetupHoleMinimapMenu()
        {
            ThrowTestController controller = Object.FindAnyObjectByType<ThrowTestController>();
            GameObject targetObj = GameObject.Find("Target");
            Transform targetTransform = targetObj != null ? targetObj.transform : null;

            if (controller != null && targetTransform != null)
            {
                SerializedObject so = new SerializedObject(controller);
                SerializedProperty targetProp = so.FindProperty("targetTransform");
                if (targetProp != null && targetProp.objectReferenceValue == null)
                {
                    targetProp.objectReferenceValue = targetTransform;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(controller);
                }
            }

            FlightPreviewRenderer preview = ConfigureFlightPreview();
            EnsureEventSystem();
            ConfigureHudCanvas(controller, targetTransform, preview);

            GrassFieldRenderer[] grassRenderers = Object.FindObjectsByType<GrassFieldRenderer>();
            for (int i = 0; i < grassRenderers.Length; i++)
            {
                grassRenderers[i].ClearCache();
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Disc Golf Tour/Create Greybox Scene (URP)")]
        public static void CreateSceneBatch()
        {
            ConfigureUrp();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Ground plane centered over the active hole layout.
            GameObject ground = EnsureHoleGround();
            ConfigureGrassAndTeePad(ground);
            ConfigureCourseTrees(ground);
            CourseWaterFeature waterFeature = ConfigureWaterFeature();

            // Humanoid golfer at the tee (0, 0, 0), facing +Z.
            GameObject player = CreatePlayerObject(out Animator playerAnimator);

            // Target marker at Par 4 basket position.
            GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            target.name = "Target";
            target.transform.position = new Vector3(FairwayContour.BasketPositionXZ.x, 1f, FairwayContour.BasketPositionXZ.y);
            target.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            SetUrpColor(target, new Color(0.9f, 0.25f, 0.2f));

            // Disc mesh + trail renderer
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Disc";
            disc.transform.position = new Vector3(0f, 1.5f, 0f);
            ConfigureDiscVisual(disc);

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

            FlightPreviewRenderer preview = ConfigureFlightPreview();
            EnsureEventSystem();

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("discVisual").objectReferenceValue = disc.transform;
            so.FindProperty("trailRenderer").objectReferenceValue = trail;
            so.FindProperty("followCam").objectReferenceValue = followCam;
            so.FindProperty("playerTransform").objectReferenceValue = player.transform;
            so.FindProperty("playerAnimator").objectReferenceValue = playerAnimator;
            so.FindProperty("targetTransform").objectReferenceValue = target.transform;
            so.FindProperty("flightPreview").objectReferenceValue = preview;
            so.FindProperty("waterFeature").objectReferenceValue = waterFeature;
            so.ApplyModifiedPropertiesWithoutUndo();

            ConfigureHudCanvas(controller, target.transform, preview);
            CourseAudioSetup.ConfigureCourseAudio(forceRegenerateClips: false);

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

        private static void PolishUrpShadows(UniversalRenderPipelineAsset urpAsset)
        {
            if (urpAsset == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(urpAsset);
            SerializedProperty shadowDistProp = so.FindProperty("m_ShadowDistance");
            if (shadowDistProp != null)
            {
                shadowDistProp.floatValue = 95f;
            }

            SerializedProperty cascadeProp = so.FindProperty("m_ShadowCascadeCount");
            if (cascadeProp != null)
            {
                cascadeProp.intValue = 3;
            }

            SerializedProperty softShadowsProp = so.FindProperty("m_SoftShadowsSupported");
            if (softShadowsProp != null)
            {
                if (softShadowsProp.propertyType == SerializedPropertyType.Boolean)
                {
                    softShadowsProp.boolValue = true;
                }
                else
                {
                    softShadowsProp.intValue = 1;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);
        }

        private static GrassFieldRenderer ConfigureGrassAndTeePad(GameObject ground)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }

            Shader turfShader = Shader.Find("DiscGolfTour/FairwayTurf");
            Shader bladesShader = Shader.Find("DiscGolfTour/GrassBlades");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (turfShader == null)
            {
                Debug.LogError("[GreyboxSceneSetup] Missing shader 'DiscGolfTour/FairwayTurf'.");
                return null;
            }

            if (bladesShader == null)
            {
                Debug.LogError("[GreyboxSceneSetup] Missing shader 'DiscGolfTour/GrassBlades'.");
                return null;
            }

            FairwayContour.EnsureGlobalShaderMap(forceRebuild: true);
            CourseHoleDefinition hole = FairwayContour.ActiveHole;

            Material turfMat = LoadOrCreateMaterial(FairwayTurfMatPath, turfShader);
            ApplyFairwayTurfMaterialDefaults(turfMat);
            Renderer groundRenderer = ground.GetComponent<Renderer>();
            if (groundRenderer != null)
            {
                groundRenderer.sharedMaterial = turfMat;
            }

            Material bladesMat = LoadOrCreateMaterial(GrassBladesMatPath, bladesShader);
            bladesMat.enableInstancing = true;
            ApplyGrassBladesMaterialDefaults(bladesMat);

            Material teePadMat = LoadOrCreateMaterial(TeePadMatPath, litShader);
            Color teeConcreteColor = new Color(0.68f, 0.67f, 0.64f, 1f);
            teePadMat.color = teeConcreteColor;
            if (teePadMat.HasProperty("_BaseColor"))
            {
                teePadMat.SetColor("_BaseColor", teeConcreteColor);
            }
            if (teePadMat.HasProperty("_Smoothness"))
            {
                teePadMat.SetFloat("_Smoothness", 0.18f);
            }
            EditorUtility.SetDirty(teePadMat);

            float teeGroundY = SampleGroundHeight(hole.TeePositionXZ.x, hole.TeePositionXZ.y);

            ConcreteTeePad concretePad = Object.FindAnyObjectByType<ConcreteTeePad>();
            if (concretePad != null)
            {
                concretePad.transform.SetPositionAndRotation(
                    new Vector3(hole.TeePositionXZ.x, teeGroundY, hole.TeePositionXZ.y + 0.20f),
                    Quaternion.identity);
                EditorUtility.SetDirty(concretePad.transform);
            }

            GameObject teePad = GameObject.Find("TeePad");
            if (teePad == null)
            {
                teePad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                teePad.name = "TeePad";
            }

            Collider teeCollider = teePad.GetComponent<Collider>();
            if (teeCollider != null)
            {
                Object.DestroyImmediate(teeCollider);
            }

            teePad.transform.SetPositionAndRotation(
                new Vector3(hole.TeePositionXZ.x, teeGroundY + 0.002f, hole.TeePositionXZ.y + 0.20f),
                Quaternion.identity);
            teePad.transform.localScale = new Vector3(1.60f, 0.012f, 3.40f);
            Renderer teeRenderer = teePad.GetComponent<Renderer>();
            if (teeRenderer != null)
            {
                teeRenderer.sharedMaterial = teePadMat;
                if (concretePad != null)
                {
                    teeRenderer.enabled = false;
                }
            }

            GameObject grassFieldObj = GameObject.Find("GrassField");
            if (grassFieldObj == null)
            {
                grassFieldObj = new GameObject("GrassField");
            }
            grassFieldObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            GrassFieldRenderer grassField = grassFieldObj.GetComponent<GrassFieldRenderer>();
            if (grassField == null)
            {
                grassField = grassFieldObj.AddComponent<GrassFieldRenderer>();
            }

            SerializedObject grassSo = new SerializedObject(grassField);
            grassSo.FindProperty("grassMaterial").objectReferenceValue = bladesMat;
            grassSo.FindProperty("groundTransform").objectReferenceValue = ground.transform;
            grassSo.FindProperty("fieldCenterXZ").vector2Value = hole.GrassFieldCenterXZ;
            grassSo.FindProperty("fieldSizeXZ").vector2Value = hole.GrassFieldSizeXZ;
            grassSo.FindProperty("lod0Distance").floatValue = 20f;
            grassSo.FindProperty("fairwayMaxDrawDistance").floatValue = 36f;
            grassSo.FindProperty("maxDrawDistance").floatValue = 76f;
            grassSo.FindProperty("teePadClearRect").rectValue = new Rect(
                hole.TeePositionXZ.x - 1.05f,
                hole.TeePositionXZ.y - 1.75f,
                2.10f,
                3.90f);
            grassSo.ApplyModifiedPropertiesWithoutUndo();
            grassField.ApplyActiveHoleLayout();
            EditorUtility.SetDirty(grassField);

            Debug.Log("[GreyboxSceneSetup] Configured FairwayTurf, GrassField, and TeePad.");
            return grassField;
        }

        private static void ApplyFairwayTurfMaterialDefaults(Material mat)
        {
            if (mat == null) return;
            mat.SetColor("_DeepGrassColor", new Color(0.14f, 0.31f, 0.09f, 1f));
            mat.SetColor("_MidGrassColor", new Color(0.24f, 0.48f, 0.14f, 1f));
            mat.SetColor("_HighlightGrassColor", new Color(0.36f, 0.60f, 0.21f, 1f));
            mat.SetColor("_GreenGrassColor", new Color(0.28f, 0.56f, 0.17f, 1f));
            mat.SetColor("_DryPatchColor", new Color(0.24f, 0.30f, 0.13f, 1f));
            mat.SetColor("_RoughGrassColor", new Color(0.11f, 0.19f, 0.06f, 1f));
            mat.SetColor("_RoughDryThatchColor", new Color(0.28f, 0.24f, 0.11f, 1f));
            mat.SetColor("_RoughSoilColor", new Color(0.16f, 0.12f, 0.07f, 1f));
            mat.SetFloat("_StripeWidth", 4.5f);
            mat.SetFloat("_StripeStrength", 0.095f);
            mat.SetFloat("_MacroScale", 0.045f);
            mat.SetFloat("_MicroScale", 4.2f);
            mat.SetFloat("_NormalStrength", 0.22f);
            mat.SetFloat("_RoughMicroScale", 1.35f);
            mat.SetFloat("_RoughNormalStrength", 0.62f);
            mat.SetFloat("_Smoothness", 0.14f);
            mat.SetColor("_WaterShallowColor", new Color(0.14f, 0.44f, 0.48f, 1f));
            mat.SetColor("_WaterDeepColor", new Color(0.04f, 0.20f, 0.34f, 1f));
            mat.SetColor("_WaterFoamColor", new Color(0.76f, 0.88f, 0.90f, 1f));
            mat.SetColor("_BankSandColor", new Color(0.42f, 0.38f, 0.30f, 1f));
            mat.SetColor("_BankWetColor", new Color(0.20f, 0.18f, 0.14f, 1f));
            mat.SetColor("_ObLineColor", new Color(0.94f, 0.95f, 0.96f, 1f));
            EditorUtility.SetDirty(mat);
        }

        private static void ApplyGrassBladesMaterialDefaults(Material mat)
        {
            if (mat == null) return;
            mat.SetColor("_DeepGrassColor", new Color(0.14f, 0.31f, 0.09f, 1f));
            mat.SetColor("_MidGrassColor", new Color(0.24f, 0.48f, 0.14f, 1f));
            mat.SetColor("_HighlightGrassColor", new Color(0.36f, 0.60f, 0.21f, 1f));
            mat.SetColor("_GreenGrassColor", new Color(0.28f, 0.56f, 0.17f, 1f));
            mat.SetColor("_DryPatchColor", new Color(0.24f, 0.30f, 0.13f, 1f));
            mat.SetColor("_RoughGrassColor", new Color(0.11f, 0.19f, 0.06f, 1f));
            mat.SetColor("_RoughDryThatchColor", new Color(0.28f, 0.24f, 0.11f, 1f));
            mat.SetColor("_RoughSoilColor", new Color(0.16f, 0.12f, 0.07f, 1f));
            mat.SetColor("_RoughTipColor", new Color(0.44f, 0.40f, 0.19f, 1f));
            mat.SetFloat("_StripeWidth", 4.5f);
            mat.SetFloat("_StripeStrength", 0.095f);
            mat.SetFloat("_MacroScale", 0.045f);
            mat.SetFloat("_RootAO", 0.50f);
            mat.SetFloat("_TipBrightness", 0.46f);
            mat.SetFloat("_Translucency", 0.30f);
            mat.SetVector("_WindDirection", new Vector4(0.8f, 0f, 0.6f, 0f));
            mat.SetFloat("_WindSpeed", 1.65f);
            mat.SetFloat("_WindStrength", 0.015f);
            mat.SetFloat("_RoughWindStrength", 0.085f);
            mat.SetFloat("_FadeStartDist", 22.0f);
            mat.SetFloat("_FadeEndDist", 35.0f);
            mat.SetFloat("_RoughFadeStartDist", 56.0f);
            mat.SetFloat("_RoughFadeEndDist", 76.0f);
            EditorUtility.SetDirty(mat);
        }

        private static CourseTreeField ConfigureCourseTrees(GameObject ground)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }

            Shader barkShader = Shader.Find("DiscGolfTour/TreeBark");
            Shader foliageShader = Shader.Find("DiscGolfTour/TreeFoliage");

            if (barkShader == null)
            {
                Debug.LogError("[GreyboxSceneSetup] Missing shader 'DiscGolfTour/TreeBark'.");
                return null;
            }

            if (foliageShader == null)
            {
                Debug.LogError("[GreyboxSceneSetup] Missing shader 'DiscGolfTour/TreeFoliage'.");
                return null;
            }

            Material barkMat = LoadOrCreateMaterial(TreeBarkMatPath, barkShader);
            Material foliageMat = LoadOrCreateMaterial(TreeFoliageMatPath, foliageShader);

            GameObject treeFieldObj = GameObject.Find("CourseTrees");
            if (treeFieldObj == null)
            {
                treeFieldObj = new GameObject("CourseTrees");
            }

            treeFieldObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            CourseTreeField treeField = treeFieldObj.GetComponent<CourseTreeField>();
            if (treeField == null)
            {
                treeField = treeFieldObj.AddComponent<CourseTreeField>();
            }

            SerializedObject treeSo = new SerializedObject(treeField);
            treeSo.FindProperty("barkMaterial").objectReferenceValue = barkMat;
            treeSo.FindProperty("foliageMaterial").objectReferenceValue = foliageMat;
            treeSo.FindProperty("groundTransform").objectReferenceValue = ground != null ? ground.transform : null;
            treeSo.ApplyModifiedPropertiesWithoutUndo();

            treeField.GenerateForActiveHole();
            treeField.RebuildTrees();
            EditorUtility.SetDirty(treeField);

            Debug.Log("[GreyboxSceneSetup] Configured CourseTrees sideline layout.");
            return treeField;
        }

        private static CourseWaterFeature ConfigureWaterFeature()
        {
            if (!AssetDatabase.IsValidFolder(MaterialsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material whiteMat = LoadOrCreateMaterial(ObStakeWhiteMatPath, litShader);
            SetLitMaterialColor(whiteMat, new Color(0.93f, 0.94f, 0.95f, 1f), 0.18f);

            Material redMat = LoadOrCreateMaterial(ObStakeRedMatPath, litShader);
            SetLitMaterialColor(redMat, new Color(0.86f, 0.18f, 0.15f, 1f), 0.22f);

            Material rockMat = LoadOrCreateMaterial(ShoreRockMatPath, litShader);
            SetLitMaterialColor(rockMat, new Color(0.36f, 0.35f, 0.33f, 1f), 0.12f);

            GameObject waterObj = GameObject.Find("CourseWater");
            if (waterObj == null)
            {
                waterObj = new GameObject("CourseWater");
            }

            waterObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            CourseWaterFeature waterFeature = waterObj.GetComponent<CourseWaterFeature>();
            if (waterFeature == null)
            {
                waterFeature = waterObj.AddComponent<CourseWaterFeature>();
            }

            SerializedObject waterSo = new SerializedObject(waterFeature);
            waterSo.FindProperty("obStakeWhiteMaterial").objectReferenceValue = whiteMat;
            waterSo.FindProperty("obStakeRedMaterial").objectReferenceValue = redMat;
            waterSo.FindProperty("shoreRockMaterial").objectReferenceValue = rockMat;
            waterSo.ApplyModifiedPropertiesWithoutUndo();

            waterFeature.RebuildForActiveHole();
            EditorUtility.SetDirty(waterFeature);
            return waterFeature;
        }

        private static void SetLitMaterialColor(Material mat, Color color, float smoothness)
        {
            if (mat == null) return;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        private static void EnsureEventSystem()
        {
            EventSystem es = Object.FindAnyObjectByType<EventSystem>();
            GameObject esObj;
            if (es == null)
            {
                esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
            }
            else
            {
                esObj = es.gameObject;
            }

            StandaloneInputModule legacyModule = esObj.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
            {
                Object.DestroyImmediate(legacyModule);
            }

            if (esObj.GetComponent<InputSystemUIInputModule>() == null)
            {
                esObj.AddComponent<InputSystemUIInputModule>();
            }
        }

        private static FlightPreviewRenderer ConfigureFlightPreview()
        {
            if (!AssetDatabase.IsValidFolder(MaterialsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }

            Shader previewShader = Shader.Find("DiscGolfTour/FlightPreview")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");

            Material previewMat = LoadOrCreateMaterial(FlightPreviewMatPath, previewShader);

            GameObject previewObj = GameObject.Find("FlightPreview");
            if (previewObj == null)
            {
                previewObj = new GameObject("FlightPreview");
            }

            previewObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            previewObj.layer = FollowCamController.HiddenTrailLayer;

            FlightPreviewRenderer rendererComp = previewObj.GetComponent<FlightPreviewRenderer>();
            if (rendererComp == null)
            {
                rendererComp = previewObj.AddComponent<FlightPreviewRenderer>();
            }

            MeshRenderer mr = previewObj.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = previewMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            return rendererComp;
        }

        private static HoleMinimapUI ConfigureHudCanvas(
            ThrowTestController controller,
            Transform targetTransform,
            FlightPreviewRenderer preview)
        {
            GameObject existingCanvas = GameObject.Find("HUDCanvas");
            if (existingCanvas != null)
            {
                Object.DestroyImmediate(existingCanvas);
            }

            GameObject canvasObj = new GameObject("HUDCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                ?? Font.CreateDynamicFontFromOSFont("Arial", 14);

            BuildAimCrosshair(canvasObj.GetComponent<RectTransform>(), controller);
            HoleMinimapUI minimap = BuildMinimapCard(canvasObj.transform, uiFont, controller, targetTransform);
            BuildPreThrowPanel(canvasObj.transform, uiFont, controller);
            ThrowMeterUI throwMeter = BuildThrowMeter(canvasObj.transform);
            AfterShotSummaryUI afterShotSummary = BuildAfterShotSummaryCard(canvasObj.transform, uiFont);

            if (controller != null)
            {
                SerializedObject so = new SerializedObject(controller);
                so.FindProperty("throwMeter").objectReferenceValue = throwMeter;
                so.FindProperty("afterShotSummary").objectReferenceValue = afterShotSummary;
                so.FindProperty("holeMinimap").objectReferenceValue = minimap;
                if (preview != null)
                {
                    so.FindProperty("flightPreview").objectReferenceValue = preview;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(controller);

                DiscPreset preset = controller.SelectedDisc;
                ThrowErrorModel.MeterDifficultyParams diff =
                    ThrowErrorModel.ComputeDifficulty(controller.IntendedPowerPercent, preset.Properties.Speed);
                throwMeter.ConfigurePreThrow(controller.IntendedHyzerAngleDeg, diff);

                if (preview != null)
                {
                    preview.SetVisible(true);
                    preview.UpdatePreview(
                        controller.ThrowOriginWorld,
                        preset.Properties,
                        controller.IntendedAimYawDeg,
                        controller.IntendedLaunchAngleDeg,
                        controller.IntendedHyzerAngleDeg,
                        controller.IntendedPowerPercent);
                }
            }

            Debug.Log("[GreyboxSceneSetup] Configured HUDCanvas (Minimap, PreThrowHUD, ThrowMeter) & FlightPreview.");
            return minimap;
        }

        private static HoleMinimapUI BuildMinimapCard(
            Transform canvasParent,
            Font uiFont,
            ThrowTestController controller,
            Transform targetTransform)
        {
            GameObject cardObj = new GameObject("MinimapCard");
            cardObj.transform.SetParent(canvasParent, false);
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(1f, 1f);
            cardRect.anchorMax = new Vector2(1f, 1f);
            cardRect.pivot = new Vector2(1f, 1f);
            cardRect.anchoredPosition = new Vector2(-20f, -20f);
            cardRect.sizeDelta = new Vector2(240f, 376f);

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.06f, 0.10f, 0.08f, 0.88f);
            cardBg.raycastTarget = true;

            HoleMinimapUI minimap = cardObj.AddComponent<HoleMinimapUI>();

            Button prevHoleBtn = CreateUiButton(
                cardObj.transform, "PrevHoleBtn", uiFont, "<", 12,
                new Color(0.16f, 0.24f, 0.20f, 0.95f), Color.white,
                new Vector2(6f, -5f), new Vector2(24f, 24f));

            Button nextHoleBtn = CreateUiButton(
                cardObj.transform, "NextHoleBtn", uiFont, ">", 12,
                new Color(0.16f, 0.24f, 0.20f, 0.95f), Color.white,
                new Vector2(210f, -5f), new Vector2(24f, 24f));

            // Header text
            GameObject headerObj = new GameObject("HeaderText");
            headerObj.transform.SetParent(cardObj.transform, false);
            RectTransform headerRect = headerObj.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0.5f, 1f);
            headerRect.anchorMax = new Vector2(0.5f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -3f);
            headerRect.sizeDelta = new Vector2(172f, 28f);

            Text headerText = headerObj.AddComponent<Text>();
            headerText.font = uiFont;
            headerText.alignment = TextAnchor.MiddleCenter;
            headerText.fontStyle = FontStyle.Bold;
            headerText.fontSize = 12;
            headerText.color = new Color(0.90f, 0.96f, 0.90f, 0.96f);
            int initialDistM = Mathf.RoundToInt(Vector2.Distance(FairwayContour.TeePositionXZ, FairwayContour.BasketPositionXZ));
            headerText.text = $"HOLE {FairwayContour.HoleNumber}  \u2022  PAR {FairwayContour.HolePar}  \u2022  {initialDistM} M";
            headerText.raycastTarget = false;

            // Masked map viewport
            GameObject viewportObj = new GameObject("MapViewport");
            viewportObj.transform.SetParent(cardObj.transform, false);
            RectTransform viewportRect = viewportObj.AddComponent<RectTransform>();
            viewportRect.anchorMin = new Vector2(0.5f, 0.5f);
            viewportRect.anchorMax = new Vector2(0.5f, 0.5f);
            viewportRect.pivot = new Vector2(0.5f, 0.5f);
            viewportRect.anchoredPosition = new Vector2(0f, -3f);
            viewportRect.sizeDelta = new Vector2(224f, 320f);
            viewportObj.AddComponent<RectMask2D>();

            // Fairway RawImage filling viewport
            GameObject mapImgObj = new GameObject("FairwayMap");
            mapImgObj.transform.SetParent(viewportObj.transform, false);
            RectTransform mapImgRect = mapImgObj.AddComponent<RectTransform>();
            mapImgRect.anchorMin = Vector2.zero;
            mapImgRect.anchorMax = Vector2.one;
            mapImgRect.offsetMin = Vector2.zero;
            mapImgRect.offsetMax = Vector2.zero;
            RawImage fairwayMapImage = mapImgObj.AddComponent<RawImage>();
            fairwayMapImage.raycastTarget = false;

            // Aim line polyline
            GameObject aimObj = new GameObject("AimLine");
            aimObj.transform.SetParent(viewportObj.transform, false);
            RectTransform aimRect = aimObj.AddComponent<RectTransform>();
            aimRect.anchorMin = new Vector2(0.5f, 0.5f);
            aimRect.anchorMax = new Vector2(0.5f, 0.5f);
            aimRect.pivot = new Vector2(0.5f, 0.5f);
            aimRect.anchoredPosition = Vector2.zero;
            aimRect.sizeDelta = new Vector2(224f, 320f);
            MinimapPolylineGraphic aimLine = aimObj.AddComponent<MinimapPolylineGraphic>();
            aimLine.color = new Color(0.65f, 0.92f, 1.0f, 0.42f);
            aimLine.raycastTarget = false;

            // Live flight trail polyline
            GameObject trailObj = new GameObject("FlightTrail");
            trailObj.transform.SetParent(viewportObj.transform, false);
            RectTransform trailRect = trailObj.AddComponent<RectTransform>();
            trailRect.anchorMin = new Vector2(0.5f, 0.5f);
            trailRect.anchorMax = new Vector2(0.5f, 0.5f);
            trailRect.pivot = new Vector2(0.5f, 0.5f);
            trailRect.anchoredPosition = Vector2.zero;
            trailRect.sizeDelta = new Vector2(224f, 320f);
            MinimapPolylineGraphic flightTrail = trailObj.AddComponent<MinimapPolylineGraphic>();
            flightTrail.color = new Color(1.0f, 0.80f, 0.20f, 0.92f);
            flightTrail.raycastTarget = false;

            // Target bullseye marker
            RawImage targetMarker = CreateMinimapMarker(viewportObj.transform, "TargetMarker", 18f);

            // Player / Tee origin marker
            RawImage playerMarker = CreateMinimapMarker(viewportObj.transform, "PlayerMarker", 16f);

            // Live disc marker
            RawImage discMarker = CreateMinimapMarker(viewportObj.transform, "DiscMarker", 11f);
            discMarker.enabled = false;

            // Legend footer
            GameObject legendObj = new GameObject("LegendFooter");
            legendObj.transform.SetParent(cardObj.transform, false);
            RectTransform legendRect = legendObj.AddComponent<RectTransform>();
            legendRect.anchorMin = new Vector2(0f, 0f);
            legendRect.anchorMax = new Vector2(1f, 0f);
            legendRect.pivot = new Vector2(0.5f, 0f);
            legendRect.anchoredPosition = new Vector2(0f, 2f);
            legendRect.sizeDelta = new Vector2(-12f, 22f);

            Text legendText = legendObj.AddComponent<Text>();
            legendText.font = uiFont;
            legendText.supportRichText = true;
            legendText.alignment = TextAnchor.MiddleCenter;
            legendText.fontStyle = FontStyle.Bold;
            legendText.fontSize = 11;
            legendText.color = new Color(0.82f, 0.90f, 0.84f, 0.90f);
            legendText.text = "<color=#2EBDFC>\u25CF</color> TEE     <color=#F24233>\u25CE</color> TARGET";
            legendText.raycastTarget = false;

            SerializedObject minimapSo = new SerializedObject(minimap);
            minimapSo.FindProperty("throwController").objectReferenceValue = controller;
            minimapSo.FindProperty("targetTransform").objectReferenceValue = targetTransform;
            minimapSo.FindProperty("treeField").objectReferenceValue = Object.FindAnyObjectByType<CourseTreeField>();
            minimapSo.FindProperty("mapViewport").objectReferenceValue = viewportRect;
            minimapSo.FindProperty("fairwayMapImage").objectReferenceValue = fairwayMapImage;
            minimapSo.FindProperty("playerMarker").objectReferenceValue = playerMarker;
            minimapSo.FindProperty("targetMarker").objectReferenceValue = targetMarker;
            minimapSo.FindProperty("discMarker").objectReferenceValue = discMarker;
            minimapSo.FindProperty("aimLine").objectReferenceValue = aimLine;
            minimapSo.FindProperty("flightTrail").objectReferenceValue = flightTrail;
            minimapSo.FindProperty("headerText").objectReferenceValue = headerText;
            minimapSo.FindProperty("legendText").objectReferenceValue = legendText;
            minimapSo.FindProperty("prevHoleButton").objectReferenceValue = prevHoleBtn;
            minimapSo.FindProperty("nextHoleButton").objectReferenceValue = nextHoleBtn;
            minimapSo.FindProperty("worldMinX").floatValue = FairwayContour.WorldMinX;
            minimapSo.FindProperty("worldMaxX").floatValue = FairwayContour.WorldMaxX;
            minimapSo.FindProperty("worldMinZ").floatValue = FairwayContour.WorldMinZ;
            minimapSo.FindProperty("worldMaxZ").floatValue = FairwayContour.WorldMaxZ;
            minimapSo.ApplyModifiedPropertiesWithoutUndo();

            minimap.RefreshImmediate();
            EditorUtility.SetDirty(minimap);
            return minimap;
        }

        private static void BuildPreThrowPanel(Transform canvasParent, Font uiFont, ThrowTestController controller)
        {
            GameObject panelObj = new GameObject("PreThrowPanel");
            panelObj.transform.SetParent(canvasParent, false);
            RectTransform panelRect = panelObj.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(20f, -20f);
            panelRect.sizeDelta = new Vector2(336f, 344f);

            Image panelBg = panelObj.AddComponent<Image>();
            panelBg.color = new Color(0.06f, 0.10f, 0.08f, 0.86f);
            panelBg.raycastTarget = true;

            PreThrowHUD hud = panelObj.AddComponent<PreThrowHUD>();

            // Row 1: Header + camera buttons
            Text headerLabel = CreateUiText(
                panelObj.transform, "PanelHeader", uiFont, "SHOT SETUP", 13, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Color(0.90f, 0.96f, 0.90f, 0.96f),
                new Vector2(14f, -14f), new Vector2(118f, 26f));

            Button behindBtn = CreateUiButton(panelObj.transform, "BehindCamBtn", uiFont, "Behind", 11,
                new Color(0.18f, 0.24f, 0.21f, 0.95f), Color.white,
                new Vector2(142f, -14f), new Vector2(56f, 26f));
            Button westBtn = CreateUiButton(panelObj.transform, "WestCamBtn", uiFont, "West", 11,
                new Color(0.18f, 0.24f, 0.21f, 0.95f), Color.white,
                new Vector2(204f, -14f), new Vector2(56f, 26f));
            Button topBtn = CreateUiButton(panelObj.transform, "TopCamBtn", uiFont, "Top", 11,
                new Color(0.18f, 0.24f, 0.21f, 0.95f), Color.white,
                new Vector2(266f, -14f), new Vector2(56f, 26f));

            // Row 2: Disc selector box
            GameObject discBox = new GameObject("DiscSelectorBox");
            discBox.transform.SetParent(panelObj.transform, false);
            RectTransform discBoxRect = discBox.AddComponent<RectTransform>();
            discBoxRect.anchorMin = new Vector2(0f, 1f);
            discBoxRect.anchorMax = new Vector2(0f, 1f);
            discBoxRect.pivot = new Vector2(0f, 1f);
            discBoxRect.anchoredPosition = new Vector2(14f, -48f);
            discBoxRect.sizeDelta = new Vector2(308f, 54f);
            Image discBoxBg = discBox.AddComponent<Image>();
            discBoxBg.color = new Color(1f, 1f, 1f, 0.06f);
            discBoxBg.raycastTarget = false;

            Button prevDiscBtn = CreateUiButton(discBox.transform, "PrevDiscBtn", uiFont, "<", 14,
                new Color(0.16f, 0.22f, 0.19f, 0.95f), Color.white,
                new Vector2(6f, -9f), new Vector2(28f, 36f));
            Button nextDiscBtn = CreateUiButton(discBox.transform, "NextDiscBtn", uiFont, ">", 14,
                new Color(0.16f, 0.22f, 0.19f, 0.95f), Color.white,
                new Vector2(274f, -9f), new Vector2(28f, 36f));

            GameObject swatchObj = new GameObject("DiscSwatch");
            swatchObj.transform.SetParent(discBox.transform, false);
            RectTransform swatchRect = swatchObj.AddComponent<RectTransform>();
            swatchRect.anchorMin = new Vector2(0f, 1f);
            swatchRect.anchorMax = new Vector2(0f, 1f);
            swatchRect.pivot = new Vector2(0f, 1f);
            swatchRect.anchoredPosition = new Vector2(42f, -14f);
            swatchRect.sizeDelta = new Vector2(26f, 26f);
            Image discSwatchImg = swatchObj.AddComponent<Image>();
            discSwatchImg.raycastTarget = false;

            Text discTitleText = CreateUiText(
                discBox.transform, "DiscTitleText", uiFont, "Fairway Pro  \u2022  Fairway Driver", 13, FontStyle.Bold,
                TextAnchor.MiddleLeft, Color.white,
                new Vector2(76f, -6f), new Vector2(192f, 22f));
            Text discNumbersText = CreateUiText(
                discBox.transform, "DiscNumbersText", uiFont, "7  |  5  |  -0.5  |  2", 12, FontStyle.Normal,
                TextAnchor.MiddleLeft, new Color(0.76f, 0.90f, 0.80f, 0.95f),
                new Vector2(76f, -27f), new Vector2(192f, 20f));

            // Row 3: Aim target readout (controlled by dragging on-screen crosshair)
            CreateUiText(
                panelObj.transform, "AimLabel", uiFont, "Aim (Drag Target)", 12, FontStyle.Normal,
                TextAnchor.MiddleLeft, new Color(0.78f, 0.88f, 0.82f, 0.94f),
                new Vector2(14f, -110f), new Vector2(132f, 22f));
            Text aimValText = CreateUiText(
                panelObj.transform, "AimValueText", uiFont, "Center  \u2022  9.0\u00B0 Up", 12, FontStyle.Bold,
                TextAnchor.MiddleRight, new Color(0.74f, 0.96f, 1.0f, 0.96f),
                new Vector2(148f, -110f), new Vector2(174f, 22f));

            // Rows 4-5: Power & Hyzer sliders
            Slider powerSlider = CreateLabeledSlider(panelObj.transform, uiFont, "Power", -142f, ThrowErrorModel.MinPowerPercent, ThrowErrorModel.MaxPowerPercent, 85f, out Text powerValText);
            Slider hyzerSlider = CreateLabeledSlider(panelObj.transform, uiFont, "Hyzer Angle", -194f, ThrowTestController.MinHyzerAngleDeg, ThrowTestController.MaxHyzerAngleDeg, 0f, out Text hyzerValText);

            // Row 6: Action + Reset
            Button actionBtn = CreateUiButton(panelObj.transform, "ActionBtn", uiFont, "Start Throw (Space)", 13,
                new Color(0.18f, 0.56f, 0.28f, 0.96f), Color.white,
                new Vector2(14f, -256f), new Vector2(202f, 38f));
            Text actionBtnText = actionBtn.GetComponentInChildren<Text>();

            Button resetBtn = CreateUiButton(panelObj.transform, "ResetBtn", uiFont, "Reset (R)", 12,
                new Color(0.22f, 0.26f, 0.25f, 0.96f), Color.white,
                new Vector2(224f, -256f), new Vector2(98f, 38f));

            // Row 7: Summary line
            Text summaryText = CreateUiText(
                panelObj.transform, "FlightSummaryText", uiFont, "Tee  \u2022  80.0 m to Pin", 12, FontStyle.Normal,
                TextAnchor.MiddleCenter, new Color(0.80f, 0.90f, 0.82f, 0.92f),
                new Vector2(14f, -302f), new Vector2(308f, 30f));

            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("throwController").objectReferenceValue = controller;
            hudSo.FindProperty("panelHeaderText").objectReferenceValue = headerLabel;
            hudSo.FindProperty("behindCamButton").objectReferenceValue = behindBtn;
            hudSo.FindProperty("westCamButton").objectReferenceValue = westBtn;
            hudSo.FindProperty("topCamButton").objectReferenceValue = topBtn;
            hudSo.FindProperty("prevDiscButton").objectReferenceValue = prevDiscBtn;
            hudSo.FindProperty("nextDiscButton").objectReferenceValue = nextDiscBtn;
            hudSo.FindProperty("discSwatchImage").objectReferenceValue = discSwatchImg;
            hudSo.FindProperty("discTitleText").objectReferenceValue = discTitleText;
            hudSo.FindProperty("discNumbersText").objectReferenceValue = discNumbersText;
            hudSo.FindProperty("aimValueText").objectReferenceValue = aimValText;
            hudSo.FindProperty("powerSlider").objectReferenceValue = powerSlider;
            hudSo.FindProperty("powerValueText").objectReferenceValue = powerValText;
            hudSo.FindProperty("hyzerSlider").objectReferenceValue = hyzerSlider;
            hudSo.FindProperty("hyzerValueText").objectReferenceValue = hyzerValText;
            hudSo.FindProperty("actionButton").objectReferenceValue = actionBtn;
            hudSo.FindProperty("actionButtonText").objectReferenceValue = actionBtnText;
            hudSo.FindProperty("resetButton").objectReferenceValue = resetBtn;
            hudSo.FindProperty("flightSummaryText").objectReferenceValue = summaryText;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static AimCrosshairUI BuildAimCrosshair(RectTransform canvasRect, ThrowTestController controller)
        {
            GameObject crosshairObj = new GameObject("AimCrosshair");
            crosshairObj.transform.SetParent(canvasRect, false);
            RectTransform rect = crosshairObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(76f, 76f);

            CanvasGroup cg = crosshairObj.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;

            RawImage img = crosshairObj.AddComponent<RawImage>();
            img.raycastTarget = true;

            AimCrosshairUI crosshair = crosshairObj.AddComponent<AimCrosshairUI>();

            SerializedObject so = new SerializedObject(crosshair);
            so.FindProperty("throwController").objectReferenceValue = controller;
            so.FindProperty("canvasRect").objectReferenceValue = canvasRect;
            so.FindProperty("crosshairRect").objectReferenceValue = rect;
            so.FindProperty("canvasGroup").objectReferenceValue = cg;
            so.FindProperty("reticleImage").objectReferenceValue = img;
            so.ApplyModifiedPropertiesWithoutUndo();

            crosshair.RefreshPositionImmediate();
            EditorUtility.SetDirty(crosshair);
            return crosshair;
        }

        private static ThrowMeterUI BuildThrowMeter(Transform canvasParent)
        {
            GameObject meterObj = new GameObject("ThrowMeter");
            meterObj.transform.SetParent(canvasParent, false);
            RectTransform meterRect = meterObj.AddComponent<RectTransform>();
            meterRect.anchorMin = new Vector2(0.5f, 0f);
            meterRect.anchorMax = new Vector2(0.5f, 0f);
            meterRect.pivot = new Vector2(0.5f, 0f);
            meterRect.anchoredPosition = new Vector2(0f, 16f);
            meterRect.sizeDelta = new Vector2(720f, 440f);

            CanvasGroup cg = meterObj.AddComponent<CanvasGroup>();
            cg.interactable = false;
            cg.blocksRaycasts = false;
            cg.alpha = 0.78f;

            ThrowMeterUI meter = meterObj.AddComponent<ThrowMeterUI>();

            RawImage glowImg = CreateMeterRawImage(meterObj.transform, "BackdropGlow", new Vector2(700f, 340f),
                new Color(0.04f, 0.08f, 0.06f, 0.80f));

            // Target slant slot
            GameObject slotObj = new GameObject("TargetSlotRoot");
            slotObj.transform.SetParent(meterObj.transform, false);
            RectTransform slotRect = slotObj.AddComponent<RectTransform>();
            slotRect.anchorMin = new Vector2(0.5f, 0.5f);
            slotRect.anchorMax = new Vector2(0.5f, 0.5f);
            slotRect.pivot = new Vector2(0.5f, 0.5f);
            slotRect.anchoredPosition = Vector2.zero;
            slotRect.sizeDelta = new Vector2(600f, 112f);

            RawImage targetCenterFill = CreateMeterRawImage(slotObj.transform, "TargetCenterFill",
                new Vector2(584f, 44f), new Color(0.22f, 0.85f, 0.45f, 0.22f));

            RectTransform upperGuide = CreateMeterGuideLine(slotObj.transform, "TargetUpperGuide",
                new Vector2(588f, 4f), new Color(0.52f, 0.98f, 0.68f, 0.70f));
            RectTransform lowerGuide = CreateMeterGuideLine(slotObj.transform, "TargetLowerGuide",
                new Vector2(588f, 4f), new Color(0.52f, 0.98f, 0.68f, 0.70f));

            // See-saw bar + Stage 2 timing elements
            GameObject barObj = new GameObject("SeeSawBarRoot");
            barObj.transform.SetParent(meterObj.transform, false);
            RectTransform barRect = barObj.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.5f, 0.5f);
            barRect.anchorMax = new Vector2(0.5f, 0.5f);
            barRect.pivot = new Vector2(0.5f, 0.5f);
            barRect.anchoredPosition = Vector2.zero;
            barRect.sizeDelta = new Vector2(ThrowMeterUI.BarWidthPx, 24f);

            RawImage barFill = CreateMeterRawImage(barObj.transform, "SeeSawBarFill",
                new Vector2(ThrowMeterUI.BarWidthPx, 24f), new Color(0.86f, 0.92f, 0.96f, 0.78f));

            RawImage outerZoneImg = CreateMeterRawImage(barObj.transform, "TimingOuterZone",
                new Vector2(ThrowMeterUI.TrackHalfSpanPx * 2f, 24f), new Color(0.95f, 0.58f, 0.16f, 0.35f));
            outerZoneImg.gameObject.SetActive(false);

            RawImage sweetZoneImg = CreateMeterRawImage(barObj.transform, "TimingSweetZone",
                new Vector2(120f, 24f), new Color(0.24f, 0.92f, 0.48f, 0.85f));
            sweetZoneImg.gameObject.SetActive(false);

            RawImage fulcrumDot = CreateMeterRawImage(barObj.transform, "CenterFulcrumDot",
                new Vector2(16f, 16f), new Color(1f, 1f, 1f, 0.92f));

            RawImage puckImg = CreateMeterRawImage(barObj.transform, "ReleasePuck",
                new Vector2(36f, 44f), Color.white);
            puckImg.enabled = false;

            SerializedObject meterSo = new SerializedObject(meter);
            meterSo.FindProperty("canvasGroup").objectReferenceValue = cg;
            meterSo.FindProperty("backdropGlow").objectReferenceValue = glowImg;
            meterSo.FindProperty("targetSlotRoot").objectReferenceValue = slotRect;
            meterSo.FindProperty("targetUpperGuide").objectReferenceValue = upperGuide;
            meterSo.FindProperty("targetLowerGuide").objectReferenceValue = lowerGuide;
            meterSo.FindProperty("targetCenterFill").objectReferenceValue = targetCenterFill;
            meterSo.FindProperty("seeSawBarRoot").objectReferenceValue = barRect;
            meterSo.FindProperty("seeSawBarFill").objectReferenceValue = barFill;
            meterSo.FindProperty("timingOuterZone").objectReferenceValue = outerZoneImg.rectTransform;
            meterSo.FindProperty("timingSweetZone").objectReferenceValue = sweetZoneImg.rectTransform;
            meterSo.FindProperty("releasePuckRect").objectReferenceValue = puckImg.rectTransform;
            meterSo.FindProperty("releasePuckImage").objectReferenceValue = puckImg;
            meterSo.FindProperty("centerFulcrumDot").objectReferenceValue = fulcrumDot;
            meterSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(meter);
            return meter;
        }

        private static AfterShotSummaryUI BuildAfterShotSummaryCard(Transform canvasParent, Font uiFont)
        {
            Transform existing = canvasParent.Find("AfterShotSummaryCard");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            GameObject cardObj = new GameObject("AfterShotSummaryCard");
            cardObj.transform.SetParent(canvasParent, false);
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 1f);
            cardRect.anchorMax = new Vector2(0.5f, 1f);
            cardRect.pivot = new Vector2(0.5f, 1f);
            cardRect.anchoredPosition = new Vector2(0f, -20f);
            cardRect.sizeDelta = new Vector2(376f, 104f);

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.06f, 0.09f, 0.13f, 0.90f);
            cardBg.raycastTarget = false;

            CanvasGroup cg = cardObj.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            AfterShotSummaryUI summary = cardObj.AddComponent<AfterShotSummaryUI>();

            GameObject accentObj = new GameObject("AccentBar");
            accentObj.transform.SetParent(cardObj.transform, false);
            RectTransform accentRect = accentObj.AddComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 1f);
            accentRect.anchorMax = new Vector2(1f, 1f);
            accentRect.pivot = new Vector2(0.5f, 1f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(0f, 4f);
            Image accentImg = accentObj.AddComponent<Image>();
            accentImg.color = new Color(0.32f, 0.72f, 0.98f, 1f);
            accentImg.raycastTarget = false;

            Text titleText = CreateUiText(
                cardObj.transform,
                "TitleText",
                uiFont,
                "SHOT 1 SUMMARY",
                12,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                new Color(0.84f, 0.90f, 0.97f, 1f),
                new Vector2(16f, -10f),
                new Vector2(344f, 20f));

            GameObject hDivObj = new GameObject("HorizontalDivider");
            hDivObj.transform.SetParent(cardObj.transform, false);
            RectTransform hDivRect = hDivObj.AddComponent<RectTransform>();
            hDivRect.anchorMin = new Vector2(0f, 1f);
            hDivRect.anchorMax = new Vector2(0f, 1f);
            hDivRect.pivot = new Vector2(0f, 1f);
            hDivRect.anchoredPosition = new Vector2(16f, -34f);
            hDivRect.sizeDelta = new Vector2(344f, 1f);
            Image hDivImg = hDivObj.AddComponent<Image>();
            hDivImg.color = new Color(1f, 1f, 1f, 0.10f);
            hDivImg.raycastTarget = false;

            CreateUiText(
                cardObj.transform,
                "ShotDistanceLabel",
                uiFont,
                "HOW FAR IT WENT",
                10,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                new Color(0.62f, 0.72f, 0.84f, 1f),
                new Vector2(14f, -42f),
                new Vector2(166f, 16f));

            Text shotDistanceValue = CreateUiText(
                cardObj.transform,
                "ShotDistanceValue",
                uiFont,
                "0.0 m",
                24,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                Color.white,
                new Vector2(14f, -60f),
                new Vector2(166f, 34f));

            GameObject vDivObj = new GameObject("Divider");
            vDivObj.transform.SetParent(cardObj.transform, false);
            RectTransform vDivRect = vDivObj.AddComponent<RectTransform>();
            vDivRect.anchorMin = new Vector2(0f, 1f);
            vDivRect.anchorMax = new Vector2(0f, 1f);
            vDivRect.pivot = new Vector2(0f, 1f);
            vDivRect.anchoredPosition = new Vector2(188f, -42f);
            vDivRect.sizeDelta = new Vector2(1f, 50f);
            Image vDivImg = vDivObj.AddComponent<Image>();
            vDivImg.color = new Color(1f, 1f, 1f, 0.14f);
            vDivImg.raycastTarget = false;

            CreateUiText(
                cardObj.transform,
                "ToPinLabel",
                uiFont,
                "FROM THE PIN",
                10,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                new Color(0.62f, 0.72f, 0.84f, 1f),
                new Vector2(196f, -42f),
                new Vector2(166f, 16f));

            Text toPinValue = CreateUiText(
                cardObj.transform,
                "ToPinValue",
                uiFont,
                "0.0 m",
                24,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                Color.white,
                new Vector2(196f, -60f),
                new Vector2(166f, 34f));

            SerializedObject summarySo = new SerializedObject(summary);
            summarySo.FindProperty("canvasGroup").objectReferenceValue = cg;
            summarySo.FindProperty("accentBar").objectReferenceValue = accentImg;
            summarySo.FindProperty("titleText").objectReferenceValue = titleText;
            summarySo.FindProperty("shotDistanceValueText").objectReferenceValue = shotDistanceValue;
            summarySo.FindProperty("toPinValueText").objectReferenceValue = toPinValue;
            summarySo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(summary);
            return summary;
        }

        private static RawImage CreateMeterRawImage(Transform parent, string name, Vector2 size, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;

            RawImage img = obj.AddComponent<RawImage>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform CreateMeterGuideLine(Transform parent, string name, Vector2 size, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;

            Image img = obj.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static Text CreateUiText(
            Transform parent,
            string name,
            Font font,
            string textValue,
            int fontSize,
            FontStyle fontStyle,
            TextAnchor alignment,
            Color color,
            Vector2 topLeftPos,
            Vector2 size)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            Text txt = obj.AddComponent<Text>();
            txt.font = font;
            txt.text = textValue;
            txt.fontSize = fontSize;
            txt.fontStyle = fontStyle;
            txt.alignment = alignment;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static Button CreateUiButton(
            Transform parent,
            string name,
            Font font,
            string label,
            int fontSize,
            Color bgColor,
            Color textColor,
            Vector2 topLeftPos,
            Vector2 size)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            Image bg = obj.AddComponent<Image>();
            bg.color = bgColor;

            Button btn = obj.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(obj.transform, false);
            RectTransform txtRt = txtObj.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            Text txt = txtObj.AddComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = textColor;
            txt.raycastTarget = false;

            return btn;
        }

        private static Slider CreateLabeledSlider(
            Transform parent,
            Font font,
            string label,
            float yOffset,
            float minValue,
            float maxValue,
            float defaultValue,
            out Text valueText)
        {
            CreateUiText(parent, label + "Label", font, label, 12, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Color(0.84f, 0.92f, 0.86f, 0.95f),
                new Vector2(14f, yOffset), new Vector2(148f, 18f));

            valueText = CreateUiText(parent, label + "Value", font, string.Empty, 12, FontStyle.Normal,
                TextAnchor.MiddleRight, new Color(0.92f, 0.98f, 0.94f, 0.96f),
                new Vector2(166f, yOffset), new Vector2(156f, 18f));

            GameObject sliderObj = new GameObject(label + "Slider");
            sliderObj.transform.SetParent(parent, false);
            RectTransform sliderRt = sliderObj.AddComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0f, 1f);
            sliderRt.anchorMax = new Vector2(0f, 1f);
            sliderRt.pivot = new Vector2(0f, 1f);
            sliderRt.anchoredPosition = new Vector2(14f, yOffset - 22f);
            sliderRt.sizeDelta = new Vector2(308f, 20f);

            // Track background
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.5f);
            bgRt.anchorMax = new Vector2(1f, 0.5f);
            bgRt.pivot = new Vector2(0.5f, 0.5f);
            bgRt.anchoredPosition = Vector2.zero;
            bgRt.sizeDelta = new Vector2(0f, 6f);
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(1f, 1f, 1f, 0.16f);

            // Fill area
            GameObject fillAreaObj = new GameObject("Fill Area");
            fillAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform fillAreaRt = fillAreaObj.AddComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
            fillAreaRt.pivot = new Vector2(0.5f, 0.5f);
            fillAreaRt.anchoredPosition = Vector2.zero;
            fillAreaRt.sizeDelta = new Vector2(-12f, 6f);

            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillAreaObj.transform, false);
            RectTransform fillRt = fillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = new Color(0.28f, 0.78f, 0.44f, 0.90f);

            // Handle slide area
            GameObject handleAreaObj = new GameObject("Handle Slide Area");
            handleAreaObj.transform.SetParent(sliderObj.transform, false);
            RectTransform handleAreaRt = handleAreaObj.AddComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(7f, 0f);
            handleAreaRt.offsetMax = new Vector2(-7f, 0f);

            GameObject handleObj = new GameObject("Handle");
            handleObj.transform.SetParent(handleAreaObj.transform, false);
            RectTransform handleRt = handleObj.AddComponent<RectTransform>();
            handleRt.anchorMin = new Vector2(0.5f, 0.5f);
            handleRt.anchorMax = new Vector2(0.5f, 0.5f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(14f, 18f);
            Image handleImg = handleObj.AddComponent<Image>();
            handleImg.color = Color.white;

            Slider slider = sliderObj.AddComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.SetValueWithoutNotify(defaultValue);
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        private static RawImage CreateMinimapMarker(Transform parent, string name, float sizePx)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(sizePx, sizePx);

            RawImage img = obj.AddComponent<RawImage>();
            img.raycastTarget = false;
            return img;
        }

        [MenuItem("Disc Golf Tour/Setup Disc Visual")]
        public static void SetupDiscVisualMenu()
        {
            GameObject disc = GameObject.Find("Disc");
            if (disc == null)
            {
                Debug.LogWarning("[GreyboxSceneSetup] Could not find 'Disc' GameObject in active scene.");
                return;
            }

            ConfigureDiscVisual(disc);
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureDiscVisual(GameObject disc)
        {
            if (disc == null)
            {
                return;
            }

            if (!AssetDatabase.IsValidFolder(MaterialsDir))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }

            Mesh discMesh = LoadPrimaryMesh(DiscModelPath);
            MeshFilter mf = disc.GetComponent<MeshFilter>();
            if (mf != null && discMesh != null)
            {
                mf.sharedMesh = discMesh;
            }

            Collider col = disc.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material plasticMat = LoadOrCreateMaterial(DiscPlasticMatPath, litShader);
            plasticMat.color = Color.white;
            if (plasticMat.HasProperty("_BaseColor"))
            {
                plasticMat.SetColor("_BaseColor", Color.white);
            }
            if (plasticMat.HasProperty("_Smoothness"))
            {
                plasticMat.SetFloat("_Smoothness", 0.72f);
            }
            if (plasticMat.HasProperty("_Metallic"))
            {
                plasticMat.SetFloat("_Metallic", 0f);
            }
            EditorUtility.SetDirty(plasticMat);

            MeshRenderer mr = disc.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = plasticMat;
            }

            disc.transform.localScale = Vector3.one;
            EditorUtility.SetDirty(disc);
            Debug.Log($"[GreyboxSceneSetup] Configured Disc visual (mesh={(discMesh != null ? discMesh.name : "fallback")}).");
        }

        private static Mesh LoadPrimaryMesh(string assetPath)
        {
            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < allAssets.Length; i++)
            {
                if (allAssets[i] is Mesh mesh)
                {
                    return mesh;
                }
            }

            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }

        private static Material LoadOrCreateMaterial(string assetPath, Shader shader)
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
                EditorUtility.SetDirty(mat);
            }

            return mat;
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

            PolishUrpShadows(urpAsset);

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
                    playerAnimator.runtimeAnimatorController = BlenderAnimationImporter.ReimportAndWireController();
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
