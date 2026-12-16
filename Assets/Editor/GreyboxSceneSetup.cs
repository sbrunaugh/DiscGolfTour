using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiscGolfTour.Editor
{
    public static class GreyboxSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/GreyboxRange.unity";

        [MenuItem("Disc Golf Tour/Create Greybox Scene")]
        public static void CreateSceneBatch()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Ground plane (200m x 200m) centered downrange at Z = 80m.
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, 0f, 80f);
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            SetColor(ground, new Color(0.28f, 0.48f, 0.28f));

            // Player capsule at the tee (0, 0, 0).
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.transform.position = new Vector3(0f, 1f, 0f);
            SetColor(player, new Color(0.22f, 0.45f, 0.85f));

            // Target marker 80m downrange.
            GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            target.name = "Target";
            target.transform.position = new Vector3(0f, 1f, 80f);
            target.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            SetColor(target, new Color(0.9f, 0.25f, 0.2f));

            // Disc cylinder + trail renderer.
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Disc";
            disc.transform.position = new Vector3(0f, 1.5f, 0f);
            disc.transform.localScale = new Vector3(0.212f, 0.015f, 0.212f);
            SetColor(disc, new Color(1f, 0.65f, 0.1f));

            TrailRenderer trail = disc.AddComponent<TrailRenderer>();
            trail.time = 8f;
            trail.startWidth = 0.12f;
            trail.endWidth = 0.02f;
            trail.emitting = false;

            // Throw controller on a dedicated Tee object at (0, 0, 0).
            GameObject tee = new GameObject("TeeController");
            tee.transform.position = Vector3.zero;
            ThrowTestController controller = tee.AddComponent<ThrowTestController>();

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("discVisual").objectReferenceValue = disc.transform;
            so.FindProperty("trailRenderer").objectReferenceValue = trail;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Position Main Camera behind and slightly above the tee looking downrange.
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.position = new Vector3(0f, 4.5f, -7f);
                mainCam.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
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

        private static void SetColor(GameObject go, Color color)
        {
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }

            Material mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            renderer.sharedMaterial = mat;
        }
    }
}
