using UnityEngine;
using Unity.Netcode;

public class PitcherController : NetworkBehaviour
{
    [Header("ボール設定")]
    [SerializeField] NetworkObject ballPrefab;
    [SerializeField] Transform pitchStart;

    [Header("投球先")]
    [Tooltip("ストライクゾーン中心。+xがピッチャーから見た右側")]
    [SerializeField] Transform courseFrame;

    [Header("コースの間隔")]
    [SerializeField] float horizontalOffset = 0.25f;
    [SerializeField] float verticalOffset = 0.25f;

    [Header("投球設定")]
    [SerializeField] float flightTime = 0.7f;

    public void RequestPitch(int courseIndex)
    {
        if (courseIndex < 0 || courseIndex >= 9)
            return;

        // 選択したコース番号をサーバーへ送信
        RequestPitchRpc(courseIndex);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestPitchRpc(int courseIndex)
    {
        if(!IsServer)
            return;
        if(courseIndex < 0 || courseIndex >= 9) 
            return;

        if(ballPrefab == null || pitchStart == null | courseFrame == null)
            return;

        // 3x3の選択位置を取得
        int column = courseIndex % 3;
        int row = courseIndex / 3;

        float x = (column -1) * horizontalOffset;
        float y = (1 - row) * verticalOffset;

        // ピッチャー目線で投球先を計算
        Vector3 targetPosition = 
            courseFrame.position 
            + courseFrame.right * x
            + courseFrame.up * y;

        // ボールを生成
        NetworkObject ball = Instantiate(
            ballPrefab,
            pitchStart.position,
            pitchStart.rotation);

        // ネットワーク上に生成
        ball.Spawn();

        Rigidbody rb = ball.GetComponent<Rigidbody>();

        if(rb ==  null)
        {
            Debug.LogError("ボールにRigidbodyがありません。");
            ball.Despawn();
            return;
        }

        // 重力を考慮して目標位置へ飛ばす
        Vector3 velocity =
            (targetPosition - pitchStart.position
            - 0.5f * Physics.gravity * flightTime * flightTime) 
            / flightTime;

        rb.linearVelocity = velocity;
    }
}
