using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>SampleSceneに球場モデルを配置する編集用メニューです。</summary>
public static class HomeRunDerbyStadiumSetup
{
    const string StadiumAssetPath = "Assets/Model/Stadium/Stadium.fbx";
    const string StadiumObjectName = "Home Run Derby Stadium";

    [MenuItem("Tools/Home Run Derby/球場モデルを配置")]
    static void PlaceStadium()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity")
        {
            Debug.LogError("SampleSceneを開いてから球場モデルを配置してください。");
            return;
        }

        Transform pitchStart = FindInScene(scene, "PitchStart (Placeholder)");
        Transform courseFrame = FindInScene(scene, "CourseFrame (Strike Zone Placeholder)");
        Transform anchorGroup = pitchStart != null ? pitchStart.parent : null;
        if (pitchStart == null || courseFrame == null || anchorGroup == null)
        {
            Debug.LogError("球場配置に必要なPitchStartまたはCourseFrameが見つかりません。");
            return;
        }

        HomeRunDerbyMarkings markings = Object.FindAnyObjectByType<HomeRunDerbyMarkings>();
        Transform placeholderPlate = FindChild(courseFrame, "Home Plate");
        Renderer placeholderPlateRenderer = placeholderPlate != null ? placeholderPlate.GetComponent<Renderer>() : null;
        if (markings == null || placeholderPlateRenderer == null)
        {
            Debug.LogError("既存のホームベースまたは配置スクリプトが見つかりません。");
            return;
        }

        GameObject stadiumAsset = AssetDatabase.LoadAssetAtPath<GameObject>(StadiumAssetPath);
        if (stadiumAsset == null)
        {
            Debug.LogError($"球場モデルを読み込めません: {StadiumAssetPath}");
            return;
        }

        GameObject stadium = FindInScene(scene, StadiumObjectName)?.gameObject;
        bool createdStadium = stadium == null;
        if (stadium == null)
        {
            stadium = PrefabUtility.InstantiatePrefab(stadiumAsset, scene) as GameObject;
            if (stadium == null)
            {
                Debug.LogError("球場モデルのPrefabをシーンへ配置できませんでした。");
                return;
            }
            Undo.RegisterCreatedObjectUndo(stadium, "球場モデルを配置");
        }

        Undo.RecordObject(stadium.transform, "球場モデルの位置を調整");
        stadium.name = StadiumObjectName;
        stadium.transform.SetParent(anchorGroup, true);
        stadium.transform.localScale = Vector3.one;
        stadium.transform.SetPositionAndRotation(
            pitchStart.position,
            pitchStart.rotation * Quaternion.Euler(0f, 180f, 0f));

        Transform stadiumPlate = FindChild(stadium.transform, "HomePlate");
        Renderer stadiumPlateRenderer = stadiumPlate != null ? stadiumPlate.GetComponent<Renderer>() : null;
        if (stadiumPlateRenderer == null)
        {
            Debug.LogError("球場モデル内にHomePlateメッシュが見つかりません。");
            if (createdStadium)
                Undo.DestroyObjectImmediate(stadium);
            return;
        }

        // 既存の打席とホームベース位置を維持しながら、球場全体を配置します。
        stadium.transform.position += placeholderPlateRenderer.bounds.center - stadiumPlateRenderer.bounds.center;

        float groundOffset = float.NaN;
        Transform fieldGround = FindChild(stadium.transform, "Field_Ground");
        if (fieldGround != null)
        {
            Renderer groundRenderer = fieldGround.GetComponent<Renderer>();
            MeshFilter groundMesh = fieldGround.GetComponent<MeshFilter>();
            if (groundRenderer != null && groundMesh != null && groundMesh.sharedMesh != null)
            {
                MeshCollider groundCollider = fieldGround.GetComponent<MeshCollider>();
                if (groundCollider == null)
                    groundCollider = Undo.AddComponent<MeshCollider>(fieldGround.gameObject);
                groundCollider.sharedMesh = groundMesh.sharedMesh;
                groundOffset = groundRenderer.bounds.min.y - courseFrame.position.y;
            }
        }

        AddMeshCollider(stadium.transform, "Mound");
        AddMeshCollider(stadium.transform, "Wall");
        AddMeshCollider(stadium.transform, "Backstop");

        SerializedObject serializedMarkings = new(markings);
        SerializedProperty stadiumHomePlateProperty = serializedMarkings.FindProperty("stadiumHomePlate");
        if (stadiumHomePlateProperty != null)
            stadiumHomePlateProperty.objectReferenceValue = stadiumPlate;
        if (!float.IsNaN(groundOffset))
        {
            SerializedProperty groundOffsetProperty = serializedMarkings.FindProperty("groundOffset");
            groundOffsetProperty.floatValue = groundOffset;
        }
        serializedMarkings.ApplyModifiedProperties();
        EditorUtility.SetDirty(markings);

        placeholderPlate.gameObject.SetActive(false);
        int hiddenBatterMarkingCount = 0;
        for (int i = 0; i < courseFrame.childCount; i++)
        {
            Transform child = courseFrame.GetChild(i);
            if (child.name.StartsWith("Left Batter Box") || child.name.StartsWith("Right Batter Box"))
            {
                child.gameObject.SetActive(false);
                hiddenBatterMarkingCount++;
            }
        }

        Transform temporaryGround = FindInScene(scene, "HomeRun Derby Temporary Ground");
        if (temporaryGround != null)
            temporaryGround.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"球場モデルを配置しました。重複する仮設バッターボックスを{hiddenBatterMarkingCount}個非表示にしました。", stadium);
    }

    [MenuItem("Tools/Home Run Derby/球場範囲とホームベースを調整")]
    static void AdjustStadiumRangeAndHomePlate()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity")
        {
            Debug.LogError("SampleSceneを開いてから球場範囲を調整してください。");
            return;
        }

        Transform baseball = FindInScene(scene, "Mini Game - BaseBall (Variant)");
        Transform barriers = baseball != null ? FindChild(baseball, "Barriers") : null;
        Transform stadium = FindInScene(scene, StadiumObjectName);
        Transform courseFrame = FindInScene(scene, "CourseFrame (Strike Zone Placeholder)");
        Transform stadiumPlate = stadium != null ? FindChild(stadium, "HomePlate") : null;
        if (baseball == null || barriers == null || courseFrame == null || stadiumPlate == null)
        {
            Debug.LogError("球場、Barriers、CourseFrame、またはHomePlateが見つかりません。");
            return;
        }

        Undo.RecordObject(barriers, "球場のBarriers範囲を拡大");
        barriers.localScale = new Vector3(3f, 1f, 3f);

        XRMultiplayer.MiniGames.MiniGameManager miniGameManager = baseball.GetComponent<XRMultiplayer.MiniGames.MiniGameManager>();
        if (miniGameManager != null)
        {
            SerializedObject serializedManager = new(miniGameManager);
            SerializedProperty renderDistance = serializedManager.FindProperty("m_BarrierRenderDistance");
            if (renderDistance != null)
            {
                renderDistance.floatValue = 200f;
                serializedManager.ApplyModifiedProperties();
            }
        }

        Undo.RecordObject(stadiumPlate, "ホームベースを打席中央へ調整");
        Vector3 plateLocalPosition = stadiumPlate.localPosition;
        plateLocalPosition.z = 0.6f;
        stadiumPlate.localPosition = plateLocalPosition;

        RenderSettings.fog = false;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("FogはScene設定で無効にし、Barriersを水平1.5倍、表示距離を200mにしました。ホームベースを打席側へ0.2m移動しました。", baseball);
    }

    static void AddMeshCollider(Transform root, string objectName)
    {
        Transform target = FindChild(root, objectName);
        if (target == null)
            return;

        MeshFilter meshFilter = target.GetComponent<MeshFilter>();
        if (meshFilter == null || meshFilter.sharedMesh == null)
            return;

        MeshCollider meshCollider = target.GetComponent<MeshCollider>();
        if (meshCollider == null)
            meshCollider = Undo.AddComponent<MeshCollider>(target.gameObject);
        meshCollider.sharedMesh = meshFilter.sharedMesh;
    }

    static Transform FindInScene(Scene scene, string objectName)
    {
        foreach (GameObject gameObject in scene.GetRootGameObjects())
        {
            Transform result = FindChild(gameObject.transform, objectName);
            if (result != null)
                return result;
        }
        return null;
    }

    static Transform FindChild(Transform root, string objectName)
    {
        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChild(root.GetChild(i), objectName);
            if (result != null)
                return result;
        }
        return null;
    }
}
