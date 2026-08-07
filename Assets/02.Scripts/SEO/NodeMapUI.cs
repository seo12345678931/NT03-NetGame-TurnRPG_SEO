using System;
using TMPro;
using TurnRPG.Network;
using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.UI
{
    public class NodeMapUI : MonoBehaviour
    {
        [Serializable]
        public class PlayerTeamSlot
        {
            public GameObject root;
            public TextMeshProUGUI userNameText;
            public TextMeshProUGUI hpText;
            public TextMeshProUGUI damageText;
            public TextMeshProUGUI armorText;
            public TextMeshProUGUI speedText;
            public Image characterIcon;
            public Slider hpSlider;
            public Image hpFillImage;
        }

        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject playerTeamsPanel;
        [SerializeField] private Toggle Collapse_Expand_Toggle;
        [SerializeField] private TextMeshProUGUI goldText;
        [SerializeField] private PlayerTeamSlot[] playerTeamSlots;
        [SerializeField] private string emptySlotName = "대기중";
        [SerializeField] private string emptyValueText = "-";

        private RectTransform playerTeamsPanelRectTransform;
        private Vector2 playerTeamsPanelOriginalPosition;
        private float nextRefreshTime;

        private void Start()
        {
            settingsPanel.SetActive(false);
            playerTeamsPanel.SetActive(true);

            playerTeamsPanelRectTransform = playerTeamsPanel.GetComponent<RectTransform>();

            if (playerTeamsPanelRectTransform != null)
            {
                playerTeamsPanelOriginalPosition = playerTeamsPanelRectTransform.anchoredPosition;
            }

            RefreshPlayerTeamData();
        }

        private void OnEnable()
        {
            if (CoopSessionManager.Instance != null)
            {
                CoopSessionManager.Instance.LobbyStateChanged += RefreshPlayerTeamData;
                CoopSessionManager.Instance.PartyStateChanged += RefreshPlayerTeamData;
            }
        }

        private void OnDisable()
        {
            if (CoopSessionManager.Instance != null)
            {
                CoopSessionManager.Instance.LobbyStateChanged -= RefreshPlayerTeamData;
                CoopSessionManager.Instance.PartyStateChanged -= RefreshPlayerTeamData;
            }
        }

        private void Update()
        {
            UpdatePlayerTeamsPanelPosition();

            if (Time.unscaledTime >= nextRefreshTime)
            {
                nextRefreshTime = Time.unscaledTime + 0.25f;
                RefreshPlayerTeamData();
                RefreshGoldText();
            }
        }

        private void UpdatePlayerTeamsPanelPosition()
        {
            if (playerTeamsPanelRectTransform == null || Collapse_Expand_Toggle == null)
            {
                return;
            }

            if (Collapse_Expand_Toggle.isOn)
            {
                playerTeamsPanelRectTransform.anchoredPosition = new Vector2(playerTeamsPanelOriginalPosition.x, -240f);
            }
            else
            {
                playerTeamsPanelRectTransform.anchoredPosition = playerTeamsPanelOriginalPosition;
            }
        }

        private void RefreshPlayerTeamData()
        {
            if (playerTeamSlots == null || playerTeamSlots.Length == 0)
            {
                return;
            }

            PartyRuntimeData partyData = GameRuntime.Inst != null ? GameRuntime.Inst.partyData : null;
            int activeMemberCount = partyData != null ? partyData.members.Count : 0;
            for (int i = 0; i < playerTeamSlots.Length; i++)
            {
                bool hasActiveMember = i < activeMemberCount;
                SetSlotActive(playerTeamSlots[i], hasActiveMember);

                CharacterRuntimeData characterData = hasActiveMember ? partyData.members[i] : null;
                ApplySlotData(playerTeamSlots[i], characterData);
            }
        }

        private void ApplySlotData(PlayerTeamSlot slot, CharacterRuntimeData characterData)
        {
            if (slot == null)
            {
                return;
            }

            if (characterData == null)
            {
                SetText(slot.userNameText, emptySlotName);
                SetText(slot.hpText, emptyValueText);
                SetText(slot.damageText, emptyValueText);
                SetText(slot.armorText, emptyValueText);
                SetText(slot.speedText, emptyValueText);
                SetHpFill(slot, 0f);

                if (slot.characterIcon != null)
                {
                    slot.characterIcon.enabled = false;
                }

                return;
            }

            SetText(slot.userNameText, ResolvePlayerName(characterData));
            SetText(slot.hpText, $"{characterData.currentHp}/{characterData.maxHp}");
            SetText(slot.damageText, characterData.attackPower.ToString());
            SetText(slot.armorText, characterData.defensePower.ToString());
            SetText(slot.speedText, characterData.speed.ToString());
            SetHpFill(slot, characterData.maxHp > 0 ? (float)characterData.currentHp / characterData.maxHp : 0f);

            if (slot.characterIcon != null)
            {
                Sprite characterIconSprite = characterData.originData != null ? characterData.originData.characterIconSprite : null;
                if (characterIconSprite != null)
                {
                    slot.characterIcon.sprite = characterIconSprite;
                }
                
                // 캐릭터가 있는 슬롯은 기존 프리팹 아이콘이라도 보이게 유지한다.
                slot.characterIcon.enabled = slot.characterIcon.sprite != null;
                slot.characterIcon.preserveAspect = true;
            }
        }

        private string ResolvePlayerName(CharacterRuntimeData characterData)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager != null && manager.Players != null)
            {
                string runtimeRoleName = characterData.role.ToString();
                for (int i = 0; i < manager.Players.Count; i++)
                {
                    PlayerSlotState player = manager.Players[i];
                    if (player.Role.ToString() != runtimeRoleName)
                    {
                        continue;
                    }

                    string displayName = player.DisplayName.ToString();
                    if (!string.IsNullOrWhiteSpace(displayName))
                    {
                        return displayName;
                    }
                }
            }

            return string.IsNullOrWhiteSpace(characterData.characterName) ? emptySlotName : characterData.characterName;
        }

        private void SetHpFill(PlayerTeamSlot slot, float normalizedValue)
        {
            float clampedValue = Mathf.Clamp01(normalizedValue);

            if (slot.hpSlider != null)
            {
                slot.hpSlider.normalizedValue = clampedValue;
            }

            if (slot.hpFillImage != null)
            {
                // HP 이미지 타입에 맞춰 체력바를 갱신한다.
                if (slot.hpFillImage.type == Image.Type.Filled)
                {
                    slot.hpFillImage.fillAmount = clampedValue;
                }
                else
                {
                    Vector3 scale = slot.hpFillImage.rectTransform.localScale;
                    slot.hpFillImage.rectTransform.localScale = new Vector3(clampedValue, scale.y, scale.z);
                }
            }
        }

        private void SetSlotActive(PlayerTeamSlot slot, bool isActive)
        {
            if (slot?.root == null || slot.root.activeSelf == isActive)
            {
                return;
            }

            // 실제 플레이 인원 수만큼 Team 슬롯을 표시한다.
            slot.root.SetActive(isActive);
        }

        private void SetText(TextMeshProUGUI text, string value)
        {
            if (text != null)
            {
                text.text = value;
            }
        }
        
        private void RefreshGoldText()
        {
            if (goldText == null)
                return;

            int gold = 0;

            if (GameRuntime.Inst != null && GameRuntime.Inst.currencyData != null)
            {
                gold = GameRuntime.Inst.currencyData.gold;
            }

            goldText.text = $"{gold}";
        }
    }
}
