using UnityEngine;

[RequireComponent (typeof(Rigidbody))]
public class BallController : MonoBehaviour
{
    [Header("打球設定")]
    [SerializeField] float powerMultiplier = 2.0f;
    [SerializeField] float upwardForce = 0.3f;
    [SerializeField] float minimumSwingSpeed = 1.0f;

    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void OnCollisionEnter(Collision collision)
    {
        // 衝突した相手からBatControllerを取得
        BatController bat = collision.collider.GetComponentInParent<BatController>();
        
        if(bat != null) 
            return;

        // バットの速度を取得
        float swingSpeed = bat.SwingSpeed;

        // 一定速度以下なら打球にしない
        if (swingSpeed < minimumSwingSpeed)
            return;

        // バットの移動方向を打球方向にする
        Vector3 hitDirection = bat.BatVelocity.normalized;

        // 少し上方向に補正
        hitDirection = (hitDirection + Vector3.up * upwardForce).normalized;

        // 振る速さに応じてボールを飛ばす
        rb.AddForce(hitDirection * swingSpeed * powerMultiplier, ForceMode.Impulse);
    }
}
