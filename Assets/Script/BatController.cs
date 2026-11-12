using UnityEngine;

public class BatController : MonoBehaviour
{
    // バットの移動速度
    public Vector3 BatVelocity {  get; private set; }

    // バットの移動速度の大きさ
    public float SwingSpeed { get; private set; }

    private Vector3 previousPosition;

    void Start()
    {
        previousPosition = transform.position;
    }

    void Update()
    {
        // 前フレームからの移動量を取得
        BatVelocity = (transform.position - previousPosition) / Time.deltaTime;

        // 移動速度の大きさを取得
        SwingSpeed = BatVelocity.magnitude;

        previousPosition = transform.position;
    }

    private void LateUpdate()
    {
        if(SwingSpeed > 1.0f)
        {
            Debug.Log("バット処理：" + SwingSpeed);
        }
    }
}
