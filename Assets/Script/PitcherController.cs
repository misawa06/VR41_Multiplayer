using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Unity.XR.CoreUtils;
using XRMultiplayer;
using XRMultiplayer.MiniGames;

public class PitcherController : NetworkBehaviour, IMiniGameRoleSpawnProvider, IHomeRunDerbyBatController, IHomeRunDerbyPitcherVisualReceiver
{
    MiniGameManager miniGameManager;
    NetworkObject currentBall;
    NetworkObject currentBat;
    float currentBallBestDistance;
    bool batterSwung;
    Coroutine pitchResolutionRoutine;
    Coroutine animationReleaseRoutine;
    XROrigin localXROrigin;
    XRINetworkPlayer hiddenSelector;
    Renderer[] hiddenSelectorRenderers;
    bool[] hiddenSelectorRendererStates;
    bool pendingPitch;
    bool pendingIsFinalPitch;
    Vector3 pendingTargetPosition;

    public MiniGameManager GameManager => miniGameManager;
    public bool ShouldShowCourseUI => miniGameManager != null && miniGameManager.IsLocalDerbyCourseSelector &&
        !miniGameManager.DerbyPitchInProgress && !miniGameManager.DerbyTurnResolving &&
        miniGameManager.currentNetworkedGameState != MiniGameManager.GameState.PostGame;
    public bool CanLocalSelectCourse => miniGameManager != null && miniGameManager.IsLocalDerbyCourseSelector &&
        miniGameManager.HasDerbyBatter && !miniGameManager.DerbyPitchInProgress &&
        !miniGameManager.DerbyTurnResolving && miniGameManager.currentNetworkedGameState != MiniGameManager.GameState.PostGame;

    [Header("ボール")]
    [SerializeField] NetworkObject ballPrefab;
    [SerializeField] Transform pitchStart;

    [Header("ストライクゾーン")]
    [SerializeField] Transform courseFrame;

    [Header("コース間隔")]
    [SerializeField] float horizontalOffset = 0.25f;
    [SerializeField] float verticalOffset = 0.25f;

    [Header("投球")]
    [SerializeField, Min(0.05f)] float flightTime = 0.7f;
    [SerializeField, Min(0.5f)] float maximumBallFlightSeconds = 8f;
    [SerializeField, Min(0f)] float pitchSpawnOffset = 0.5f;

    [Header("ピッチャーアニメーション")]
    [SerializeField] Animator pitcherAnimator;
    [SerializeField] Transform ballReleasePoint;
    [SerializeField] string pitchTriggerName = "Pitch";
    [SerializeField, Min(0.5f)] float animationReleaseTimeout = 4f;

    [Header("バット")]
    [SerializeField] NetworkObject batPrefab;

    [Header("役割の開始位置")]
    [SerializeField] Vector3 batterSpawnOffset = new(-0.65f, 0f, -1.2f);
    [SerializeField] Vector3 courseSelectorSpawnOffset = new(1.5f, 0f, 0f);
    [SerializeField] float playerGroundY = 2.8f;

    [Header("打席内の移動範囲")]
    [SerializeField, Min(0.1f)] float batterBoxHalfWidth = 0.55f;
    [SerializeField, Min(0.1f)] float batterBoxHalfDepth = 0.75f;
    [SerializeField] float batterBoxCenterZ = -1.2f;
    [SerializeField] float batterBoxCenterX = 0.65f;

    void Awake()
    {
        miniGameManager = GetComponent<MiniGameManager>();
    }

    public void ConfigurePitcherVisual(Animator animator, Transform releasePoint)
    {
        pitcherAnimator = animator;
        ballReleasePoint = releasePoint;
    }

    void Update()
    {
        if (IsOwner && currentBall != null && currentBall.IsSpawned && miniGameManager != null && courseFrame != null)
        {
            BallController ballController = currentBall.GetComponent<BallController>();
            if (ballController != null && ballController.HasBeenHit)
            {
                Vector3 groundOffset = Vector3.ProjectOnPlane(currentBall.transform.position - courseFrame.position, Vector3.up);
                currentBallBestDistance = Mathf.Max(currentBallBestDistance, groundOffset.magnitude);
                miniGameManager.RecordDerbyDistance(currentBallBestDistance);
            }
        }

        UpdateSelectorVisibility();
    }

    void LateUpdate()
    {
        ConstrainLocalBatterToBox();
    }

    void OnDisable()
    {
        RestoreSelectorVisibility();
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

        Vector3 anchorPosition;
        if (batter)
        {
            Vector3 offset = batterSpawnOffset;
            if (miniGameManager != null)
                offset.x = Mathf.Abs(batterSpawnOffset.x) * (miniGameManager.DerbyBatterUsesLeftBox ? -1f : 1f);
            anchorPosition = spawn.TransformPoint(offset);
        }
        else
        {
            // 予定しているピッチャーNPCと重ならないよう、コース選択役はマウンド脇に立たせます。
            anchorPosition = spawn.TransformPoint(courseSelectorSpawnOffset);
        }

        position = new Vector3(anchorPosition.x, playerGroundY, anchorPosition.z);
        Transform lookTarget = batter ? pitchStart : courseFrame;
        Vector3 direction = lookTarget != null ? lookTarget.position - position : spawn.forward;
        direction.y = 0f;
        rotation = direction.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(direction.normalized, Vector3.up)
            : spawn.rotation;
        return true;
    }

    public void RequestPitch(int courseIndex)
    {
        if (!IsSpawned || courseIndex < 0 || courseIndex >= 9)
            return;

        if (miniGameManager == null)
            miniGameManager = GetComponent<MiniGameManager>();
        if (miniGameManager == null || !CanLocalSelectCourse)
            return;

        RequestPitchRpc(courseIndex);
    }

    [Rpc(SendTo.Owner)]
    void RequestPitchRpc(int courseIndex, RpcParams rpcParams = default)
    {
        if (!IsOwner || courseIndex < 0 || courseIndex >= 9)
            return;

        if (miniGameManager == null)
            miniGameManager = GetComponent<MiniGameManager>();
        if (miniGameManager == null || !miniGameManager.IsDerbyCourseSelector(rpcParams.Receive.SenderClientId) ||
            miniGameManager.currentNetworkedGameState == MiniGameManager.GameState.PostGame)
            return;

        // 役割選択役が先に参加しても、バッターが決まるまでは球を生成しません。
        if (!miniGameManager.HasDerbyBatter)
        {
            RejectPitchRpc("バッターの参加を待っています");
            return;
        }
        if (miniGameManager.DerbyPitchInProgress || miniGameManager.DerbyTurnResolving)
            return;

        if (ballPrefab == null || pitchStart == null || courseFrame == null || flightTime <= 0f)
        {
            Debug.LogError("PitcherControllerのボールPrefab、投球位置、コース枠、飛行時間を確認してください。", this);
            return;
        }

        int column = courseIndex % 3;
        int row = courseIndex / 3;
        float x = (column - 1) * horizontalOffset;
        float y = (1 - row) * verticalOffset;
        Vector3 targetPosition = courseFrame.position + courseFrame.right * x + courseFrame.up * y;
        if (currentBall != null && currentBall.IsSpawned)
            currentBall.Despawn(true);
        currentBall = null;
        currentBallBestDistance = 0f;
        batterSwung = false;

        bool isFinalPitch = miniGameManager.TryBeginDerbyPitch();
        if (!miniGameManager.DerbyPitchInProgress)
            return;

        pendingPitch = true;
        pendingIsFinalPitch = isFinalPitch;
        pendingTargetPosition = targetPosition;
        miniGameManager.LockDerbyBatterSide();
        miniGameManager.DerbyPitchStartedRpc();

        // モデル未設定時は従来どおり即時投球し、Animator設定後はAnimation Eventでリリースします。
        if (pitcherAnimator == null)
        {
            ReleasePendingPitch();
            return;
        }

        PlayPitchAnimationRpc();
        if (animationReleaseRoutine != null)
            StopCoroutine(animationReleaseRoutine);
        animationReleaseRoutine = StartCoroutine(ReleaseOnAnimationTimeout());
    }

    [Rpc(SendTo.Everyone)]
    void PlayPitchAnimationRpc()
    {
        if (pitcherAnimator == null)
            return;

        PitcherAnimationEventRelay relay = pitcherAnimator.GetComponent<PitcherAnimationEventRelay>();
        if (relay == null)
            relay = pitcherAnimator.gameObject.AddComponent<PitcherAnimationEventRelay>();
        relay.Bind(this);
        pitcherAnimator.ResetTrigger(pitchTriggerName);
        pitcherAnimator.SetTrigger(pitchTriggerName);
    }

    /// <summary>ピッチャーのAnimation Eventから呼び、投球モーションのリリース位置でボールを生成します。</summary>
    public void ReleasePitchFromAnimation()
    {
        if (IsOwner && pendingPitch)
            ReleasePendingPitch();
    }

    IEnumerator ReleaseOnAnimationTimeout()
    {
        yield return new WaitForSecondsRealtime(animationReleaseTimeout);
        animationReleaseRoutine = null;
        if (pendingPitch)
        {
            Debug.LogWarning("投球Animation Eventが呼ばれなかったため、タイムアウト後にボールをリリースします。", this);
            ReleasePendingPitch();
        }
    }

    void ReleasePendingPitch()
    {
        if (!pendingPitch || !IsOwner)
            return;

        pendingPitch = false;
        Transform releasePoint = ballReleasePoint != null ? ballReleasePoint : pitchStart;
        if (releasePoint == null || ballPrefab == null)
        {
            miniGameManager.FinishDerbyPitch("見逃し", 0f);
            CompleteFailedFinalPitch();
            return;
        }

        Vector3 pitchDirection = (pendingTargetPosition - releasePoint.position).normalized;
        Vector3 ballSpawnPosition = releasePoint.position + pitchDirection * pitchSpawnOffset;
        NetworkObject ball = Instantiate(ballPrefab, ballSpawnPosition, Quaternion.LookRotation(pitchDirection, Vector3.up));
        ball.Spawn();
        if (!ball.IsSpawned)
        {
            Debug.LogError("ボールのNetworkObject.Spawnに失敗しました。NetworkPrefab登録を確認してください。", ball);
            Destroy(ball.gameObject);
            miniGameManager.FinishDerbyPitch("見逃し", 0f);
            CompleteFailedFinalPitch();
            return;
        }

        Rigidbody rb = ball.GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogError("ボールPrefabにRigidbodyがありません。", ball);
            ball.Despawn(true);
            miniGameManager.FinishDerbyPitch("見逃し", 0f);
            CompleteFailedFinalPitch();
            return;
        }

        currentBall = ball;
        Vector3 velocity = (pendingTargetPosition - ballSpawnPosition - 0.5f * Physics.gravity * flightTime * flightTime) / flightTime;
        rb.isKinematic = false;
        rb.linearVelocity = velocity;
        rb.WakeUp();

        if (pitchResolutionRoutine != null)
            StopCoroutine(pitchResolutionRoutine);
        pitchResolutionRoutine = StartCoroutine(ResolvePitch(pendingIsFinalPitch));
    }

    void CompleteFailedFinalPitch()
    {
        if (pendingIsFinalPitch)
            StartCoroutine(CompleteFailedFinalPitchRoutine());
    }

    IEnumerator CompleteFailedFinalPitchRoutine()
    {
        yield return new WaitForSecondsRealtime(2f);
        if (IsOwner && miniGameManager != null)
            miniGameManager.CompleteDerbyTurn();
    }

    [Rpc(SendTo.Owner)]
    void ReportBatterSwingRpc(RpcParams rpcParams = default)
    {
        if (IsOwner && miniGameManager != null && miniGameManager.DerbyPitchInProgress &&
            miniGameManager.IsDerbyBatter(rpcParams.Receive.SenderClientId))
            batterSwung = true;
    }

    public void ReportLocalBatterSwing()
    {
        if (IsSpawned && miniGameManager != null && miniGameManager.IsLocalDerbyBatter && miniGameManager.DerbyPitchInProgress)
            ReportBatterSwingRpc();
    }

    [Rpc(SendTo.Everyone)]
    void RejectPitchRpc(string message)
    {
        PlayerHudNotification.Instance?.ShowText(message, 2f);
    }

    IEnumerator ResolvePitch(bool isFinalPitch)
    {
        float elapsed = 0f;
        float settledTime = 0f;
        bool wasHit = false;
        Rigidbody ballBody = currentBall != null ? currentBall.GetComponent<Rigidbody>() : null;

        while (elapsed < maximumBallFlightSeconds)
        {
            yield return null;
            elapsed += Time.deltaTime;

            BallController ballController = currentBall != null ? currentBall.GetComponent<BallController>() : null;
            wasHit = ballController != null && ballController.HasBeenHit;

            if (!wasHit && elapsed >= flightTime + 0.5f)
                break;

            if (wasHit && elapsed >= 1.5f && ballBody != null && ballBody.linearVelocity.magnitude < 1.2f)
            {
                settledTime += Time.deltaTime;
                if (settledTime >= 0.65f)
                    break;
            }
            else
            {
                settledTime = 0f;
            }
        }

        string result;
        float distance = 0f;
        if (wasHit)
        {
            result = "飛距離";
            distance = currentBallBestDistance;
        }
        else
        {
            result = batterSwung ? "空振り" : "見逃し";
        }

        if (currentBall != null && currentBall.IsSpawned)
            currentBall.Despawn(true);
        currentBall = null;
        miniGameManager.FinishDerbyPitch(result, distance);

        if (isFinalPitch)
        {
            yield return new WaitForSeconds(2.5f);
            if (IsOwner && miniGameManager != null)
                miniGameManager.CompleteDerbyTurn();
        }

        pitchResolutionRoutine = null;
    }

    void ConstrainLocalBatterToBox()
    {
        if (miniGameManager == null || !miniGameManager.IsLocalDerbyBatter || courseFrame == null)
            return;

        if (localXROrigin == null)
            localXROrigin = FindAnyObjectByType<XROrigin>();
        if (localXROrigin == null)
            return;

        Vector3 originPosition = localXROrigin.transform.position;
        Vector3 offset = originPosition - courseFrame.position;
        float centerX = batterBoxCenterX * (miniGameManager.DerbyBatterUsesLeftBox ? -1f : 1f);
        float x = Mathf.Clamp(Vector3.Dot(offset, courseFrame.right), centerX - batterBoxHalfWidth, centerX + batterBoxHalfWidth);
        float z = Mathf.Clamp(Vector3.Dot(offset, courseFrame.forward), batterBoxCenterZ - batterBoxHalfDepth, batterBoxCenterZ + batterBoxHalfDepth);
        localXROrigin.transform.position = originPosition + courseFrame.right * (x - Vector3.Dot(offset, courseFrame.right)) +
            courseFrame.forward * (z - Vector3.Dot(offset, courseFrame.forward));
    }

    void UpdateSelectorVisibility()
    {
        if (miniGameManager == null)
            return;

        if (!miniGameManager.IsLocalDerbyBatter || XRINetworkGameManager.Instance == null ||
            !XRINetworkGameManager.Instance.TryGetPlayerByID(miniGameManager.DerbyCourseSelectorClientId, out XRINetworkPlayer selector))
        {
            RestoreSelectorVisibility();
            return;
        }

        if (selector == hiddenSelector)
            return;

        RestoreSelectorVisibility();
        hiddenSelector = selector;
        hiddenSelectorRenderers = selector.GetComponentsInChildren<Renderer>(true);
        hiddenSelectorRendererStates = new bool[hiddenSelectorRenderers.Length];
        for (int i = 0; i < hiddenSelectorRenderers.Length; i++)
        {
            hiddenSelectorRendererStates[i] = hiddenSelectorRenderers[i] != null && hiddenSelectorRenderers[i].enabled;
            if (hiddenSelectorRenderers[i] != null)
                hiddenSelectorRenderers[i].enabled = false;
        }
    }

    void RestoreSelectorVisibility()
    {
        if (hiddenSelectorRenderers != null)
        {
            for (int i = 0; i < hiddenSelectorRenderers.Length; i++)
            {
                if (hiddenSelectorRenderers[i] != null && i < hiddenSelectorRendererStates.Length)
                    hiddenSelectorRenderers[i].enabled = hiddenSelectorRendererStates[i];
            }
        }
        hiddenSelector = null;
        hiddenSelectorRenderers = null;
        hiddenSelectorRendererStates = null;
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
