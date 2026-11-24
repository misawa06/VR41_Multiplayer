using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

[RequireComponent(typeof(TeleportationAnchor))]
public sealed class TeleportAnchorDestinationSetter : MonoBehaviour
{
    [SerializeField] Transform destination;

    void Awake()
    {
        if (destination == null)
        {
            Debug.LogError("テレポート先が設定されていません。", this);
            return;
        }

        GetComponent<TeleportationAnchor>().teleportAnchorTransform = destination;
    }
}
