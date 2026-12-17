using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>CourseFrameを基準にホームベースと左右のバッターボックスを配置します。</summary>
[ExecuteAlways]
public class HomeRunDerbyMarkings : MonoBehaviour
{
    [SerializeField] Transform courseFrame;
    [SerializeField] Transform stadiumHomePlate;
    [SerializeField] float batterBoxCenterOffset = -1.2f;
    [SerializeField] float groundOffset = -0.985f;
    [SerializeField] float boxWidth = 0.9f;
    [SerializeField] float boxDepth = 1.4f;
    [SerializeField] float lineThickness = 0.035f;

    const string MaterialName = "Home Run Derby White Markings";
    const float HomePlateWidth = 0.42f;
    const float BaseballDiameter = 0.073f;

    void OnEnable()
    {
        EnsureMarkings();
    }

    void Awake()
    {
        EnsureMarkings();
    }

    void EnsureMarkings()
    {
        if (courseFrame == null)
        {
            Debug.LogError("CourseFrameが設定されていません。", this);
            return;
        }

        bool markingsAlreadyExist = courseFrame.Find("Home Plate") != null
            && courseFrame.Find("Left Batter Box Outer Line") != null
            && courseFrame.Find("Right Batter Box Outer Line") != null;

        Material material = GetMarkingMaterial();
        if (material == null)
            return;

        Vector3 homePlateCenter = new(0f, 0f, batterBoxCenterOffset);
        Quaternion homePlateRotation = Quaternion.identity;
        Renderer stadiumHomePlateRenderer = stadiumHomePlate != null ? stadiumHomePlate.GetComponent<Renderer>() : null;
        if (stadiumHomePlateRenderer != null)
        {
            homePlateCenter = courseFrame.InverseTransformPoint(stadiumHomePlateRenderer.bounds.center);
            homePlateRotation = Quaternion.Inverse(courseFrame.rotation) * stadiumHomePlate.rotation;
        }
        homePlateCenter.y = groundOffset;

        float boxCenterX = boxWidth * 0.5f + HomePlateWidth * 0.5f + BaseballDiameter;
        CreateOrUpdateBatterBox("Left Batter Box", -boxCenterX, homePlateCenter, homePlateRotation, material);
        CreateOrUpdateBatterBox("Right Batter Box", boxCenterX, homePlateCenter, homePlateRotation, material);
        CreateOrUpdateHomePlate(material, homePlateCenter, homePlateRotation);

#if UNITY_EDITOR
        if (!Application.isPlaying && !markingsAlreadyExist && gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    Material GetMarkingMaterial()
    {
        Transform existingLine = courseFrame.Find("Left Batter Box Outer Line");
        if (existingLine != null)
        {
            MeshRenderer existingRenderer = existingLine.GetComponent<MeshRenderer>();
            if (existingRenderer != null && existingRenderer.sharedMaterial != null)
                return existingRenderer.sharedMaterial;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
            return null;

        Material material = new Material(shader) { name = MaterialName };
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", Color.white);
        return material;
    }

    void CreateOrUpdateBatterBox(string boxName, float centerX, Vector3 homePlateCenter, Quaternion homePlateRotation, Material material)
    {
        float halfWidth = boxWidth * 0.5f;
        float halfDepth = boxDepth * 0.5f;
        Vector3 boxCenter = homePlateCenter + homePlateRotation * new Vector3(centerX, 0f, 0f);

        CreateOrUpdateLine($"{boxName} Outer Line", boxCenter + homePlateRotation * new Vector3(-halfWidth, 0f, 0f), new Vector3(lineThickness, 0.012f, boxDepth), homePlateRotation, material);
        CreateOrUpdateLine($"{boxName} Inner Line", boxCenter + homePlateRotation * new Vector3(halfWidth, 0f, 0f), new Vector3(lineThickness, 0.012f, boxDepth), homePlateRotation, material);
        CreateOrUpdateLine($"{boxName} Front Line", boxCenter + homePlateRotation * new Vector3(0f, 0f, -halfDepth), new Vector3(boxWidth, 0.012f, lineThickness), homePlateRotation, material);
        CreateOrUpdateLine($"{boxName} Back Line", boxCenter + homePlateRotation * new Vector3(0f, 0f, halfDepth), new Vector3(boxWidth, 0.012f, lineThickness), homePlateRotation, material);
    }

    void CreateOrUpdateLine(string objectName, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
    {
        Transform lineTransform = courseFrame.Find(objectName);
        GameObject line;
        if (lineTransform == null)
        {
            line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = objectName;
            line.transform.SetParent(courseFrame, false);
            Collider lineCollider = line.GetComponent<Collider>();
            if (lineCollider != null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                    DestroyImmediate(lineCollider);
                else
#endif
                    Destroy(lineCollider);
            }
        }
        else
        {
            line = lineTransform.gameObject;
        }

        line.transform.localPosition = localPosition;
        line.transform.localRotation = localRotation;
        line.transform.localScale = localScale;
        MeshRenderer renderer = line.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }

    void CreateOrUpdateHomePlate(Material material, Vector3 homePlateCenter, Quaternion homePlateRotation)
    {
        Transform plateTransform = courseFrame.Find("Home Plate");
        GameObject plate;
        if (plateTransform == null)
        {
            plate = new GameObject("Home Plate");
            plate.transform.SetParent(courseFrame, false);

            float width = HomePlateWidth;
            Vector3[] vertices =
            {
                new(-width * 0.5f, 0f, -0.18f),
                new(width * 0.5f, 0f, -0.18f),
                new(width * 0.5f, 0f, 0.02f),
                new(0f, 0f, 0.32f),
                new(-width * 0.5f, 0f, 0.02f),
                new(0f, 0f, 0f)
            };

            Mesh mesh = new() { name = "Home Plate Mesh" };
            mesh.vertices = vertices;
            mesh.triangles = new[] { 5, 1, 0, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 0, 4 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            plate.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer newRenderer = plate.AddComponent<MeshRenderer>();
            newRenderer.shadowCastingMode = ShadowCastingMode.Off;
            newRenderer.receiveShadows = false;
        }
        else
        {
            plate = plateTransform.gameObject;
        }

        // FBX内のホームベース中心と向きに合わせます。
        Vector3 meshCenterOffset = homePlateRotation * new Vector3(0f, 0f, 0.07f);
        plate.transform.localPosition = new Vector3(homePlateCenter.x - meshCenterOffset.x, groundOffset, homePlateCenter.z - meshCenterOffset.z);
        plate.transform.localRotation = homePlateRotation;
        MeshRenderer renderer = plate.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!isActiveAndEnabled || Application.isPlaying)
            return;

        EnsureMarkings();
        if (gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif
}
