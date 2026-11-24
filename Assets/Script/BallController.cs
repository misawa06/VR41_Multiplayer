using Unity.Netcode;
using UnityEngine;
using XRMultiplayer.MiniGames;

[RequireComponent(typeof(Rigidbody))]
public class BallController : MonoBehaviour
{
    [Header("Bat response")]
    [SerializeField] float powerMultiplier = 2f;
    [SerializeField] float upwardForce = 0.3f;
    [SerializeField] float minimumSwingSpeed = 1f;

    Rigidbody rb;
    NetworkObject networkObject;
    bool hasBeenHit;
    public bool HasBeenHit => hasBeenHit;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        networkObject = GetComponent<NetworkObject>();
    }

    void OnCollisionEnter(Collision collision)
    {
        // ネットワークボールの物理計算は、所有者だけが行う。
        if (networkObject != null && networkObject.IsSpawned && !networkObject.IsOwner)
            return;

        if (hasBeenHit)
            return;

        BatController bat = collision.collider.GetComponentInParent<BatController>();
        if (bat == null || bat.SwingSpeed < minimumSwingSpeed)
            return;

        NetworkObject batNetworkObject = bat.GetComponentInParent<NetworkObject>();
        if (batNetworkObject == null)
            batNetworkObject = bat.GetComponentInChildren<NetworkObject>();
        HomeRunDerbyGame derbyGame = HomeRunDerbyGame.Instance;
        if (batNetworkObject == null || derbyGame == null || !derbyGame.IsDerbyBatter(batNetworkObject.OwnerClientId))
            return;

        Vector3 hitDirection = bat.BatVelocity;
        if (hitDirection.sqrMagnitude <= Mathf.Epsilon)
            return;

        hitDirection = (hitDirection.normalized + Vector3.up * upwardForce).normalized;
        rb.AddForce(hitDirection * bat.SwingSpeed * powerMultiplier, ForceMode.Impulse);
        hasBeenHit = true;
    }
}
