using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;
using TurnRPG.FirebaseIntegration;

namespace TurnRPG.Network
{
    public class CoopSessionManager : NetworkBehaviour
    {
        private const string InvalidInviteCodeReason = "초대코드가 올바르지 않아 참가할 수 없습니다.";

        private const string BattleNodeEventId = "battle_tower_start";
        private const string BossNodeEventId = "boss_default_encounter";

        public static CoopSessionManager Instance { get; private set; }

        [Header("Session")]
        [SerializeField] private int minPlayersToStart = 2;
        [SerializeField] private int maxPlayers = 3;
        [SerializeField] private bool useRelay = true;
        [SerializeField] private string relayConnectionType = "udp";
        [SerializeField] private string mapSceneName = "Map";
        [SerializeField] private string battleSceneName = "GameScene";
        [SerializeField] private string endingSceneName = "EndingScene";

        [Header("Map")]
        [SerializeField] private MapNodeGenerator mapNodeGenerator;

        [Header("Character Runtime")]
        [SerializeField] private CharacterSelectionDatabase characterSelectionDatabase;
        
        [Header("Event")]
        [SerializeField] private string eventSceneName = "EventScene";
        [SerializeField] private EventDatabaseSO eventDatabase;

        [Serializable]
        private struct NodeFootprintConfig
        {
            public NodeType nodeType;
            [Min(1)] public int width;
            [Min(1)] public int height;
            public Vector2Int offset;
        }

        [Header("Node Footprints")]
        [SerializeField] private NodeFootprintConfig[] nodeFootprints =
        {
            new NodeFootprintConfig { nodeType = NodeType.Start, width = 1, height = 1, offset = default },
            new NodeFootprintConfig { nodeType = NodeType.Battle, width = 1, height = 1, offset = default },
            new NodeFootprintConfig { nodeType = NodeType.Rest, width = 1, height = 1, offset = default },
            new NodeFootprintConfig { nodeType = NodeType.Upgrade, width = 1, height = 1, offset = default },
            new NodeFootprintConfig { nodeType = NodeType.Boss, width = 1, height = 1, offset = default },
            new NodeFootprintConfig { nodeType = NodeType.Event, width = 1, height = 1, offset = default }
        };

        private readonly NetworkVariable<FixedString64Bytes> activeEventId = new NetworkVariable<FixedString64Bytes>(default);

        public string ActiveEventId => NormalizeEventId(activeEventId.Value.ToString());
        private readonly NetworkVariable<SessionPhase> phase = new NetworkVariable<SessionPhase>(SessionPhase.Lobby);
        private readonly NetworkVariable<int> currentNodeId = new NetworkVariable<int>(-1);
        private readonly NetworkVariable<int> mapSeed = new NetworkVariable<int>(0);
        private readonly NetworkVariable<FixedString32Bytes> inviteCode = new NetworkVariable<FixedString32Bytes>(default);
        private readonly NetworkVariable<int> partyCellPacked = new NetworkVariable<int>(int.MinValue);
        private readonly NetworkVariable<EncounterState> activeEncounter = new NetworkVariable<EncounterState>(new EncounterState(int.MinValue, false));
        private readonly NetworkVariable<bool> activeEncounterIsBoss = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<RewardChoicesState> rewardChoices = new NetworkVariable<RewardChoicesState>(RewardChoicesState.Empty);
        private NetworkList<PlayerSlotState> players;
        private NetworkList<MapNodeState> mapNodes;
        private NetworkList<int> defeatedMonsterCells;

        public NetworkVariable<SessionPhase> Phase => phase;
        public NetworkVariable<int> CurrentNodeId => currentNodeId;
        public NetworkVariable<int> MapSeed => mapSeed;
        public string InviteCode => inviteCode.Value.ToString();
        public RewardChoicesState RewardChoices => RewardSelection != null ? RewardSelection.CurrentState : rewardChoices.Value;
        public NetworkList<PlayerSlotState> Players => players;
        public NetworkList<MapNodeState> MapNodes => mapNodes;
        public EncounterState ActiveEncounter => activeEncounter.Value;
        public bool ActiveEncounterIsBoss => activeEncounterIsBoss.Value;
        public NetworkRewardSelectionController RewardSelection { get; private set; }

        public event Action LobbyStateChanged;
        public event Action MapStateChanged;
        public event Action PartyStateChanged;
        public event Action<string> SessionStartFailed;
        public event Action<int> BattleRoundStarted;
        public event Action<int, string, int, string, string> BattleActionExecutionRequested;
        public event Action<int, string, int, string, int> BattleEnemyIntentSynced;
        public event Action<string, int> EventChoiceResolved;
        public event Action<string, ulong, int> EventChoiceVoteChanged;
        public event Action EventContinueResolved;
        public event Action<int> EncounterGoldDropGranted;
        public event Action<CharacterRole, string, bool> ItemUpgradeApplied;
        public event Action<CharacterRole, string, bool> ShopPurchaseApplied;

        private readonly Dictionary<CharacterRole, BattleActionCommand> hostBattleSelections = new Dictionary<CharacterRole, BattleActionCommand>();
        private int currentBattleRound;
        private int activeEncounterDefeatCellPacked = int.MinValue;
        private bool activeEncounterShouldMarkMapMonster = true;
        private Coroutine mapEnemyTurnRoutine;
        private Coroutine pendingSceneLoadWithFadeRoutine;
        private readonly HashSet<ulong> pendingSceneFadeCompletedClients = new HashSet<ulong>();
        private readonly HashSet<ulong> battleSceneReadyClients = new HashSet<ulong>();
        private int pendingSceneFadeRequestId;
        private bool hasQueuedMapEnemyTurn;
        private Vector3Int queuedMapEnemyTurnPartyCell;
        private string pendingRelayJoinCode = string.Empty;
        private bool isStartingSession;
        private string pendingEventChoiceEventId = string.Empty;
        private readonly Dictionary<ulong, int> pendingEventChoiceVotes = new Dictionary<ulong, int>();
        private readonly System.Collections.Generic.HashSet<ulong> pendingEventContinueVotes = new System.Collections.Generic.HashSet<ulong>();

        public bool IsMapEnemyTurnPlaying { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            players = new NetworkList<PlayerSlotState>();
            mapNodes = new NetworkList<MapNodeState>();
            defeatedMonsterCells = new NetworkList<int>();
            RewardSelection = new NetworkRewardSelectionController(this, rewardChoices);
        }

        public override void OnNetworkSpawn()
        {
            Phase.OnValueChanged += OnPhaseChanged;
            CurrentNodeId.OnValueChanged += OnCurrentNodeChanged;
            MapSeed.OnValueChanged += OnMapSeedChanged;
            inviteCode.OnValueChanged += OnInviteCodeChanged;
            partyCellPacked.OnValueChanged += OnPartyCellChanged;
            activeEncounter.OnValueChanged += OnActiveEncounterChanged;
            rewardChoices.OnValueChanged += OnRewardChoicesChanged;
            Players.OnListChanged += OnPlayersChanged;
            MapNodes.OnListChanged += OnMapNodesChanged;
            defeatedMonsterCells.OnListChanged += OnDefeatedMonsterCellsChanged;
            activeEventId.OnValueChanged += OnActiveEventIdChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;

            Debug.Log($"[CoopSession] 네트워크 세션 오브젝트 활성화 - ClientId: {NetworkManager.LocalClientId}, Host: {IsHost}, Server: {IsServer}, Client: {IsClient}");

            if (IsServer)
            {
                if (inviteCode.Value.Length == 0)
                {
                    inviteCode.Value = !string.IsNullOrWhiteSpace(pendingRelayJoinCode)
                        ? new FixedString32Bytes(SanitizeInviteCode(pendingRelayJoinCode))
                        : GenerateInviteCode();
                }

                RegisterConnectedPlayers();
                NetworkManager.OnClientConnectedCallback += HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            }

            TrySyncLocalPlayerIdentity();
        }

        public override void OnNetworkDespawn()
        {
            Phase.OnValueChanged -= OnPhaseChanged;
            CurrentNodeId.OnValueChanged -= OnCurrentNodeChanged;
            MapSeed.OnValueChanged -= OnMapSeedChanged;
            inviteCode.OnValueChanged -= OnInviteCodeChanged;
            partyCellPacked.OnValueChanged -= OnPartyCellChanged;
            activeEncounter.OnValueChanged -= OnActiveEncounterChanged;
            rewardChoices.OnValueChanged -= OnRewardChoicesChanged;
            Players.OnListChanged -= OnPlayersChanged;
            MapNodes.OnListChanged -= OnMapNodesChanged;
            defeatedMonsterCells.OnListChanged -= OnDefeatedMonsterCellsChanged;
            activeEventId.OnValueChanged -= OnActiveEventIdChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;

            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        public async void StartHostSession()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                Debug.LogWarning("[CoopSession] 호스트 시작 실패 - NetworkManager가 없습니다.");
                return;
            }

            if (isStartingSession)
            {
                Debug.Log("[CoopSession] 이미 세션 시작을 처리 중입니다.");
                return;
            }

            isStartingSession = true;
            PrepareConnectionApproval(networkManager);
            networkManager.NetworkConfig.ConnectionData = Array.Empty<byte>();

            if (useRelay && !await TryPrepareRelayHostAsync(networkManager))
            {
                isStartingSession = false;
                SessionStartFailed?.Invoke("Relay 호스트 준비에 실패했습니다.");
                return;
            }

            bool started = networkManager.StartHost();
            isStartingSession = false;
            if (!started)
            {
                SessionStartFailed?.Invoke("호스트 시작에 실패했습니다.");
            }

            Debug.Log(started ? "[CoopSession] 호스트 방을 열었습니다." : "[CoopSession] 호스트 시작에 실패했습니다.");
        }

        public void StartClientSession()
        {
            StartClientSession(string.Empty);
        }

        public bool StartClientSession(string enteredInviteCode)
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                Debug.LogWarning("[CoopSession] 클라이언트 시작 실패 - NetworkManager가 없습니다.");
                return false;
            }

            string sanitizedInviteCode = SanitizeInviteCode(enteredInviteCode);
            if (string.IsNullOrWhiteSpace(sanitizedInviteCode))
            {
                Debug.LogWarning("[CoopSession] 클라이언트 시작 실패 - 초대코드가 비어 있습니다.");
                return false;
            }

            if (isStartingSession)
            {
                Debug.Log("[CoopSession] 이미 세션 시작을 처리 중입니다.");
                return false;
            }

            StartClientSessionAsync(networkManager, sanitizedInviteCode);
            return true;
        }

        public void StopSession()
        {
            NetworkManager.Singleton.Shutdown();
            pendingRelayJoinCode = string.Empty;
            isStartingSession = false;
            Debug.Log("[CoopSession] 네트워크 세션을 종료했습니다.");
        }

        public void StartBattleRoundPlanning(int round)
        {
            if (!IsServer)
            {
                return;
            }

            currentBattleRound = round;
            hostBattleSelections.Clear();
            SyncBattleRoundStartedRpc(round);
        }

        public void SubmitBattleSceneReady()
        {
            if (!CanSendLobbyRpc("전투 씬 준비"))
            {
                return;
            }

            if (IsServer)
            {
                MarkBattleSceneReady(NetworkManager.LocalClientId);
                return;
            }

            NotifyBattleSceneReadyRpc();
        }

        public bool HaveAllConnectedClientsReadiedBattleScene()
        {
            if (NetworkManager == null)
            {
                return true;
            }

            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                if (!battleSceneReadyClients.Contains(clientId))
                {
                    return false;
                }
            }

            return true;
        }

        public void ResetBattleSceneReadyState()
        {
            if (IsServer)
            {
                battleSceneReadyClients.Clear();
            }
        }

        public void BroadcastEnemyIntent(int round, string enemyUnitId, int actionIndex, string targetUnitId, int damagePower)
        {
            if (!IsServer)
            {
                return;
            }

            SyncEnemyIntentRpc(
                round,
                new FixedString64Bytes(enemyUnitId ?? string.Empty),
                actionIndex,
                new FixedString64Bytes(targetUnitId ?? string.Empty),
                damagePower);
        }

        public bool SubmitBattleAction(int round, CharacterRole role, string actorUnitId, int actionIndex, string targetUnitId)
        {
            if (!CanSendLobbyRpc("전투 행동 제출"))
            {
                return false;
            }

            if (IsServer)
            {
                StoreBattleAction(NetworkManager.LocalClientId, round, role, actorUnitId, actionIndex, targetUnitId);
                return true;
            }

            Debug.Log($"[CoopSession] 전투 행동 제출 RPC 전송 - Round: {round}, LocalClientId: {NetworkManager.LocalClientId}, Role: {role}, Actor: {actorUnitId}, Action: {actionIndex}, Target: {targetUnitId}");
            RequestSubmitBattleActionRpc(round, role, new FixedString64Bytes(actorUnitId ?? string.Empty), actionIndex, new FixedString64Bytes(targetUnitId ?? string.Empty));
            return true;
        }

        /// <summary>
        /// 게임오버 씨 로비로 복귀하는 네트워크 관련로직
        /// </summary>
        /// <param name="lobbySceneName">로비씬 이름</param>
        /// <param name="rpcParams"></param>
        [Rpc(SendTo.Server)]
        private void RequestReturnToLobbyRpc(FixedString32Bytes lobbySceneName, RpcParams rpcParams = default)
        {
            ReturnToLobbyInternal(lobbySceneName.ToString());
        }
        [Rpc(SendTo.ClientsAndHost)]
        private void PrepareReturnToLobbyRpc()
        {
            GameRuntime.Inst?.ResetRun();
        }
        private void ReturnToLobbyInternal(string lobbySceneName)
        {
            if (!IsServer)
            {
                return;
            }
            PrepareReturnToLobbyRpc();
            phase.Value = SessionPhase.Lobby;
            currentNodeId.Value = -1;
            mapSeed.Value = 0;
            partyCellPacked.Value = int.MinValue;
            activeEncounter.Value = new EncounterState(int.MinValue, false);
            activeEncounterIsBoss.Value = false;
            activeEventId.Value = default;
            mapNodes.Clear();
            defeatedMonsterCells.Clear();
            hostBattleSelections.Clear();
            currentBattleRound = 0;
            IsMapEnemyTurnPlaying = false;
            mapEnemyTurnRoutine = null;
            hasQueuedMapEnemyTurn = false;
            if (!Application.CanStreamedLevelBeLoaded(lobbySceneName))
            {
                Debug.LogError($"[CoopSession] ?? ?? ?? - Build Settings? '{lobbySceneName}' ?? ????.");
                return;
            }
            NetworkManager.SceneManager?.LoadScene(lobbySceneName, LoadSceneMode.Single);
            LobbyStateChanged?.Invoke();
            MapStateChanged?.Invoke();
            PartyStateChanged?.Invoke();
            Debug.Log($"[CoopSession] ?? ?? - Scene: {lobbySceneName}");
        }
        public bool TryGetSubmittedBattleAction(CharacterRole role, out BattleActionCommand command)
        {
            return hostBattleSelections.TryGetValue(role, out command);
        }

        public void BroadcastBattleActionExecution(int round, string actorUnitId, int actionIndex, string targetUnitId, string randomHitTargetIds = "")
        {
            if (!IsServer)
            {
                return;
            }

            SyncBattleActionExecutionRpc(round, new FixedString64Bytes(actorUnitId ?? string.Empty), actionIndex, new FixedString64Bytes(targetUnitId ?? string.Empty), new FixedString512Bytes(randomHitTargetIds ?? string.Empty));
        }

        public void DispatchEncounterGoldDrop(int goldAmount)
        {
            if (!IsServer)
            {
                return;
            }

            ApplyEncounterGoldDropRpc(Mathf.Max(0, goldAmount));
        }

        public bool SubmitItemUpgrade(CharacterRole ownerRole, string itemId)
        {
            if (!CanSendLobbyRpc("아이템 강화"))
            {
                return false;
            }

            string safeItemId = itemId ?? string.Empty;
            if (IsServer)
            {
                return HandleItemUpgradeRequest(NetworkManager.LocalClientId, ownerRole, safeItemId);
            }

            RequestItemUpgradeRpc(ownerRole, new FixedString64Bytes(safeItemId));
            return true;
        }

        public bool SubmitShopPurchase(CharacterRole ownerRole, string itemId)
        {
            if (!CanSendLobbyRpc("상점 구매"))
            {
                return false;
            }

            string safeItemId = itemId ?? string.Empty;
            if (IsServer)
            {
                return HandleShopPurchaseRequest(NetworkManager.LocalClientId, ownerRole, safeItemId);
            }

            RequestShopPurchaseRpc(ownerRole, new FixedString64Bytes(safeItemId));
            return true;
        }

        public void SelectCharacter(CharacterRole role)
        {
            if (!CanSendLobbyRpc("캐릭터 선택"))
            {
                return;
            }

            RequestSelectCharacterRpc(role);
        }

        public void SetReady(bool isReady)
        {
            if (!CanSendLobbyRpc("준비 상태 변경"))
            {
                return;
            }

            RequestSetReadyRpc(isReady);
        }

        public void StartGame()
        {
            if (!CanSendLobbyRpc("게임 시작"))
            {
                return;
            }

            RequestStartGameRpc();
        }

        public void MoveToNode(int nodeId)
        {
            if (!CanSendLobbyRpc("노드 이동"))
            {
                return;
            }

            RequestMoveToNodeRpc(nodeId);
        }

        public void MovePartyToCell(Vector3Int cell)
        {
            if (!CanSendLobbyRpc("파티 타일 이동"))
            {
                return;
            }

            RequestMovePartyToCellRpc(cell.x, cell.y);
        }

        public void NotifyPartyArrivedAtCell(Vector3Int cell)
        {
            if (!CanSendLobbyRpc("파티 도착 처리"))
            {
                return;
            }

            RequestPartyArrivedAtCellRpc(cell.x, cell.y);
        }

        public bool CanStartGame()
        {
            return IsServer && HasEnoughReadyPlayers();
        }

        public PlayerSlotState GetPlayer(ulong clientId)
        {
            int index = FindPlayerIndex(clientId);
            return index >= 0 ? Players[index] : new PlayerSlotState(clientId, BuildFallbackPlayerName(clientId));
        }

        public bool TryGetNode(int nodeId, out MapNodeState node)
        {
            int index = FindNodeIndex(nodeId);
            if (index >= 0)
            {
                node = MapNodes[index];
                return true;
            }

            node = default;
            return false;
        }

        public bool TryGetPartyCell(out Vector3Int cell)
        {
            if (partyCellPacked.Value != int.MinValue)
            {
                cell = UnpackPartyCell(partyCellPacked.Value);
                return true;
            }

            cell = default;
            return false;
        }

        public MapGenerationSettings GetMapGenerationSettings()
        {
            mapNodeGenerator ??= GetComponent<MapNodeGenerator>();
            return mapNodeGenerator != null ? mapNodeGenerator.Settings : MapGenerationSettings.Default;
        }

        public bool IsMonsterCellDefeated(Vector2Int cell)
        {
            int packedCell = PackPartyCell(cell.x, cell.y);
            for (int i = 0; i < defeatedMonsterCells.Count; i++)
            {
                if (defeatedMonsterCells[i] == packedCell)
                {
                    return true;
                }
            }

            return false;
        }

        public void RefreshLocalPlayerIdentity()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsListening || !IsSpawned)
            {
                return;
            }

            TrySyncLocalPlayerIdentity();
        }

        public void ResolveEncounterVictory()
        {
            if (!CanSendLobbyRpc("전투 승리 처리"))
            {
                return;
            }

            if (IsServer)
            {
                ResolveEncounterVictoryInternal();
                return;
            }

            RequestResolveEncounterVictoryRpc();
        }

        public void ResolveBossEncounterVictory()
        {
            if (!CanSendLobbyRpc("보스 전투 승리 처리"))
            {
                return;
            }

            if (IsServer)
            {
                ResolveBossEncounterVictoryInternal();
                return;
            }

            RequestResolveBossEncounterVictoryRpc();
        }

        public void PrepareEncounterRewards(RewardPoolSO rewardPool)
        {
            RewardSelection?.PrepareEncounterRewards(rewardPool);
        }

        public bool SelectEncounterReward(int rewardIndex, CharacterRole role)
        {
            return RewardSelection != null && RewardSelection.SelectEncounterReward(rewardIndex, role);
        }

        public bool StartEventBattle(EnemyDataSO[] enemies, string[] enemyIds)
        {
            return StartEventBattle(enemies, enemyIds, false);
        }

        public bool StartEventBossBattle(EnemyDataSO[] enemies, string[] enemyIds)
        {
            return StartEventBattle(enemies, enemyIds, true);
        }

        private bool StartEventBattle(EnemyDataSO[] enemies, string[] enemyIds, bool isBossEncounter)
        {
            if (!CanSendLobbyRpc("이벤트 전투 시작"))
            {
                return false;
            }

            int enemyCount = GetBattleEnemyCount(enemies, enemyIds);
            if (enemyCount <= 0)
            {
                Debug.LogWarning("[CoopSession] 이벤트 전투 시작 실패 - 적 데이터가 없습니다.");
                return false;
            }

            FixedString64Bytes enemyId0 = GetBattleEnemyId(enemies, enemyIds, 0);
            FixedString64Bytes enemyId1 = GetBattleEnemyId(enemies, enemyIds, 1);
            FixedString64Bytes enemyId2 = GetBattleEnemyId(enemies, enemyIds, 2);

            if (IsServer)
            {
                return StartEventBattleInternal(enemies, BuildEncounterEnemyIds(enemyId0, enemyId1, enemyId2, enemyCount), isBossEncounter);
            }

            RequestStartEventBattleRpc(enemyId0, enemyId1, enemyId2, enemyCount, isBossEncounter);
            return true;
        }

        public bool AdvanceEvent(string nextEventId)
        {
            if (!CanSendLobbyRpc("이벤트 진행"))
            {
                return false;
            }

            string sanitizedEventId = NormalizeEventId(nextEventId);
            if (string.IsNullOrWhiteSpace(sanitizedEventId))
            {
                Debug.LogWarning("[CoopSession] 이벤트 진행 실패 - 다음 이벤트 ID가 비어 있습니다.");
                return false;
            }

            if (IsServer)
            {
                return AdvanceEventInternal(sanitizedEventId);
            }

            RequestAdvanceEventRpc(new FixedString64Bytes(sanitizedEventId));
            return true;
        }

        public bool SubmitEventChoice(string eventId, int choiceIndex)
        {
            if (!CanSendLobbyRpc("이벤트 선택 제출"))
            {
                return false;
            }

            string sanitizedEventId = NormalizeEventId(eventId);
            if (string.IsNullOrWhiteSpace(sanitizedEventId) || choiceIndex < 0)
            {
                Debug.LogWarning($"[CoopSession] 이벤트 선택 제출 실패 - EventId: {sanitizedEventId}, ChoiceIndex: {choiceIndex}");
                return false;
            }

            if (IsServer)
            {
                return SubmitEventChoiceInternal(NetworkManager.LocalClientId, sanitizedEventId, choiceIndex);
            }

            RequestSubmitEventChoiceRpc(new FixedString64Bytes(sanitizedEventId), choiceIndex);
            return true;
        }

        public bool SubmitEventContinue()
        {
            if (!CanSendLobbyRpc("이벤트 진행 제출"))
            {
                return false;
            }

            if (IsServer)
            {
                return SubmitEventContinueInternal(NetworkManager.LocalClientId);
            }

            RequestSubmitEventContinueRpc();
            return true;
        }

        private bool CanSendLobbyRpc(string actionName)
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsListening)
            {
                Debug.Log($"[CoopSession] {actionName} 입력 무시 - NetworkManager가 시작되지 않았습니다.");
                return false;
            }

            if (!IsSpawned)
            {
                Debug.Log($"[CoopSession] {actionName} 입력 무시 - 세션 오브젝트가 아직 네트워크에 스폰되지 않았습니다.");
                return false;
            }

            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSelectCharacterRpc(CharacterRole role, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            int index = FindPlayerIndex(clientId);
            if (index < 0 || Phase.Value != SessionPhase.Lobby)
            {
                Debug.Log($"[CoopSession] 캐릭터 선택 거절 - ClientId: {clientId}, Role: {role}, Phase: {Phase.Value}");
                return;
            }

            // 같은 역할 중복 선택을 막아 협동 역할 구분을 유지한다.
            if (role != CharacterRole.None && IsRoleTakenByOtherClient(role, clientId))
            {
                Debug.Log($"[CoopSession] 캐릭터 선택 거절 - 이미 선택된 역할입니다. ClientId: {clientId}, Role: {role}");
                return;
            }

            PlayerSlotState player = Players[index];
            player.Role = role;
            player.IsReady = false;
            Players[index] = player;
            Debug.Log($"[CoopSession] 캐릭터 선택 완료 - ClientId: {clientId}, Role: {role}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSyncPlayerIdentityRpc(FixedString64Bytes displayName, RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            ulong clientId = rpcParams.Receive.SenderClientId;
            int index = FindPlayerIndex(clientId);
            if (index < 0)
            {
                return;
            }

            PlayerSlotState player = Players[index];
            player.DisplayName = displayName.Length > 0 ? displayName : new FixedString64Bytes(BuildFallbackPlayerName(clientId));
            Players[index] = player;
            Debug.Log($"[CoopSession] 플레이어 이름 동기화 - ClientId: {clientId}, Name: {player.DisplayName}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSubmitBattleActionRpc(int round, CharacterRole role, FixedString64Bytes actorUnitId, int actionIndex, FixedString64Bytes targetUnitId, RpcParams rpcParams = default)
        {
            Debug.Log($"[CoopSession] 전투 행동 제출 RPC 수신 - SenderClientId: {rpcParams.Receive.SenderClientId}, Round: {round}, Role: {role}, Actor: {actorUnitId}, Action: {actionIndex}, Target: {targetUnitId}");
            StoreBattleAction(rpcParams.Receive.SenderClientId, round, role, actorUnitId.ToString(), actionIndex, targetUnitId.ToString());
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncBattleRoundStartedRpc(int round)
        {
            BattleRoundStarted?.Invoke(round);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void NotifyBattleSceneReadyRpc(RpcParams rpcParams = default)
        {
            MarkBattleSceneReady(rpcParams.Receive.SenderClientId);
        }

        private void MarkBattleSceneReady(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            battleSceneReadyClients.Add(clientId);
            Debug.Log($"[CoopSession] 전투 씬 준비 완료 - ClientId: {clientId}, Ready: {battleSceneReadyClients.Count}/{NetworkManager.ConnectedClientsIds.Count}");
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncBattleActionExecutionRpc(int round, FixedString64Bytes actorUnitId, int actionIndex, FixedString64Bytes targetUnitId, FixedString512Bytes randomHitTargetIds)
        {
            BattleActionExecutionRequested?.Invoke(round, actorUnitId.ToString(), actionIndex, targetUnitId.ToString(), randomHitTargetIds.ToString());
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncEnemyIntentRpc(int round, FixedString64Bytes enemyUnitId, int actionIndex, FixedString64Bytes targetUnitId, int damagePower)
        {
            BattleEnemyIntentSynced?.Invoke(round, enemyUnitId.ToString(), actionIndex, targetUnitId.ToString(), damagePower);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ApplyEncounterGoldDropRpc(int goldAmount)
        {
            int safeGold = Mathf.Max(0, goldAmount);
            if (safeGold <= 0)
            {
                return;
            }

            GameRuntime runtime = GameRuntime.EnsureInstance();
            if (runtime.currencyData == null)
            {
                runtime.currencyData = new CurrencyRuntimeData();
            }

            // 골드는 파티 공용이 아니라 각 클라이언트의 로컬 지갑에 같은 지급량을 더한다.
            runtime.currencyData.AddGold(safeGold);
            EncounterGoldDropGranted?.Invoke(safeGold);
            Debug.Log($"[CoopSession] 전투 골드 지급 동기화: +{safeGold}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestItemUpgradeRpc(CharacterRole ownerRole, FixedString64Bytes itemId, RpcParams rpcParams = default)
        {
            HandleItemUpgradeRequest(rpcParams.Receive.SenderClientId, ownerRole, itemId.ToString());
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ApplyItemUpgradeRpc(CharacterRole ownerRole, FixedString64Bytes itemId, bool success)
        {
            string safeItemId = itemId.ToString();
            bool applied = success && ApplyItemUpgradeLocally(ownerRole, safeItemId);
            ItemUpgradeApplied?.Invoke(ownerRole, safeItemId, applied);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestShopPurchaseRpc(CharacterRole ownerRole, FixedString64Bytes itemId, RpcParams rpcParams = default)
        {
            HandleShopPurchaseRequest(rpcParams.Receive.SenderClientId, ownerRole, itemId.ToString());
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ApplyShopPurchaseRpc(ulong targetClientId, CharacterRole ownerRole, FixedString64Bytes itemId, bool success)
        {
            if (NetworkManager == null || NetworkManager.LocalClientId != targetClientId)
            {
                return;
            }

            string safeItemId = itemId.ToString();
            ShopPurchaseApplied?.Invoke(ownerRole, safeItemId, success);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NotifyClientToSyncIdentityRpc(ulong targetClientId)
        {
            if (NetworkManager == null || NetworkManager.LocalClientId != targetClientId)
            {
                return;
            }

            // 서버 슬롯 생성 직후 대상 클라이언트만 한 번 더 이름 동기화를 시도한다.
            TrySyncLocalPlayerIdentity();
        }

        private void StoreBattleAction(ulong clientId, int round, CharacterRole role, string actorUnitId, int actionIndex, string targetUnitId)
        {
            if (!IsServer || Phase.Value != SessionPhase.Encounter || round != currentBattleRound)
            {
                Debug.LogWarning($"[CoopSession] 전투 행동 제출 거절 - 서버 상태 불일치. IsServer: {IsServer}, Phase: {Phase.Value}, SubmittedRound: {round}, CurrentRound: {currentBattleRound}, ClientId: {clientId}");
                return;
            }

            int index = FindPlayerIndex(clientId);
            if (index < 0)
            {
                Debug.LogWarning($"[CoopSession] 전투 행동 제출 거절 - 플레이어 슬롯을 찾지 못했습니다. ClientId: {clientId}");
                return;
            }

            PlayerSlotState player = Players[index];
            if (player.Role != role)
            {
                Debug.Log($"[CoopSession] 전투 행동 제출 거절 - Role 불일치. ClientId: {clientId}, PlayerRole: {player.Role}, SubmittedRole: {role}");
                return;
            }

            hostBattleSelections[role] = new BattleActionCommand(role, actorUnitId, actionIndex, targetUnitId);
            Debug.Log($"[CoopSession] 전투 행동 제출 완료 - Round: {round}, ClientId: {clientId}, Role: {role}, Actor: {actorUnitId}, Action: {actionIndex}, Target: {targetUnitId}");
        }

        private bool HandleItemUpgradeRequest(ulong clientId, CharacterRole ownerRole, string itemId)
        {
            if (!IsServer || Phase.Value != SessionPhase.Event)
            {
                Debug.LogWarning($"[CoopSession] 아이템 강화 거절 - 서버 상태 불일치. IsServer: {IsServer}, Phase: {Phase.Value}");
                return false;
            }

            int playerIndex = FindPlayerIndex(clientId);
            if (playerIndex < 0)
            {
                Debug.LogWarning($"[CoopSession] 아이템 강화 거절 - 플레이어 슬롯 없음. ClientId: {clientId}");
                return false;
            }

            PlayerSlotState player = Players[playerIndex];
            if (player.Role != ownerRole || ownerRole == CharacterRole.None)
            {
                Debug.LogWarning($"[CoopSession] 아이템 강화 거절 - 자기 캐릭터 아이템만 강화할 수 있습니다. ClientId: {clientId}, PlayerRole: {player.Role}, OwnerRole: {ownerRole}");
                ApplyItemUpgradeRpc(ownerRole, new FixedString64Bytes(itemId ?? string.Empty), false);
                return false;
            }

            bool canUpgrade = CanUpgradeLocalItem(ownerRole, itemId);
            ApplyItemUpgradeRpc(ownerRole, new FixedString64Bytes(itemId ?? string.Empty), canUpgrade);
            Debug.Log($"[CoopSession] 아이템 강화 요청 처리 - Role: {ownerRole}, ItemId: {itemId}, Success: {canUpgrade}");
            return canUpgrade;
        }

        private bool HandleShopPurchaseRequest(ulong clientId, CharacterRole ownerRole, string itemId)
        {
            if (!IsServer || Phase.Value != SessionPhase.Event)
            {
                Debug.LogWarning($"[CoopSession] 상점 구매 거절 - 서버 상태 불일치. IsServer: {IsServer}, Phase: {Phase.Value}");
                return false;
            }

            int playerIndex = FindPlayerIndex(clientId);
            if (playerIndex < 0)
            {
                Debug.LogWarning($"[CoopSession] 상점 구매 거절 - 플레이어 슬롯 없음. ClientId: {clientId}");
                return false;
            }

            PlayerSlotState player = Players[playerIndex];
            if (player.Role != ownerRole || ownerRole == CharacterRole.None)
            {
                Debug.LogWarning($"[CoopSession] 상점 구매 거절 - 자기 캐릭터 인벤토리에만 구매할 수 있습니다. ClientId: {clientId}, PlayerRole: {player.Role}, OwnerRole: {ownerRole}");
                ApplyShopPurchaseRpc(clientId, ownerRole, new FixedString64Bytes(itemId ?? string.Empty), false);
                return false;
            }

            bool canPurchase = !string.IsNullOrWhiteSpace(itemId);
            if (canPurchase && clientId != NetworkManager.LocalClientId)
            {
                // 원격 클라이언트 구매도 서버 런타임 데이터에 먼저 반영해야 이후 전투/강화 검증에 사용된다.
                canPurchase = ApplyShopPurchaseLocally(ownerRole, itemId);
            }

            ApplyShopPurchaseRpc(clientId, ownerRole, new FixedString64Bytes(itemId ?? string.Empty), canPurchase);
            Debug.Log($"[CoopSession] 상점 구매 요청 처리 - Role: {ownerRole}, ItemId: {itemId}, Success: {canPurchase}, ServerApplied: {clientId != NetworkManager.LocalClientId}");
            return canPurchase;
        }

        private bool CanUpgradeLocalItem(CharacterRole ownerRole, string itemId)
        {
            ItemRuntimeData item = FindRuntimeItem(ownerRole, itemId);
            return item != null && item.CanUpgrade();
        }

        private bool ApplyItemUpgradeLocally(CharacterRole ownerRole, string itemId)
        {
            ItemRuntimeData item = FindRuntimeItem(ownerRole, itemId);
            return item != null && item.TryUpgrade(1);
        }

        private bool ApplyShopPurchaseLocally(CharacterRole ownerRole, string itemId)
        {
            ShopItemDataSO shopItem = FindActiveShopItem(itemId);
            CharacterRuntimeData owner = FindRuntimeCharacter(ownerRole);
            if (shopItem == null || shopItem.itemData == null || owner == null || InventoryManager.Inst == null)
            {
                return false;
            }

            if (!shopItem.infiniteStock && shopItem.stock <= 0)
            {
                return false;
            }

            // 서버에서는 구매한 역할의 런타임 인벤토리에 반영해 이후 네트워크 검증의 기준으로 사용한다.
            if (shopItem.itemData.itemType == ItemType.Relic)
            {
                InventoryManager.Inst.AddRelic(shopItem.itemData, owner);
            }
            else
            {
                InventoryManager.Inst.AddToPersonalInventory(shopItem.itemData, owner, 1);
            }

            if (!shopItem.infiniteStock)
            {
                shopItem.stock = Mathf.Max(0, shopItem.stock - 1);
            }

            return true;
        }

        private ShopItemDataSO FindActiveShopItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return null;
            }

            EventDataSO eventData = Sg_EventRuntime.Inst != null ? Sg_EventRuntime.Inst.CurrentEventData : null;
            if (eventData == null)
            {
                TryResolveEventDataById(ActiveEventId, out eventData);
            }

            if (eventData == null || eventData.choices == null)
            {
                return null;
            }

            for (int choiceIndex = 0; choiceIndex < eventData.choices.Length; choiceIndex++)
            {
                ShopDataSO shopData = eventData.choices[choiceIndex]?.shopData;
                if (shopData == null || shopData.shopItems == null)
                {
                    continue;
                }

                for (int itemIndex = 0; itemIndex < shopData.shopItems.Length; itemIndex++)
                {
                    ShopItemDataSO shopItem = shopData.shopItems[itemIndex];
                    if (shopItem != null && shopItem.itemData != null && shopItem.itemData.itemId == itemId)
                    {
                        return shopItem;
                    }
                }
            }

            return null;
        }

        private ItemRuntimeData FindRuntimeItem(CharacterRole ownerRole, string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || GameRuntime.Inst == null || GameRuntime.Inst.partyData == null)
            {
                return null;
            }

            List<CharacterRuntimeData> members = GameRuntime.Inst.partyData.members;
            for (int i = 0; i < members.Count; i++)
            {
                CharacterRuntimeData member = members[i];
                if (member == null || member.role.ToString() != ownerRole.ToString())
                {
                    continue;
                }

                ItemRuntimeData relic = FindRuntimeItemInList(member.relics, itemId);
                if (relic != null)
                {
                    return relic;
                }

                if (member.personalInventory != null)
                {
                    ItemRuntimeData item = FindRuntimeItemInList(member.personalInventory.items, itemId);
                    if (item != null)
                    {
                        return item;
                    }
                }
            }

            return null;
        }

        private CharacterRuntimeData FindRuntimeCharacter(CharacterRole ownerRole)
        {
            if (GameRuntime.Inst == null || GameRuntime.Inst.partyData == null)
            {
                return null;
            }

            List<CharacterRuntimeData> members = GameRuntime.Inst.partyData.members;
            for (int i = 0; i < members.Count; i++)
            {
                CharacterRuntimeData member = members[i];
                if (member != null && member.role.ToString() == ownerRole.ToString())
                {
                    return member;
                }
            }

            return null;
        }

        private static ItemRuntimeData FindRuntimeItemInList(List<ItemRuntimeData> items, string itemId)
        {
            if (items == null)
            {
                return null;
            }

            for (int i = 0; i < items.Count; i++)
            {
                ItemRuntimeData item = items[i];
                if (item != null && item.itemId == itemId && item.CanUpgrade())
                {
                    return item;
                }
            }

            return null;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSetReadyRpc(bool isReady, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            int index = FindPlayerIndex(clientId);
            if (index < 0 || Phase.Value != SessionPhase.Lobby)
            {
                Debug.Log($"[CoopSession] 준비 상태 변경 거절 - ClientId: {clientId}, Ready: {isReady}, Phase: {Phase.Value}");
                return;
            }

            PlayerSlotState player = Players[index];
            if (isReady && player.Role == CharacterRole.None)
            {
                Debug.Log($"[CoopSession] 준비 상태 변경 거절 - 캐릭터를 먼저 선택해야 합니다. ClientId: {clientId}");
                return;
            }

            player.IsReady = isReady && player.Role != CharacterRole.None;
            Players[index] = player;
            Debug.Log($"[CoopSession] 준비 상태 변경 - ClientId: {clientId}, Role: {player.Role}, Ready: {player.IsReady}");

            // 최소 인원 이상이 모두 준비되면 호스트 수동 입력 없이 자동으로 게임을 시작한다.
            TryStartGameIfReady("all players ready");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestStartGameRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || !HasEnoughReadyPlayers())
            {
                Debug.Log($"[CoopSession] 게임 시작 거절 - SenderClientId: {rpcParams.Receive.SenderClientId}, ReadyCondition: {HasEnoughReadyPlayers()}");
                return;
            }

            StartGameInternal("host request");
        }

        private void StartGameInternal(string reason)
        {
            Phase.Value = SessionPhase.LoadingMap;
            activeEncounterDefeatCellPacked = int.MinValue;
            RebuildLocalPartyRuntimeRpc();
            MapSeed.Value = UnityEngine.Random.Range(1, int.MaxValue);
            GenerateAndSyncMap();
            CurrentNodeId.Value = FindStartNodeId();
            SetPartyCellFromNode(CurrentNodeId.Value);

            if (NetworkManager.SceneManager != null && !string.IsNullOrWhiteSpace(mapSceneName))
            {
                // 로비에서 맵으로 넘어갈 때도 모든 클라이언트의 페이드아웃 완료 후 씬을 전환한다.
                LoadNetworkSceneWithFade(mapSceneName);
            }

            Phase.Value = SessionPhase.Map;
            Debug.Log($"[CoopSession] 게임 시작 완료 - Reason: {reason}, Scene: {mapSceneName}, Seed: {MapSeed.Value}, StartNode: {CurrentNodeId.Value}, NodeCount: {MapNodes.Count}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestMovePartyToCellRpc(int x, int y, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || Phase.Value != SessionPhase.Map)
            {
                Debug.Log($"[CoopSession] 파티 타일 이동 거절 - SenderClientId: {rpcParams.Receive.SenderClientId}, Cell: ({x}, {y}), Phase: {Phase.Value}");
                return;
            }

            // 실제 이동 가능 여부는 맵 타일을 가진 MapPartyView에서 먼저 검사하고, 서버는 확정 좌표만 동기화한다.
            partyCellPacked.Value = PackPartyCell(x, y);
            Debug.Log($"[CoopSession] 파티 타일 이동 동기화 - Cell: ({x}, {y})");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestPartyArrivedAtCellRpc(int x, int y, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || Phase.Value != SessionPhase.Map)
            {
                Debug.Log($"[CoopSession] 파티 도착 처리 거절 - SenderClientId: {rpcParams.Receive.SenderClientId}, Cell: ({x}, {y}), Phase: {Phase.Value}");
                return;
            }

            if (partyCellPacked.Value != PackPartyCell(x, y))
            {
                Debug.Log($"[CoopSession] 파티 도착 처리 거절 - 동기화된 좌표와 다릅니다. Arrived: ({x}, {y}), Synced: {UnpackPartyCell(partyCellPacked.Value)}");
                return;
            }

            Vector3Int targetCell = new Vector3Int(x, y, 0);

            // 파티 스프라이트가 목적지에 도착한 뒤에만 씬 전환/적 턴을 처리한다.
            if (TryStartMonsterEncounter(targetCell))
            {
                return;
            }

            if (TryStartMapEvent(targetCell))
            {
                return;
            }

            SyncMapEnemyTurnRpc(x, y);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestMoveToNodeRpc(int targetNodeId, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || Phase.Value != SessionPhase.Map || !CanMoveToNode(targetNodeId))
            {
                Debug.Log($"[CoopSession] 노드 이동 거절 - SenderClientId: {rpcParams.Receive.SenderClientId}, TargetNodeId: {targetNodeId}, CurrentNodeId: {CurrentNodeId.Value}, Phase: {Phase.Value}");
                return;
            }

            MarkCurrentNodeCleared();
            CurrentNodeId.Value = targetNodeId;
            SetPartyCellFromNode(targetNodeId);
            Debug.Log($"[CoopSession] 노드 이동 완료 - TargetNodeId: {targetNodeId}");

            if (TryGetNode(targetNodeId, out MapNodeState node) && node.Type == NodeType.Boss)
            {
                StartBossEncounter(node);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestResolveEncounterVictoryRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
            {
                Debug.Log($"[CoopSession] 전투 승리 처리 거절 - SenderClientId: {rpcParams.Receive.SenderClientId}");
                return;
            }

            ResolveEncounterVictoryInternal();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestResolveBossEncounterVictoryRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
            {
                Debug.Log($"[CoopSession] 보스 전투 승리 처리 거절 - SenderClientId: {rpcParams.Receive.SenderClientId}");
                return;
            }

            ResolveBossEncounterVictoryInternal();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSelectEncounterRewardRpc(int rewardIndex, CharacterRole role, RpcParams rpcParams = default)
        {
            RewardSelection?.HandleSelectionRequest(rpcParams.Receive.SenderClientId, rewardIndex, role);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ApplyEncounterRewardRpc(ulong targetClientId, int rewardIndex, FixedString64Bytes rewardId, CharacterRole role)
        {
            RewardSelection?.HandleRewardGranted(rewardIndex, rewardId.ToString(), role);
        }

        private void RegisterConnectedPlayers()
        {
            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                AddPlayerIfNeeded(clientId);
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (Players.Count >= maxPlayers)
            {
                Debug.Log($"[CoopSession] 접속 거절 - 최대 인원 초과. ClientId: {clientId}");
                NetworkManager.DisconnectClient(clientId);
                return;
            }

            AddPlayerIfNeeded(clientId);
            // 슬롯이 등록된 다음 대상 클라이언트가 이름을 다시 보내게 해 fallback 표시를 정정한다.
            NotifyClientToSyncIdentityRpc(clientId);
            Debug.Log($"[CoopSession] 클라이언트가 방에 참여했습니다. ClientId: {clientId}, PlayerCount: {Players.Count}");
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            int index = FindPlayerIndex(clientId);
            if (index >= 0)
            {
                Players.RemoveAt(index);
                Debug.Log($"[CoopSession] 클라이언트가 방에서 나갔습니다. ClientId: {clientId}, PlayerCount: {Players.Count}");
            }
        }

        private void AddPlayerIfNeeded(ulong clientId)
        {
            if (FindPlayerIndex(clientId) < 0)
            {
                Players.Add(new PlayerSlotState(clientId, BuildFallbackPlayerName(clientId)));
                Debug.Log($"[CoopSession] 플레이어 슬롯 등록 - ClientId: {clientId}");
            }
        }

        private bool HasEnoughReadyPlayers()
        {
            int readyCount = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].Role != CharacterRole.None && Players[i].IsReady)
                {
                    readyCount++;
                }
            }

            return readyCount >= minPlayersToStart && readyCount == Players.Count;
        }

        private void TryStartGameIfReady(string reason)
        {
            if (!IsServer || Phase.Value != SessionPhase.Lobby)
            {
                return;
            }

            if (!HasEnoughReadyPlayers())
            {
                return;
            }

            StartGameInternal(reason);
        }

        private bool IsRoleTakenByOtherClient(CharacterRole role, ulong clientId)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId != clientId && Players[i].Role == role)
                {
                    return true;
                }
            }

            return false;
        }

        private void GenerateAndSyncMap()
        {
            MapNodes.Clear();
            MapGenerationSettings generationSettings = GetMapGenerationSettings();
            var generatedNodes = MapNodeGenerator.Generate(MapSeed.Value, generationSettings);

            for (int i = 0; i < generatedNodes.Count; i++)
            {
                MapNodes.Add(generatedNodes[i]);
            }
        }

        private int FindStartNodeId()
        {
            for (int i = 0; i < MapNodes.Count; i++)
            {
                if (MapNodes[i].Type == NodeType.Start)
                {
                    return MapNodes[i].NodeId;
                }
            }

            Debug.Log("[CoopSession] 시작 노드를 찾지 못해 0번 노드에서 시작합니다.");
            return 0;
        }

        private void SetPartyCellFromNode(int nodeId)
        {
            if (!TryGetNode(nodeId, out MapNodeState node))
            {
                return;
            }

            // 노드 좌표와 타일 좌표를 같은 기준으로 사용해 시작 위치를 모든 클라이언트에 맞춘다.
            partyCellPacked.Value = PackPartyCell(node.Depth, node.RowIndex);
        }

        private int PackPartyCell(int x, int y)
        {
            return (x & 0xFFFF) << 16 | (y & 0xFFFF);
        }

        private Vector3Int UnpackPartyCell(int packedCell)
        {
            short x = (short)(packedCell >> 16);
            short y = (short)(packedCell & 0xFFFF);
            return new Vector3Int(x, y, 0);
        }


        private bool CanMoveToNode(int targetNodeId)
        {
            if (!TryGetNode(CurrentNodeId.Value, out MapNodeState currentNode))
            {
                return false;
            }

            return currentNode.HasNeighbor(targetNodeId);
        }

        public bool CanLocalHostSelectNode(int targetNodeId)
        {
            return NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost && Phase.Value == SessionPhase.Map && CanMoveToNode(targetNodeId);
        }

        private void MarkCurrentNodeCleared()
        {
            int index = FindNodeIndex(CurrentNodeId.Value);
            if (index < 0)
            {
                return;
            }

            MapNodeState node = MapNodes[index];
            node.IsCleared = true;
            MapNodes[index] = node;
        }

        private int FindPlayerIndex(ulong clientId)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        private int FindNodeIndex(int nodeId)
        {
            for (int i = 0; i < MapNodes.Count; i++)
            {
                if (MapNodes[i].NodeId == nodeId)
                {
                    return i;
                }
            }

            return -1;
        }

        private void OnPhaseChanged(SessionPhase previousValue, SessionPhase newValue)
        {
            LobbyStateChanged?.Invoke();
            MapStateChanged?.Invoke();
        }

        private void OnCurrentNodeChanged(int previousValue, int newValue)
        {
            MapStateChanged?.Invoke();
        }

        private void OnMapSeedChanged(int previousValue, int newValue)
        {
            MapStateChanged?.Invoke();
        }

        private void OnInviteCodeChanged(FixedString32Bytes previousValue, FixedString32Bytes newValue)
        {
            LobbyStateChanged?.Invoke();
        }

        private void OnPartyCellChanged(int previousValue, int newValue)
        {
            PartyStateChanged?.Invoke();
        }

        private void OnActiveEncounterChanged(EncounterState previousValue, EncounterState newValue)
        {
            if (newValue.IsActive)
            {
                TryPrepareEncounterRuntimeData(UnpackPartyCell(newValue.PackedCell));
            }
        }

        private void OnRewardChoicesChanged(RewardChoicesState previousValue, RewardChoicesState newValue)
        {
            RewardSelection?.HandleRewardChoicesChanged(previousValue, newValue);
        }

        private void OnPlayersChanged(NetworkListEvent<PlayerSlotState> changeEvent)
        {
            LobbyStateChanged?.Invoke();
        }

        private void OnMapNodesChanged(NetworkListEvent<MapNodeState> changeEvent)
        {
            MapStateChanged?.Invoke();
        }

        private void OnDefeatedMonsterCellsChanged(NetworkListEvent<int> changeEvent)
        {
            MapStateChanged?.Invoke();
        }

        private void TrySyncLocalPlayerIdentity()
        {
            if (!CanSendLobbyRpc("플레이어 이름 동기화"))
            {
                return;
            }

            RequestSyncPlayerIdentityRpc(new FixedString64Bytes(ResolveLocalPlayerDisplayName()));
        }

        private string ResolveLocalPlayerDisplayName()
        {
            if (FirebaseAuthService.Instance != null)
            {
                if (!string.IsNullOrWhiteSpace(FirebaseAuthService.Instance.CurrentNickname))
                {
                    return FirebaseAuthService.Instance.CurrentNickname;
                }

                if (FirebaseAuthService.Instance.CurrentUser != null && !string.IsNullOrWhiteSpace(FirebaseAuthService.Instance.CurrentUser.Email))
                {
                    return FirebaseAuthService.Instance.CurrentUser.Email;
                }
            }

            ulong localClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
            return BuildFallbackPlayerName(localClientId);
        }

        private string BuildFallbackPlayerName(ulong clientId)
        {
            return $"유저이름_{clientId + 1}";
        }

        public static string SanitizeInviteCode(string inviteCodeText)
        {
            return string.IsNullOrWhiteSpace(inviteCodeText)
                ? string.Empty
                : inviteCodeText.Trim().ToUpperInvariant();
        }

        private async void StartClientSessionAsync(NetworkManager networkManager, string sanitizedInviteCode)
        {
            isStartingSession = true;

            if (useRelay && !await TryPrepareRelayClientAsync(networkManager, sanitizedInviteCode))
            {
                isStartingSession = false;
                SessionStartFailed?.Invoke("Relay 참가에 실패했습니다. 코드를 다시 확인해 주세요.");
                return;
            }

            // 접속 시도 전에 입력한 Relay 참가 코드를 승인 데이터로 전달한다.
            PrepareConnectionApproval(networkManager);
            networkManager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(sanitizedInviteCode);

            bool started = networkManager.StartClient();
            isStartingSession = false;
            if (!started)
            {
                SessionStartFailed?.Invoke("클라이언트 연결을 시작하지 못했습니다.");
            }

            Debug.Log(started
                ? $"[CoopSession] 클라이언트 접속을 시도합니다. RelayCode: {sanitizedInviteCode}"
                : "[CoopSession] 클라이언트 시작에 실패했습니다.");
        }

        private async Task<bool> TryPrepareRelayHostAsync(NetworkManager networkManager)
        {
            try
            {
                UnityTransport transport = ResolveUnityTransport(networkManager);
                if (transport == null)
                {
                    Debug.LogWarning("[CoopSession] Relay 호스트 준비 실패 - UnityTransport가 없습니다.");
                    return false;
                }

                await EnsureUnityServicesSignedInAsync();

                // Relay Allocation의 연결 수는 호스트를 제외한 참가자 수다.
                int relayConnectionCount = Mathf.Max(1, maxPlayers - 1);
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(relayConnectionCount);
                string joinCode = SanitizeInviteCode(await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId));

                RelayServerData relayServerData = allocation.ToRelayServerData(relayConnectionType);
                transport.SetRelayServerData(relayServerData);
                pendingRelayJoinCode = joinCode;

                Debug.Log($"[CoopSession] Relay 호스트 준비 완료 - JoinCode: {joinCode}");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[CoopSession] Relay 호스트 준비 실패: {FormatRelayException(exception)}");
                return false;
            }
        }

        private async Task<bool> TryPrepareRelayClientAsync(NetworkManager networkManager, string joinCode)
        {
            try
            {
                UnityTransport transport = ResolveUnityTransport(networkManager);
                if (transport == null)
                {
                    Debug.LogWarning("[CoopSession] Relay 클라이언트 준비 실패 - UnityTransport가 없습니다.");
                    return false;
                }

                await EnsureUnityServicesSignedInAsync();

                JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
                RelayServerData relayServerData = joinAllocation.ToRelayServerData(relayConnectionType);
                transport.SetRelayServerData(relayServerData);

                Debug.Log($"[CoopSession] Relay 참가 준비 완료 - JoinCode: {joinCode}");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[CoopSession] Relay 참가 준비 실패: {FormatRelayException(exception)}");
                return false;
            }
        }

        private async Task EnsureUnityServicesSignedInAsync()
        {
            // Relay 사용 전 Unity Services 초기화와 익명 인증을 보장한다.
            if (string.IsNullOrWhiteSpace(Application.cloudProjectId))
            {
                throw new InvalidOperationException("Unity Services 프로젝트가 연결되어 있지 않습니다. Project Settings > Services에서 Unity Dashboard 프로젝트를 연결한 뒤 Relay와 Authentication을 활성화해야 합니다.");
            }

            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                await UnityServices.InitializeAsync();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        private string FormatRelayException(Exception exception)
        {
            if (exception == null)
            {
                return "알 수 없는 오류";
            }

            StringBuilder builder = new StringBuilder(exception.Message);
            Exception innerException = exception.InnerException;
            while (innerException != null)
            {
                builder.Append(" / Inner: ");
                builder.Append(innerException.Message);
                innerException = innerException.InnerException;
            }

            return builder.ToString();
        }

        private UnityTransport ResolveUnityTransport(NetworkManager networkManager)
        {
            if (networkManager == null)
            {
                return null;
            }

            return networkManager.NetworkConfig.NetworkTransport as UnityTransport
                   ?? networkManager.GetComponent<UnityTransport>();
        }

        private FixedString32Bytes GenerateInviteCode()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            char[] buffer = new char[6];
            string seedText = Guid.NewGuid().ToString("N").ToUpperInvariant();

            // 사람이 읽기 쉬운 6자리 표시 코드를 만들어 호스트/클라이언트 UI에 함께 보여준다.
            for (int i = 0; i < buffer.Length; i++)
            {
                int sourceIndex = (seedText[i] + i * 7) % alphabet.Length;
                buffer[i] = alphabet[sourceIndex];
            }

            return new FixedString32Bytes(new string(buffer));
        }

        private void PrepareConnectionApproval(NetworkManager networkManager)
        {
            if (networkManager == null)
            {
                return;
            }

            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.ConnectionApprovalCallback = HandleConnectionApproval;
        }

        private void HandleConnectionApproval(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            string expectedInviteCode = SanitizeInviteCode(InviteCode);
            string requestedInviteCode = request.Payload == null || request.Payload.Length == 0
                ? string.Empty
                : SanitizeInviteCode(Encoding.UTF8.GetString(request.Payload));
            bool isApproved = !string.IsNullOrWhiteSpace(expectedInviteCode) && requestedInviteCode == expectedInviteCode;

            response.Approved = isApproved;
            response.CreatePlayerObject = isApproved;

            if (!isApproved)
            {
                // 호스트가 승인 단계에서 잘못된 코드를 바로 차단한다.
                response.Reason = InvalidInviteCodeReason;
                Debug.Log($"[CoopSession] 클라이언트 접속 거절 - InviteCode mismatch. ClientId: {request.ClientNetworkId}, Requested: {requestedInviteCode}, Expected: {expectedInviteCode}");
            }
        }

        private bool TryStartMonsterEncounter(Vector3Int targetCell)
        {
            if (!IsServer || Phase.Value != SessionPhase.Map)
            {
                return false;
            }

            if (ProceduralWorldTilemap.Instance == null)
            {
                return false;
            }

            if (!ProceduralWorldTilemap.Instance.TryGetMonsterEncounter(targetCell, out MapMonsterEncounter encounter) || encounter == null)
            {
                return false;
            }

            if (!Application.CanStreamedLevelBeLoaded(battleSceneName))
            {
                Debug.LogError($"[CoopSession] 전투씬 로드 실패 - Build Settings에 '{battleSceneName}' 씬이 없습니다.");
                return false;
            }

            activeEncounterDefeatCellPacked = PackPartyCell(encounter.SpawnCell.x, encounter.SpawnCell.y);
            activeEncounterShouldMarkMapMonster = true;
            activeEncounterIsBoss.Value = false;
            hostBattleSelections.Clear();
            currentBattleRound = 0;
            ResetBattleSceneReadyState();
            EncounterBackgroundType backgroundType = PickFieldEncounterBackground();

            SyncEncounterRuntimeDataRpc(
                targetCell.x,
                targetCell.y,
                GetEncounterEnemyId(encounter, 0),
                GetEncounterEnemyId(encounter, 1),
                GetEncounterEnemyId(encounter, 2),
                GetEncounterEnemyCount(encounter),
                (int)backgroundType);
            ApplyEncounterRuntimeData(targetCell, encounter.EncounterEnemies, encounter.EncounterEnemyIds, backgroundType);

            activeEncounter.Value = new EncounterState(PackPartyCell(targetCell.x, targetCell.y), true);
            Phase.Value = SessionPhase.Encounter;
            NetworkManager.SceneManager?.LoadScene(battleSceneName, LoadSceneMode.Single);

            Debug.Log($"[CoopSession] 월드 몬스터 조우 시작 - Cell: {targetCell}, Scene: {battleSceneName}, Background: {backgroundType}");
            return true;
        }

        public bool TryStartMonsterEncounterAtCell(Vector3Int targetCell)
        {
            return TryStartMonsterEncounter(targetCell);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestStartEventBattleRpc(FixedString64Bytes enemyId0, FixedString64Bytes enemyId1, FixedString64Bytes enemyId2, int enemyCount, bool isBossEncounter, RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            string[] resolvedEnemyIds = BuildEncounterEnemyIds(enemyId0, enemyId1, enemyId2, enemyCount);
            StartEventBattleInternal(ResolveEnemyDataArray(resolvedEnemyIds), resolvedEnemyIds, isBossEncounter);
        }

        private bool StartEventBattleInternal(EnemyDataSO[] enemies, string[] enemyIds, bool isBossEncounter = false)
        {
            if (!IsServer || Phase.Value != SessionPhase.Event)
            {
                return false;
            }

            if (!Application.CanStreamedLevelBeLoaded(battleSceneName))
            {
                Debug.LogError($"[CoopSession] 이벤트 전투씬 로드 실패 - Build Settings에 '{battleSceneName}' 씬이 없습니다.");
                return false;
            }

            EnemyDataSO[] battleEnemies = enemies != null && enemies.Length > 0
                ? enemies
                : ResolveEnemyDataArray(enemyIds);
            string[] battleEnemyIds = NormalizeBattleEnemyIds(battleEnemies, enemyIds);
            if (battleEnemies.Length == 0)
            {
                Debug.LogWarning("[CoopSession] 이벤트 전투 시작 실패 - EnemyDataSO를 찾지 못했습니다.");
                return false;
            }

            Vector3Int encounterCell = TryGetPartyCell(out Vector3Int partyCell) ? partyCell : Vector3Int.zero;
            EncounterBackgroundType backgroundType = isBossEncounter ? EncounterBackgroundType.Boss : EncounterBackgroundType.Event;

            // 이벤트 전투는 맵 몬스터가 아니므로 승리 후 처치 셀 목록에 기록하지 않는다.
            activeEncounterDefeatCellPacked = int.MinValue;
            activeEncounterShouldMarkMapMonster = false;
            activeEncounterIsBoss.Value = isBossEncounter;
            hostBattleSelections.Clear();
            currentBattleRound = 0;
            ResetBattleSceneReadyState();
            ClearPendingEventChoices();

            SyncEncounterRuntimeDataRpc(
                encounterCell.x,
                encounterCell.y,
                GetBattleEnemyId(battleEnemies, battleEnemyIds, 0),
                GetBattleEnemyId(battleEnemies, battleEnemyIds, 1),
                GetBattleEnemyId(battleEnemies, battleEnemyIds, 2),
                GetBattleEnemyCount(battleEnemies, battleEnemyIds),
                (int)backgroundType);
            ApplyEncounterRuntimeData(encounterCell, battleEnemies, battleEnemyIds, backgroundType);

            activeEventId.Value = default;
            SyncActiveEventRpc(default);

            activeEncounter.Value = new EncounterState(PackPartyCell(encounterCell.x, encounterCell.y), true);
            Phase.Value = SessionPhase.Encounter;
            NetworkManager.SceneManager?.LoadScene(battleSceneName, LoadSceneMode.Single);

            Debug.Log($"[CoopSession] 이벤트 전투 시작 - Cell: {encounterCell}, Scene: {battleSceneName}, EnemyCount: {battleEnemies.Length}");
            return true;
        }

        private bool TryStartMapEvent(Vector3Int targetCell)
        {
            if (!IsServer || Phase.Value != SessionPhase.Map)
            {
                return false;
            }

            if (eventDatabase == null)
            {
                Debug.Log("[CoopSession] EventDatabase가 없어 이벤트를 시작하지 않습니다.");
                return false;
            }

            if (!Application.CanStreamedLevelBeLoaded(eventSceneName))
            {
                Debug.LogError($"[CoopSession] 이벤트 씬 로드 실패 - Build Settings에 '{eventSceneName}' 씬이 없습니다.");
                return false;
            }

            if (!TryFindMapNodeAtCell(targetCell, out MapNodeState node))
            {
                return false;
            }

            if (!IsEventNode(node.Type) || node.IsCleared)
            {
                return false;
            }

            if (!TryResolveEventData(node, out EventDataSO eventData, true))
            {
                return false;
            }

            MarkNodeCleared(node.NodeId);
            ClearPendingEventChoices();

            string eventId = NormalizeEventId(eventData.eventId);
            activeEventId.Value = new FixedString64Bytes(eventId);

            if (Sg_EventRuntime.Inst != null)
            {
                Sg_EventRuntime.Inst.SetEvent(eventData);
            }

            SyncActiveEventRpc(activeEventId.Value);

            Phase.Value = SessionPhase.Event;
            NetworkManager.SceneManager?.LoadScene(eventSceneName, LoadSceneMode.Single);

            Debug.Log($"[CoopSession] 이벤트 시작 - NodeId: {node.NodeId}, Type: {node.Type}, EventId: {eventData.eventId}, Scene: {eventSceneName}");
            return true;
        }

        private bool TryStartMapEventNode(MapNodeState node)
        {
            if (!IsServer || Phase.Value != SessionPhase.Map)
            {
                return false;
            }

            if (eventDatabase == null)
            {
                Debug.Log("[CoopSession] EventDatabase가 없어 이벤트를 시작하지 않습니다.");
                return false;
            }

            if (!Application.CanStreamedLevelBeLoaded(eventSceneName))
            {
                Debug.LogError($"[CoopSession] 이벤트 씬 로드 실패 - Build Settings에 '{eventSceneName}' 씬이 없습니다.");
                return false;
            }

            if (!IsEventNode(node.Type) || node.IsCleared)
            {
                return false;
            }

            if (!TryResolveEventData(node, out EventDataSO eventData, true))
            {
                return false;
            }

            MarkNodeCleared(node.NodeId);
            ClearPendingEventChoices();

            string eventId = NormalizeEventId(eventData.eventId);
            activeEventId.Value = new FixedString64Bytes(eventId);

            if (Sg_EventRuntime.Inst != null)
            {
                Sg_EventRuntime.Inst.SetEvent(eventData);
            }

            SyncActiveEventRpc(activeEventId.Value);

            Phase.Value = SessionPhase.Event;
            NetworkManager.SceneManager?.LoadScene(eventSceneName, LoadSceneMode.Single);

            Debug.Log($"[CoopSession] 이벤트 시작 - NodeId: {node.NodeId}, Type: {node.Type}, EventId: {eventData.eventId}, Scene: {eventSceneName}");
            return true;
        }

        private bool StartBossEncounter(MapNodeState node)
        {
            if (!IsServer || Phase.Value != SessionPhase.Map)
            {
                return false;
            }

            return TryStartMapEventNode(node);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncMapEnemyTurnRpc(int partyCellX, int partyCellY)
        {
            if (Phase.Value != SessionPhase.Map || ProceduralWorldTilemap.Instance == null)
            {
                IsMapEnemyTurnPlaying = false;
                hasQueuedMapEnemyTurn = false;
                return;
            }

            // 파티 이동 애니메이션이 끝난 뒤 MapPartyView가 실제 적 턴을 시작한다.
            queuedMapEnemyTurnPartyCell = new Vector3Int(partyCellX, partyCellY, 0);
            hasQueuedMapEnemyTurn = true;
            IsMapEnemyTurnPlaying = true;

            MapPartyView partyView = FindFirstObjectByType<MapPartyView>();
            if (partyView == null || partyView.IsPartyVisualAtCell(queuedMapEnemyTurnPartyCell))
            {
                PlayQueuedMapEnemyTurn();
            }
        }

        public void PlayQueuedMapEnemyTurn()
        {
            if (!hasQueuedMapEnemyTurn || Phase.Value != SessionPhase.Map || ProceduralWorldTilemap.Instance == null)
            {
                IsMapEnemyTurnPlaying = false;
                hasQueuedMapEnemyTurn = false;
                return;
            }

            if (mapEnemyTurnRoutine != null)
            {
                StopCoroutine(mapEnemyTurnRoutine);
            }

            hasQueuedMapEnemyTurn = false;
            mapEnemyTurnRoutine = StartCoroutine(MapEnemyTurnRoutine(queuedMapEnemyTurnPartyCell));
        }

        private IEnumerator MapEnemyTurnRoutine(Vector3Int partyCell)
        {
            IsMapEnemyTurnPlaying = true;
            bool didAct = false;

            // 플레이어 이동/상호작용이 끝난 뒤 모든 클라이언트에서 같은 적 턴을 재생한다.
            yield return ProceduralWorldTilemap.Instance.RunMonsterTurnRoutine(partyCell, value => didAct = value);

            IsMapEnemyTurnPlaying = false;
            mapEnemyTurnRoutine = null;
            Debug.Log(didAct
                ? $"[CoopSession] 적 턴 진행 - PartyCell: {partyCell}"
                : $"[CoopSession] 적 턴 대기 - PartyCell: {partyCell}");
        }

        private bool TryFindMapNodeAtCell(Vector3Int targetCell, out MapNodeState matchedNode)
        {
            if (TryGetExactNodeAtCell(targetCell, NodeType.Boss, out matchedNode))
            {
                return true;
            }

            if (TryGetNodeAtCell(targetCell, out matchedNode))
            {
                return true;
            }

            matchedNode = default;
            int bestDistance = int.MaxValue;
            bool hasMatch = false;

            for (int i = 0; i < MapNodes.Count; i++)
            {
                MapNodeState candidate = MapNodes[i];
                // 모든 노드 타입을 같은 footprint 규칙으로 판정해 보이는 크기와 체감 판정을 맞춘다.
                if (!IsCellInsideNodeFootprint(targetCell, candidate))
                {
                    continue;
                }

                int distance = Mathf.Abs(candidate.Depth - targetCell.x) + Mathf.Abs(candidate.RowIndex - targetCell.y);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    matchedNode = candidate;
                    hasMatch = true;

                    if (distance == 0)
                    {
                        return true;
                    }
                }
            }

            return hasMatch;
        }

        private bool TryGetExactNodeAtCell(Vector3Int cell, NodeType nodeType, out MapNodeState node)
        {
            for (int i = 0; i < MapNodes.Count; i++)
            {
                MapNodeState candidate = MapNodes[i];

                if (candidate.Type == nodeType && candidate.Depth == cell.x && candidate.RowIndex == cell.y)
                {
                    node = candidate;
                    return true;
                }
            }

            node = default;
            return false;
        }

        private bool TryGetNodeAtCell(Vector3Int cell, out MapNodeState node)
        {
            for (int i = 0; i < MapNodes.Count; i++)
            {
                MapNodeState candidate = MapNodes[i];

                if (candidate.Depth == cell.x && candidate.RowIndex == cell.y)
                {
                    node = candidate;
                    return true;
                }
            }

            node = default;
            return false;
        }

        private bool TryResolveEventData(MapNodeState node, out EventDataSO eventData, bool logWarning)
        {
            if (node.Type == NodeType.Battle)
            {
                if (eventDatabase.TryFindById(BattleNodeEventId, out eventData))
                {
                    return true;
                }

                if (logWarning)
                {
                    Debug.LogWarning($"[CoopSession] Battle node event not found. EventId: {BattleNodeEventId}");
                }

                return false;
            }

            if (node.Type == NodeType.Boss && eventDatabase.TryFindById(BossNodeEventId, out eventData))
            {
                return true;
            }

            EventCategory category = ConvertNodeTypeToEventCategory(node.Type);
            int eventSeed = BuildNodeEventSeed(node);
            eventData = eventDatabase.PickByCategory(category, eventSeed);

            if (eventData == null)
            {
                if (logWarning)
                {
                    Debug.LogWarning($"[CoopSession] 이벤트 데이터를 찾지 못했습니다. NodeId: {node.NodeId}, Category: {category}");
                }

                return false;
            }

            return true;
        }

        private int BuildNodeEventSeed(MapNodeState node)
        {
            unchecked
            {
                int seed = MapSeed.Value;
                seed = (seed * 397) ^ node.NodeId;
                seed = (seed * 397) ^ (int)node.Type;
                seed = (seed * 397) ^ node.Depth;
                seed = (seed * 397) ^ node.RowIndex;
                return seed;
            }
        }

        private bool IsCellInsideNodeFootprint(Vector3Int targetCell, MapNodeState node)
        {
            if (IsEventNode(node.Type) && TryResolveEventData(node, out EventDataSO eventData, false))
            {
                return IsCellInsideFootprint(targetCell, node.Depth, node.RowIndex, eventData.footprintWidth, eventData.footprintHeight, eventData.footprintOffset);
            }

            NodeFootprintConfig footprint = GetNodeFootprint(node.Type);
            return IsCellInsideFootprint(targetCell, node.Depth, node.RowIndex, footprint.width, footprint.height, footprint.offset);
        }

        private NodeFootprintConfig GetNodeFootprint(NodeType nodeType)
        {
            for (int i = 0; i < nodeFootprints.Length; i++)
            {
                if (nodeFootprints[i].nodeType == nodeType)
                {
                    NodeFootprintConfig config = nodeFootprints[i];
                    config.width = Mathf.Max(1, config.width);
                    config.height = Mathf.Max(1, config.height);
                    return config;
                }
            }

            return new NodeFootprintConfig
            {
                nodeType = nodeType,
                width = 1,
                height = 1,
                offset = Vector2Int.zero
            };
        }

        private bool IsCellInsideFootprint(Vector3Int targetCell, int originX, int originY, int width, int height, Vector2Int offset)
        {
            int minX = originX + offset.x;
            int minY = originY + offset.y;
            int maxX = minX + width - 1;
            int maxY = minY + height - 1;

            return targetCell.x >= minX
                   && targetCell.x <= maxX
                   && targetCell.y >= minY
                   && targetCell.y <= maxY;
        }

        public RectInt GetNodeFootprintRect(MapNodeState node)
        {
            if (IsEventNode(node.Type) && TryResolveEventData(node, out EventDataSO eventData, false))
            {
                return BuildFootprintRect(node.Depth, node.RowIndex, eventData.footprintWidth, eventData.footprintHeight, eventData.footprintOffset);
            }

            NodeFootprintConfig footprint = GetNodeFootprint(node.Type);
            return BuildFootprintRect(node.Depth, node.RowIndex, footprint.width, footprint.height, footprint.offset);
        }

        private RectInt BuildFootprintRect(int originX, int originY, int width, int height, Vector2Int offset)
        {
            return new RectInt(
                originX + offset.x,
                originY + offset.y,
                Mathf.Max(1, width),
                Mathf.Max(1, height));
        }

        private bool IsEventNode(NodeType nodeType)
        {
            return nodeType == NodeType.Battle
                   || nodeType == NodeType.Event
                   || nodeType == NodeType.Rest
                   || nodeType == NodeType.Upgrade
                   || nodeType == NodeType.Boss;
        }

        private EventCategory ConvertNodeTypeToEventCategory(NodeType nodeType)
        {
            return nodeType switch
            {
                NodeType.Event => EventCategory.Story,
                NodeType.Rest => EventCategory.Camp,
                NodeType.Upgrade => EventCategory.Treasure,
                NodeType.Boss => EventCategory.Boss,
                _ => EventCategory.Story
            };
        }

        private void MarkNodeCleared(int nodeId)
        {
            int index = FindNodeIndex(nodeId);
            if (index < 0)
            {
                return;
            }

            MapNodeState node = MapNodes[index];
            node.IsCleared = true;
            MapNodes[index] = node;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncActiveEventRpc(FixedString64Bytes eventId)
        {
            if (Sg_EventRuntime.Inst == null || eventDatabase == null)
            {
                return;
            }

            string id = NormalizeEventId(eventId.ToString());

            if (string.IsNullOrWhiteSpace(id))
            {
                Sg_EventRuntime.Inst.ClearEvent();
                return;
            }

            if (TryResolveEventDataById(id, out EventDataSO eventData))
            {
                Sg_EventRuntime.Inst.SetEvent(eventData);
            }
        }

        public void ReturnFromEvent()
        {
            if (!CanSendLobbyRpc("이벤트 종료"))
            {
                return;
            }

            if (IsServer)
            {
                ReturnFromEventInternal();
                return;
            }

            RequestReturnFromEventRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestReturnFromEventRpc(RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            ReturnFromEventInternal();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestAdvanceEventRpc(FixedString64Bytes nextEventId, RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            AdvanceEventInternal(nextEventId.ToString());
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSubmitEventChoiceRpc(FixedString64Bytes eventId, int choiceIndex, RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            SubmitEventChoiceInternal(rpcParams.Receive.SenderClientId, eventId.ToString(), choiceIndex);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncResolvedEventChoiceRpc(FixedString64Bytes eventId, int choiceIndex)
        {
            EventChoiceResolved?.Invoke(eventId.ToString(), choiceIndex);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncEventChoiceVoteRpc(FixedString64Bytes eventId, ulong clientId, int choiceIndex)
        {
            EventChoiceVoteChanged?.Invoke(eventId.ToString(), clientId, choiceIndex);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSubmitEventContinueRpc(RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            SubmitEventContinueInternal(rpcParams.Receive.SenderClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncResolvedEventContinueRpc()
        {
            EventContinueResolved?.Invoke();
        }

        private void ReturnFromEventInternal()
        {
            if (!IsServer || Phase.Value != SessionPhase.Event)
            {
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(mapSceneName))
            {
                Debug.LogError($"[CoopSession] 이벤트 후 맵 복귀 실패 - Build Settings에 '{mapSceneName}' 씬이 없습니다.");
                return;
            }

            ClearPendingEventChoices();
            activeEventId.Value = default;
            SyncActiveEventRpc(default);

            Phase.Value = SessionPhase.Map;
            NetworkManager.SceneManager?.LoadScene(mapSceneName, LoadSceneMode.Single);

            Debug.Log($"[CoopSession] 이벤트 종료 후 맵 복귀 - Scene: {mapSceneName}");
        }

        private bool AdvanceEventInternal(string nextEventId)
        {
            nextEventId = NormalizeEventId(nextEventId);

            if (!IsServer || Phase.Value != SessionPhase.Event)
            {
                Debug.LogWarning($"[CoopSession] 이벤트 진행 거절 - 서버 상태 불일치. IsServer: {IsServer}, Phase: {Phase.Value}, EventId: {nextEventId}");
                return false;
            }

            if (!TryResolveEventDataById(nextEventId, out EventDataSO eventData))
            {
                Debug.LogWarning($"[CoopSession] 이벤트 진행 실패 - 다음 이벤트를 찾지 못했습니다. EventId: {nextEventId}");
                return false;
            }

            ClearPendingEventChoices();
            activeEventId.Value = new FixedString64Bytes(nextEventId);

            if (Sg_EventRuntime.Inst != null)
            {
                Sg_EventRuntime.Inst.SetEvent(eventData);
            }

            SyncActiveEventRpc(activeEventId.Value);
            Debug.Log($"[CoopSession] 이벤트 진행 - NextEventId: {nextEventId}");
            return true;
        }

        private bool TryResolveEventDataById(string eventId, out EventDataSO eventData)
        {
            eventData = null;
            eventId = NormalizeEventId(eventId);

            if (string.IsNullOrWhiteSpace(eventId))
            {
                return false;
            }

            if (eventDatabase != null && eventDatabase.TryFindById(eventId, out eventData) && eventData != null)
            {
                return true;
            }

            // EventDatabase에 누락된 체인 이벤트는 현재 이벤트의 선택지 연결에서 보조 탐색한다.
            EventDataSO currentEventData = Sg_EventRuntime.Inst != null ? Sg_EventRuntime.Inst.CurrentEventData : null;
            return TryFindLinkedEventData(currentEventData, eventId, out eventData);
        }

        private bool TryFindLinkedEventData(EventDataSO sourceEventData, string eventId, out EventDataSO eventData)
        {
            eventData = null;

            if (sourceEventData == null || sourceEventData.choices == null)
            {
                return false;
            }

            for (int i = 0; i < sourceEventData.choices.Length; i++)
            {
                EventChoiceData choice = sourceEventData.choices[i];
                if (choice == null)
                {
                    continue;
                }

                if (IsSameEventId(choice.nextEventData, eventId))
                {
                    eventData = choice.nextEventData;
                    return true;
                }

                if (choice.nextEventCandidates == null)
                {
                    continue;
                }

                for (int j = 0; j < choice.nextEventCandidates.Length; j++)
                {
                    EventDataSO candidate = choice.nextEventCandidates[j];
                    if (IsSameEventId(candidate, eventId))
                    {
                        eventData = candidate;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsSameEventId(EventDataSO eventData, string eventId)
        {
            return eventData != null
                   && string.Equals(NormalizeEventId(eventData.eventId), NormalizeEventId(eventId), StringComparison.Ordinal);
        }

        private bool SubmitEventChoiceInternal(ulong clientId, string eventId, int choiceIndex)
        {
            eventId = NormalizeEventId(eventId);

            if (!IsServer || Phase.Value != SessionPhase.Event)
            {
                Debug.LogWarning($"[CoopSession] 이벤트 선택 거절 - 서버 상태 불일치. IsServer: {IsServer}, Phase: {Phase.Value}, ClientId: {clientId}");
                return false;
            }

            string currentEventId = NormalizeEventId(activeEventId.Value.ToString());
            if (!string.Equals(currentEventId, eventId, StringComparison.Ordinal))
            {
                Debug.LogWarning($"[CoopSession] 이벤트 선택 거절 - 현재 이벤트와 다릅니다. Active: {activeEventId.Value}, Submitted: {eventId}, ClientId: {clientId}");
                return false;
            }

            int playerIndex = FindPlayerIndex(clientId);
            if (playerIndex < 0)
            {
                Debug.LogWarning($"[CoopSession] 이벤트 선택 거절 - 플레이어 슬롯을 찾지 못했습니다. ClientId: {clientId}");
                return false;
            }

            if (Players[playerIndex].Role == CharacterRole.None)
            {
                Debug.LogWarning($"[CoopSession] 이벤트 선택 거절 - 역할이 없는 플레이어입니다. ClientId: {clientId}");
                return false;
            }

            if (!string.Equals(pendingEventChoiceEventId, eventId, StringComparison.Ordinal))
            {
                pendingEventChoiceEventId = eventId;
                pendingEventChoiceVotes.Clear();
            }

            pendingEventChoiceVotes[clientId] = choiceIndex;
            SyncEventChoiceVoteRpc(new FixedString64Bytes(eventId), clientId, choiceIndex);
            Debug.Log($"[CoopSession] 이벤트 선택 제출 - ClientId: {clientId}, EventId: {eventId}, ChoiceIndex: {choiceIndex}");

            if (!TryGetUnifiedEventChoice(out int resolvedChoiceIndex))
            {
                return true;
            }

            SyncResolvedEventChoiceRpc(new FixedString64Bytes(eventId), resolvedChoiceIndex);
            ClearPendingEventChoices();
            Debug.Log($"[CoopSession] 이벤트 선택 만장일치 - EventId: {eventId}, ChoiceIndex: {resolvedChoiceIndex}");
            return true;
        }

        private static string NormalizeEventId(string eventId)
        {
            return eventId?.Trim() ?? string.Empty;
        }

        private bool TryGetUnifiedEventChoice(out int choiceIndex)
        {
            choiceIndex = -1;
            int requiredSelections = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                PlayerSlotState player = Players[i];
                if (player.Role == CharacterRole.None)
                {
                    continue;
                }

                requiredSelections++;
                if (!pendingEventChoiceVotes.TryGetValue(player.ClientId, out int votedChoice))
                {
                    return false;
                }

                if (choiceIndex < 0)
                {
                    choiceIndex = votedChoice;
                    continue;
                }

                if (choiceIndex != votedChoice)
                {
                    choiceIndex = -1;
                    return false;
                }
            }

            return requiredSelections > 0 && choiceIndex >= 0;
        }

        private bool SubmitEventContinueInternal(ulong clientId)
        {
            if (!IsServer || Phase.Value != SessionPhase.Event)
            {
                return false;
            }

            int playerIndex = FindPlayerIndex(clientId);
            if (playerIndex < 0 || Players[playerIndex].Role == CharacterRole.None)
            {
                return false;
            }

            pendingEventContinueVotes.Add(clientId);
            Debug.Log($"[CoopSession] 이벤트 진행 제출 - ClientId: {clientId}");

            int requiredSelections = 0;
            int currentSelections = 0;

            for (int i = 0; i < Players.Count; i++)
            {
                PlayerSlotState player = Players[i];
                if (player.Role == CharacterRole.None) continue;

                requiredSelections++;
                if (pendingEventContinueVotes.Contains(player.ClientId))
                {
                    currentSelections++;
                }
            }

            if (requiredSelections > 0 && currentSelections >= requiredSelections)
            {
                SyncResolvedEventContinueRpc();
                ClearPendingEventChoices();
                Debug.Log($"[CoopSession] 이벤트 진행 만장일치");
            }

            return true;
        }

        private void ClearPendingEventChoices()
        {
            pendingEventChoiceEventId = string.Empty;
            pendingEventChoiceVotes.Clear();
            pendingEventContinueVotes.Clear();
        }

        private void ResolveEncounterVictoryInternal()
        {
            if (!IsServer || Phase.Value != SessionPhase.Encounter || !activeEncounter.Value.IsActive)
            {
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(mapSceneName))
            {
                Debug.LogError($"[CoopSession] 맵 복귀 실패 - Build Settings에 '{mapSceneName}' 씬이 없습니다.");
                return;
            }

            int packedCell = activeEncounterDefeatCellPacked != int.MinValue
                ? activeEncounterDefeatCellPacked
                : activeEncounter.Value.PackedCell;
            if (activeEncounterShouldMarkMapMonster && !ContainsDefeatedCell(packedCell))
            {
                defeatedMonsterCells.Add(packedCell);
            }

            Vector3Int defeatedCell = UnpackPartyCell(packedCell);
            activeEncounter.Value = new EncounterState(int.MinValue, false);
            activeEncounterDefeatCellPacked = int.MinValue;
            activeEncounterShouldMarkMapMonster = true;
            activeEncounterIsBoss.Value = false;
            hostBattleSelections.Clear();
            RewardSelection?.ResetState();
            currentBattleRound = 0;
            Phase.Value = SessionPhase.Map;

            if (GameRuntime.Inst != null)
            {
                GameRuntime.Inst.MarkEncounterVictory();
            }

            LoadNetworkSceneWithFade(mapSceneName);
            Debug.Log($"[CoopSession] 전투 승리 복귀 - Cell: {defeatedCell}, Scene: {mapSceneName}");
        }

        private void LoadNetworkSceneWithFade(string sceneName)
        {
            if (!IsServer)
            {
                return;
            }

            if (pendingSceneLoadWithFadeRoutine != null)
            {
                StopCoroutine(pendingSceneLoadWithFadeRoutine);
            }

            pendingSceneFadeRequestId++;
            pendingSceneFadeCompletedClients.Clear();
            FadeOutBeforeNetworkSceneLoadRpc(pendingSceneFadeRequestId);
            pendingSceneLoadWithFadeRoutine = StartCoroutine(LoadNetworkSceneAfterFadeRoutine(sceneName, pendingSceneFadeRequestId));
        }

        private IEnumerator LoadNetworkSceneAfterFadeRoutine(string sceneName, int fadeRequestId)
        {
            float elapsed = 0f;
            float timeout = SceneFadeController.GetFadeOutTotalDuration() + 2f;

            // 모든 접속 클라이언트가 페이드아웃 완료를 알려준 뒤 네트워크 씬 전환을 시작한다.
            while (elapsed < timeout && !HaveAllConnectedClientsFinishedFade())
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            NetworkManager.SceneManager?.LoadScene(sceneName, LoadSceneMode.Single);
            pendingSceneLoadWithFadeRoutine = null;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void FadeOutBeforeNetworkSceneLoadRpc(int fadeRequestId)
        {
            StartCoroutine(FadeOutBeforeNetworkSceneLoadRoutine(fadeRequestId));
        }

        private IEnumerator FadeOutBeforeNetworkSceneLoadRoutine(int fadeRequestId)
        {
            yield return SceneFadeController.EnsureInstance().FadeOutOnlyAndWait();

            if (IsServer)
            {
                MarkNetworkSceneFadeComplete(NetworkManager.LocalClientId, fadeRequestId);
            }
            else
            {
                NotifyFadeOutCompleteBeforeNetworkSceneLoadRpc(fadeRequestId);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void NotifyFadeOutCompleteBeforeNetworkSceneLoadRpc(int fadeRequestId, RpcParams rpcParams = default)
        {
            MarkNetworkSceneFadeComplete(rpcParams.Receive.SenderClientId, fadeRequestId);
        }

        private void MarkNetworkSceneFadeComplete(ulong clientId, int fadeRequestId)
        {
            if (!IsServer || fadeRequestId != pendingSceneFadeRequestId)
            {
                return;
            }

            pendingSceneFadeCompletedClients.Add(clientId);
        }

        private bool HaveAllConnectedClientsFinishedFade()
        {
            if (NetworkManager == null)
            {
                return true;
            }

            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                if (!pendingSceneFadeCompletedClients.Contains(clientId))
                {
                    return false;
                }
            }

            return true;
        }

        private void ResolveBossEncounterVictoryInternal()
        {
            if (!IsServer || Phase.Value != SessionPhase.Encounter || !activeEncounter.Value.IsActive)
            {
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(endingSceneName))
            {
                Debug.LogError($"[CoopSession] 보스 클리어 결과 씬 로드 실패 - Build Settings에 '{endingSceneName}' 씬이 없습니다.");
                return;
            }

            activeEncounter.Value = new EncounterState(int.MinValue, false);
            activeEncounterDefeatCellPacked = int.MinValue;
            activeEncounterShouldMarkMapMonster = true;
            activeEncounterIsBoss.Value = false;
            hostBattleSelections.Clear();
            RewardSelection?.ResetState();
            currentBattleRound = 0;
            Phase.Value = SessionPhase.Completed;

            if (GameRuntime.Inst != null)
            {
                GameRuntime.Inst.MarkEncounterVictory();
            }

            LoadNetworkSceneWithFade(endingSceneName);
            Debug.Log($"[CoopSession] 보스 전투 승리 - Scene: {endingSceneName}");
        }

        internal bool CanSendRewardRpc(string actionName)
        {
            return CanSendLobbyRpc(actionName);
        }

        internal int FindPlayerSlotIndex(ulong clientId)
        {
            return FindPlayerIndex(clientId);
        }

        internal int CurrentBattleRound => currentBattleRound;

        internal void RequestSelectEncounterReward(int rewardIndex, CharacterRole role)
        {
            RequestSelectEncounterRewardRpc(rewardIndex, role);
        }

        internal void DispatchEncounterReward(ulong targetClientId, int rewardIndex, string rewardId, CharacterRole role)
        {
            ApplyEncounterRewardRpc(targetClientId, rewardIndex, new FixedString64Bytes(rewardId), role);
        }

        internal void CompleteEncounterVictoryFromRewards()
        {
            ResolveEncounterVictoryInternal();
        }

        internal int BuildRewardSeed()
        {
            unchecked
            {
                int seed = MapSeed.Value;
                seed = (seed * 397) ^ activeEncounter.Value.PackedCell;
                seed = (seed * 397) ^ currentBattleRound;
                return seed;
            }
        }

        internal string GetRewardIdentifier(RewardDataSO reward)
        {
            if (reward == null)
            {
                return string.Empty;
            }

            return string.IsNullOrWhiteSpace(reward.rewardId) ? reward.name : reward.rewardId;
        }

        private bool ContainsDefeatedCell(int packedCell)
        {
            for (int i = 0; i < defeatedMonsterCells.Count; i++)
            {
                if (defeatedMonsterCells[i] == packedCell)
                {
                    return true;
                }
            }

            return false;
        }

        private void TryPrepareEncounterRuntimeData(Vector3Int encounterCell)
        {
            if (ProceduralWorldTilemap.Instance == null)
            {
                return;
            }

            if (!ProceduralWorldTilemap.Instance.TryGetMonsterEncounter(encounterCell, out MapMonsterEncounter encounter) || encounter == null)
            {
                if (GameRuntime.Inst == null || !GameRuntime.Inst.hasActiveEncounter || GameRuntime.Inst.currentEncounterCell != encounterCell)
                {
                    Debug.Log($"[CoopSession] 조우 데이터 준비 실패 - Cell: {encounterCell}");
                }

                return;
            }

            // 씬 전환 전에 맵에 있는 몬스터 컴포넌트에서 전투 적 정보를 캡처해 런타임으로 넘긴다.
            EncounterBackgroundType backgroundType = GetPreparedEncounterBackground(encounterCell);
            ApplyEncounterRuntimeData(encounterCell, encounter.EncounterEnemies, encounter.EncounterEnemyIds, backgroundType);
            Debug.Log($"[CoopSession] 조우 데이터 준비 완료 - Cell: {encounterCell}, EnemyCount: {encounter.EncounterEnemies.Length}, EnemyIdCount: {encounter.EncounterEnemyIds.Length}");
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SyncEncounterRuntimeDataRpc(int cellX, int cellY, FixedString64Bytes enemyId0, FixedString64Bytes enemyId1, FixedString64Bytes enemyId2, int enemyCount, int backgroundType)
        {
            Vector3Int encounterCell = new Vector3Int(cellX, cellY, 0);
            string[] enemyIds = BuildEncounterEnemyIds(enemyId0, enemyId1, enemyId2, enemyCount);
            EnemyDataSO[] enemies = ResolveEnemyDataArray(enemyIds);
            EncounterBackgroundType resolvedBackgroundType = ToEncounterBackgroundType(backgroundType);
            ApplyEncounterRuntimeData(encounterCell, enemies, enemyIds, resolvedBackgroundType);
            Debug.Log($"[CoopSession] 조우 데이터 동기화 - Cell: {encounterCell}, EnemyIdCount: {enemyIds.Length}, EnemyCount: {enemies.Length}, Background: {resolvedBackgroundType}");
        }

        private void ApplyEncounterRuntimeData(Vector3Int encounterCell, EnemyDataSO[] enemies, string[] enemyIds, EncounterBackgroundType backgroundType)
        {
            GameRuntime runtime = GameRuntime.EnsureInstance();
            runtime.SetEncounter(enemies, enemyIds, encounterCell, mapSceneName, backgroundType);

            // 전투 씬 로드 타이밍보다 배경 동기화가 늦어도 현재 씬 배경을 다시 맞춘다.
            BattleSceneSpawner spawner = FindFirstObjectByType<BattleSceneSpawner>();
            if (spawner != null)
            {
                spawner.RefreshEncounterBackground(backgroundType);
            }
        }

        private EncounterBackgroundType PickFieldEncounterBackground()
        {
            // 필드 몬스터 전투는 서버가 Ground1/Ground2 중 하나를 고르고 RPC로 고정한다.
            return UnityEngine.Random.value < 0.5f
                ? EncounterBackgroundType.Ground1
                : EncounterBackgroundType.Ground2;
        }

        private EncounterBackgroundType GetPreparedEncounterBackground(Vector3Int encounterCell)
        {
            if (GameRuntime.Inst != null && GameRuntime.Inst.hasActiveEncounter && GameRuntime.Inst.currentEncounterCell == encounterCell)
            {
                return GameRuntime.Inst.encounterBackgroundType;
            }

            return EncounterBackgroundType.Ground1;
        }

        private EncounterBackgroundType ToEncounterBackgroundType(int value)
        {
            return Enum.IsDefined(typeof(EncounterBackgroundType), value)
                ? (EncounterBackgroundType)value
                : EncounterBackgroundType.Ground1;
        }

        private FixedString64Bytes GetEncounterEnemyId(MapMonsterEncounter encounter, int index)
        {
            string enemyId = string.Empty;
            if (encounter != null && encounter.EncounterEnemyIds != null && index >= 0 && index < encounter.EncounterEnemyIds.Length)
            {
                enemyId = encounter.EncounterEnemyIds[index];
            }

            if (string.IsNullOrWhiteSpace(enemyId)
                && encounter != null
                && encounter.EncounterEnemies != null
                && index >= 0
                && index < encounter.EncounterEnemies.Length)
            {
                enemyId = GetEnemyDataId(encounter.EncounterEnemies[index]);
            }

            if (string.IsNullOrWhiteSpace(enemyId))
            {
                return default;
            }

            return new FixedString64Bytes(enemyId);
        }

        private int GetEncounterEnemyCount(MapMonsterEncounter encounter)
        {
            if (encounter == null)
            {
                return 0;
            }

            int idCount = encounter.EncounterEnemyIds != null ? encounter.EncounterEnemyIds.Length : 0;
            int enemyCount = encounter.EncounterEnemies != null ? encounter.EncounterEnemies.Length : 0;
            return Mathf.Min(Mathf.Max(idCount, enemyCount), 3);
        }

        private FixedString64Bytes GetBattleEnemyId(EnemyDataSO[] enemies, string[] enemyIds, int index)
        {
            string enemyId = string.Empty;
            if (enemyIds != null && index >= 0 && index < enemyIds.Length)
            {
                enemyId = SanitizeEnemyId(enemyIds[index]);
            }

            if (string.IsNullOrWhiteSpace(enemyId) && enemies != null && index >= 0 && index < enemies.Length)
            {
                enemyId = GetEnemyDataId(enemies[index]);
            }

            return string.IsNullOrWhiteSpace(enemyId) ? default : new FixedString64Bytes(enemyId);
        }

        private int GetBattleEnemyCount(EnemyDataSO[] enemies, string[] enemyIds)
        {
            int idCount = enemyIds != null ? enemyIds.Length : 0;
            int enemyCount = enemies != null ? enemies.Length : 0;
            return Mathf.Min(Mathf.Max(idCount, enemyCount), 3);
        }

        private string[] NormalizeBattleEnemyIds(EnemyDataSO[] enemies, string[] enemyIds)
        {
            int enemyCount = GetBattleEnemyCount(enemies, enemyIds);
            string[] normalizedIds = new string[enemyCount];
            for (int i = 0; i < enemyCount; i++)
            {
                string enemyId = enemyIds != null && i < enemyIds.Length ? SanitizeEnemyId(enemyIds[i]) : string.Empty;
                if (string.IsNullOrWhiteSpace(enemyId) && enemies != null && i < enemies.Length)
                {
                    enemyId = GetEnemyDataId(enemies[i]);
                }

                normalizedIds[i] = enemyId;
            }

            return normalizedIds;
        }

        private string GetEnemyDataId(EnemyDataSO enemyData)
        {
            if (enemyData == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(enemyData.enemyId))
            {
                return enemyData.enemyId;
            }

            if (!string.IsNullOrWhiteSpace(enemyData.enemyName))
            {
                return enemyData.enemyName;
            }

            return enemyData.name;
        }

        private string[] BuildEncounterEnemyIds(FixedString64Bytes enemyId0, FixedString64Bytes enemyId1, FixedString64Bytes enemyId2, int enemyCount)
        {
            int count = Mathf.Clamp(enemyCount, 0, 3);
            string[] enemyIds = new string[count];

            if (count > 0)
            {
                enemyIds[0] = SanitizeEnemyId(enemyId0.ToString());
            }

            if (count > 1)
            {
                enemyIds[1] = SanitizeEnemyId(enemyId1.ToString());
            }

            if (count > 2)
            {
                enemyIds[2] = SanitizeEnemyId(enemyId2.ToString());
            }

            return enemyIds;
        }

        private string SanitizeEnemyId(string enemyId)
        {
            string sanitizedEnemyId = enemyId?.Trim() ?? string.Empty;

            // FixedString 기본값이 "0"으로 문자열화되는 경우는 빈 적 슬롯으로 취급한다.
            if (sanitizedEnemyId == "0")
            {
                return string.Empty;
            }

            return sanitizedEnemyId;
        }

        private EnemyDataSO[] ResolveEnemyDataArray(string[] enemyIds)
        {
            if (enemyIds == null || enemyIds.Length == 0)
            {
                return Array.Empty<EnemyDataSO>();
            }

            List<EnemyDataSO> enemies = new List<EnemyDataSO>();
            for (int i = 0; i < enemyIds.Length; i++)
            {
                string enemyId = SanitizeEnemyId(enemyIds[i]);
                if (TryResolveEnemyData(enemyId, out EnemyDataSO enemyData))
                {
                    enemies.Add(enemyData);
                }
            }

            return enemies.ToArray();
        }

        private bool TryResolveEnemyData(string enemyId, out EnemyDataSO enemyData)
        {
            enemyData = null;
            if (string.IsNullOrWhiteSpace(enemyId))
            {
                return false;
            }

            MapMonsterEncounter[] encounters = FindObjectsByType<MapMonsterEncounter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < encounters.Length; i++)
            {
                EnemyDataSO[] encounterEnemies = encounters[i].EncounterEnemies;
                for (int enemyIndex = 0; encounterEnemies != null && enemyIndex < encounterEnemies.Length; enemyIndex++)
                {
                    if (IsSameEnemyId(encounterEnemies[enemyIndex], enemyId))
                    {
                        enemyData = encounterEnemies[enemyIndex];
                        return true;
                    }
                }
            }

            EnemyDataSO[] loadedEnemies = Resources.FindObjectsOfTypeAll<EnemyDataSO>();
            for (int i = 0; i < loadedEnemies.Length; i++)
            {
                if (IsSameEnemyId(loadedEnemies[i], enemyId))
                {
                    enemyData = loadedEnemies[i];
                    return true;
                }
            }

            Debug.LogWarning($"[CoopSession] EnemyDataSO를 찾지 못했습니다. EnemyId: {enemyId}");
            return false;
        }

        private bool IsSameEnemyId(EnemyDataSO enemyData, string enemyId)
        {
            if (enemyData == null || string.IsNullOrWhiteSpace(enemyId))
            {
                return false;
            }

            return string.Equals(enemyData.enemyId, enemyId, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(enemyData.enemyName, enemyId, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(enemyData.name, enemyId, StringComparison.OrdinalIgnoreCase);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
        {
            if (scene.name != mapSceneName)
            {
                return;
            }

            hostBattleSelections.Clear();
            currentBattleRound = 0;
            IsMapEnemyTurnPlaying = false;
            mapEnemyTurnRoutine = null;
            hasQueuedMapEnemyTurn = false;

            if (GameRuntime.Inst != null)
            {
                GameRuntime.Inst.ClearEncounter();
            }
        }
        [Rpc(SendTo.ClientsAndHost)]
        private void RebuildLocalPartyRuntimeRpc()
        {
            BuildLocalPartyRuntimeFromSelections();
        }

        private void BuildLocalPartyRuntimeFromSelections()
        {
            if (characterSelectionDatabase == null)
            {
                Debug.LogWarning("[CoopSession] CharacterSelectionDatabase가 없습니다. 파티 데이터를 만들 수 없습니다.");
                return;
            }

            GameRuntime runtime = GameRuntime.EnsureInstance();
            PartyRuntimeData partyData = new PartyRuntimeData();

            for (int i = 0; i < Players.Count; i++)
            {
                PlayerSlotState player = Players[i];

                if (player.Role == CharacterRole.None)
                {
                    continue;
                }

                if (!characterSelectionDatabase.TryGetCharacterData(player.Role, out CharacterDataSO characterData))
                {
                    Debug.LogWarning($"[CoopSession] Role에 맞는 CharacterDataSO를 찾지 못했습니다. Role: {player.Role}");
                    continue;
                }

                partyData.AddMember(characterData);
                Debug.Log($"[CoopSession] 파티 멤버 추가 - Player: {player.DisplayName}, Role: {player.Role}, Character: {characterData.characterName}");
            }

            runtime.SetParty(partyData);
            runtime.isRunStarted = true;

            Debug.Log($"[CoopSession] 파티 런타임 생성 완료 - MemberCount: {partyData.members.Count}");
        }
        private void OnActiveEventIdChanged(FixedString64Bytes previousValue, FixedString64Bytes newValue)
        {
            MapStateChanged?.Invoke();
        }
    }
}
