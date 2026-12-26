using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DiscGolfTour.Editor
{
    /// <summary>
    /// Automatically configures Blender-exported golfer <c>.fbx</c> clips in <c>Assets/Animations/</c>
    /// as Humanoid, bakes root transforms into pose, attaches the <c>OnThrowRelease</c> event on the
    /// release frame (Frame 30 of 74 for RHBH throw, Frame 34 of 66 for putt), and wires
    /// <c>GolferAnimator.controller</c>.
    /// </summary>
    public class BlenderAnimationImporter : AssetPostprocessor
    {
        public const string IdleFbxPath = "Assets/Animations/Golfer_Standstill_Idle.fbx";
        public const string ThrowFbxPath = "Assets/Animations/Golfer_RHBH_Throw.fbx";
        public const string ThrowAnhyzerFbxPath = "Assets/Animations/Golfer_RHBH_Anhyzer.fbx";
        public const string ThrowMidHyzerFbxPath = "Assets/Animations/Golfer_RHBH_MidHyzer.fbx";
        public const string ThrowHyzerFbxPath = "Assets/Animations/Golfer_RHBH_Hyzer.fbx";
        public const string PuttFbxPath = "Assets/Animations/Golfer_Putt.fbx";
        public const string ControllerPath = "Assets/Animations/GolferAnimator.controller";

        public const string IdleStateName = "Idle";
        public const string ThrowStateName = "RHBH_Throw";
        public const string IdleAnhyzerClipName = "Idle_Anhyzer";
        public const string ThrowAnhyzerClipName = "RHBH_Anhyzer";
        public const string IdleMidHyzerClipName = "Idle_MidHyzer";
        public const string ThrowMidHyzerClipName = "RHBH_MidHyzer";
        public const string IdleHyzerClipName = "Idle_Hyzer";
        public const string ThrowHyzerClipName = "RHBH_Hyzer";
        public const string PuttStateName = "Putt";
        public const string PuttIdleStateName = "Putt_Idle";
        public const string ThrowTriggerParam = "Throw";
        public const string PuttTriggerParam = "Putt";
        public const string IsPuttingBoolParam = "IsPutting";
        public const string HyzerBlendFloatParam = "HyzerBlend";

        // Throw release happens on Frame 30 out of Frames 1..74 -> normalized time = (30 - 1) / (74 - 1)
        private const float NormalizedReleaseTime = 29f / 73f;

        // Putt release happens on Frame 34 out of Frames 1..66 -> normalized time = (34 - 1) / (66 - 1)
        private const float NormalizedPuttReleaseTime = 33f / 65f;

        private bool IsGolferAnimFbx =>
            assetPath == IdleFbxPath ||
            assetPath == ThrowFbxPath ||
            assetPath == ThrowAnhyzerFbxPath ||
            assetPath == ThrowMidHyzerFbxPath ||
            assetPath == ThrowHyzerFbxPath ||
            assetPath == PuttFbxPath;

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
            bool isPutt = assetPath == PuttFbxPath;

            if (isPutt)
            {
                ConfigureDualClipFbx(importer, clips[0], PuttStateName, PuttIdleStateName, NormalizedPuttReleaseTime);
                return;
            }

            if (assetPath == ThrowAnhyzerFbxPath)
            {
                ConfigureDualClipFbx(importer, clips[0], ThrowAnhyzerClipName, IdleAnhyzerClipName, NormalizedReleaseTime);
                return;
            }

            if (assetPath == ThrowMidHyzerFbxPath)
            {
                ConfigureDualClipFbx(importer, clips[0], ThrowMidHyzerClipName, IdleMidHyzerClipName, NormalizedReleaseTime);
                return;
            }

            if (assetPath == ThrowHyzerFbxPath)
            {
                ConfigureDualClipFbx(importer, clips[0], ThrowHyzerClipName, IdleHyzerClipName, NormalizedReleaseTime);
                return;
            }

            string clipName = isIdle ? IdleStateName : ThrowStateName;

            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation c = clips[i];
                c.name = clipName;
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
            AssetDatabase.ImportAsset(ThrowAnhyzerFbxPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(ThrowMidHyzerFbxPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(ThrowHyzerFbxPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(PuttFbxPath, ImportAssetOptions.ForceUpdate);

            AnimationClip idleClip = LoadPrimaryClip(IdleFbxPath);
            AnimationClip throwClip = LoadPrimaryClip(ThrowFbxPath);
            AnimationClip idleAnhyzerClip = LoadClipByName(ThrowAnhyzerFbxPath, IdleAnhyzerClipName);
            AnimationClip throwAnhyzerClip = LoadClipByName(ThrowAnhyzerFbxPath, ThrowAnhyzerClipName);
            AnimationClip idleMidHyzerClip = LoadClipByName(ThrowMidHyzerFbxPath, IdleMidHyzerClipName);
            AnimationClip throwMidHyzerClip = LoadClipByName(ThrowMidHyzerFbxPath, ThrowMidHyzerClipName);
            AnimationClip idleHyzerClip = LoadClipByName(ThrowHyzerFbxPath, IdleHyzerClipName);
            AnimationClip throwHyzerClip = LoadClipByName(ThrowHyzerFbxPath, ThrowHyzerClipName);
            AnimationClip puttClip = LoadClipByName(PuttFbxPath, PuttStateName);
            AnimationClip puttIdleClip = LoadClipByName(PuttFbxPath, PuttIdleStateName);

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

                Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(ControllerPath);
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is BlendTree)
                    {
                        Object.DestroyImmediate(subAssets[i], true);
                    }
                }
            }

            controller.AddParameter(ThrowTriggerParam, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(PuttTriggerParam, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(IsPuttingBoolParam, AnimatorControllerParameterType.Bool);
            controller.AddParameter(HyzerBlendFloatParam, AnimatorControllerParameterType.Float);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            BlendTree idleBlendTree = CreateHyzerBlendTree(
                controller,
                "Idle_HyzerBlend",
                idleAnhyzerClip,
                idleClip,
                idleMidHyzerClip,
                idleHyzerClip);

            BlendTree throwBlendTree = CreateHyzerBlendTree(
                controller,
                "RHBH_Throw_HyzerBlend",
                throwAnhyzerClip,
                throwClip,
                throwMidHyzerClip,
                throwHyzerClip);

            AnimatorState idleState = sm.AddState(IdleStateName, new Vector3(260f, 110f, 0f));
            idleState.motion = idleBlendTree;
            idleState.iKOnFeet = true;
            sm.defaultState = idleState;

            AnimatorState throwState = sm.AddState(ThrowStateName, new Vector3(530f, 110f, 0f));
            throwState.motion = throwBlendTree;
            throwState.iKOnFeet = true;

            AnimatorState puttIdleState = sm.AddState(PuttIdleStateName, new Vector3(260f, 200f, 0f));
            puttIdleState.motion = puttIdleClip;

            AnimatorState puttState = sm.AddState(PuttStateName, new Vector3(530f, 200f, 0f));
            puttState.motion = puttClip;

            AnimatorStateTransition toThrow = idleState.AddTransition(throwState);
            toThrow.hasExitTime = false;
            toThrow.duration = 0.06f;
            toThrow.AddCondition(AnimatorConditionMode.If, 0f, ThrowTriggerParam);

            AnimatorStateTransition backToIdle = throwState.AddTransition(idleState);
            backToIdle.hasExitTime = true;
            backToIdle.exitTime = 0.96f;
            backToIdle.duration = 0.12f;

            AnimatorStateTransition idleToPuttIdle = idleState.AddTransition(puttIdleState);
            idleToPuttIdle.hasExitTime = false;
            idleToPuttIdle.duration = 0.10f;
            idleToPuttIdle.AddCondition(AnimatorConditionMode.If, 0f, IsPuttingBoolParam);

            AnimatorStateTransition puttIdleToIdle = puttIdleState.AddTransition(idleState);
            puttIdleToIdle.hasExitTime = false;
            puttIdleToIdle.duration = 0.10f;
            puttIdleToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, IsPuttingBoolParam);

            AnimatorStateTransition puttIdleToPutt = puttIdleState.AddTransition(puttState);
            puttIdleToPutt.hasExitTime = false;
            puttIdleToPutt.duration = 0.06f;
            puttIdleToPutt.AddCondition(AnimatorConditionMode.If, 0f, PuttTriggerParam);

            AnimatorStateTransition toPutt = idleState.AddTransition(puttState);
            toPutt.hasExitTime = false;
            toPutt.duration = 0.06f;
            toPutt.AddCondition(AnimatorConditionMode.If, 0f, PuttTriggerParam);

            AnimatorStateTransition puttBackToPuttIdle = puttState.AddTransition(puttIdleState);
            puttBackToPuttIdle.hasExitTime = true;
            puttBackToPuttIdle.exitTime = 0.96f;
            puttBackToPuttIdle.duration = 0.12f;

            EditorUtility.SetDirty(controller);

            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null)
            {
                Animator sceneAnimator = playerObj.GetComponentInChildren<Animator>();
                if (sceneAnimator != null &&
                    (!sceneAnimator.enabled ||
                     sceneAnimator.runtimeAnimatorController != controller ||
                     sceneAnimator.applyRootMotion))
                {
                    sceneAnimator.enabled = true;
                    sceneAnimator.runtimeAnimatorController = controller;
                    sceneAnimator.applyRootMotion = false;
                    EditorUtility.SetDirty(sceneAnimator);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[BlenderAnimationImporter] Wired GolferAnimator: IdleBlend=(Anhy={idleAnhyzerClip?.name}, Flat={idleClip?.name}, Mid={idleMidHyzerClip?.name}, Hy={idleHyzerClip?.name}), ThrowBlend=(Anhy={throwAnhyzerClip?.name}, Flat={throwClip?.name}, Mid={throwMidHyzerClip?.name}, Hy={throwHyzerClip?.name}) @ {NormalizedReleaseTime:P0}, Putt={puttClip?.name} @ {NormalizedPuttReleaseTime:P0}");
            return controller;
        }

        private static void ConfigureDualClipFbx(
            ModelImporter importer,
            ModelImporterClipAnimation src,
            string fullClipName,
            string idleClipName,
            float releaseNormalizedTime)
        {
            ModelImporterClipAnimation fullClip = new ModelImporterClipAnimation
            {
                name = fullClipName,
                takeName = src.takeName,
                firstFrame = src.firstFrame,
                lastFrame = src.lastFrame,
                loopTime = false,
                loopPose = false,
                lockRootRotation = true,
                lockRootHeightY = true,
                lockRootPositionXZ = true,
                keepOriginalOrientation = true,
                keepOriginalPositionY = true,
                keepOriginalPositionXZ = true,
                events = new[]
                {
                    new AnimationEvent
                    {
                        time = releaseNormalizedTime,
                        functionName = nameof(GolferAnimationEvents.OnThrowRelease)
                    }
                }
            };

            ModelImporterClipAnimation idleClip = new ModelImporterClipAnimation
            {
                name = idleClipName,
                takeName = src.takeName,
                firstFrame = src.firstFrame,
                lastFrame = Mathf.Min(src.firstFrame + 1f, src.lastFrame),
                loopTime = true,
                loopPose = true,
                lockRootRotation = true,
                lockRootHeightY = true,
                lockRootPositionXZ = true,
                keepOriginalOrientation = true,
                keepOriginalPositionY = true,
                keepOriginalPositionXZ = true,
                events = System.Array.Empty<AnimationEvent>()
            };

            importer.clipAnimations = new[] { fullClip, idleClip };
        }

        private static BlendTree CreateHyzerBlendTree(
            AnimatorController controller,
            string treeName,
            AnimationClip anhyzerClip,
            AnimationClip flatClip,
            AnimationClip midHyzerClip,
            AnimationClip hyzerClip)
        {
            BlendTree tree = new BlendTree
            {
                name = treeName,
                blendType = BlendTreeType.Simple1D,
                blendParameter = HyzerBlendFloatParam,
                useAutomaticThresholds = false
            };

            AssetDatabase.AddObjectToAsset(tree, controller);

            tree.AddChild(anhyzerClip, -1.0f);
            tree.AddChild(flatClip, 0.0f);
            tree.AddChild(midHyzerClip, 0.5f);
            tree.AddChild(hyzerClip, 1.0f);
            return tree;
        }

        private static AnimationClip LoadClipByName(string fbxPath, string clipName)
        {
            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object asset in allAssets)
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") && clip.name == clipName)
                {
                    return clip;
                }
            }

            return LoadPrimaryClip(fbxPath);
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
