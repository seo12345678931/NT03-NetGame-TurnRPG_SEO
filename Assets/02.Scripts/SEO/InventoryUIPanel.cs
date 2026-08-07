using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.UI
{
    /// <summary>
    /// ?Œëª¨???¸ë²¤? ë¦¬ UI ?¨ë„ (5ì¹?ê³ ì •).
    ///
    /// [???°ê²° ë°©ë²• ??Inspector]
    ///   Action Panel   : ActionPanel GameObject ?œë˜ê·?
    ///   Switch Button  : SwitchButton GameObject ?œë˜ê·?
    ///   Slot Buttons   : 5ê°??¬ë¡¯ ë²„íŠ¼ ?œë˜ê·?
    ///   Icons          : 5ê°??„ì´ì½?Image ?œë˜ê·?
    ///
    /// [ì´ˆê¸°????BattleSceneSpawner ?ëŠ” ë¡œì»¬ ìºë¦­???¸íŒ… ??
    ///   inventoryUIPanel.SetActiveCharacter(battleUnit.characterRuntimeData);
    ///
    /// [?™ì‘]
    ///   - ê¸°ë³¸: ActionPanel ?œì‹œ, InventoryPanel ?¨ê?
    ///   - SwitchButton ?´ë¦­: ActionPanel ??InventoryPanel ? ê?
    ///   - ?Œëª¨???ë“ ?? ?´ë‹¹ ìºë¦­?°ì˜ ?¬ë¡¯ ?ë™ ê°±ì‹ 
    ///   - ?¬ë¡¯ ?´ë¦­: TurnManager.SelectItemFromInventory(slotIndex) ?¸ì¶œ
    /// </summary>
    public class InventoryUIPanel : MonoBehaviour
    {
        [Header("?¨ë„ ì°¸ì¡°")]
        // actionPanelê³?switchButton ?„ë“œ??UIToggleButton?¼ë¡œ ?´ê??˜ì–´ ?œê±°??

        [Header("?„ì´???¬ë¡¯ (5ì¹?ê³ ì •)")]
        public Button[] slotButtons;      // ?¸ë²¤? ë¦¬ ?¬ë¡¯ ë²„íŠ¼ 5ê°?
        public Image[]  icons;            // ?¬ë¡¯ ?„ì´ì½??´ë?ì§€ 5ê°?
        public TextMeshProUGUI[] names_txt;         // ?„ì´???´ë¦„ 5ê°?
        public TextMeshProUGUI[] descriptions_txt;  // ?„ì´???¤ëª… 5ê°?

        private CharacterRuntimeData activeCharacter;
        private bool slotListenersBound;

        // -----------------------------------------------------------------------
        // ?ëª…ì£¼ê¸°
        // -----------------------------------------------------------------------

        private void Awake()
        {
            BindSlotButtons();
        }

        private void Start()
        {
            // ?œì‘ ???¸ë²¤? ë¦¬ ?¨ë„ ?¨ê? (TurnManagerê°€ actionPanel??ê´€ë¦?
        }

        private void OnEnable()
        {
            BindSlotButtons();
            InventoryManager.OnPersonalItemAdded   += HandleInventoryChanged;
            InventoryManager.OnPersonalItemRemoved += HandleInventoryChanged;
            InventoryManager.OnPersonalItemUsed    += HandleItemUsed;
            RefreshUI();
        }

        private void OnDisable()
        {
            InventoryManager.OnPersonalItemAdded   -= HandleInventoryChanged;
            InventoryManager.OnPersonalItemRemoved -= HandleInventoryChanged;
            InventoryManager.OnPersonalItemUsed    -= HandleItemUsed;
        }

        // -----------------------------------------------------------------------
        // ê³µê°œ API
        // -----------------------------------------------------------------------

        /// <summary>
        /// ???´ë¼?´ì–¸?¸ê? ì¡°ì¢…?˜ëŠ” ìºë¦­?°ë? ?¤ì •?©ë‹ˆ??
        /// BattleSceneSpawner ?ëŠ” ì´ˆê¸°???œì ????ë²??¸ì¶œ?˜ì„¸??
        /// </summary>
        public void SetActiveCharacter(CharacterRuntimeData character)
        {
            activeCharacter = character;
            RefreshUI();
        }

        // -----------------------------------------------------------------------
        // ?´ë²¤???¸ë“¤??
        // -----------------------------------------------------------------------

        private void HandleInventoryChanged(CharacterRuntimeData character, ItemRuntimeData item)
        {
            if (!IsMyCharacter(character)) return;
            RefreshUI();
        }

        private void HandleItemUsed(CharacterRuntimeData character, ItemRuntimeData item, BattleUnit target)
        {
            if (!IsMyCharacter(character)) return;
            RefreshUI();
        }

        // -----------------------------------------------------------------------
        // UI ë¡œì§
        // -----------------------------------------------------------------------



        private void BindSlotButtons()
        {
            if (slotListenersBound || slotButtons == null)
            {
                return;
            }

            for (int i = 0; i < slotButtons.Length; i++)
            {
                Button button = slotButtons[i];
                if (button == null)
                {
                    continue;
                }

                int slotIndex = i;
                button.onClick.AddListener(() => OnSlotButtonClicked(slotIndex));
            }

            slotListenersBound = true;
        }

        public void OnSlotButtonClicked(int slotIndex)
        {
            TurnManager tm = TurnManager.FindObjectOfType<TurnManager>();
            if (tm == null)
            {
                Debug.LogWarning("[InventoryUIPanel] TurnManagerë¥?ì°¾ì„ ???†ìŠµ?ˆë‹¤.");
                return;
            }

            tm.SelectItemFromInventory(slotIndex);

            // ?„ì´??? íƒ ???¨ë„ ?«ê¸°
            gameObject.SetActive(false);
        }

        private void RefreshUI()
        {
            IReadOnlyList<ItemRuntimeData> items =
                (activeCharacter != null && InventoryManager.Inst != null)
                    ? InventoryManager.Inst.GetPersonalItems(activeCharacter)
                    : new List<ItemRuntimeData>();

            for (int i = 0; i < slotButtons.Length; i++)
            {
                bool hasItem = i < items.Count && items[i] != null && items[i].count > 0;

                // ?„ì´ì½?ê°±ì‹ 
                if (icons != null && i < icons.Length && icons[i] != null)
                {
                    Sprite icon = hasItem ? items[i].originData?.iconSprite : null;
                    icons[i].sprite  = icon;
                    icons[i].enabled = icon != null;
                }
                
                // ?„ì´???´ë¦„ ê°±ì‹ 
                if (names_txt != null && i < names_txt.Length && names_txt[i] != null)
                {
                    names_txt[i].text = hasItem && items[i].originData != null
                        ? items[i].originData.itemName
                        : string.Empty;
                }

                // ?„ì´???¤ëª… ê°±ì‹ 
                if (descriptions_txt != null && i < descriptions_txt.Length && descriptions_txt[i] != null)
                {
                    descriptions_txt[i].text = hasItem && items[i].originData != null
                        ? items[i].originData.description
                        : string.Empty;
                }

                // ë²„íŠ¼ ?œì„±??
                if (slotButtons[i] != null)
                    slotButtons[i].interactable = hasItem;
            }
        }

        private bool IsMyCharacter(CharacterRuntimeData character)
        {
            return activeCharacter != null
                && character != null
                && activeCharacter.characterId == character.characterId;
        }
    }
}
