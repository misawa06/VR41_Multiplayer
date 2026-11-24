using Unity.Netcode;
using UnityEngine;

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
        bool wasNearRoleEntry;
        [SerializeField] GameObject roleSelectionPrefab;

        void Awake()
        {
            Instance = this;
            miniGameManager = GetComponent<MiniGameManager>();
            GameObject entryPointObject = GameObject.Find("HomeRun Derby Teleport Destination");
            if (entryPointObject != null)
                roleSelectionEntryPoint = entryPointObject.transform;
            if (miniGameManager != null)
                miniGameManager.maxAllowedPlayers = 2;
        }

        public bool IsDerbyBatter(ulong clientId) => miniGameManager != null && miniGameManager.IsDerbyBatter(clientId);

        void Update()
        {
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
            CloseRoleSelection();
            if (Instance == this)
                Instance = null;
        }
    }
}
