using System.Collections.Generic;
using TurnRPG.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

using NetCharacterRole = TurnRPG.Network.CharacterRole;

namespace TurnRPG.UI
{
    /// <summary>
    /// 전투 승리 후 보상 선택 UI 패널.
    ///
    /// [멀티플레이어 클릭-획득 방식]
    ///   각 플레이어가 버튼을 클릭하면 자신의 캐릭터에게 보상이 귀속됩니다.
    ///   SetLocalCharacter(characterRuntimeData) 로 이 클라이언트의 캐릭터를 설정해두세요.
    ///
    /// [TurnManager 연결]
    ///   OnBattleWin UnityEvent → OpenRewardPanel() 을 드래그 연결
    /// </summary>
    public class RewardUIPanel : MonoBehaviour
    {
        [Header("UI 연결 칸 (드래그 앤 드롭)")]
        public GameObject panelRoot;        // 보상 창 전체 끄고 켜는 용도
        public Button[] rewardButtons;      // 버튼 3개
        public TextMeshProUGUI[] titleTexts;// 제목 텍스트 3개
        public TextMeshProUGUI[] descTexts; // 설명 텍스트 3개
        public Image[] iconImages;          // 아이콘 이미지 3개

        private bool hasSelectedReward;

        /// <summary>
        /// 이 클라이언트가 조종하는 캐릭터.
        /// BattleSceneSpawner 또는 로컬 캐릭터 초기화 시점에 설정하세요.
        /// </summary>
        private CharacterRuntimeData localCharacter;

        private void OnEnable()
        {
            SubscribeRewardEvents();
        }

        private void OnDisable()
        {
            UnsubscribeRewardEvents();
        }

        private void Start()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        /// <summary>
        /// 이 클라이언트(플레이어)의 CharacterRuntimeData를 설정합니다.
        /// BattleUnit.characterRuntimeData 를 전달하면 됩니다.
        /// </summary>
        public void SetLocalCharacter(CharacterRuntimeData character)
        {
            localCharacter = character;
        }

        // TurnManager의 OnBattleWin 이벤트에 이 함수를 연결
        public void OpenRewardPanel()
        {
            hasSelectedReward = false;
            panelRoot.SetActive(true);

            SubscribeRewardEvents();

            CoopSessionManager sessionManager = CoopSessionManager.Instance;
            if (sessionManager != null && sessionManager.IsSpawned && sessionManager.RewardSelection != null)
            {
                RenderNetworkRewards(sessionManager.RewardSelection.CurrentState);
                return;
            }

            List<RewardDataSO> rewards = RewardSystemCore.Inst.RollAndGetRewards();
            RenderRewards(rewards, default);
        }

        private void RenderNetworkRewards(RewardChoicesState rewardState)
        {
            if (RewardSystemCore.Inst == null)
            {
                return;
            }

            if (!rewardState.IsActive)
            {
                for (int i = 0; i < rewardButtons.Length; i++)
                {
                    rewardButtons[i].gameObject.SetActive(false);
                }
                return;
            }

            string[] rewardIds = new string[rewardState.ChoiceCount];
            for (int i = 0; i < rewardIds.Length; i++)
            {
                rewardIds[i] = rewardState.GetRewardId(i);
            }

            List<RewardDataSO> rewards = RewardSystemCore.Inst.SetChoicesByIds(rewardIds);
            RenderRewards(rewards, rewardState);
        }

        private void RenderRewards(IReadOnlyList<RewardDataSO> rewards, RewardChoicesState rewardState)
        {
            for (int i = 0; i < rewardButtons.Length; i++)
            {
                if (i < rewards.Count)
                {
                    bool isNetworkReward = rewardState.IsActive;
                    bool isSelectedByAnyone = isNetworkReward && rewardState.GetSelectedClient(i) != RewardChoicesState.NoSelection;
                    rewardButtons[i].gameObject.SetActive(true);
                    titleTexts[i].text  = rewards[i].rewardName;
                    descTexts[i].text   = isSelectedByAnyone ? $"{rewards[i].description}\n선택됨" : rewards[i].description;
                    iconImages[i].sprite = rewards[i].iconSprite;
                    rewardButtons[i].interactable = !hasSelectedReward && !isSelectedByAnyone;

                    int buttonIndex = i; // 클로저 캡처용
                    rewardButtons[i].onClick.RemoveAllListeners();
                    rewardButtons[i].onClick.AddListener(() => OnClickRewardButton(buttonIndex));
                }
                else
                {
                    rewardButtons[i].gameObject.SetActive(false);
                }
            }
        }

        private void OnClickRewardButton(int index)
        {
            if (hasSelectedReward)
            {
                return;
            }

            CoopSessionManager sessionManager = CoopSessionManager.Instance;
            if (sessionManager != null && sessionManager.IsSpawned && sessionManager.RewardSelection != null)
            {
                if (!TryGetLocalRole(out NetCharacterRole role))
                {
                    Debug.LogWarning("[RewardUIPanel] 로컬 플레이어 역할을 찾지 못해 보상을 선택할 수 없습니다.");
                    return;
                }

                if (!sessionManager.SelectEncounterReward(index, role))
                {
                    return;
                }

                return;
            }

            hasSelectedReward = true;

            if (localCharacter == null)
            {
                localCharacter = ResolveLocalCharacter();
                if (localCharacter == null)
                {
                    Debug.LogWarning("[RewardUIPanel] localCharacter가 설정되지 않았습니다. SetLocalCharacter()를 호출하세요.");
                }
            }

            // 클릭한 플레이어의 캐릭터에게 보상 귀속
            RewardSystemCore.Inst.SelectRewardByIndex(index, localCharacter);

            panelRoot.SetActive(false);
            ReturnToMapAfterReward();
        }

        private void HandleRewardChoicesChanged()
        {
            CoopSessionManager sessionManager = CoopSessionManager.Instance;
            if (sessionManager != null && sessionManager.IsSpawned && sessionManager.RewardSelection != null && panelRoot != null && panelRoot.activeSelf)
            {
                RenderNetworkRewards(sessionManager.RewardSelection.CurrentState);
            }
        }

        private void HandleRewardGranted(int rewardIndex, string rewardId, NetCharacterRole grantedRole)
        {
            RewardDataSO reward = null;
            if (RewardSystemCore.Inst != null && RewardSystemCore.Inst.TryFindRewardById(rewardId, out RewardDataSO resolvedReward))
            {
                reward = resolvedReward;
            }

            if (reward == null)
            {
                Debug.LogWarning($"[RewardUIPanel] 선택된 보상 데이터를 찾지 못했습니다. RewardId: {rewardId}");
                return;
            }

            CharacterRuntimeData grantedCharacter = ResolveCharacterByRole(grantedRole);
            PartyRuntimeData party = GameRuntime.Inst != null ? GameRuntime.Inst.partyData : null;
            if (reward.rewardType == RewardType.GainGold
                && (!TryGetLocalRole(out NetCharacterRole rewardLocalRole) || rewardLocalRole != grantedRole))
            {
                // 골드는 각 클라이언트의 개인 자원이므로 선택한 플레이어에게만 로컬 지급한다.
                HandleRewardChoicesChanged();
                return;
            }

            RewardApplySystem.ApplyReward(reward, party, grantedCharacter);

            if (TryGetLocalRole(out NetCharacterRole localRole) && localRole == grantedRole)
            {
                hasSelectedReward = true;
                localCharacter = grantedCharacter;
            }

            HandleRewardChoicesChanged();
            Debug.Log($"[RewardUIPanel] 네트워크 보상 획득 - Index: {rewardIndex}, Reward: {reward.rewardName}, Role: {grantedRole}, Character: {(grantedCharacter != null ? grantedCharacter.characterName : "null")}");
        }

        private bool TryGetLocalRole(out NetCharacterRole role)
        {
            role = NetCharacterRole.None;
            if (CoopSessionManager.Instance == null || NetworkManager.Singleton == null)
            {
                return false;
            }

            role = CoopSessionManager.Instance.GetPlayer(NetworkManager.Singleton.LocalClientId).Role;
            return role != NetCharacterRole.None;
        }

        private CharacterRuntimeData ResolveLocalCharacter()
        {
            if (localCharacter != null)
            {
                return localCharacter;
            }

            if (!TryGetLocalRole(out NetCharacterRole role) || GameRuntime.Inst == null || GameRuntime.Inst.partyData == null || GameRuntime.Inst.partyData.members == null)
            {
                return null;
            }

            return ResolveCharacterByRole(role);
        }

        private CharacterRuntimeData ResolveCharacterByRole(NetCharacterRole role)
        {
            if (GameRuntime.Inst == null || GameRuntime.Inst.partyData == null || GameRuntime.Inst.partyData.members == null)
            {
                return null;
            }

            for (int i = 0; i < GameRuntime.Inst.partyData.members.Count; i++)
            {
                CharacterRuntimeData member = GameRuntime.Inst.partyData.members[i];
                if (member != null && member.role.ToString() == role.ToString())
                {
                    return member;
                }
            }

            return null;
        }

        private void SubscribeRewardEvents()
        {
            CoopSessionManager sessionManager = CoopSessionManager.Instance;
            if (sessionManager == null || sessionManager.RewardSelection == null)
            {
                return;
            }

            sessionManager.RewardSelection.RewardChoicesChanged -= HandleRewardChoicesChanged;
            sessionManager.RewardSelection.RewardChoicesChanged += HandleRewardChoicesChanged;
            sessionManager.RewardSelection.RewardGranted -= HandleRewardGranted;
            sessionManager.RewardSelection.RewardGranted += HandleRewardGranted;
        }

        private void UnsubscribeRewardEvents()
        {
            CoopSessionManager sessionManager = CoopSessionManager.Instance;
            if (sessionManager == null || sessionManager.RewardSelection == null)
            {
                return;
            }

            sessionManager.RewardSelection.RewardChoicesChanged -= HandleRewardChoicesChanged;
            sessionManager.RewardSelection.RewardGranted -= HandleRewardGranted;
        }

        private void ReturnToMapAfterReward()
        {
            CoopSessionManager sessionManager = CoopSessionManager.Instance;
            if (sessionManager != null && sessionManager.IsSpawned)
            {
                // 보상 선택이 끝난 뒤에만 네트워크 전투 승리 처리를 완료하고 맵으로 복귀한다.
                sessionManager.ResolveEncounterVictory();
                return;
            }

            if (GameRuntime.Inst != null && GameRuntime.Inst.hasActiveEncounter)
            {
                GameRuntime.Inst.MarkEncounterVictory();
                string returnSceneName = string.IsNullOrWhiteSpace(GameRuntime.Inst.encounterReturnSceneName)
                    ? "Map"
                    : GameRuntime.Inst.encounterReturnSceneName;
                // 싱글 전투 복귀도 검은 화면 페이드아웃 뒤에 맵을 로드한다.
                SceneFadeController.LoadSceneWithFade(returnSceneName);
            }
        }
    }
}
