using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR;

namespace XRMultiplayer.MiniGames
{
    public interface IMiniGameRoleSpawnProvider
    {
        bool TryGetRoleSpawn(bool batter, out Vector3 position, out Quaternion rotation);
    }

    public interface IHomeRunDerbyBatController
    {
        void SpawnBatterBat(ulong clientId);
        void DespawnBatterBat();
        void SetBatterBatHand(bool useRightHand);
    }

    public interface IHomeRunDerbyPitcherVisualReceiver
    {
        void ConfigurePitcherVisual(Animator animator, Transform releasePoint);
    }

    /// <summary>
    /// Manages the state of the minigame
    /// </summary>
    public class MiniGameManager : NetworkBehaviour
    {
        /// <summary>
        /// Format for the time text
        /// </summary>
        private const string TIME_FORMAT = "mm':'ss'.'ff";

        /// <summary>
        /// Keeps track of the current game state
        /// </summary>
        public GameState currentNetworkedGameState
        {
            get => networkedGameState.Value;
        }
        public enum GameState { None, PreGame, InGame, PostGame }

        /// <summary>
        /// Keeps track of the current game state synchronized across the network
        /// </summary>
        readonly NetworkVariable<GameState> networkedGameState = new(GameState.PreGame, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>
        /// Dictionary of players and their assigned scoreboard slots
        /// </summary>
        [NonSerialized]
        public Dictionary<XRINetworkPlayer, ScoreboardSlot> currentPlayerDictionary = new();

        [Tooltip("The current minigame being used")]
        public MiniGameBase currentMiniGame;

        /// <summary>
        /// Determines if the local player is in the game
        /// </summary>
        public bool LocalPlayerInGame => m_LocalPlayerInGame;
        bool m_LocalPlayerInGame = false;

        [Header("UI")]
        public TMP_Text m_GameStateText;
        [SerializeField] TMP_Text m_BestAllText;
        [SerializeField] TMP_Text m_GameNameText;
        [SerializeField, Tooltip("Prefab used for scoreboard ui slots")] GameObject m_PlayerScoreboardSlotPrefab;
        [SerializeField, Tooltip("Prefab used for scoreboard ui slots")] Transform m_ContentListParent;
        [SerializeField] TextButton m_DynamicButton;

        [Header("Video Player")]
        [SerializeField] GameObject m_VideoPlayerObject;
        [SerializeField] GameObject m_TooltipObject;
        [SerializeField] Mask m_TopMask;
        [SerializeField] Mask m_BottomMask;

        [Header("Game")]
        public int maxAllowedPlayers = 4;
        [SerializeField] int m_ReadyUpTimeInSeconds = 15;
        [SerializeField] int m_StartCoutdownTimeInSeconds = 5;
        [SerializeField] int m_PostGameWaitTimeInSeconds = 3;
        [SerializeField] int m_PostGameCountdownTimeInSeconds = 7;
        [SerializeField] GameObject m_TeleportZonesObject;
        [SerializeField] bool m_HideTeleportZoneVisuals;
        [SerializeField] SubTrigger[] m_StartZoneTrigger;

        [Header("Transform References")]
        [SerializeField] Transform m_ScoreboardTransform;
        [SerializeField] Transform m_ScoreboardInGameTransform;
        [SerializeField] Transform m_JoinTeleportTransform;
        [SerializeField] Transform m_LeaveTeleportTransform;
        [SerializeField] Transform m_FinishTeleportTransform;

        [Header("Transform Offsets")]
        [SerializeField] bool m_UseInGameOffset = true;
        [SerializeField, Tooltip("Determines the offset of the canvas during game")] Vector3 m_InGameOffset;
        [SerializeField, Tooltip("Determines the offset of the canvas during the pre-game")] Vector3 m_PreGameOffset;
        [SerializeField] float m_ScoreboardLerpSpeed = 5.0f;

        [Header("Barrier")]
        [SerializeField] bool m_UseBarrier = true;
        [SerializeField] float m_DistanceCheckTime = .5f;
        [SerializeField] float m_BarrierRenderDistance = 30.0f;
        [SerializeField] Renderer m_BarrierRend;

        readonly List<ScoreboardSlot> m_ScoreboardSlots = new();
        NetworkList<ulong> m_CurrentPlayers;
        NetworkList<ulong> m_QueuedUpPlayers;
        readonly NetworkVariable<float> m_BestAllScore = new(0.0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        const ulong k_NoDerbyPlayer = ulong.MaxValue;
        readonly NetworkVariable<ulong> m_DerbyBatter = new(k_NoDerbyPlayer, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<ulong> m_DerbyCourseSelector = new(k_NoDerbyPlayer, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> m_DerbyBatterUsesLeftBox = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> m_DerbyBatterSideLocked = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<int> m_DerbyPitchesInTurn = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> m_DerbyTurnResolving = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> m_DerbyTurnNumber = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> m_DerbyTurnBestDistance = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> m_DerbyFirstTurnBestDistance = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> m_DerbySecondTurnBestDistance = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> m_DerbyPitchInProgress = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        [SerializeField, Min(1)] int m_DerbyPitchesPerTurn = 5;
        bool m_LocalDerbySpectator;
        bool m_HasLocalDerbyRoleOverride;
        bool m_LocalDerbyBatterOverride;
        bool m_LocalDerbyCourseSelectorOverride;
        bool m_LocalDerbyBatterUsesLeftBoxOverride;
        bool m_DerbyResultTransitionStarted;
        bool m_PreviousSideButton;
        TeleportationProvider m_LocalPlayerTeleportProvider;

        float m_CurrentTimer = 0.0f;
        Pose m_ScoreboardStartPose;
        IEnumerator m_StartGameRoutine;
        IEnumerator m_PostGameRoutine;

        /// <inheritdoc/>
        void Start()
        {
            if (currentMiniGame == null)
            {
                TryGetComponent(out currentMiniGame);
            }

            m_LocalPlayerTeleportProvider = FindAnyObjectByType<TeleportationProvider>();

            m_TeleportZonesObject.SetActive(false);
            if (m_HideTeleportZoneVisuals && m_TeleportZonesObject != null)
            {
                foreach (Renderer zoneRenderer in m_TeleportZonesObject.GetComponentsInChildren<Renderer>(true))
                    zoneRenderer.enabled = false;
            }

            m_BestAllText.text = "<b>Current Record</b>: No Record Set";
            m_ScoreboardStartPose = new Pose(m_ScoreboardTransform.position, m_ScoreboardTransform.rotation);
            m_GameNameText.text = currentMiniGame.gameName;

            foreach (var trigger in m_StartZoneTrigger)
            {
                trigger.OnTriggerAction += TriggerReadyState;
            }

            m_QueuedUpPlayers = new NetworkList<ulong>();
            m_CurrentPlayers = new NetworkList<ulong>();

            if (m_BarrierRend == null)
            {
                m_UseBarrier = false;
            }
            else
            {
                if (m_UseBarrier)
                {
                    StartCoroutine(CheckBarrierRendererDistance());
                }
                else
                {
                    m_BarrierRend.enabled = false;
                }
            }

            SetupPlayerSlots();
        }

        void HandleBatterSideInput()
        {
            if (!IsSpawned || !IsLocalDerbyBatter || m_DerbyBatterSideLocked.Value)
                return;

            InputDevice rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (rightController.isValid && rightController.TryGetFeatureValue(CommonUsages.primaryButton, out bool isPressed))
            {
                if (isPressed && !m_PreviousSideButton)
                    RequestBatterSideChange(!m_DerbyBatterUsesLeftBox.Value);
                m_PreviousSideButton = isPressed;
            }
        }

        /// <inheritdoc/>
        public virtual void Update()
        {
            HandleBatterSideInput();
            if (networkedGameState.Value == GameState.InGame)
            {
                float dt = Time.deltaTime;
                m_CurrentTimer += dt;
                currentMiniGame.UpdateGame(dt);
            }
            if ((networkedGameState.Value == GameState.PreGame || (networkedGameState.Value == GameState.InGame && m_UseInGameOffset)) && LocalPlayerInGame)
            {
                UpdateScoreboardPosition();
            }
        }

        /// <inheritdoc/>
        public override void OnDestroy()
        {
            base.OnDestroy();

            foreach (var trigger in m_StartZoneTrigger)
            {
                trigger.OnTriggerAction -= TriggerReadyState;
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            networkedGameState.OnValueChanged += GameStateValueChanged;
            m_BestAllScore.OnValueChanged += BestAllScoreChanged;
            m_CurrentPlayers.OnListChanged += UpdatePlayerList;
            UpdateBestScore(m_BestAllScore.Value, m_BestAllText);

            if (IsOwner)
            {
                networkedGameState.Value = GameState.PreGame;
                m_BestAllScore.Value = 0;
            }
            UpdateGameState();

            if (networkedGameState.Value == GameState.InGame)
            {
                ResetContestants(true);
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            m_LocalPlayerInGame = false;
            currentPlayerDictionary.Clear();
            m_ScoreboardTransform.SetPositionAndRotation(m_ScoreboardStartPose.position, m_ScoreboardStartPose.rotation);
        }

        private void UpdatePlayerList(NetworkListEvent<ulong> changeEvent)
        {
            if (networkedGameState.Value != GameState.InGame) return;

            // Wipe scoreboard.
            foreach (ScoreboardSlot s in m_ScoreboardSlots)
            {
                s.SetSlotOpen();
            }

            currentPlayerDictionary.Clear();

            foreach (var playerId in m_CurrentPlayers)
            {
                AddPlayerToList(playerId);
            }

            for (int i = currentPlayerDictionary.Count; i < m_ScoreboardSlots.Count; i++)
            {
                m_ScoreboardSlots[i].gameObject.SetActive(false);
            }

            for (int i = 0; i < currentPlayerDictionary.Count; i++)
            {
                m_ScoreboardSlots[i].gameObject.SetActive(true);
                m_ScoreboardSlots[i].UpdateScore(0, currentMiniGame.currentGameType);
            }
        }

        void BestAllScoreChanged(float old, float current)
        {
            if (m_BestAllScore.Value <= 0.0f)
            {
                m_BestAllText.text = $"<b>Current Record</b>: No Record Set";
            }
            else
            {
                if (currentMiniGame.currentGameType == MiniGameBase.GameType.Time)
                {
                    TimeSpan time = TimeSpan.FromSeconds(current);
                    m_BestAllText.text = $"<b>Current Record</b>: {time.ToString(TIME_FORMAT)}";
                }
                else
                {
                    m_BestAllText.text = $"<b>Current Record</b>: {current:N0}";
                }
            }
        }

        void GameStateValueChanged(GameState oldState, GameState currentState)
        {
            UpdateGameState();
        }

        void UpdateGameState()
        {
            switch (networkedGameState.Value)
            {
                case GameState.PreGame:
                    SetPreGameState();
                    break;
                case GameState.InGame:
                    SetInGameState();
                    break;
                case GameState.PostGame:
                    SetPostGameState();
                    break;
            }
        }

        void SetPreGameState()
        {
            m_LocalPlayerInGame = false;
            if (m_PostGameRoutine != null)
            {
                StopCoroutine(m_PostGameRoutine);
            }

            currentMiniGame.SetupGame();
            m_ScoreboardTransform.SetPositionAndRotation(m_ScoreboardStartPose.position, m_ScoreboardStartPose.rotation);

            for (int i = 0; i < m_ScoreboardSlots.Count; i++)
            {
                m_ScoreboardSlots[i].gameObject.SetActive(true);
            }

            ResetContestants(false);

            m_GameStateText.text = "Pre Game";

            m_DynamicButton.UpdateButton(AddLocalPlayer, "Join");
            StartCoroutine(ResetReadyZones());
        }

        void SetInGameState()
        {
            m_CurrentTimer = 0.0f;
            ResetContestants(true);

            foreach (var slot in currentPlayerDictionary.Values)
            {
                slot.UpdateScore(0.0f, currentMiniGame.currentGameType);
            }

            for (int i = currentPlayerDictionary.Count; i < m_ScoreboardSlots.Count; i++)
            {
                m_ScoreboardSlots[i].gameObject.SetActive(false);
            }

            foreach (var trigger in m_StartZoneTrigger)
            {
                trigger.subTriggerCollider.enabled = false;
            }

            m_GameStateText.text = "In Progess";

            if (LocalPlayerInGame)
            {
                m_DynamicButton.button.interactable = true;
                PlayerHudNotification.Instance.ShowText($"Game Started!");
                ToggleShrink(true);
                if (!m_UseInGameOffset)
                {
                    m_ScoreboardTransform.SetPositionAndRotation(m_ScoreboardInGameTransform.position, m_ScoreboardInGameTransform.rotation);
                }
            }
            else
            {
                m_DynamicButton.button.interactable = currentMiniGame is HomeRunDerbyGame;
            }

            currentMiniGame.StartGame();
        }

        void SetPostGameState()
        {
            if (IsOwner)
            {
                m_DerbyBatter.Value = k_NoDerbyPlayer;
                m_DerbyCourseSelector.Value = k_NoDerbyPlayer;
                m_DerbyBatterUsesLeftBox.Value = false;
                m_DerbyBatterSideLocked.Value = false;
                m_DerbyPitchesInTurn.Value = 0;
                m_DerbyTurnResolving.Value = false;
                m_DerbyPitchInProgress.Value = false;
                m_DerbyTurnNumber.Value = 0;
                m_DerbyTurnBestDistance.Value = 0f;
                m_DerbyFirstTurnBestDistance.Value = 0f;
                m_DerbySecondTurnBestDistance.Value = 0f;
                GetDerbyBatController()?.DespawnBatterBat();
            }

            if (LocalPlayerInGame)
            {
                ToggleShrink(false);
                TeleportToArea(m_LeaveTeleportTransform);
                m_BarrierRend.gameObject.SetActive(true);
                m_ScoreboardTransform.SetPositionAndRotation(m_ScoreboardStartPose.position, m_ScoreboardStartPose.rotation);
            }

            m_LocalPlayerInGame = false;
            m_TeleportZonesObject.SetActive(false);
            SortPlayers();
            m_GameStateText.text = "Post Game";
            m_DynamicButton.UpdateButton(ResetGame, $"Wait", true, false);
            if (!currentMiniGame.finished)
            {
                currentMiniGame.FinishGame(false);
            }

            m_PostGameRoutine = PostGameRoutine();
            StartCoroutine(m_PostGameRoutine);
            if (currentPlayerDictionary.Count <= 0)
            {
                if (IsOwner)
                {
                    networkedGameState.Value = GameState.PreGame;
                }
            }
        }

        IEnumerator PostGameRoutine()
        {
            yield return new WaitForSeconds(m_PostGameWaitTimeInSeconds);
            m_GameStateText.text = "Next Game in";
            for (int i = m_PostGameCountdownTimeInSeconds; i > 0; i--)
            {
                m_DynamicButton.UpdateButton(ResetGame, $"{i}", true, false);
                yield return new WaitForSeconds(1);
            }

            if (IsOwner)
            {
                networkedGameState.Value = GameState.PreGame;
            }
        }

        void TriggerReadyState(Collider other, bool entered)
        {
            if (other.TryGetComponent(out CharacterController controller))
            {
                TogglePlayerReadyRpc(XRINetworkPlayer.LocalPlayer.OwnerClientId, entered);
            }
        }

        [Rpc(SendTo.Everyone)]
        void TogglePlayerReadyRpc(ulong clientId, bool isReady)
        {
            if (XRINetworkGameManager.Instance.TryGetPlayerByID(clientId, out var player))
            {
                if (currentPlayerDictionary.ContainsKey(player))
                {
                    currentPlayerDictionary[player].ToggleReady(isReady);
                }
            }

            if (networkedGameState.Value != GameState.InGame)
            {
                CheckPlayersReady();
            }
        }

        void CheckPlayersReady()
        {
            if (currentMiniGame is HomeRunDerbyGame &&
                (m_DerbyBatter.Value == k_NoDerbyPlayer || m_DerbyCourseSelector.Value == k_NoDerbyPlayer))
            {
                if (m_StartGameRoutine != null)
                    StopCoroutine(m_StartGameRoutine);
                m_GameStateText.text = "2人目の参加待ち";
                return;
            }

            int readyCount = 0;
            if (m_QueuedUpPlayers.Count <= 0) return;

            foreach (var clientId in m_QueuedUpPlayers)
            {
                if (XRINetworkGameManager.Instance.TryGetPlayerByID(clientId, out var player))
                {
                    if (currentPlayerDictionary.ContainsKey(player))
                    {
                        if (currentPlayerDictionary[player].isReady)
                        {
                            readyCount++;
                        }
                    }
                }
            }

            if (readyCount > 0 && readyCount < m_QueuedUpPlayers.Count)
            {
                if (LocalPlayerInGame)
                {
                    m_DynamicButton.button.interactable = false;
                }
                if (m_StartGameRoutine != null) StopCoroutine(m_StartGameRoutine);
                m_StartGameRoutine = StartGameAfterTime(m_ReadyUpTimeInSeconds);
                StartCoroutine(m_StartGameRoutine);
            }
            else if (readyCount <= 0)
            {
                if (LocalPlayerInGame)
                {
                    m_DynamicButton.button.interactable = true;
                }
                if (m_StartGameRoutine != null) StopCoroutine(m_StartGameRoutine);

                if (LocalPlayerInGame)
                {
                    PlayerHudNotification.Instance.ShowText("Game Start Cancelled");
                }
                m_GameStateText.text = "Pre Game";
            }
            else
            {
                if (LocalPlayerInGame)
                {
                    m_DynamicButton.button.interactable = false;
                }
                if (m_StartGameRoutine != null) StopCoroutine(m_StartGameRoutine);
                m_StartGameRoutine = StartGameAfterTime(m_StartCoutdownTimeInSeconds);
                StartCoroutine(m_StartGameRoutine);
            }
        }
        IEnumerator StartGameAfterTime(int countdownTime)
        {
            for (int i = countdownTime; i > 0; i--)
            {
                m_GameStateText.text = $"Game Starting In {i}";

                if (LocalPlayerInGame)
                {
                    PlayerHudNotification.Instance.ShowText(m_GameStateText.text);
                }
                yield return new WaitForSeconds(1);
            }

            m_GameStateText.text = $"Game Starting Now!";

            if (IsOwner)
            {
                m_DynamicButton.button.interactable = false;
                StartGameOwnerRpc();
            }
        }

        [Rpc(SendTo.Owner)]
        void StartGameOwnerRpc()
        {
            for (int i = 0; i < m_QueuedUpPlayers.Count; i++)
            {
                m_CurrentPlayers.Add(m_QueuedUpPlayers[i]);
            }
            m_QueuedUpPlayers.Clear();
            networkedGameState.Value = GameState.InGame;
        }

        [Rpc(SendTo.Owner)]
        public void StopGameOwnerRpc()
        {
            networkedGameState.Value = GameState.PostGame;
            m_CurrentPlayers.Clear();
            if (currentPlayerDictionary.Count > 0)
            {
                float score = currentPlayerDictionary.First().Value.currentScore;
                if (currentMiniGame.currentGameType == MiniGameBase.GameType.Time)
                {
                    if (score < m_BestAllScore.Value || m_BestAllScore.Value <= 0.0f)
                    {
                        m_BestAllScore.Value = score;
                    }
                }
                else
                {
                    if (score > m_BestAllScore.Value || m_BestAllScore.Value <= 0.0f)
                    {
                        m_BestAllScore.Value = score;
                    }
                }
            }
        }

        /// <summary>
        /// Submits a player score. If <see cref="finishGameOnScoreSubmit"/> is true, it will finish the game for that player.
        /// This function will also check if all players have finished the game, and if so, will stop the game.
        /// </summary>
        /// <param name="score">The Score to set for the player.</param>
        /// <param name="clientId">Client ID of the player to set the score for.</param>
        /// <param name="finishGameOnScoreSubmit">Whether or not to finish the game on score submit.</param>
        [Rpc(SendTo.Everyone)]
        public void SubmitScoreRpc(float score, ulong clientId, bool finishGameOnScoreSubmit = false)
        {
            if (XRINetworkGameManager.Instance.TryGetPlayerByID(clientId, out XRINetworkPlayer player))
            {
                if (currentPlayerDictionary.ContainsKey(player))
                {
                    currentPlayerDictionary[player].UpdateScore(score, currentMiniGame.currentGameType);
                    if (finishGameOnScoreSubmit)
                    {
                        currentPlayerDictionary[player].isFinished = true;
                        if (player.IsLocalPlayer)
                        {
                            FinishGame();
                        }
                    }
                }
            }

            SortPlayers();
            CheckIfAllPlayersAreFinished();
        }

        void CheckIfAllPlayersAreFinished()
        {
            bool gameOver = true;
            foreach (KeyValuePair<XRINetworkPlayer, ScoreboardSlot> kvp in currentPlayerDictionary)
            {
                if (!kvp.Value.isFinished)
                {
                    gameOver = false;
                    break;
                }
            }

            if (gameOver && IsOwner)
            {
                StopGameOwnerRpc();
            }
        }

        /// <summary>
        /// Called localled on each client when the game is finished.
        /// </summary>
        public void FinishGame()
        {
            if (LocalPlayerInGame)
            {
                ToggleShrink(false);
            }
            StartCoroutine(TeleportAfterFinish());
        }

        IEnumerator TeleportAfterFinish()
        {
            yield return new WaitForSeconds(1.5f);
            if (networkedGameState.Value == GameState.InGame)
            {
                TeleportToArea(m_FinishTeleportTransform);
            }
        }

        /// <summary>
        /// Called from UI Buttons
        /// </summary>
        public void AddLocalPlayer()
        {
            if (currentMiniGame is HomeRunDerbyGame derbyGame)
            {
                derbyGame.OpenRoleSelection(this, m_DynamicButton.button.transform);
                return;
            }

            m_DynamicButton.button.interactable = false;
            AddPlayerOwnerRpc(XRINetworkPlayer.LocalPlayer.OwnerClientId);
        }

        public bool IsDerbyBatter(ulong clientId) => m_DerbyBatter.Value == clientId;
        public bool IsDerbyCourseSelector(ulong clientId) => m_DerbyCourseSelector.Value == clientId;
        public bool IsLocalDerbyCourseSelector => XRINetworkPlayer.LocalPlayer != null &&
            (m_HasLocalDerbyRoleOverride ? m_LocalDerbyCourseSelectorOverride : IsDerbyCourseSelector(XRINetworkPlayer.LocalPlayer.OwnerClientId));
        public bool IsLocalDerbyBatter => XRINetworkPlayer.LocalPlayer != null &&
            (m_HasLocalDerbyRoleOverride ? m_LocalDerbyBatterOverride : IsDerbyBatter(XRINetworkPlayer.LocalPlayer.OwnerClientId));
        public bool DerbyBatterUsesLeftBox => IsLocalDerbyBatter && m_HasLocalDerbyRoleOverride
            ? m_LocalDerbyBatterUsesLeftBoxOverride
            : m_DerbyBatterUsesLeftBox.Value;
        public bool DerbyBatterSideLocked => m_DerbyBatterSideLocked.Value;
        public bool DerbyTurnResolving => m_DerbyTurnResolving.Value;
        public bool DerbyPitchInProgress => m_DerbyPitchInProgress.Value;
        public bool HasDerbyBatter => m_DerbyBatter.Value != k_NoDerbyPlayer;
        public ulong DerbyCourseSelectorClientId => m_DerbyCourseSelector.Value;
        public int DerbyPitchesInTurn => m_DerbyPitchesInTurn.Value;
        public int DerbyPitchesPerTurn => Mathf.Max(1, m_DerbyPitchesPerTurn);
        public bool CanLocalChangeDerbyBatterSide => IsLocalDerbyBatter && !m_DerbyBatterSideLocked.Value;
        public bool HasLocalDerbyRole => IsLocalDerbyBatter || IsLocalDerbyCourseSelector || m_LocalDerbySpectator;

        void SetLocalDerbyRole(bool batter, bool courseSelector, bool usesLeftBox)
        {
            m_HasLocalDerbyRoleOverride = true;
            m_LocalDerbyBatterOverride = batter;
            m_LocalDerbyCourseSelectorOverride = courseSelector;
            m_LocalDerbyBatterUsesLeftBoxOverride = usesLeftBox;
        }

        public void RequestDerbyRole(byte preferredRole)
        {
            if (!IsSpawned || XRINetworkPlayer.LocalPlayer == null)
                return;

            m_DynamicButton.button.interactable = false;
            RequestDerbyRoleRpc(preferredRole);
        }

        [Rpc(SendTo.Owner)]
        void RequestDerbyRoleRpc(byte preferredRole, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            if (!IsOwner || preferredRole > 1 || networkedGameState.Value == GameState.PostGame)
            {
                DerbyJoinRejectedRpc(clientId);
                return;
            }

            bool isInGame = networkedGameState.Value == GameState.InGame;
            if (isInGame && m_DerbyBatter.Value != k_NoDerbyPlayer && m_DerbyCourseSelector.Value != k_NoDerbyPlayer)
            {
                SetDerbySpectatorRpc(clientId);
                return;
            }

            if (m_DerbyBatter.Value == clientId || m_DerbyCourseSelector.Value == clientId)
            {
                DerbyJoinRejectedRpc(clientId);
                return;
            }

            bool wantsBatter = preferredRole == 0;
            if (wantsBatter && m_DerbyBatter.Value == k_NoDerbyPlayer)
                m_DerbyBatter.Value = clientId;
            else if (!wantsBatter && m_DerbyCourseSelector.Value == k_NoDerbyPlayer)
                m_DerbyCourseSelector.Value = clientId;
            else if (m_DerbyBatter.Value == k_NoDerbyPlayer)
                m_DerbyBatter.Value = clientId;
            else if (m_DerbyCourseSelector.Value == k_NoDerbyPlayer)
                m_DerbyCourseSelector.Value = clientId;
            else if (isInGame)
            {
                // 試合中に空いた役割枠がなければ観戦参加にします。
                SetDerbySpectatorRpc(clientId);
                return;
            }
            else
            {
                SetDerbySpectatorRpc(clientId);
                return;
            }

            AddPlayerOwner(clientId);
            if (m_DerbyBatter.Value == clientId)
            {
                m_DerbyBatterUsesLeftBox.Value = false;
                m_DerbyBatterSideLocked.Value = false;
                m_DerbyPitchesInTurn.Value = 0;
                m_DerbyTurnResolving.Value = false;
                m_DerbyPitchInProgress.Value = false;
                m_DerbyTurnNumber.Value = 0;
                m_DerbyTurnBestDistance.Value = 0f;
                m_DerbyFirstTurnBestDistance.Value = 0f;
                m_DerbySecondTurnBestDistance.Value = 0f;
                GetDerbyBatController()?.SpawnBatterBat(clientId);
            }
        }

        public void RequestBatterSideChange(bool useLeftBox)
        {
            if (CanLocalChangeDerbyBatterSide)
                RequestBatterSideChangeRpc(useLeftBox);
        }

        [Rpc(SendTo.Owner)]
        void RequestBatterSideChangeRpc(bool useLeftBox, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            if (!IsOwner || m_DerbyBatter.Value != clientId || m_DerbyBatterSideLocked.Value)
                return;

            m_DerbyBatterUsesLeftBox.Value = useLeftBox;
            BatterSideChangedRpc(clientId, useLeftBox);
        }

        [Rpc(SendTo.Everyone)]
        void BatterSideChangedRpc(ulong clientId, bool useLeftBox)
        {
            if (IsOwner)
                GetDerbyBatController()?.SetBatterBatHand(useLeftBox);

            if (XRINetworkPlayer.LocalPlayer == null || XRINetworkPlayer.LocalPlayer.OwnerClientId != clientId)
                return;

            SetLocalDerbyRole(true, false, useLeftBox);
            if (TryGetRoleSpawn(true, out Vector3 position, out Quaternion rotation))
                TeleportLocalPlayer(position, rotation);
            PlayerHudNotification.Instance.ShowText(useLeftBox ? "左打席に変更しました" : "右打席に変更しました");
        }

        public void LockDerbyBatterSide()
        {
            if (IsOwner && m_DerbyBatterSideLocked.Value == false)
                m_DerbyBatterSideLocked.Value = true;
        }

        public bool TryBeginDerbyPitch()
        {
            if (!IsOwner || m_DerbyTurnResolving.Value || m_DerbyPitchInProgress.Value || m_DerbyBatter.Value == k_NoDerbyPlayer || m_DerbyCourseSelector.Value == k_NoDerbyPlayer)
                return false;

            m_DerbyPitchInProgress.Value = true;
            m_DerbyPitchesInTurn.Value++;
            bool isFinalPitch = m_DerbyPitchesInTurn.Value >= DerbyPitchesPerTurn;
            if (isFinalPitch)
                m_DerbyTurnResolving.Value = true;
            return isFinalPitch;
        }

        public void CancelDerbyPitch()
        {
            if (!IsOwner || !m_DerbyPitchInProgress.Value)
                return;

            m_DerbyPitchInProgress.Value = false;
            m_DerbyTurnResolving.Value = false;
            m_DerbyPitchesInTurn.Value = Mathf.Max(0, m_DerbyPitchesInTurn.Value - 1);
        }

        public void FinishDerbyPitch(string result, float distance)
        {
            if (!IsOwner || !m_DerbyPitchInProgress.Value)
                return;

            m_DerbyPitchInProgress.Value = false;
            DerbyPitchResultRpc(result, distance);
        }

        [Rpc(SendTo.Everyone)]
        public void DerbyPitchStartedRpc()
        {
            HomeRunDerbyPitchStatusDisplay.ShowPlay();
        }

        [Rpc(SendTo.Everyone)]
        void DerbyPitchResultRpc(string result, float distance)
        {
            HomeRunDerbyPitchStatusDisplay.ShowResult(result, distance);
        }

        public void RecordDerbyDistance(float distance)
        {
            if (IsOwner && distance > m_DerbyTurnBestDistance.Value)
                m_DerbyTurnBestDistance.Value = distance;
        }

        public void CompleteDerbyTurn()
        {
            if (!IsOwner || !m_DerbyTurnResolving.Value)
                return;

            if (m_DerbyTurnNumber.Value == 0)
            {
                m_DerbyFirstTurnBestDistance.Value = Mathf.Max(0f, m_DerbyTurnBestDistance.Value);
                ulong previousBatter = m_DerbyBatter.Value;
                m_DerbyBatter.Value = m_DerbyCourseSelector.Value;
                m_DerbyCourseSelector.Value = previousBatter;
                m_DerbyTurnNumber.Value = 1;
                m_DerbyPitchesInTurn.Value = 0;
                m_DerbyTurnBestDistance.Value = 0f;
                m_DerbyTurnResolving.Value = false;
                m_DerbyPitchInProgress.Value = false;
                m_DerbyBatterUsesLeftBox.Value = false;
                m_DerbyBatterSideLocked.Value = false;

                IHomeRunDerbyBatController batController = GetDerbyBatController();
                batController?.DespawnBatterBat();
                batController?.SpawnBatterBat(m_DerbyBatter.Value);
                DerbyRolesChangedRpc(m_DerbyBatter.Value, m_DerbyCourseSelector.Value, m_DerbyBatterUsesLeftBox.Value);
                return;
            }

            m_DerbySecondTurnBestDistance.Value = Mathf.Max(0f, m_DerbyTurnBestDistance.Value);
            string result = Mathf.Approximately(m_DerbyFirstTurnBestDistance.Value, m_DerbySecondTurnBestDistance.Value)
                ? "引き分け"
                : m_DerbyFirstTurnBestDistance.Value > m_DerbySecondTurnBestDistance.Value ? "先攻の勝ち" : "後攻の勝ち";
            DerbyMatchCompletedRpc(result, m_DerbyFirstTurnBestDistance.Value, m_DerbySecondTurnBestDistance.Value);
        }

        [Rpc(SendTo.Everyone)]
        void DerbyRolesChangedRpc(ulong batterClientId, ulong courseSelectorClientId, bool batterUsesLeftBox)
        {
            if (XRINetworkPlayer.LocalPlayer == null)
                return;

            ulong localClientId = XRINetworkPlayer.LocalPlayer.OwnerClientId;
            bool localIsBatter = localClientId == batterClientId;
            bool localIsCourseSelector = localClientId == courseSelectorClientId;
            if (localIsBatter || localIsCourseSelector)
                SetLocalDerbyRole(localIsBatter, localIsCourseSelector, batterUsesLeftBox);
            else if (!m_LocalDerbySpectator)
                SetLocalDerbyRole(false, false, batterUsesLeftBox);
            if (localIsBatter || localIsCourseSelector)
            {
                if (TryGetRoleSpawn(localIsBatter, out Vector3 position, out Quaternion rotation))
                    TeleportLocalPlayer(position, rotation);
                PlayerHudNotification.Instance.ShowText(localIsBatter ? "攻守交代：バッターです" : "攻守交代：コース選択です");
            }
        }

        [Rpc(SendTo.Everyone)]
        void DerbyMatchCompletedRpc(string result, float firstDistance, float secondDistance)
        {
            if (m_DerbyResultTransitionStarted)
                return;

            m_DerbyResultTransitionStarted = true;
            PlayerHudNotification.Instance.ShowText($"{result} / 飛距離 {firstDistance:F1} m - {secondDistance:F1} m", 8f);
            HomeRunDerbyResultTransition.Begin(result, firstDistance, secondDistance,
                m_DerbyCourseSelector.Value, m_DerbyBatter.Value);
        }

        IHomeRunDerbyBatController GetDerbyBatController()
        {
            foreach (MonoBehaviour component in GetComponents<MonoBehaviour>())
            {
                if (component is IHomeRunDerbyBatController batController)
                    return batController;
            }

            return null;
        }

        [Rpc(SendTo.Everyone)]
        void SetDerbySpectatorRpc(ulong clientId)
        {
            if (XRINetworkPlayer.LocalPlayer == null || XRINetworkPlayer.LocalPlayer.OwnerClientId != clientId)
                return;

            SetLocalDerbyRole(false, false, m_DerbyBatterUsesLeftBox.Value);
            m_LocalDerbySpectator = true;
            m_DynamicButton.UpdateButton(RemoveLocalPlayer, "観戦をやめる");
            m_DynamicButton.button.interactable = true;

            Vector3 destination = m_JoinTeleportTransform.position;
            Quaternion rotation = m_JoinTeleportTransform.rotation;
            if (XRINetworkGameManager.Instance.TryGetPlayerByID(m_DerbyCourseSelector.Value, out XRINetworkPlayer coursePlayer))
            {
                destination = coursePlayer.transform.position + coursePlayer.transform.right * 2.0f;
                rotation = coursePlayer.transform.rotation;
            }
            TeleportLocalPlayer(destination, rotation);
            PlayerHudNotification.Instance.ShowText("観戦者として参加しました");
        }

        [Rpc(SendTo.Everyone)]
        void DerbyJoinRejectedRpc(ulong clientId)
        {
            if (XRINetworkPlayer.LocalPlayer != null && XRINetworkPlayer.LocalPlayer.OwnerClientId == clientId)
            {
                m_DynamicButton.button.interactable = true;
                PlayerHudNotification.Instance.ShowText("現在は参加できません");
            }
        }

        void TeleportLocalPlayer(Vector3 position, Quaternion rotation)
        {
            TeleportRequest teleportRequest = new()
            {
                destinationPosition = position,
                destinationRotation = rotation,
                matchOrientation = MatchOrientation.TargetUpAndForward
            };
            m_LocalPlayerTeleportProvider.QueueTeleportRequest(teleportRequest);
        }

        public bool TryGetRoleSpawn(bool batter, out Vector3 position, out Quaternion rotation)
        {
            foreach (MonoBehaviour component in GetComponents<MonoBehaviour>())
            {
                if (component is IMiniGameRoleSpawnProvider spawnProvider && spawnProvider.TryGetRoleSpawn(batter, out position, out rotation))
                    return true;
            }

            position = default;
            rotation = Quaternion.identity;
            return false;
        }

        [Rpc(SendTo.Owner)]
        void AddPlayerOwnerRpc(ulong clientId)
        {
            AddPlayerOwner(clientId);
        }

        void AddPlayerOwner(ulong clientId)
        {
            byte derbyRole = 255;
            if (currentMiniGame is HomeRunDerbyGame)
            {
                if (m_DerbyBatter.Value == clientId)
                    derbyRole = 0;
                else if (m_DerbyCourseSelector.Value == clientId)
                    derbyRole = 1;
            }

            AddPlayerRpc(clientId, derbyRole, m_DerbyBatterUsesLeftBox.Value);
            if (m_QueuedUpPlayers.Count < maxAllowedPlayers)
            {
                m_QueuedUpPlayers.Add(clientId);
            }
        }

        [Rpc(SendTo.Everyone)]
        void AddPlayerRpc(ulong clientId, byte derbyRole, bool batterUsesLeftBox)
        {
            if (currentPlayerDictionary.Count < maxAllowedPlayers)
            {
                if (networkedGameState.Value != GameState.PostGame)
                {
                    AddPlayerToList(clientId);
                }

                if (clientId == XRINetworkPlayer.LocalPlayer.OwnerClientId)
                {
                    m_LocalDerbySpectator = false;
                    if (derbyRole < 2)
                        SetLocalDerbyRole(derbyRole == 0, derbyRole == 1, batterUsesLeftBox);
                    else
                        m_HasLocalDerbyRoleOverride = false;
                    m_LocalPlayerInGame = true;
                    m_TeleportZonesObject.SetActive(true);
                    m_DynamicButton.UpdateButton(RemoveLocalPlayer, "Leave");

                    Vector3 joinPosition = m_JoinTeleportTransform.position;
                    Quaternion joinRotation = m_JoinTeleportTransform.rotation;
                    if (derbyRole < 2)
                    {
                        if (TryGetRoleSpawn(derbyRole == 0, out Vector3 rolePosition, out Quaternion roleRotation))
                        {
                            joinPosition = rolePosition;
                            joinRotation = roleRotation;
                        }
                    }

                    TeleportRequest teleportRequest = new()
                    {
                        destinationPosition = joinPosition,
                        destinationRotation = joinRotation,
                        matchOrientation = MatchOrientation.TargetUpAndForward
                    };

                    m_LocalPlayerTeleportProvider.QueueTeleportRequest(teleportRequest);
                    Transform destination = GetClosestReadyPosition(m_JoinTeleportTransform.position);
                    m_ScoreboardTransform.rotation = destination.rotation;
                    m_ScoreboardTransform.position = destination.position + (m_ScoreboardTransform.forward + m_PreGameOffset);
                    PlayerHudNotification.Instance.ShowText(derbyRole == 0 ? "バッター参加：Aボタンで打席を変更" : $"Joined {currentMiniGame.gameName}");
                    m_BarrierRend.gameObject.SetActive(false);
                }

                if (currentPlayerDictionary.Count >= maxAllowedPlayers & !LocalPlayerInGame && networkedGameState.Value != GameState.PostGame && currentMiniGame is not HomeRunDerbyGame)
                {
                    m_DynamicButton.button.interactable = false;
                }
            }
        }

        void AddPlayerToList(ulong clientId)
        {
            if (XRINetworkGameManager.Instance.TryGetPlayerByID(clientId, out XRINetworkPlayer player))
            {
                if (!currentPlayerDictionary.ContainsKey(player))
                {
                    ScoreboardSlot slot = m_ScoreboardSlots[currentPlayerDictionary.Count];
                    currentPlayerDictionary.Add(player, slot);
                    slot.SetupPlayerSlot(currentPlayerDictionary.Count, player.playerName);
                    player.onDisconnected += PlayerDisconnected;
                }
            }
        }

        /// <summary>
        /// Called from UI buttons
        /// </summary>
        public void RemoveLocalPlayer()
        {
            m_LocalDerbySpectator = false;
            m_DynamicButton.UpdateButton(AddLocalPlayer, "Join", false, false);
            RemovePlayerOwnerRpc(XRINetworkPlayer.LocalPlayer.OwnerClientId);
        }

        [Rpc(SendTo.Owner)]
        void RemovePlayerOwnerRpc(ulong clientId)
        {
            if (IsOwner && m_DerbyBatter.Value == clientId)
            {
                m_DerbyBatter.Value = k_NoDerbyPlayer;
                m_DerbyBatterSideLocked.Value = false;
                m_DerbyBatterUsesLeftBox.Value = false;
                m_DerbyPitchesInTurn.Value = 0;
                m_DerbyTurnResolving.Value = false;
                m_DerbyPitchInProgress.Value = false;
                m_DerbyTurnNumber.Value = 0;
                m_DerbyTurnBestDistance.Value = 0f;
                m_DerbyFirstTurnBestDistance.Value = 0f;
                m_DerbySecondTurnBestDistance.Value = 0f;
                GetDerbyBatController()?.DespawnBatterBat();
            }
            if (IsOwner && m_DerbyCourseSelector.Value == clientId)
                m_DerbyCourseSelector.Value = k_NoDerbyPlayer;

            RemovePlayerRpc(clientId);

            if (m_QueuedUpPlayers.Contains(clientId))
            {
                m_QueuedUpPlayers.Remove(clientId);
            }

            if (m_CurrentPlayers.Contains(clientId))
            {
                m_CurrentPlayers.Remove(clientId);
            }
        }

        [Rpc(SendTo.Everyone)]
        void RemovePlayerRpc(ulong clientId)
        {
            if (XRINetworkGameManager.Instance.TryGetPlayerByID(clientId, out XRINetworkPlayer player))
            {
                CheckDroppedPlayer(player);
            }

            if (clientId == XRINetworkPlayer.LocalPlayer.OwnerClientId)
            {
                m_LocalDerbySpectator = false;
                m_HasLocalDerbyRoleOverride = false;
                m_LocalPlayerInGame = false;
                m_TeleportZonesObject.SetActive(false);

                //If local player left, and we are still in game, don't let them rejoin mid game.
                if (networkedGameState.Value != GameState.InGame || currentMiniGame is HomeRunDerbyGame)
                {
                    m_DynamicButton.UpdateButton(AddLocalPlayer, "Join");
                    m_DynamicButton.button.interactable = true;
                }

                ToggleShrink(false);
                currentMiniGame.RemoveInteractables();
                PlayerHudNotification.Instance.ShowText($"Left {currentMiniGame.gameName}");
                TeleportToArea(m_LeaveTeleportTransform);
                m_ScoreboardTransform.SetPositionAndRotation(m_ScoreboardStartPose.position, m_ScoreboardStartPose.rotation);
                m_BarrierRend.gameObject.SetActive(true);
            }
        }

        private void PlayerDisconnected(XRINetworkPlayer droppedPlayer)
        {
            CheckDroppedPlayer(droppedPlayer);
        }

        void CheckDroppedPlayer(XRINetworkPlayer droppedPlayer)
        {
            if (IsOwner)
            {
                if (m_DerbyBatter.Value == droppedPlayer.OwnerClientId)
                {
                    m_DerbyBatter.Value = k_NoDerbyPlayer;
                    m_DerbyBatterSideLocked.Value = false;
                    m_DerbyBatterUsesLeftBox.Value = false;
                    m_DerbyPitchesInTurn.Value = 0;
                    m_DerbyTurnResolving.Value = false;
                    m_DerbyPitchInProgress.Value = false;
                    m_DerbyTurnNumber.Value = 0;
                    m_DerbyTurnBestDistance.Value = 0f;
                    m_DerbyFirstTurnBestDistance.Value = 0f;
                    m_DerbySecondTurnBestDistance.Value = 0f;
                    GetDerbyBatController()?.DespawnBatterBat();
                }
                if (m_DerbyCourseSelector.Value == droppedPlayer.OwnerClientId)
                {
                    m_DerbyCourseSelector.Value = k_NoDerbyPlayer;
                    m_DerbyPitchInProgress.Value = false;
                    m_DerbyTurnResolving.Value = false;
                }
            }

            ScoreboardSlot removedSlot = null;
            if (currentPlayerDictionary.ContainsKey(droppedPlayer) && networkedGameState.Value != GameState.PostGame)
            {
                removedSlot = currentPlayerDictionary[droppedPlayer];
                removedSlot.SetSlotOpen();
                currentPlayerDictionary.Remove(droppedPlayer);
                droppedPlayer.onDisconnected -= PlayerDisconnected;

                SortPlayers();
            }

            if (IsOwner && m_QueuedUpPlayers.Contains(droppedPlayer.OwnerClientId))
            {
                m_QueuedUpPlayers.Remove(droppedPlayer.OwnerClientId);
            }

            if (networkedGameState.Value == GameState.InGame)
            {
                if (removedSlot != null)
                {
                    removedSlot.gameObject.SetActive(false);
                }

                if (currentPlayerDictionary.Count <= 0)
                {
                    m_DynamicButton.button.interactable = false;
                    if (IsOwner)
                    {
                        StopGameOwnerRpc();
                    }
                }
                else
                {
                    CheckIfAllPlayersAreFinished();
                }
            }
            else if (networkedGameState.Value == GameState.PreGame)
            {
                if (currentPlayerDictionary.Count > 0)
                {
                    if (currentPlayerDictionary.Count >= maxAllowedPlayers)
                    {
                        m_DynamicButton.button.interactable = false;
                    }
                    else
                    {
                        m_DynamicButton.button.interactable = true;
                    }
                }
                CheckPlayersReady();
            }
        }
        void SortPlayers()
        {
            if (currentMiniGame.currentGameType == MiniGameBase.GameType.Time)
            {
                currentPlayerDictionary = currentPlayerDictionary.OrderBy(x => x.Value.currentScore).ToDictionary(x => x.Key, x => x.Value);
            }
            else
            {
                currentPlayerDictionary = currentPlayerDictionary.OrderByDescending(x => x.Value.currentScore).ToDictionary(x => x.Key, x => x.Value);
            }
            OrganizePlayerList();
        }

        void OrganizePlayerList()
        {
            int currentPlace = 1;
            foreach (var slot in currentPlayerDictionary.Values)
            {
                slot.transform.SetSiblingIndex(currentPlace - 1);
                slot.UpdatePlace(currentPlace++);
            }

            m_ScoreboardSlots.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
        }

        void ToggleShrink(bool toggle)
        {
            m_BottomMask.enabled = toggle;
            m_BottomMask.graphic.enabled = toggle;

            m_TopMask.enabled = !toggle;
            m_TopMask.graphic.enabled = !toggle;
            m_GameNameText.enabled = !toggle;
            m_VideoPlayerObject.SetActive(!toggle);
            m_TooltipObject.SetActive(!toggle);
        }

        IEnumerator CheckBarrierRendererDistance()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(m_DistanceCheckTime);
                if (m_UseBarrier)
                {
                    m_BarrierRend.enabled = Vector3.Distance(m_BarrierRend.transform.position, Camera.main.transform.position) < m_BarrierRenderDistance;
                }
            }
        }

        void UpdateScoreboardPosition()
        {
            Vector3 offset = networkedGameState.Value == GameState.InGame ? m_InGameOffset : m_PreGameOffset;
            Transform destination = GetClosestReadyPosition(XRINetworkPlayer.LocalPlayer.transform.position);
            m_ScoreboardTransform.rotation = destination.rotation;
            Vector3 destinationPosition = destination.position + (m_ScoreboardTransform.right * offset.x) + (m_ScoreboardTransform.up * offset.y) + (m_ScoreboardTransform.forward * offset.z);
            m_ScoreboardTransform.position = Vector3.Lerp(m_ScoreboardTransform.position, destinationPosition, Time.deltaTime * m_ScoreboardLerpSpeed);
        }

        Transform GetClosestReadyPosition(Vector3 position)
        {
            Transform closestTransform = null;

            foreach (var readyZone in m_StartZoneTrigger)
            {
                if (closestTransform == null || Vector3.Distance(readyZone.transform.position, position) < Vector3.Distance(closestTransform.position, position))
                {
                    closestTransform = readyZone.transform;
                }
            }

            return closestTransform;
        }

        /// <summary>
        /// Updates the player scores based on <see cref="m_CurrentTimer"/>.
        /// </summary>
        public void UpdatePlayerScores()
        {
            foreach (var p in currentPlayerDictionary)
            {
                if (!p.Value.isFinished)
                {
                    p.Value.UpdateScore(m_CurrentTimer, currentMiniGame.currentGameType);
                }
            }
        }

        /// <summary>
        /// Resets the Game State
        /// </summary>
        /// <remarks>
        /// This function is called locally at times, which creates a divergence between local game state and network game state
        /// </remarks>
        void ResetGame()
        {
            networkedGameState.Value = GameState.PreGame;
            if (IsOwner)
            {
                m_DerbyBatter.Value = k_NoDerbyPlayer;
                m_DerbyCourseSelector.Value = k_NoDerbyPlayer;
                m_DerbyBatterUsesLeftBox.Value = false;
                m_DerbyBatterSideLocked.Value = false;
                m_DerbyPitchesInTurn.Value = 0;
                m_DerbyTurnResolving.Value = false;
                m_DerbyPitchInProgress.Value = false;
                m_DerbyTurnNumber.Value = 0;
                m_DerbyTurnBestDistance.Value = 0f;
                m_DerbyFirstTurnBestDistance.Value = 0f;
                m_DerbySecondTurnBestDistance.Value = 0f;
                GetDerbyBatController()?.DespawnBatterBat();
            }
            SetPreGameState();
        }

        IEnumerator ResetReadyZones()
        {
            yield return new WaitForSeconds(1.0f);
            foreach (var trigger in m_StartZoneTrigger)
            {
                trigger.subTriggerCollider.enabled = true;
            }
        }

        void ResetContestants(bool showGamePlayers)
        {
            // Wipe scoreboard.
            foreach (ScoreboardSlot s in m_ScoreboardSlots)
            {
                s.SetSlotOpen();
            }

            currentPlayerDictionary.Clear();

            if (showGamePlayers)
            {
                // Add all contestants in current match.
                foreach (var playerId in m_CurrentPlayers)
                {
                    AddPlayerToList(playerId);
                }
            }
            else
            {
                // Add all contestants in queue.
                foreach (var playerId in m_QueuedUpPlayers)
                {
                    AddPlayerToList(playerId);
                }
            }
        }

        void TeleportToArea(Transform teleportTransform)
        {
            TeleportRequest teleportRequest = new TeleportRequest
            {
                destinationPosition = teleportTransform.position,
                destinationRotation = teleportTransform.rotation,
                matchOrientation = MatchOrientation.TargetUpAndForward
            };

            m_LocalPlayerTeleportProvider.QueueTeleportRequest(teleportRequest);
        }

        void UpdateBestScore(float score, TMP_Text textAsset)
        {
            if (m_BestAllScore.Value <= 0.0f)
            {
                textAsset.text = $"<b>Current Record</b>: No Record Set";
            }
            else
            {
                if (currentMiniGame.currentGameType == MiniGameBase.GameType.Time)
                {
                    if (score <= m_BestAllScore.Value && m_BestAllScore.Value > 0.0f)
                    {
                        TimeSpan time = TimeSpan.FromSeconds(score);
                        textAsset.text = $"<b>Current Record</b>: {time.ToString(TIME_FORMAT)}";
                    }
                }
                else
                {
                    if (score >= m_BestAllScore.Value && m_BestAllScore.Value > 0.0f)
                    {
                        textAsset.text = $"<b>Current Record</b>:  {score:N0}";
                    }
                }
            }
        }

        void SetupPlayerSlots()
        {
            for (int i = 0; i < maxAllowedPlayers; i++)
            {
                Instantiate(m_PlayerScoreboardSlotPrefab, m_ContentListParent).TryGetComponent(out ScoreboardSlot slot);
                m_ScoreboardSlots.Add(slot);
                slot.SetSlotOpen();
            }
        }
    }
}
