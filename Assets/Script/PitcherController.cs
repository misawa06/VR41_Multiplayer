using System.Collections;
using Unity.Netcode;
using UnityEngine;
using XRMultiplayer.MiniGames;
using XRMultiplayer;

public class PitcherController : NetworkBehaviour, IMiniGameRoleSpawnProvider, IHomeRunDerbyBatController
{
    MiniGameManager miniGameManager;
    NetworkObject currentBall;
    NetworkObject currentBat;
    float currentBallBestDistance;
    Coroutine finalPitchRoutine;
    public MiniGameManager GameManager => miniGameManager;
    public bool CanLocalSelectCourse => miniGameManager != null && miniGameManager.IsLocalDerbyCourseSelector && !miniGameManager.DerbyTurnResolving && miniGameManager.currentNetworkedGameState != MiniGameManager.GameState.PostGame;

    void Awake()
    {
        miniGameManager = GetComponent<MiniGameManager>();
    }

    void Update()
    {
        if (!IsOwner || currentBall == null || !currentBall.IsSpawned || miniGameManager == null || courseFrame == null)
            return;

        BallController ballController = currentBall.GetComponent<BallController>();
        if (ballController == null || !ballController.HasBeenHit)
            return;

        Vector3 groundOffset = Vector3.ProjectOnPlane(currentBall.transform.position - courseFrame.position, Vector3.up);
        currentBallBestDistance = Mathf.Max(currentBallBestDistance, groundOffset.magnitude);
        miniGameManager.RecordDerbyDistance(currentBallBestDistance);
    }

    public bool TryGetRoleSpawn(bool batter, out Vector3 position, out Quaternion rotation)
    {
        Transform spawn = batter ? courseFrame : pitchStart;
        if (spawn == null)
        {
            position = default;
            rotation = Quaternion.identity;
            return false;
        }

        Vector3 batterOffset = batterSpawnOffset;
        if (batter && miniGameManager != null)
            batterOffset.x = Mathf.Abs(batterSpawnOffset.x) * (miniGameManager.DerbyBatterUsesLeftBox ? -1f : 1f);
        Vector3 anchorPosition = batter ? spawn.TransformPoint(batterOffset) : spawn.position;
        position = new Vector3(anchorPosition.x, playerGroundY, anchorPosition.z);

        Transform lookTarget = batter ? pitchStart : courseFrame;
        Vector3 direction = lookTarget != null ? lookTarget.position - position : spawn.forward;
        direction.y = 0f;
        rotation = direction.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(direction.normalized, Vector3.up)
            : spawn.rotation;
        return true;
    }
    [Header("Ball")]
    [SerializeField] NetworkObject ballPrefab;
    [SerializeField] Transform pitchStart;

    [Header("Strike zone")]
    [Tooltip("The frame origin and axes define the 3x3 target area.")]
    [SerializeField] Transform courseFrame;

    [Header("Course spacing")]
    [SerializeField] float horizontalOffset = 0.25f;
    [SerializeField] float verticalOffset = 0.25f;

    [Header("Pitch")]
    [SerializeField, Min(0.05f)] float flightTime = 0.7f;
    [SerializeField, Min(1f)] float finalPitchResolutionSeconds = 8f;
    [SerializeField, Min(0f), Tooltip("投球役のCharacterControllerに当たらないよう、PitchStartから目標方向へ離す距離です。")]
    float pitchSpawnOffset = 0.5f;

    [Header("バット")]
    [SerializeField] NetworkObject batPrefab;

    [Header("Role start")]
    [SerializeField] Vector3 batterSpawnOffset = new(-0.65f, 0f, -1.2f);
    [SerializeField] float playerGroundY = 2.8f;

    public void RequestPitch(int courseIndex)
    {
        if (!IsSpawned || courseIndex < 0 || courseIndex >= 9)
            return;

        if (miniGameManager == null)
            miniGameManager = GetComponent<MiniGameManager>();
        if (miniGameManager == null || !miniGameManager.IsLocalDerbyCourseSelector)
            return;

        RequestPitchRpc(courseIndex);
    }

    [Rpc(SendTo.Owner)]
    void RequestPitchRpc(int courseIndex, RpcParams rpcParams = default)
    {
        // 分散権限では、ミニゲームのNetworkObject所有者がボールを生成します。
        if (!IsOwner || courseIndex < 0 || courseIndex >= 9)
            return;

        if (miniGameManager == null)
            miniGameManager = GetComponent<MiniGameManager>();
        if (miniGameManager == null || !miniGameManager.IsDerbyCourseSelector(rpcParams.Receive.SenderClientId) || miniGameManager.currentNetworkedGameState == MiniGameManager.GameState.PostGame)
        {
            Debug.LogWarning($"投球要求を拒否しました。送信者={rpcParams.Receive.SenderClientId} / コース選択役={miniGameManager?.IsLocalDerbyCourseSelector}", this);
            return;
        }
        if (miniGameManager.DerbyTurnResolving)
        {
            Debug.LogWarning("攻守交代処理中のため投球要求を拒否しました。", this);
            return;
        }

        if (ballPrefab == null || pitchStart == null || courseFrame == null)
        {
            Debug.LogError("PitcherController is missing its ball prefab or pitch transforms.", this);
            return;
        }

        if (flightTime <= 0f)
        {
            Debug.LogError("Pitch flight time must be greater than zero.", this);
            return;
        }

        int column = courseIndex % 3;
        int row = courseIndex / 3;
        float x = (column - 1) * horizontalOffset;
        float y = (1 - row) * verticalOffset;

        Vector3 targetPosition =
            courseFrame.position +
            courseFrame.right * x +
            courseFrame.up * y;
        Vector3 pitchDirection = (targetPosition - pitchStart.position).normalized;
        Vector3 ballSpawnPosition = pitchStart.position + pitchDirection * pitchSpawnOffset;

        if (currentBall != null && currentBall.IsSpawned)
            currentBall.Despawn(true);
        currentBall = null;
        currentBallBestDistance = 0f;

        NetworkObject ball = Instantiate(ballPrefab, ballSpawnPosition, pitchStart.rotation);
        ball.Spawn();
        if (!ball.IsSpawned)
        {
            Debug.LogError("ボールのNetworkObject.Spawnに失敗しました。NetworkPrefab登録を確認してください。", ball);
            Destroy(ball.gameObject);
            return;
        }
        currentBall = ball;
        ball.transform.SetPositionAndRotation(ballSpawnPosition, pitchStart.rotation);

        Rigidbody rb = ball.GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogError("The configured baseball prefab has no Rigidbody.", ball);
            ball.Despawn(true);
            currentBall = null;
            return;
        }

        Vector3 velocity =
            (targetPosition - ballSpawnPosition -
             0.5f * Physics.gravity * flightTime * flightTime) / flightTime;

        // 投球側がNetworkRigidbodyの物理権限を持つため、確実に物理計算を有効にしてから速度を設定します。
        rb.isKinematic = false;
        rb.linearVelocity = velocity;
        rb.WakeUp();
        Debug.Log(
            $"投球しました。送信者={rpcParams.Receive.SenderClientId} / コース={courseIndex} / " +
            $"開始={pitchStart.position} / 目標={targetPosition} / 速度={rb.linearVelocity} / Kinematic={rb.isKinematic}",
            ball);

        miniGameManager.LockDerbyBatterSide();
        bool isFinalPitch = miniGameManager.RegisterDerbyPitch();
        if (isFinalPitch)
        {
            if (finalPitchRoutine != null)
                StopCoroutine(finalPitchRoutine);
            finalPitchRoutine = StartCoroutine(ResolveFinalPitch());
        }
    }

    IEnumerator ResolveFinalPitch()
    {
        yield return new WaitForSeconds(finalPitchResolutionSeconds);
        if (!IsOwner || miniGameManager == null)
            yield break;

        if (currentBall != null && currentBall.IsSpawned)
            currentBall.Despawn(true);
        currentBall = null;
        miniGameManager.CompleteDerbyTurn();
        finalPitchRoutine = null;
    }

    public void SpawnBatterBat(ulong clientId)
    {
        if (!IsOwner || batPrefab == null)
            return;

        if (currentBat != null && currentBat.IsSpawned)
            currentBat.Despawn(true);

        currentBat = Instantiate(batPrefab, transform.position, Quaternion.identity);
        currentBat.SpawnWithOwnership(clientId);
        bool useRightHand = miniGameManager != null && miniGameManager.DerbyBatterUsesLeftBox;
        currentBat.GetComponent<BatHandAttachment>()?.SetHandForAllClients(useRightHand);
    }

    public void DespawnBatterBat()
    {
        if (!IsOwner || currentBat == null)
            return;

        if (currentBat.IsSpawned)
        {
            BatHandAttachment attachment = currentBat.GetComponent<BatHandAttachment>();
            if (attachment != null)
                attachment.RequestOwnerDespawn();
            else if (currentBat.IsOwner || (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.IsSessionOwner))
                currentBat.Despawn(true);
        }
        currentBat = null;
    }

    public void SetBatterBatHand(bool useRightHand)
    {
        if (currentBat != null && currentBat.IsSpawned)
            currentBat.GetComponent<BatHandAttachment>()?.SetHandForAllClients(useRightHand);
    }
}
