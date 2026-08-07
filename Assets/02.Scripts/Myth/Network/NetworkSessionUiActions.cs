using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using TurnRPG.Lobby;

namespace TurnRPG.Network
{
    public class NetworkSessionUiActions : MonoBehaviour
    {
        [Header("Lobby Info UI")]
        [SerializeField] private TMP_Text inviteCodeText;
        [SerializeField] private TMP_Text[] playerNameTexts;
        [SerializeField] private Toggle[] readyStateToggles;
        [SerializeField] private string inviteCodeObjectName = "GameCode_txt";
        [SerializeField] private string playerNameObjectPrefix = "UserName";
        [SerializeField] private string readyToggleObjectName = "ReadyCheck";
        [SerializeField] private string inviteCodePlaceholder = "초대코드 표시";
        [SerializeField] private string emptyPlayerName = "대기중";
        [Header("Join UI")]
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private TMP_Text joinStatusText;
        [SerializeField] private Button joinConfirmButton;
        [SerializeField] private Button joinCancelButton;

        [Header("Character Select Toggles")]
        [Tooltip("순서: Tanker, Dealer, Supporter")]
        [SerializeField] private Toggle[] characterRoleToggles;

        private CoopSessionManager subscribedManager;
        private NetworkManager subscribedNetworkManager;
        private LobbyManager lobbyManager;
        private bool isJoinAttemptInProgress;
        private bool isWaitingForLobbyConnection;

        private void Awake()
        {
            ResolveLobbyInfoReferences();
            ResolveJoinUiReferences();
            BindJoinPanelButtons();
        }

        private void OnEnable()
        {
            SubscribeLobbyEvents();
            SubscribeNetworkEvents();
            RefreshLobbyInfoUi();
        }

        private void OnDisable()
        {
            UnsubscribeLobbyEvents();
            UnsubscribeNetworkEvents();
        }

        private void Update()
        {
            if (subscribedManager == null && CoopSessionManager.Instance != null)
            {
                SubscribeLobbyEvents();
                RefreshLobbyInfoUi();
            }

            if (subscribedNetworkManager == null && NetworkManager.Singleton != null)
            {
                SubscribeNetworkEvents();
            }
        }

        public void StartHost()
        {
            Debug.Log("[SessionUI] Host 버튼 입력");
            SetLobbyConnectionWaiting(true);
            CoopSessionManager.Instance.StartHostSession();
            RefreshLobbyInfoUi();
        }

        public void StartClient()
        {
            Debug.Log("[SessionUI] Client 버튼 입력");
            ResolveJoinUiReferences();
            BindJoinPanelButtons();
            SetJoinStatus(string.Empty);

            if (IsJoinPanelActive())
            {
                string enteredInviteCode = joinCodeInput != null
                    ? CoopSessionManager.SanitizeInviteCode(joinCodeInput.text)
                    : string.Empty;

                if (!string.IsNullOrWhiteSpace(enteredInviteCode))
                {
                    // 확인 버튼에 StartClient가 잘못 연결돼 있어도 입력된 코드는 참가 시도로 처리한다.
                    ConfirmJoinWithEnteredCode();
                    return;
                }
            }

            if (!SetJoinPanelActive(true))
            {
                Debug.LogWarning("[SessionUI] JoinGamePanel을 찾지 못해 참가 코드를 입력받을 수 없습니다.");
                return;
            }

            if (joinCodeInput != null && string.IsNullOrWhiteSpace(joinCodeInput.text))
            {
                joinCodeInput.text = string.Empty;
                joinCodeInput.ActivateInputField();
            }

            SetJoinInteractable(true);
        }

        public void ConfirmJoinWithEnteredCode()
        {
            ResolveJoinUiReferences();

            if (isJoinAttemptInProgress)
            {
                return;
            }

            string inviteCode = joinCodeInput != null
                ? CoopSessionManager.SanitizeInviteCode(joinCodeInput.text)
                : string.Empty;

            if (string.IsNullOrWhiteSpace(inviteCode))
            {
                SetJoinStatus("방 코드를 입력해 주세요.");
                return;
            }

            if (CoopSessionManager.Instance == null)
            {
                SetJoinStatus("세션 매니저를 찾지 못했습니다.");
                return;
            }

            SetJoinInteractable(false);
            SetJoinStatus("방 참가를 시도하는 중입니다...");
            isJoinAttemptInProgress = true;
            SetLobbyConnectionWaiting(true);

            if (!CoopSessionManager.Instance.StartClientSession(inviteCode))
            {
                isJoinAttemptInProgress = false;
                SetJoinInteractable(true);
                SetLobbyConnectionWaiting(false);
                SetJoinStatus("클라이언트 연결을 시작하지 못했습니다.");
            }
        }

        public void CancelJoin()
        {
            isJoinAttemptInProgress = false;
            SetJoinStatus(string.Empty);
            SetJoinInteractable(true);
            SetLobbyConnectionWaiting(false);
            SetJoinPanelActive(false);
        }

        public void StopSession()
        {
            Debug.Log("[SessionUI] Stop 버튼 입력");
            CoopSessionManager.Instance.StopSession();
        }

        public void SelectTanker()
        {
            SelectRole(CharacterRole.Tanker);
        }

        public void SelectDealer()
        {
            SelectRole(CharacterRole.Dealer);
        }

        public void SelectSupporter()
        {
            SelectRole(CharacterRole.Supporter);
        }

        public void ClearSelection()
        {
            Debug.Log("[SessionUI] 캐릭터 선택 해제 입력");
            SelectRole(CharacterRole.None);
        }

        public void ToggleReady()
        {
            if (!CanUseLobbyInput())
            {
                Debug.Log("[SessionUI] 접속 완료 전에는 준비 상태를 변경할 수 없습니다.");
                return;
            }

            bool nextReady = !GetLocalPlayerReady();
            Debug.Log($"[SessionUI] Ready 토글 입력 - Ready: {nextReady}");
            CoopSessionManager.Instance.SetReady(nextReady);
        }

        public void StartGame()
        {
            // 현재 UI의 시작 버튼은 모든 유저가 공용으로 쓰는 준비 버튼으로 동작한다.
            Debug.Log("[SessionUI] 준비 버튼 입력");
            ToggleReady();
        }

        public void MoveLeft()
        {
            MoveByBranch(true);
        }

        public void MoveRight()
        {
            MoveByBranch(false);
        }

        public void MoveToNode(int nodeId)
        {
            Debug.Log($"[SessionUI] 노드 이동 입력 - NodeId: {nodeId}");
            CoopSessionManager.Instance.MoveToNode(nodeId);
        }

        private void SelectRole(CharacterRole role)
        {
            if (!CanUseLobbyInput())
            {
                Debug.Log("[SessionUI] 접속 완료 전에는 캐릭터를 선택할 수 없습니다.");
                return;
            }

            Debug.Log($"[SessionUI] 캐릭터 선택 입력 - Role: {role}");
            CoopSessionManager.Instance.SelectCharacter(role);
        }

        private bool GetLocalPlayerReady()
        {
            if (NetworkManager.Singleton == null || CoopSessionManager.Instance == null)
            {
                return false;
            }

            // Ready 토글은 로컬 변수 대신 서버에서 동기화된 플레이어 상태를 기준으로 계산한다.
            ulong localClientId = NetworkManager.Singleton.LocalClientId;
            return CoopSessionManager.Instance.GetPlayer(localClientId).IsReady;
        }

        private void MoveByBranch(bool useLeftBranch)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (!manager.TryGetNode(manager.CurrentNodeId.Value, out MapNodeState currentNode))
            {
                return;
            }

            int neighborIndex = useLeftBranch ? 0 : 1;
            int targetNodeId = currentNode.GetNeighbor(neighborIndex);
            if (targetNodeId >= 0)
            {
                Debug.Log($"[SessionUI] 인접 노드 이동 입력 - Index: {neighborIndex}, NodeId: {targetNodeId}");
                manager.MoveToNode(targetNodeId);
            }
            else
            {
                Debug.Log($"[SessionUI] 인접 노드 이동 입력 무시 - 이동할 노드가 없습니다. Index: {neighborIndex}");
            }
        }

        private void SubscribeLobbyEvents()
        {
            if (CoopSessionManager.Instance == null || subscribedManager == CoopSessionManager.Instance)
            {
                return;
            }

            UnsubscribeLobbyEvents();
            subscribedManager = CoopSessionManager.Instance;
            subscribedManager.LobbyStateChanged += RefreshLobbyInfoUi;
            subscribedManager.SessionStartFailed += HandleSessionStartFailed;
        }

        private void UnsubscribeLobbyEvents()
        {
            if (subscribedManager == null)
            {
                return;
            }

            subscribedManager.LobbyStateChanged -= RefreshLobbyInfoUi;
            subscribedManager.SessionStartFailed -= HandleSessionStartFailed;
            subscribedManager = null;
        }

        private void SubscribeNetworkEvents()
        {
            NetworkManager currentNetworkManager = NetworkManager.Singleton;
            if (currentNetworkManager == null || subscribedNetworkManager == currentNetworkManager)
            {
                return;
            }

            UnsubscribeNetworkEvents();
            subscribedNetworkManager = currentNetworkManager;
            subscribedNetworkManager.OnClientConnectedCallback += HandleClientConnected;
            subscribedNetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void UnsubscribeNetworkEvents()
        {
            if (subscribedNetworkManager == null)
            {
                return;
            }

            subscribedNetworkManager.OnClientConnectedCallback -= HandleClientConnected;
            subscribedNetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            subscribedNetworkManager = null;
        }

        private void RefreshLobbyInfoUi()
        {
            ResolveLobbyInfoReferences();

            CoopSessionManager manager = CoopSessionManager.Instance;
            if (isWaitingForLobbyConnection && IsLocalPlayerSlotReady(manager))
            {
                SetLobbyConnectionWaiting(false);
            }

            if (inviteCodeText != null)
            {
                inviteCodeText.text = manager != null && !string.IsNullOrWhiteSpace(manager.InviteCode)
                    ? manager.InviteCode
                    : inviteCodePlaceholder;
            }

            if (playerNameTexts == null || playerNameTexts.Length == 0)
            {
                return;
            }

            for (int i = 0; i < playerNameTexts.Length; i++)
            {
                if (playerNameTexts[i] == null)
                {
                    continue;
                }

                if (manager != null && i < manager.Players.Count)
                {
                    string displayName = manager.Players[i].DisplayName.ToString();
                    playerNameTexts[i].text = string.IsNullOrWhiteSpace(displayName) ? emptyPlayerName : displayName;
                }
                else
                {
                    playerNameTexts[i].text = emptyPlayerName;
                }
            }

            RefreshReadyStateUi(manager);
            RefreshCharacterButtonStates(manager);
        }

        private void ResolveJoinUiReferences()
        {
            if (lobbyManager == null)
            {
                lobbyManager = FindFirstObjectByType<LobbyManager>(FindObjectsInactive.Include);
            }

            GameObject joinPanel = lobbyManager != null ? lobbyManager.JoinPanel : null;
            if (joinPanel == null)
            {
                return;
            }

            if (joinCodeInput == null)
            {
                joinCodeInput = joinPanel.GetComponentInChildren<TMP_InputField>(true);
            }

            if (joinStatusText == null)
            {
                TMP_Text[] textComponents = joinPanel.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < textComponents.Length; i++)
                {
                    TMP_Text textComponent = textComponents[i];
                    if (textComponent == null || joinCodeInput == null || textComponent == joinCodeInput.textComponent || textComponent == joinCodeInput.placeholder)
                    {
                        continue;
                    }

                    string lowerName = textComponent.name.ToLowerInvariant();
                    if (lowerName.Contains("status") || lowerName.Contains("message") || lowerName.Contains("info") || lowerName.Contains("notice"))
                    {
                        joinStatusText = textComponent;
                        break;
                    }
                }
            }

            Button[] buttons = joinPanel.GetComponentsInChildren<Button>(true);
            if (joinConfirmButton == null)
            {
                joinConfirmButton = FindButtonByKeywords(buttons, "확인", "입장", "참가", "접속", "join", "ok", "apply");
            }

            if (joinCancelButton == null)
            {
                joinCancelButton = FindButtonByKeywords(buttons, "취소", "닫기", "cancel", "close", "back", "exit");
            }

            if (joinConfirmButton == null && buttons.Length > 0)
            {
                joinConfirmButton = buttons[0];
            }

            if (joinCancelButton == null && buttons.Length > 1)
            {
                joinCancelButton = buttons[1];
            }
        }

        private void BindJoinPanelButtons()
        {
            ResolveJoinUiReferences();

            if (joinConfirmButton != null)
            {
                joinConfirmButton.onClick.RemoveListener(ConfirmJoinWithEnteredCode);
                joinConfirmButton.onClick.AddListener(ConfirmJoinWithEnteredCode);
            }

            if (joinCodeInput != null)
            {
                joinCodeInput.onSubmit.RemoveListener(ConfirmJoinFromInputSubmit);
                joinCodeInput.onSubmit.AddListener(ConfirmJoinFromInputSubmit);
            }

            if (joinCancelButton != null)
            {
                joinCancelButton.onClick.RemoveListener(CancelJoin);
                joinCancelButton.onClick.AddListener(CancelJoin);
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (subscribedNetworkManager == null || subscribedNetworkManager.IsHost || clientId != subscribedNetworkManager.LocalClientId)
            {
                return;
            }

            // 본인 접속 성공 시 코드 입력 패널을 닫는다.
            isJoinAttemptInProgress = false;
            SetJoinStatus(string.Empty);
            SetJoinInteractable(true);
            SetJoinPanelActive(false);
            lobbyManager?.OpenChooseCharacterPanel();
            RefreshLobbyInfoUi();
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (subscribedNetworkManager == null || subscribedNetworkManager.IsHost || clientId != subscribedNetworkManager.LocalClientId)
            {
                return;
            }

            SetJoinPanelActive(true);
            isJoinAttemptInProgress = false;
            SetJoinInteractable(true);
            SetLobbyConnectionWaiting(false);

            string disconnectReason = subscribedNetworkManager.DisconnectReason;
            SetJoinStatus(string.IsNullOrWhiteSpace(disconnectReason)
                ? "방 참가에 실패했습니다. 코드를 다시 확인해 주세요."
                : disconnectReason);
        }

        private void HandleSessionStartFailed(string message)
        {
            isJoinAttemptInProgress = false;
            SetJoinInteractable(true);
            SetLobbyConnectionWaiting(false);
            SetJoinStatus(string.IsNullOrWhiteSpace(message) ? "세션 시작에 실패했습니다." : message);
        }

        private void ConfirmJoinFromInputSubmit(string _)
        {
            ConfirmJoinWithEnteredCode();
        }

        private void ResolveLobbyInfoReferences()
        {
            TMP_Text[] textComponents = TMP_Text.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (inviteCodeText == null)
            {
                for (int i = 0; i < textComponents.Length; i++)
                {
                    if (textComponents[i] != null && textComponents[i].name == inviteCodeObjectName)
                    {
                        inviteCodeText = textComponents[i];
                        break;
                    }
                }
            }

            if (playerNameTexts != null && playerNameTexts.Length > 0)
            {
                return;
            }

            List<TMP_Text> nameTexts = new List<TMP_Text>();
            for (int i = 0; i < textComponents.Length; i++)
            {
                TMP_Text textComponent = textComponents[i];
                if (textComponent == null || !textComponent.name.StartsWith(playerNameObjectPrefix))
                {
                    continue;
                }

                string hierarchyPath = GetHierarchyPath(textComponent.transform);
                if (hierarchyPath.Contains("ChooseCharacter/PlayerTeam_Group"))
                {
                    nameTexts.Add(textComponent);
                }
            }

            // Team_1, Team_2, Team_3 순서대로 슬롯을 맞춰 참가 순서 표시를 안정적으로 유지한다.
            nameTexts.Sort((left, right) => CompareLobbySlotOrder(left.transform, right.transform));
            playerNameTexts = nameTexts.ToArray();

            if (readyStateToggles != null && readyStateToggles.Length > 0)
            {
                return;
            }

            List<Toggle> readyToggles = new List<Toggle>();
            Toggle[] toggleComponents = Resources.FindObjectsOfTypeAll<Toggle>();
            for (int i = 0; i < toggleComponents.Length; i++)
            {
                Toggle current = toggleComponents[i];
                if (current == null || current.name != readyToggleObjectName || !current.gameObject.scene.IsValid())
                {
                    continue;
                }

                string hierarchyPath = GetHierarchyPath(current.transform);
                if (hierarchyPath.Contains("ChooseCharacter/PlayerTeam_Group")
                    && hierarchyPath.Contains(readyToggleObjectName))
                {
                    readyToggles.Add(current);
                }
            }

            // Team_1, Team_2, Team_3 순서대로 토글도 같이 맞춘다.
            readyToggles.Sort((left, right) => CompareLobbySlotOrder(left.transform, right.transform));
            readyStateToggles = readyToggles.ToArray();
        }

        private void RefreshReadyStateUi(CoopSessionManager manager)
        {
            if (readyStateToggles == null || readyStateToggles.Length == 0)
            {
                return;
            }

            for (int i = 0; i < readyStateToggles.Length; i++)
            {
                Toggle readyToggle = readyStateToggles[i];
                if (readyToggle == null)
                {
                    continue;
                }

                bool isReady = manager != null && i < manager.Players.Count && manager.Players[i].IsReady;
                if (readyToggle.isOn != isReady)
                {
                    // 준비 상태는 Toggle 값만 바꿔 표시하고, 직접 입력용으로 쓰지 않는다.
                    readyToggle.isOn = isReady;
                }
            }
        }

        /// <summary>
        /// 다른 플레이어가 이미 선택한 역할의 토글을 비활성화한다.
        /// 순서: characterRoleToggles[0]=Tanker, [1]=Dealer, [2]=Supporter
        /// </summary>
        private void RefreshCharacterButtonStates(CoopSessionManager manager)
        {
            // 토글 배열이 Inspector에서 연결되지 않은 경우 이름 기반으로 자동 탐색한다.
            if (characterRoleToggles == null || characterRoleToggles.Length == 0)
            {
                characterRoleToggles = FindCharacterRoleToggles();
            }

            if (characterRoleToggles == null || characterRoleToggles.Length < 3)
            {
                return;
            }

            ulong localClientId = NetworkManager.Singleton != null
                ? NetworkManager.Singleton.LocalClientId
                : ulong.MaxValue;

            // 다른 플레이어가 선택한 역할 세트
            System.Collections.Generic.HashSet<CharacterRole> takenRoles =
                new System.Collections.Generic.HashSet<CharacterRole>();

            if (manager != null)
            {
                for (int i = 0; i < manager.Players.Count; i++)
                {
                    PlayerSlotState slot = manager.Players[i];
                    if (slot.Role == CharacterRole.None) continue;
                    if (slot.ClientId != localClientId)
                    {
                        takenRoles.Add(slot.Role);
                    }
                }
            }

            // characterRoleToggles[0]=Tanker, [1]=Dealer, [2]=Supporter
            CharacterRole[] roleOrder = { CharacterRole.Tanker, CharacterRole.Dealer, CharacterRole.Supporter };
            SetChooseCharacterButtonsInteractable(!isWaitingForLobbyConnection);

            for (int i = 0; i < roleOrder.Length && i < characterRoleToggles.Length; i++)
            {
                Toggle toggle = characterRoleToggles[i];
                if (toggle == null) continue;

                bool isTakenByOther = takenRoles.Contains(roleOrder[i]);
                toggle.interactable = !isWaitingForLobbyConnection && !isTakenByOther;

                // 시각적 비활성화: CanvasGroup 사용
                CanvasGroup cg = toggle.GetComponent<CanvasGroup>();
                if (cg == null)
                {
                    cg = toggle.gameObject.AddComponent<CanvasGroup>();
                }
                cg.alpha = isWaitingForLobbyConnection || isTakenByOther ? 0.35f : 1f;
            }
        }

        private static readonly string[] TankerKeywords    = { "tanker", "knight", "warrior", "tank", "탱커", "탱", "전사" };
        private static readonly string[] DealerKeywords    = { "dealer", "archer", "dps", "딜러", "딜", "궁수" };
        private static readonly string[] SupporterKeywords = { "supporter", "priest", "healer", "support", "서포터", "힐러", "신관" };

        /// <summary>
        /// Inspector에 연결되지 않은 경우 이름 기반으로 ChooseCharacter 패널에서 토글을 탐색한다.
        /// </summary>
        private Toggle[] FindCharacterRoleToggles()
        {
            Toggle[] allToggles = Resources.FindObjectsOfTypeAll<Toggle>();
            Toggle tankerTgl = null, dealerTgl = null, supporterTgl = null;

            for (int i = 0; i < allToggles.Length; i++)
            {
                Toggle tgl = allToggles[i];
                if (tgl == null || !tgl.gameObject.scene.IsValid()) continue;

                string path = GetHierarchyPath(tgl.transform).ToLowerInvariant();
                if (!path.Contains("choosecharacter")) continue;

                // readyStateToggles로 이미 취득된 토글은 제외
                bool isReadyToggle = false;
                if (readyStateToggles != null)
                {
                    for (int j = 0; j < readyStateToggles.Length; j++)
                    {
                        if (readyStateToggles[j] == tgl) { isReadyToggle = true; break; }
                    }
                }
                if (isReadyToggle) continue;

                string searchKey = tgl.name.ToLowerInvariant();
                TMP_Text label = tgl.GetComponentInChildren<TMP_Text>(true);
                if (label != null) searchKey += label.text.ToLowerInvariant();

                if (tankerTgl == null && ContainsAny(searchKey, TankerKeywords))    { tankerTgl    = tgl; continue; }
                if (dealerTgl == null && ContainsAny(searchKey, DealerKeywords))    { dealerTgl    = tgl; continue; }
                if (supporterTgl == null && ContainsAny(searchKey, SupporterKeywords)) { supporterTgl = tgl; }
            }

            if (tankerTgl == null && dealerTgl == null && supporterTgl == null)
            {
                return null;
            }

            return new Toggle[] { tankerTgl, dealerTgl, supporterTgl };
        }

        private static bool ContainsAny(string source, string[] keywords)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                if (source.Contains(keywords[i])) return true;
            }
            return false;
        }


        private int CompareLobbySlotOrder(Transform left, Transform right)
        {
            return ExtractLobbySlotOrder(left).CompareTo(ExtractLobbySlotOrder(right));
        }

        private int ExtractLobbySlotOrder(Transform target)
        {
            string hierarchyPath = GetHierarchyPath(target);

            if (hierarchyPath.Contains("Team_1"))
            {
                return 1;
            }

            if (hierarchyPath.Contains("Team_2"))
            {
                return 2;
            }

            if (hierarchyPath.Contains("Team_3"))
            {
                return 3;
            }

            return int.MaxValue;
        }

        private string GetHierarchyPath(Transform target)
        {
            if (target == null)
            {
                return string.Empty;
            }

            string path = target.name;
            Transform current = target.parent;
            while (current != null)
            {
                path = $"{current.name}/{path}";
                current = current.parent;
            }

            return path;
        }

        private bool SetJoinPanelActive(bool isActive)
        {
            ResolveJoinUiReferences();

            if (lobbyManager == null || lobbyManager.JoinPanel == null)
            {
                return false;
            }

            if (isActive)
            {
                lobbyManager.OpenJoinGamePanel();
            }
            else
            {
                lobbyManager.CloseJoinGamePanel();
            }

            return true;
        }

        private bool IsJoinPanelActive()
        {
            ResolveJoinUiReferences();
            return lobbyManager != null && lobbyManager.JoinPanel != null && lobbyManager.JoinPanel.activeInHierarchy;
        }

        private void SetJoinInteractable(bool isInteractable)
        {
            if (joinCodeInput != null)
            {
                joinCodeInput.interactable = isInteractable;
            }

            if (joinConfirmButton != null)
            {
                joinConfirmButton.interactable = isInteractable;
            }

            if (joinCancelButton != null)
            {
                joinCancelButton.interactable = isInteractable;
            }
        }

        private void SetJoinStatus(string message)
        {
            if (joinStatusText != null)
            {
                joinStatusText.text = message;
            }
        }

        private void SetLobbyConnectionWaiting(bool isWaiting)
        {
            isWaitingForLobbyConnection = isWaiting;

            if (lobbyManager == null)
            {
                lobbyManager = FindFirstObjectByType<LobbyManager>(FindObjectsInactive.Include);
            }

            if (isWaiting)
            {
                // 접속 완료 전에는 선택 화면 이미지만 보여주고 버튼 입력은 잠근다.
                lobbyManager?.ShowChooseCharacterLoadingView();
            }

            SetChooseCharacterButtonsInteractable(!isWaiting);
            RefreshCharacterButtonStates(CoopSessionManager.Instance);
        }

        private bool CanUseLobbyInput()
        {
            return !isWaitingForLobbyConnection && IsLocalPlayerSlotReady(CoopSessionManager.Instance);
        }

        private bool IsLocalPlayerSlotReady(CoopSessionManager manager)
        {
            if (manager == null || NetworkManager.Singleton == null || manager.Players == null)
            {
                return false;
            }

            ulong localClientId = NetworkManager.Singleton.LocalClientId;
            for (int i = 0; i < manager.Players.Count; i++)
            {
                if (manager.Players[i].ClientId == localClientId)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetChooseCharacterButtonsInteractable(bool isInteractable)
        {
            if (lobbyManager == null || lobbyManager.ChooseCharacterPanelObject == null)
            {
                return;
            }

            Selectable[] selectables = lobbyManager.ChooseCharacterPanelObject.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                Selectable selectable = selectables[i];
                if (selectable == null)
                {
                    continue;
                }

                selectable.interactable = isInteractable && !IsReadyStateDisplayToggle(selectable);
            }
        }

        private bool IsReadyStateDisplayToggle(Selectable selectable)
        {
            Toggle toggle = selectable as Toggle;
            if (toggle == null || readyStateToggles == null)
            {
                return false;
            }

            for (int i = 0; i < readyStateToggles.Length; i++)
            {
                if (readyStateToggles[i] == toggle)
                {
                    return true;
                }
            }

            return false;
        }

        private Button FindButtonByKeywords(Button[] buttons, params string[] keywords)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                Button button = buttons[i];
                if (button == null)
                {
                    continue;
                }

                string searchTarget = button.name.ToLowerInvariant();
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    searchTarget += label.text.ToLowerInvariant();
                }

                for (int keywordIndex = 0; keywordIndex < keywords.Length; keywordIndex++)
                {
                    if (searchTarget.Contains(keywords[keywordIndex].ToLowerInvariant()))
                    {
                        return button;
                    }
                }
            }

            return null;
        }
    }
}
