using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DiscGolfTour.Editor
{
    /// <summary>
    /// Automatically configures Blender-exported golfer <c>.fbx</c> clips in <c>Assets/Animations/</c>
    /// as Humanoid, bakes root transforms into pose, attaches the <c>OnThrowRelease</c> event on the
    /// release frame (Frame 30 of 74), and wires <c>GolferAnimator.controller</c>.
    /// </summary>
    public class BlenderAnimationImporter : AssetPostprocessor
    {
        public const string IdleFbxPath = "Assets/Animations/Golfer_Standstill_Idle.fbx";
        public const string ThrowFbxPath = "Assets/Animations/Golfer_RHBH_Throw.fbx";
        public const string ControllerPath = "Assets/Animations/GolferAnimator.controller";

        public const string IdleStateName = "Idle";
        public const string ThrowStateName = "RHBH_Throw";
        public const string ThrowTriggerParam = "Throw";

        // Release happens on Frame 30 out of Frames 1..74 -> normalized time = (30 - 1) / (74 - 1)
        private const float NormalizedReleaseTime = 29f / 73f;

        private bool IsGolferAnimFbx =>
            assetPath == IdleFbxPath || assetPath == ThrowFbxPath;

        private void OnPreprocessModel()
        {
            if (!IsGolferAnimFbx)
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.sourceAvatar = null;
                importer.humanDescription = new HumanDescription();
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsGolferAnimFbx)
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
            {
                return;
            }

            bool isIdle = assetPath == IdleFbxPath;
            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation c = clips[i];
                c.name = isIdle ? IdleStateName : ThrowStateName;
                c.loopTime = isIdle;
                c.loopPose = isIdle;

                // Bake root rotation & position into pose so the golfer stays anchored on the tee pad.
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;

                if (!isIdle)
                {
                    c.events = new[]
                    {
                        new AnimationEvent
                        {
                            time = NormalizedReleaseTime,
                            functionName = nameof(GolferAnimationEvents.OnThrowRelease)
                        }
                    };
                }
            }

            importer.clipAnimations = clips;
        }

        [MenuItem("Disc Golf Tour/Wire Blender Golfer Animations")]
        public static AnimatorController ReimportAndWireController()
        {
            AssetDatabase.ImportAsset(IdleFbxPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(ThrowFbxPath, ImportAssetOptions.ForceUpdate);

            AnimationClip idleClip = LoadPrimaryClip(IdleFbxPath);
            AnimationClip throwClip = LoadPrimaryClip(ThrowFbxPath);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }
            else
            {
                for (int i = controller.parameters.Length - 1; i >= 0; i--)
                {
                    controller.RemoveParameter(i);
                }

                AnimatorStateMachine existingSm = controller.layers[0].stateMachine;
                ChildAnimatorState[] existingStates = existingSm.states;
                for (int i = 0; i < existingStates.Length; i++)
                {
                    existingSm.RemoveState(existingStates[i].state);
                }
            }

            controller.AddParameter(ThrowTriggerParam, AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idleState = sm.AddState(IdleStateName, new Vector3(260f, 110f, 0f));
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState throwState = sm.AddState(ThrowStateName, new Vector3(530f, 110f, 0f));
            throwState.motion = throwClip;

            AnimatorStateTransition toThrow = idleState.AddTransition(throwState);
            toThrow.hasExitTime = false;
            toThrow.duration = 0.06f;
            toThrow.AddCondition(AnimatorConditionMode.If, 0f, ThrowTriggerParam);

            AnimatorStateTransition backToIdle = throwState.AddTransition(idleState);
            backToIdle.hasExitTime = true;
            backToIdle.exitTime = 0.96f;
            backToIdle.duration = 0.12f;

            EditorUtility.SetDirty(controller);

            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null)
            {
                Animator sceneAnimator = playerObj.GetComponentInChildren<Animator>();
                if (sceneAnimator != null)
                {
                    sceneAnimator.enabled = true;
                    sceneAnimator.runtimeAnimatorController = controller;
                    sceneAnimator.applyRootMotion = false;
                    EditorUtility.SetDirty(sceneAnimator);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[BlenderAnimationImporter] Wired GolferAnimator: Idle={idleClip?.name}, Throw={throwClip?.name} (OnThrowRelease @ {NormalizedReleaseTime:P0})");
            return controller;
        }

        private static AnimationClip LoadPrimaryClip(string fbxPath)
        {
            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object asset in allAssets)
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            return AssetDatabase.LoadAssetAtPath<AnimationClip>(fbxPath);
        }
    }
}
