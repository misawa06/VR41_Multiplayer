using UnityEngine;
using UnityEngine.Rendering;

/// <summary>CourseFrameを基準にホームベースとバッターボックスを仮設します。</summary>
public class HomeRunDerbyMarkings : MonoBehaviour
{
    [SerializeField] Transform courseFrame;
    [SerializeField] float batterBoxCenterOffset = -1.2f;
    [SerializeField] float groundOffset = -0.985f;
    [SerializeField] float boxWidth = 0.9f;
    [SerializeField] float boxDepth = 1.4f;
    [SerializeField] float lineThickness = 0.035f;

    Material markingMaterial;
    Mesh homePlateMesh;

    void Awake()
    {
        if (courseFrame == null)
        {
            Debug.LogError("CourseFrameが設定されていません。", this);
            return;
        }

        CreateMarkingMaterial();
        CreateBatterBox();
        CreateHomePlate();
    }

    void CreateMarkingMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
            return;

        markingMaterial = new Material(shader) { name = "Home Run Derby White Markings" };
        if (markingMaterial.HasProperty("_BaseColor"))
            markingMaterial.SetColor("_BaseColor", Color.white);
        if (markingMaterial.HasProperty("_Color"))
            markingMaterial.SetColor("_Color", Color.white);
    }

    void CreateBatterBox()
    {
        float halfWidth = boxWidth * 0.5f;
        float halfDepth = boxDepth * 0.5f;
        float centerZ = batterBoxCenterOffset;

        float centerX = halfWidth + 0.2f;
        CreateBatterBox("Left Batter Box", -centerX, centerZ, halfDepth);
        CreateBatterBox("Right Batter Box", centerX, centerZ, halfDepth);
    }

    void CreateBatterBox(string boxName, float centerX, float centerZ, float halfDepth)
    {
        float halfWidth = boxWidth * 0.5f;
        CreateLine($"{boxName} Outer Line", new Vector3(centerX - halfWidth, groundOffset, centerZ), new Vector3(lineThickness, 0.012f, boxDepth));
        CreateLine($"{boxName} Inner Line", new Vector3(centerX + halfWidth, groundOffset, centerZ), new Vector3(lineThickness, 0.012f, boxDepth));
        CreateLine($"{boxName} Front Line", new Vector3(centerX, groundOffset, centerZ - halfDepth), new Vector3(boxWidth, 0.012f, lineThickness));
        CreateLine($"{boxName} Back Line", new Vector3(centerX, groundOffset, centerZ + halfDepth), new Vector3(boxWidth, 0.012f, lineThickness));
    }

    void CreateLine(string objectName, Vector3 localPosition, Vector3 localScale)
    {
        GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
        line.name = objectName;
        line.transform.SetParent(courseFrame, false);
        line.transform.localPosition = localPosition;
        line.transform.localScale = localScale;

        Collider lineCollider = line.GetComponent<Collider>();
        if (lineCollider != null)
            Destroy(lineCollider);

        MeshRenderer lineRenderer = line.GetComponent<MeshRenderer>();
        if (lineRenderer != null)
        {
            lineRenderer.sharedMaterial = markingMaterial;
            lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
        }
    }

    void CreateHomePlate()
    {
        GameObject plate = new("Home Plate");
        plate.transform.SetParent(courseFrame, false);

        float width = 0.42f;
        float backZ = -0.18f;
        float shoulderZ = 0.02f;
        float pointZ = 0.32f;
        Vector3[] vertices =
        {
            new(-width * 0.5f, groundOffset, backZ),
            new(width * 0.5f, groundOffset, backZ),
            new(width * 0.5f, groundOffset, shoulderZ),
            new(0f, groundOffset, pointZ),
            new(-width * 0.5f, groundOffset, shoulderZ),
            new(0f, groundOffset, 0f)
        };

        homePlateMesh = new Mesh { name = "Home Plate Mesh" };
        homePlateMesh.vertices = vertices;
        homePlateMesh.triangles = new[]
        {
            5, 1, 0,
            5, 2, 1,
            5, 3, 2,
            5, 4, 3,
            5, 0, 4
        };
        homePlateMesh.RecalculateNormals();
        homePlateMesh.RecalculateBounds();

        MeshFilter filter = plate.AddComponent<MeshFilter>();
        filter.sharedMesh = homePlateMesh;
        MeshRenderer renderer = plate.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = markingMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    void OnDestroy()
    {
        if (markingMaterial != null)
            Destroy(markingMaterial);
        if (homePlateMesh != null)
            Destroy(homePlateMesh);
    }
}
