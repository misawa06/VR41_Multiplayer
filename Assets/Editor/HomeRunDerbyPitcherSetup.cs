using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>追加されたピッチャーFBXとアニメーションをホームランダービーへ接続します。</summary>
public static class HomeRunDerbyPitcherSetup
{
    const string k_ModelPath = "Assets/Model/Pitcher.fbx";
    const string k_IdleFbxPath = "Assets/Model/Pitcher@Idle.fbx";
    const string k_PitchFbxPath = "Assets/Model/Pitcher@Pitch.fbx";
    const string k_IdleClipPath = "Assets/Animation/HomeRunDerby/PitcherIdle.anim";
    const string k_PitchClipPath = "Assets/Animation/HomeRunDerby/PitcherPitch.anim";
    const string k_ControllerPath = "Assets/Animation/HomeRunDerby/Pitcher.controller";
    const string k_PitcherPrefabPath = "Assets/Resources/HomeRunDerbyPitcher.prefab";

    [MenuItem("Tools/Home Run Derby/ピッチャーモデルをセットアップ")]
    static void SetupPitcher()
    {
        try
        {
            ModelImporter modelImporter = GetModelImporter(k_ModelPath);
            modelImporter.animationType = ModelImporterAnimationType.Generic;
            modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelImporter.SaveAndReimport();

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(k_ModelPath).OfType<Avatar>().FirstOrDefault();
            ConfigureAnimationImporter(k_IdleFbxPath, avatar);
            ConfigureAnimationImporter(k_PitchFbxPath, avatar);
            AssetDatabase.Refresh();

            AnimationClip idleClip = CreateEditableClip(k_IdleFbxPath, "Idle", k_IdleClipPath, true, false);
            AnimationClip pitchClip = CreateEditableClip(k_PitchFbxPath, "Pitch", k_PitchClipPath, false, true);
            AnimatorController controller = CreateController(idleClip, pitchClip);
            GameObject pitcherPrefab = CreatePitcherPrefab(controller, avatar);
            PlacePitcherInScene(pitcherPrefab);

            AssetDatabase.SaveAssets();
            Debug.Log("ホームランダービーのピッチャーモデル、Animator、リリース位置を設定しました。", pitcherPrefab);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    static ModelImporter GetModelImporter(string path)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
            throw new InvalidOperationException($"ModelImporterが見つかりません: {path}");
        return importer;
    }

    static void ConfigureAnimationImporter(string path, Avatar avatar)
    {
        ModelImporter importer = GetModelImporter(path);
        importer.animationType = ModelImporterAnimationType.Generic;
        if (avatar != null)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
        }
        importer.SaveAndReimport();
    }

    static AnimationClip CreateEditableClip(string sourcePath, string sourceClipName, string destinationPath, bool loop, bool addReleaseEvent)
    {
        AnimationClip source = AssetDatabase.LoadAllAssetsAtPath(sourcePath)
            .OfType<AnimationClip>()
            .FirstOrDefault(clip => clip.name.IndexOf(sourceClipName, StringComparison.OrdinalIgnoreCase) >= 0 &&
                                    !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase));
        if (source == null)
            throw new InvalidOperationException($"{sourceClipName}アニメーションクリップが見つかりません: {sourcePath}");

        AnimationClip editableClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(destinationPath);
        if (editableClip == null)
        {
            string folder = System.IO.Path.GetDirectoryName(destinationPath)?.Replace('\\', '/');
            EnsureFolder(folder);
            editableClip = new AnimationClip();
            EditorUtility.CopySerialized(source, editableClip);
            AssetDatabase.CreateAsset(editableClip, destinationPath);
        }
        else
        {
            EditorUtility.CopySerialized(source, editableClip);
        }

        editableClip.name = System.IO.Path.GetFileNameWithoutExtension(destinationPath);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(editableClip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(editableClip, settings);

        if (addReleaseEvent)
        {
            float frameRate = Mathf.Max(1f, editableClip.frameRate);
            float releaseTime = Mathf.Round(editableClip.length * 0.68f * frameRate) / frameRate;
            AnimationUtility.SetAnimationEvents(editableClip, new[]
            {
                new AnimationEvent
                {
                    time = Mathf.Clamp(releaseTime, 0f, editableClip.length),
                    functionName = "ReleaseBall"
                }
            });
        }

        EditorUtility.SetDirty(editableClip);
        return editableClip;
    }

    static AnimatorController CreateController(AnimationClip idleClip, AnimationClip pitchClip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(k_ControllerPath);
        if (controller == null)
        {
            EnsureFolder("Assets/Animation/HomeRunDerby");
            controller = AnimatorController.CreateAnimatorControllerAtPath(k_ControllerPath);
        }

        if (!controller.parameters.Any(parameter => parameter.name == "Pitch"))
            controller.AddParameter("Pitch", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState idleState = stateMachine.states.Select(entry => entry.state).FirstOrDefault(state => state.name == "Idle");
        if (idleState == null)
            idleState = stateMachine.AddState("Idle", new Vector3(250f, 50f, 0f));
        idleState.motion = idleClip;
        idleState.writeDefaultValues = true;
        stateMachine.defaultState = idleState;

        AnimatorState pitchState = stateMachine.states.Select(entry => entry.state).FirstOrDefault(state => state.name == "Pitch");
        if (pitchState == null)
            pitchState = stateMachine.AddState("Pitch", new Vector3(500f, 150f, 0f));
        pitchState.motion = pitchClip;
        pitchState.writeDefaultValues = true;

        AnimatorStateTransition toPitch = stateMachine.anyStateTransitions.FirstOrDefault(transition =>
            transition.destinationState == pitchState);
        if (toPitch == null)
            toPitch = stateMachine.AddAnyStateTransition(pitchState);
        toPitch.hasExitTime = false;
        toPitch.hasFixedDuration = true;
        toPitch.duration = 0.05f;
        toPitch.conditions = Array.Empty<AnimatorCondition>();
        toPitch.AddCondition(AnimatorConditionMode.If, 0f, "Pitch");

        AnimatorStateTransition toIdle = pitchState.transitions.FirstOrDefault(transition =>
            transition.destinationState == idleState);
        if (toIdle == null)
            toIdle = pitchState.AddTransition(idleState);
        toIdle.hasExitTime = true;
        toIdle.exitTime = 0.98f;
        toIdle.hasFixedDuration = true;
        toIdle.duration = 0.08f;
        toIdle.conditions = Array.Empty<AnimatorCondition>();

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static GameObject CreatePitcherPrefab(AnimatorController controller, Avatar avatar)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(k_ModelPath);
        if (modelAsset == null)
            throw new InvalidOperationException($"ピッチャーモデルが見つかりません: {k_ModelPath}");

        GameObject wrapper = new("HomeRun Derby Pitcher");
        GameObject model = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
        if (model == null)
        {
            UnityEngine.Object.DestroyImmediate(wrapper);
            throw new InvalidOperationException("Pitcher.fbxをPrefabインスタンス化できません。");
        }

        model.name = "Pitcher Model";
        model.transform.SetParent(wrapper.transform, false);
        model.transform.localPosition = new Vector3(0f, -0.2f, 0f);
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        model.transform.localScale = Vector3.one;

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.avatar = avatar;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        Transform hand = FindPitchingHand(model.transform);
        GameObject releaseObject = new("Ball Release Point");
        releaseObject.transform.SetParent(hand != null ? hand : model.transform, false);
        releaseObject.transform.localPosition = hand != null ? new Vector3(0f, 0f, 0.08f) : new Vector3(0f, 1.35f, 0f);
        releaseObject.transform.localRotation = Quaternion.identity;

        if (hand == null)
            Debug.LogWarning("右手の骨を特定できませんでした。Ball Release Pointをモデル原点近くに作成したので、PrefabのInspectorで手の位置へ移動してください。", wrapper);

        EnsureFolder("Assets/Prefab");
        GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_PitcherPrefabPath);
        if (existingPrefab != null)
        {
            UnityEngine.Object.DestroyImmediate(wrapper);
            return existingPrefab;
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, k_PitcherPrefabPath);
        UnityEngine.Object.DestroyImmediate(wrapper);
        return prefab;
    }

    static Transform FindPitchingHand(Transform modelRoot)
    {
        Transform[] transforms = modelRoot.GetComponentsInChildren<Transform>(true);
        string[] preferredNames = { "RightHand", "Hand_R", "R_Hand", "hand.r", "mixamorig:RightHand" };
        foreach (string preferredName in preferredNames)
        {
            Transform exact = transforms.FirstOrDefault(transform =>
                string.Equals(transform.name, preferredName, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
                return exact;
        }

        return transforms.FirstOrDefault(transform =>
            transform.name.IndexOf("RightHand", StringComparison.OrdinalIgnoreCase) >= 0 ||
            transform.name.IndexOf("Hand_R", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    static void PlacePitcherInScene(GameObject pitcherPrefab)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity")
            throw new InvalidOperationException("SampleSceneを開いてからセットアップを実行してください。");

        // GameObject.Findは非アクティブな親の下にある仮ピッチャーを見つけられないため、
        // SampleSceneのルートから非アクティブも含めて検索します。
        GameObject anchor = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Where(transform => transform.name == "HomeRun Derby Temporary Pitcher" ||
                                transform.name == "HomeRun Derby Pitcher")
            .Select(transform => transform.gameObject)
            .FirstOrDefault();
        if (anchor == null)
            throw new InvalidOperationException("SampleScene内にHomeRun Derby Temporary PitcherまたはHomeRun Derby Pitcherが見つかりません。");

        Transform anchorTransform = anchor.transform;
        anchor.name = "HomeRun Derby Pitcher";
        anchorTransform.localScale = Vector3.one;
        MeshRenderer placeholderRenderer = anchor.GetComponent<MeshRenderer>();
        if (placeholderRenderer != null)
            placeholderRenderer.enabled = false;
        MeshFilter placeholderFilter = anchor.GetComponent<MeshFilter>();
        if (placeholderFilter != null)
            UnityEngine.Object.DestroyImmediate(placeholderFilter);

        Transform existingModel = anchorTransform.Find("HomeRun Derby Pitcher");
        if (existingModel == null)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(pitcherPrefab, anchor.scene) as GameObject;
            if (instance == null)
                throw new InvalidOperationException("ピッチャーPrefabをSampleSceneへ配置できません。");
            instance.transform.SetParent(anchorTransform, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
        }
        else
        {
            Debug.Log("ピッチャーPrefabは既に配置されているため、重複配置をスキップしました。", existingModel);
        }

        Transform placedModel = anchorTransform.Find("HomeRun Derby Pitcher");
        Animator animator = placedModel != null ? placedModel.GetComponentInChildren<Animator>(true) : null;
        Transform releasePoint = placedModel != null ? FindChildByName(placedModel, "Ball Release Point") : null;
        PitcherController pitcherController = UnityEngine.Object.FindAnyObjectByType<PitcherController>(FindObjectsInactive.Include);
        if (pitcherController == null || animator == null || releasePoint == null)
            throw new InvalidOperationException("PitcherController、Animator、Ball Release Pointのいずれかを特定できません。");

        SerializedObject serializedController = new(pitcherController);
        serializedController.FindProperty("pitcherAnimator").objectReferenceValue = animator;
        serializedController.FindProperty("ballReleasePoint").objectReferenceValue = releasePoint;
        serializedController.FindProperty("pitchSpawnOffset").floatValue = 0.05f;
        serializedController.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pitcherController);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static Transform FindChildByName(Transform root, string objectName)
    {
        return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(transform => transform.name == objectName);
    }

    static void EnsureFolder(string folderPath)
    {
        if (string.IsNullOrEmpty(folderPath) || AssetDatabase.IsValidFolder(folderPath))
            return;

        string parent = System.IO.Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string name = System.IO.Path.GetFileName(folderPath);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        if (!AssetDatabase.IsValidFolder(folderPath))
            AssetDatabase.CreateFolder(parent, name);
    }
}
