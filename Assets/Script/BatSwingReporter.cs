using Unity.Netcode;
using UnityEngine;

/// <summary>バッターのスイング開始を投球管理側へ通知します。</summary>
public class BatSwingReporter : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float swingStartSpeed = 1f;
    [SerializeField, Min(0f)] float swingResetSpeed = 0.45f;

    BatController batController;
    NetworkObject networkObject;
    bool reportedThisSwing;

    void Awake()
    {
        batController = GetComponent<BatController>();
        networkObject = GetComponent<NetworkObject>();
    }

    void Update()
    {
        if (networkObject == null || !networkObject.IsSpawned || !networkObject.IsOwner || batController == null)
            return;

        if (batController.SwingSpeed <= swingResetSpeed)
            reportedThisSwing = false;

        if (reportedThisSwing || batController.SwingSpeed < swingStartSpeed)
            return;

        PitcherController pitcher = FindAnyObjectByType<PitcherController>();
        if (pitcher != null)
            pitcher.ReportLocalBatterSwing();
        reportedThisSwing = true;
    }
}
