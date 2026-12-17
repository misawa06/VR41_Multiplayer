using Unity.Netcode;
using UnityEngine;
using XRMultiplayer;
using UnityEngine.Serialization;

namespace XRMultiplayer.MiniGames
{
    public class HomeRunDerbyGame : MiniGameBase
    {
        public static HomeRunDerbyGame Instance { get; private set; }
        GameObject roleSelectionUI;
        Transform roleCanvasTransform;
        Vector3 roleSelectionPosition;
        bool hasRoleSelectionPosition;
        Camera localCamera;
        MiniGameManager miniGameManager;
        Transform roleSelectionEntryPoint;
        Canvas[] baseballVariantCanvases;
        bool[] baseballVariantCanvasInitialStates;
        [SerializeField, FormerlySerializedAs("hideSharedCanvasRadius"), Min(1f)] float hideBaseballCanvasRadius = 6f;
        [SerializeField] GameObject pitcherVisualPrefab;
        [SerializeField] Transform pitcherSpawnAnchor;
        bool wasNearRoleEntry;
        bool wasInsideDerbyArea;
        [SerializeField] GameObject roleSelectionPrefab;

        void Awake()
        {
            Instance = this;
            miniGameManager = GetComponent<MiniGameManager>();
            GameObject entryPointObject = GameObject.Find("HomeRun Derby Teleport Destination");
            if (entryPointObject != null)
                roleSelectionEntryPoint = entryPointObject.transform;
            CacheBaseballVariantCanvases();
            EnsureLocalPitcherVisual();
            if (miniGameManager != null)
                miniGameManager.maxAllowedPlayers = 2;
        }

        public bool IsDerbyBatter(ulong clientId) => miniGameManager != null && miniGameManager.IsDerbyBatter(clientId);

        void Update()
        {
            UpdateBaseballCanvasVisibility();
            UpdateAreaBgm();

            if (miniGameManager == null || miniGameManager.currentNetworkedGameState == MiniGameManager.GameState.PostGame || miniGameManager.HasLocalDerbyRole || miniGameManager.LocalPlayerInGame)
            {
                wasNearRoleEntry = false;
                return;
            }

            if (localCamera == null)
                localCamera = Camera.main;
            if (localCamera == null)
                return;

            Vector2 cameraPosition = new(localCamera.transform.position.x, localCamera.transform.position.z);
            Vector3 entryPositionWorld;
            float entryRadius;
            if (roleSelectionEntryPoint != null)
            {
                entryPositionWorld = roleSelectionEntryPoint.position;
                entryRadius = 4f;
            }
            else if (miniGameManager.TryGetRoleSpawn(true, out Vector3 batterPosition, out _))
            {
                entryPositionWorld = batterPosition;
                entryRadius = 5f;
            }
            else
            {
                return;
            }

            Vector2 entryPosition = new(entryPositionWorld.x, entryPositionWorld.z);
            bool nearRoleEntry = (cameraPosition - entryPosition).sqrMagnitude <= entryRadius * entryRadius;
            if (nearRoleEntry && !wasNearRoleEntry)
                OpenRoleSelection(miniGameManager, null);

            wasNearRoleEntry = nearRoleEntry;
        }

        void UpdateAreaBgm()
        {
            if (roleSelectionEntryPoint == null)
                return;

            if (localCamera == null)
                localCamera = Camera.main;
            if (localCamera == null)
                return;

            Vector3 cameraPosition = localCamera.transform.position;
            Vector3 entryPosition = roleSelectionEntryPoint.position;
            cameraPosition.y = 0f;
            entryPosition.y = 0f;
            bool insideDerbyArea = (cameraPosition - entryPosition).sqrMagnitude <=
                                   hideBaseballCanvasRadius * hideBaseballCanvasRadius;

            if (insideDerbyArea && !wasInsideDerbyArea)
                SoundManager.PlayMainBgm();
            else if (!insideDerbyArea && wasInsideDerbyArea)
                SoundManager.StopBgm();

            wasInsideDerbyArea = insideDerbyArea;
        }

        void CacheBaseballVariantCanvases()
        {
            Transform variantRoot = transform;
            while (variantRoot != null && variantRoot.name != "Mini Game - BaseBall (Variant)")
                variantRoot = variantRoot.parent;

            if (variantRoot == null)
            {
                GameObject variantObject = GameObject.Find("Mini Game - BaseBall (Variant)");
                if (variantObject != null)
                    variantRoot = variantObject.transform;
            }

            if (variantRoot == null)
                return;

            baseballVariantCanvases = variantRoot.GetComponentsInChildren<Canvas>(true);
            baseballVariantCanvasInitialStates = new bool[baseballVariantCanvases.Length];
            for (int i = 0; i < baseballVariantCanvases.Length; i++)
                baseballVariantCanvasInitialStates[i] = baseballVariantCanvases[i] != null && baseballVariantCanvases[i].enabled;
        }

        void UpdateBaseballCanvasVisibility()
        {
            if (baseballVariantCanvases == null || roleSelectionEntryPoint == null)
                return;

            if (localCamera == null)
                localCamera = Camera.main;
            if (localCamera == null)
                return;

            Vector3 cameraPosition = localCamera.transform.position;
            Vector3 entryPosition = roleSelectionEntryPoint.position;
            cameraPosition.y = 0f;
            entryPosition.y = 0f;
            bool insideDerbyArea = (cameraPosition - entryPosition).sqrMagnitude <=
                                   hideBaseballCanvasRadius * hideBaseballCanvasRadius;
            for (int i = 0; i < baseballVariantCanvases.Length; i++)
            {
                if (baseballVariantCanvases[i] != null)
                    baseballVariantCanvases[i].enabled = baseballVariantCanvasInitialStates[i] && !insideDerbyArea;
            }
        }

        void EnsureLocalPitcherVisual()
        {
            if (pitcherSpawnAnchor == null)
            {
                Transform[] sceneTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (Transform candidate in sceneTransforms)
                {
                    if (candidate.name == "HomeRun Derby Pitcher" || candidate.name == "HomeRun Derby Temporary Pitcher")
                    {
                        pitcherSpawnAnchor = candidate;
                        break;
                    }
                }
            }

            if (pitcherVisualPrefab == null)
                pitcherVisualPrefab = Resources.Load<GameObject>("HomeRunDerbyPitcher");

            if (pitcherSpawnAnchor == null || pitcherVisualPrefab == null)
            {
                Debug.LogError($"ピッチャー表示Prefabまたは配置アンカーが見つかりません。Prefab={pitcherVisualPrefab != null}, Anchor={pitcherSpawnAnchor != null}", this);
                return;
            }

            Transform visual = pitcherSpawnAnchor.Find("Pitcher Visual (Local)");
            if (visual == null)
            {
                // 見た目だけを各クライアントで生成し、Animator RPCで両者の投球モーションを揃えます。
                GameObject instance = Instantiate(pitcherVisualPrefab, pitcherSpawnAnchor);
                instance.name = "Pitcher Visual (Local)";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                visual = instance.transform;
            }

            Animator animator = visual.GetComponentInChildren<Animator>(true);
            Transform releasePoint = null;
            foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Ball Release Point")
                {
                    releasePoint = child;
                    break;
                }
            }

            IHomeRunDerbyPitcherVisualReceiver pitcherController = null;
            foreach (MonoBehaviour component in GetComponents<MonoBehaviour>())
            {
                if (component is IHomeRunDerbyPitcherVisualReceiver receiver)
                {
                    pitcherController = receiver;
                    break;
                }
            }

            if (animator == null || releasePoint == null || pitcherController == null)
            {
                Debug.LogError("ピッチャーPrefabにAnimator、Ball Release Point、またはPitcherControllerがありません。", this);
                return;
            }

            pitcherController.ConfigurePitcherVisual(animator, releasePoint);
        }

        public override void SetupGame()
        {
            base.SetupGame();
            Debug.Log("ホームランダービー：ゲーム準備");
        }

        public override void StartGame()
        {
            base.StartGame();
            CloseRoleSelection();
            Debug.Log("ホームランダービー：ゲーム開始");
        }

        public override void FinishGame(bool submitScore = true)
        {
            CloseRoleSelection();
            base.FinishGame(submitScore);
            Debug.Log("ホームランダービー：ゲーム終了");
        }

        public void OpenRoleSelection(MiniGameManager manager, Transform anchor)
        {
            if (manager == null || manager.currentNetworkedGameState == MiniGameManager.GameState.PostGame)
                return;

            if (roleSelectionUI != null)
                return;

            if (roleSelectionPrefab == null)
            {
                Debug.LogError("役選択UI Prefab が設定されていません。", this);
                return;
            }

            localCamera = Camera.main;
            if (localCamera == null)
            {
                Debug.LogError("役選択UIを表示するカメラが見つかりません。", this);
                return;
            }

            hasRoleSelectionPosition = anchor != null;
            if (hasRoleSelectionPosition)
                roleSelectionPosition = anchor.position + anchor.up * 0.85f + anchor.forward * 0.15f;

            roleSelectionUI = Instantiate(roleSelectionPrefab);
            roleCanvasTransform = roleSelectionUI.transform;
            Canvas roleCanvas = roleSelectionUI.GetComponent<Canvas>();
            roleCanvas.worldCamera = localCamera;
            roleCanvas.overrideSorting = true;
            roleCanvas.sortingOrder = 100;
            roleSelectionUI.transform.localScale = Vector3.one * 0.0015f;
            roleSelectionUI.GetComponent<HomeRunDerbyRoleSelectionUI>().Initialize(manager);

            FollowRoleSelectionAnchor();
        }

        void LateUpdate()
        {
            if (roleSelectionUI == null)
            {
                roleCanvasTransform = null;
                return;
            }

            if (roleCanvasTransform == null || localCamera == null)
            {
                CloseRoleSelection();
                return;
            }

            FollowRoleSelectionAnchor();
        }

        void FollowRoleSelectionAnchor()
        {
            if (roleSelectionUI == null || roleCanvasTransform == null || localCamera == null)
            {
                CloseRoleSelection();
                return;
            }

            if (hasRoleSelectionPosition)
            {
                roleCanvasTransform.position = roleSelectionPosition;
                FaceRoleSelectionUIToCamera();
                return;
            }

            roleCanvasTransform.position = localCamera.transform.position + localCamera.transform.forward * 1.15f;
            FaceRoleSelectionUIToCamera();
        }

        void FaceRoleSelectionUIToCamera()
        {
            Vector3 directionToCamera = localCamera.transform.position - roleCanvasTransform.position;
            if (directionToCamera.sqrMagnitude > 0.001f)
                roleCanvasTransform.rotation = Quaternion.LookRotation(directionToCamera, Vector3.up) * Quaternion.Euler(0f, 180f, 0f);
        }

        void CloseRoleSelection()
        {
            GameObject uiToDestroy = roleSelectionUI;
            roleSelectionUI = null;
            roleCanvasTransform = null;
            hasRoleSelectionPosition = false;
            localCamera = null;

            if (uiToDestroy != null)
                Destroy(uiToDestroy);
        }

        void OnDestroy()
        {
            if (wasInsideDerbyArea)
                SoundManager.StopBgm();

            CloseRoleSelection();
            if (baseballVariantCanvases != null && baseballVariantCanvasInitialStates != null)
            {
                for (int i = 0; i < baseballVariantCanvases.Length; i++)
                {
                    if (baseballVariantCanvases[i] != null)
                        baseballVariantCanvases[i].enabled = baseballVariantCanvasInitialStates[i];
                }
            }
            if (Instance == this)
                Instance = null;
        }
    }
}
