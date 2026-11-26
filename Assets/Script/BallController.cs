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
        if (bat == null || collision.contactCount == 0)
            return;

        NetworkObject batNetworkObject = bat.GetComponentInParent<NetworkObject>();
        if (batNetworkObject == null)
            batNetworkObject = bat.GetComponentInChildren<NetworkObject>();
        HomeRunDerbyGame derbyGame = HomeRunDerbyGame.Instance;
        if (batNetworkObject == null || derbyGame == null || !derbyGame.IsDerbyBatter(batNetworkObject.OwnerClientId))
            return;

        ContactPoint contact = collision.GetContact(0);
        Vector3 impactVelocity = bat.GetVelocityAtPoint(contact.point);
        float impactSpeed = impactVelocity.magnitude;
        if (impactSpeed < minimumSwingSpeed || impactSpeed <= Mathf.Epsilon)
            return;

        Vector3 hitDirection = (impactVelocity.normalized + Vector3.up * upwardForce).normalized;
        float contactPower = bat.GetContactPower(contact.point);
        rb.AddForce(hitDirection * impactSpeed * powerMultiplier * contactPower, ForceMode.Impulse);
        hasBeenHit = true;
    }
}
