using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UI_ItemUpgradePanel : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject root;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private Transform itemButtonParent;
    [SerializeField] private UI_ItemUpgradeButton itemButtonPrefab;
    [SerializeField] private Button closeButton;

    private Action<ItemRuntimeData> onItemSelected;
    private Action onClosed;
    private Func<CharacterRuntimeData, bool> memberFilter;

    private void Awake()
    {
        Hide();

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(Close);
        }
    }

    public void Show(Action<ItemRuntimeData> selectedCallback, Action closedCallback)
    {
        Show(selectedCallback, closedCallback, null);
    }

    public void Show(Action<ItemRuntimeData> selectedCallback, Action closedCallback, Func<CharacterRuntimeData, bool> filter)
    {
        onItemSelected = selectedCallback;
        onClosed = closedCallback;
        memberFilter = filter;

        if (root != null)
            root.SetActive(true);
        else
            gameObject.SetActive(true);

        if (titleText != null)
            titleText.text = "강화할 아이템 선택";

        RefreshItems();
    }

    public void Hide()
    {
        memberFilter = null;

        if (root != null)
            root.SetActive(false);
        else
            gameObject.SetActive(false);
    }

    private void RefreshItems()
    {
        ClearButtons();

        PartyRuntimeData party = GameRuntime.Inst != null ? GameRuntime.Inst.partyData : null;

        if (party == null || party.members.Count == 0)
        {
            Debug.Log("[UI_ItemUpgradePanel] 파티 데이터가 없습니다.");
            return;
        }

        // 파티 전체 멤버의 유물 + 개인 인벤토리에서 업그레이드 가능한 아이템 수집
        List<ItemRuntimeData> upgradeableItems = new List<ItemRuntimeData>();
        foreach (CharacterRuntimeData member in party.members)
        {
            if (memberFilter != null && !memberFilter(member))
            {
                continue;
            }

            foreach (ItemRuntimeData relic in member.relics)
            {
                if (relic != null && relic.CanUpgrade())
                    upgradeableItems.Add(relic);
            }
            if (member.personalInventory != null)
                upgradeableItems.AddRange(member.personalInventory.GetUpgradeableItems());
        }

        if (upgradeableItems.Count == 0)
        {
            Debug.Log("[UI_ItemUpgradePanel] 강화 가능한 아이템이 없습니다.");
            return;
        }

        for (int i = 0; i < upgradeableItems.Count; i++)
        {
            UI_ItemUpgradeButton button = Instantiate(itemButtonPrefab, itemButtonParent);
            button.Setup(upgradeableItems[i], HandleItemSelected);
        }
    }

    private void HandleItemSelected(ItemRuntimeData itemData)
    {
        onItemSelected?.Invoke(itemData);
    }

    private void Close()
    {
        Hide();
        onClosed?.Invoke();
    }

    private void ClearButtons()
    {
        if (itemButtonParent == null)
            return;

        for (int i = itemButtonParent.childCount - 1; i >= 0; i--)
        {
            Destroy(itemButtonParent.GetChild(i).gameObject);
        }
    }
}
