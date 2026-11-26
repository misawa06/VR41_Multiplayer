using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using XRMultiplayer;

/// <summary>バットを担当バッターの指定した手に追従させます。</summary>
public class BatHandAttachment : NetworkBehaviour
{
    [SerializeField] Vector3 handLocalPosition;
    [SerializeField] Vector3 handLocalEulerAngles;

    bool useRightHand;
    XRINetworkPlayer batter;
    Rigidbody batRigidbody;
    XRGrabInteractable grabInteractable;

    void Awake()
    {
        batRigidbody = GetComponent<Rigidbody>();
        grabInteractable = GetComponent<XRGrabInteractable>();
        if (grabInteractable != null)
        {
            grabInteractable.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Multiple;
            grabInteractable.enabled = false;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        ResolveBatter();
        if (grabInteractable != null)
            grabInteractable.enabled = IsOwner;
    }

    /// <summary>左右の手の選択を参加中の全クライアントへ通知します。</summary>
    public void SetHandForAllClients(bool rightHand)
    {
        SetHandClientRpc(rightHand);
    }

    public void RequestOwnerDespawn()
    {
        DespawnOnOwnerRpc();
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void SetHandClientRpc(bool rightHand)
    {
        useRightHand = rightHand;
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    void DespawnOnOwnerRpc()
    {
        if (IsOwner && IsSpawned)
            NetworkObject.Despawn(true);
    }

    void LateUpdate()
    {
        if (batter == null)
            ResolveBatter();

        if (batter == null)
            return;

        Transform hand = useRightHand ? batter.rightHand : batter.leftHand;
        if (hand == null)
            return;

        // XR Grab中は指定手への自動追従を止め、もう一方の手で持ち替えられるようにします。
        if (IsOwner && grabInteractable != null && grabInteractable.enabled && grabInteractable.isSelected)
            return;

        transform.SetPositionAndRotation(
            hand.TransformPoint(handLocalPosition),
            hand.rotation * Quaternion.Euler(handLocalEulerAngles));

        if (IsOwner && batRigidbody != null)
            batRigidbody.isKinematic = true;
    }

    void ResolveBatter()
    {
        if (XRINetworkGameManager.Instance != null &&
            XRINetworkGameManager.Instance.TryGetPlayerByID(OwnerClientId, out XRINetworkPlayer player))
        {
            batter = player;
        }
    }
}
