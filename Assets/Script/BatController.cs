using UnityEngine;

/// <summary>バットの並進と回転からスイング速度を求めます。</summary>
public class BatController : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float effectiveBatLength = 0.9f;
    [SerializeField, Range(0f, 1f)] float sweetSpotPosition = 0.68f;
    [SerializeField, Range(0.05f, 1f)] float sweetSpotHalfWidth = 0.35f;
    [SerializeField, Range(0f, 1f)] float minimumContactPower = 0.45f;
    [SerializeField, Min(1f)] float maximumContactPower = 1.25f;

    public Vector3 BatVelocity { get; private set; }
    public Vector3 AngularVelocity { get; private set; }
    public float SwingSpeed { get; private set; }

    Vector3 previousPosition;
    Quaternion previousRotation;

    void OnEnable()
    {
        previousPosition = transform.position;
        previousRotation = transform.rotation;
    }

    void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= Mathf.Epsilon)
            return;

        BatVelocity = (transform.position - previousPosition) / deltaTime;
        Quaternion rotationDelta = transform.rotation * Quaternion.Inverse(previousRotation);
        rotationDelta.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f)
            angle -= 360f;
        AngularVelocity = axis * (angle * Mathf.Deg2Rad / deltaTime);

        Vector3 barrelPoint = transform.TransformPoint(Vector3.up * effectiveBatLength);
        SwingSpeed = GetVelocityAtPoint(barrelPoint).magnitude;
        previousPosition = transform.position;
        previousRotation = transform.rotation;
    }

    public Vector3 GetVelocityAtPoint(Vector3 worldPoint)
    {
        return BatVelocity + Vector3.Cross(AngularVelocity, worldPoint - transform.position);
    }

    public float GetContactPower(Vector3 worldPoint)
    {
        float normalizedPosition = Mathf.Clamp01(transform.InverseTransformPoint(worldPoint).y / effectiveBatLength);
        float distanceFromSweetSpot = Mathf.Abs(normalizedPosition - sweetSpotPosition);
        float quality = 1f - Mathf.Clamp01(distanceFromSweetSpot / sweetSpotHalfWidth);
        quality = quality * quality * (3f - 2f * quality);
        return Mathf.Lerp(minimumContactPower, maximumContactPower, quality);
    }
}
