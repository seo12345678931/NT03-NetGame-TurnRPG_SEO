using System;
using System.Collections.Generic;
using TMPro;
using TurnRPG.Network;
using TurnRPG.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

using NetCharacterRole = TurnRPG.Network.CharacterRole;

public class UI_EventPanel : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject root;

    [Header("UI")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI descriptionText;

    [Header("Choice")]
    [SerializeField] private Transform choiceButtonParent;
    [SerializeField] private UI_EventChoiceButton choiceButtonPrefab;

    [Header("Result")]
    [SerializeField] private Button continueButton;
    [SerializeField] private TextMeshProUGUI continueButtonText;

    [Header("Item Upgrade")]
    [SerializeField] private UI_ItemUpgradePanel itemUpgradePanel;

    [Header("Shop")]
    [SerializeField] private UI_ShopPanel shopPanel;

    private EventDataSO currentEventData;
    private EventDataSO pendingNextEventData;
    private Action onEventFinished;
    private EventChoiceData pendingChoiceAfterItemUpgrade;
    private NetCharacterRole pendingNetworkUpgradeRole = NetCharacterRole.None;
    private string pendingNetworkUpgradeItemId = string.Empty;
    private NetCharacterRole pendingNetworkShopRole = NetCharacterRole.None;
    private string pendingNetworkShopItemId = string.Empty;
    private int pendingNetworkShopPrice;
    private ShopItemDataSO pendingNetworkShopItemData;
    private readonly List<UI_EventChoiceButton> choiceButtons = new List<UI_EventChoiceButton>();
    private readonly Dictionary<ulong, int> networkChoiceVotes = new Dictionary<ulong, int>();

    private void Awake()
    {
        Hide();

        if (continueButton != null)
        {
            continueButton.onClick.RemoveAllListeners();
            continueButton.onClick.AddListener(HandleContinueButton);
            continueButton.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        SubscribeNetworkEvents();
    }

    private void OnDisable()
    {
        UnsubscribeNetworkEvents();
    }

    public void Show(EventDataSO eventData, Action finishedCallback)
    {
        currentEventData = eventData;
        pendingNextEventData = null;
        networkChoiceVotes.Clear();
        onEventFinished = finishedCallback;

        if (currentEventData == null)
        {
            Debug.LogWarning("[UI_EventPanel] EventData is null.");
            return;
        }

        if (root != null)
            root.SetActive(true);
        else
            gameObject.SetActive(true);

        if (continueButton != null)
            continueButton.gameObject.SetActive(false);

        ApplyEventVisual();
        CreateChoiceButtons();
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
        else
            gameObject.SetActive(false);
    }

    private void ApplyEventVisual()
    {
        if (titleText != null)
            titleText.text = currentEventData.eventTitle;

        if (descriptionText != null)
            descriptionText.text = currentEventData.eventDescription;

        if (backgroundImage != null)
        {
            backgroundImage.sprite = currentEventData.backgroundImage;
            backgroundImage.enabled = currentEventData.backgroundImage != null;
        }
    }

    private void CreateChoiceButtons()
    {
        ClearChoiceButtons();
        choiceButtons.Clear();
        networkChoiceVotes.Clear();

        if (choiceButtonParent == null || choiceButtonPrefab == null)
        {
            Debug.LogWarning("[UI_EventPanel] Choice button references are missing.");
            return;
        }

        if (currentEventData.choices == null)
            return;

        foreach (EventChoiceData choice in currentEventData.choices)
        {
            UI_EventChoiceButton button = Instantiate(choiceButtonPrefab, choiceButtonParent);
            button.Setup(choice, OnChoiceSelected);
            choiceButtons.Add(button);
        }

        RefreshChoiceVoteIndicators();
    }

    private void ClearChoiceButtons()
    {
        if (choiceButtonParent == null)
            return;

        for (int i = choiceButtonParent.childCount - 1; i >= 0; i--)
        {
            Destroy(choiceButtonParent.GetChild(i).gameObject);
        }
    }

    private void OnChoiceSelected(EventChoiceData choice)
    {
        if (choice == null)
            return;

        if (TrySubmitNetworkChoiceVote(choice))
        {
            return;
        }

        if (!CanControlNetworkEventFlow())
        {
            Debug.Log("[UI_EventPanel] 클라이언트는 이벤트 진행을 직접 변경하지 않습니다.");
            return;
        }

        Debug.Log($"[UI_EventPanel] Choice selected: {choice.choiceText}");

        EventResultApplier.Apply(choice);

        ClearChoiceButtons();
        if (choice.resultType == EventResultType.StartBattle
            || (choice.resultType == EventResultType.StartBossBattle && HasBossEncounterData(choice)))
        {
            return;
        }
        if (choice.resultType == EventResultType.OpenItemUpgradePanel)
        {
            OpenItemUpgradePanel(choice);
            return;
        }
        if (choice.resultType == EventResultType.OpenShop)
        {
            OpenShopPanel(choice);
            return;
        }
        EventDataSO nextEventData = choice.ResolveNextEvent(BuildNextEventSeed(choice));
        if (nextEventData != null)
        {
            pendingNextEventData = nextEventData;

            if (choice.showResultBeforeNextEvent && descriptionText != null && !string.IsNullOrEmpty(choice.resultText))
            {
                descriptionText.text = choice.resultText;
                ShowContinueButton("다음");
            }
            else
            {
                if (!TryAdvanceNetworkEvent(nextEventData))
                {
                    ShowNextEvent();
                }
            }

            return;
        }

        if (descriptionText != null && !string.IsNullOrEmpty(choice.resultText))
            descriptionText.text = choice.resultText;

        if (choice.returnToMapAfterSelect)
        {
            ShowContinueButton("계속");
        }
        else if (choice.closeEventAfterSelect)
        {
            Hide();
        }
    }

    private void ShowContinueButton(string text)
    {
        if (continueButtonText != null)
            continueButtonText.text = text;

        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(true);
            continueButton.interactable = true;
        }
    }

    private void HandleContinueButton()
    {
        // 다음/계속 버튼은 투표 없이 누른 클라이언트가 바로 서버 진행 요청을 보낸다.
        ExecuteContinueLogic();
    }

    private bool TrySubmitNetworkContinueVote()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned || manager.Phase.Value != SessionPhase.Event)
        {
            return false;
        }

        manager.SubmitEventContinue();
        return true;
    }

    private void HandleNetworkEventContinueResolved()
    {
        ExecuteContinueLogic();
    }

    private void ExecuteContinueLogic()
    {
        if (continueButton != null)
            continueButton.interactable = true;

        if (pendingNextEventData != null)
        {
            if (!TryAdvanceNetworkEvent(pendingNextEventData))
            {
                ShowNextEvent();
            }

            return;
        }

        FinishEvent();
    }

    private void HandleNetworkEventChoiceResolved(string eventId, int choiceIndex)
    {
        if (currentEventData == null || string.IsNullOrWhiteSpace(eventId))
        {
            return;
        }

        if (!string.Equals(NormalizeEventId(currentEventData.eventId), NormalizeEventId(eventId), StringComparison.Ordinal))
        {
            return;
        }

        if (currentEventData.choices == null || choiceIndex < 0 || choiceIndex >= currentEventData.choices.Length)
        {
            Debug.LogWarning($"[UI_EventPanel] 동기화된 선택지를 적용할 수 없습니다. EventId: {eventId}, ChoiceIndex: {choiceIndex}");
            return;
        }

        ApplyResolvedChoice(currentEventData.choices[choiceIndex]);
    }

    private void HandleNetworkEventChoiceVoteChanged(string eventId, ulong clientId, int choiceIndex)
    {
        if (currentEventData == null || string.IsNullOrWhiteSpace(eventId))
        {
            return;
        }

        if (!string.Equals(NormalizeEventId(currentEventData.eventId), NormalizeEventId(eventId), StringComparison.Ordinal))
        {
            return;
        }

        networkChoiceVotes[clientId] = choiceIndex;
        RefreshChoiceVoteIndicators();
    }

    private void ShowNextEvent()
    {
        EventDataSO nextEvent = pendingNextEventData;
        pendingNextEventData = null;
        networkChoiceVotes.Clear();

        if (nextEvent == null)
        {
            FinishEvent();
            return;
        }

        currentEventData = nextEvent;

        if (continueButton != null)
            continueButton.gameObject.SetActive(false);

        ApplyEventVisual();
        CreateChoiceButtons();
    }

    private void FinishEvent()
    {
        onEventFinished?.Invoke();
    }

    private void OpenItemUpgradePanel(EventChoiceData choice)
    {
        ClearChoiceButtons();
        pendingChoiceAfterItemUpgrade = choice;

        if (descriptionText != null && !string.IsNullOrEmpty(choice.resultText))
        {
            descriptionText.text = choice.resultText;
        }

        if (itemUpgradePanel == null)
        {
            Debug.LogWarning("[UI_EventPanel] itemUpgradePanel이 연결되어 있지 않습니다.");
            ShowContinueButton("계속");
            return;
        }

        if (TryGetLocalNetworkRole(out NetCharacterRole localRole))
        {
            itemUpgradePanel.Show(
                HandleItemUpgradeSelected,
                HandleItemUpgradeClosed,
                member => member != null && member.role.ToString() == localRole.ToString());
            return;
        }

        itemUpgradePanel.Show(HandleItemUpgradeSelected, HandleItemUpgradeClosed);
    }

    private void HandleItemUpgradeSelected(ItemRuntimeData itemData)
    {
        if (TrySubmitNetworkItemUpgrade(itemData))
        {
            return;
        }

        // 아이템 강화: ItemRuntimeData 자체에 업그레이드 로직이 있음
        bool success = itemData != null && itemData.TryUpgrade(1);

        if (itemUpgradePanel != null)
        {
            itemUpgradePanel.Hide();
        }

        if (descriptionText != null)
        {
            descriptionText.text = success
                ? $"{itemData.itemName}이(가) +{itemData.upgradeLevel}로 강화되었다."
                : "아이템 강화에 실패했다.";
        }

        FinishChoiceAfterItemUpgrade();
    }

    private void HandleItemUpgradeClosed()
    {
        if (descriptionText != null)
        {
            descriptionText.text = "아이템 강화를 취소했다.";
        }

        FinishChoiceAfterItemUpgrade();
    }

    private void FinishChoiceAfterItemUpgrade()
    {
        EventChoiceData choice = pendingChoiceAfterItemUpgrade;
        pendingChoiceAfterItemUpgrade = null;
        pendingNetworkUpgradeRole = NetCharacterRole.None;
        pendingNetworkUpgradeItemId = string.Empty;

        EventDataSO nextEventData = choice != null
            ? choice.ResolveNextEvent(BuildNextEventSeed(choice))
            : null;

        if (nextEventData != null)
        {
            pendingNextEventData = nextEventData;
            ShowContinueButton("다음");
            return;
        }

        ShowContinueButton("계속");
    }
    private EventChoiceData pendingChoiceAfterShop;

    private void OpenShopPanel(EventChoiceData choice)
    {
        ClearChoiceButtons();
        pendingChoiceAfterShop = choice;

        if (descriptionText != null && !string.IsNullOrEmpty(choice.resultText))
        {
            descriptionText.text = choice.resultText;
        }

        if (shopPanel == null)
        {
            Debug.LogWarning("[UI_EventPanel] shopPanel이 연결되어 있지 않습니다.");
            ShowContinueButton("계속");
            return;
        }

        shopPanel.Show(choice.shopData, HandleShopClosed, TrySubmitNetworkShopPurchase);
    }

    private void HandleShopClosed()
    {
        EventChoiceData choice = pendingChoiceAfterShop;
        pendingChoiceAfterShop = null;
        pendingNetworkShopRole = NetCharacterRole.None;
        pendingNetworkShopItemId = string.Empty;
        pendingNetworkShopPrice = 0;

        EventDataSO nextEventData = choice != null
            ? choice.ResolveNextEvent(BuildNextEventSeed(choice))
            : null;

        if (nextEventData != null)
        {
            pendingNextEventData = nextEventData;
            ShowContinueButton("다음");
            return;
        }

        ShowContinueButton("계속");
    }

    private int BuildNextEventSeed(EventChoiceData choice)
    {
        if (choice != null && choice.nextRouteMode == EventNextRouteMode.RandomCandidate)
        {
            return UnityEngine.Random.Range(int.MinValue, int.MaxValue);
        }

        unchecked
        {
            int seed = 17;
            seed = seed * 31 + StableHash(currentEventData != null ? currentEventData.eventId : string.Empty);
            seed = seed * 31 + StableHash(choice != null ? choice.choiceText : string.Empty);
            seed = seed * 31 + (GameRuntime.Inst != null ? GameRuntime.Inst.currentNodeIndex : 0);

            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager != null)
            {
                seed = seed * 31 + manager.MapSeed.Value;
                seed = seed * 31 + manager.CurrentNodeId.Value;
            }

            return seed;
        }
    }

    private bool TrySubmitNetworkItemUpgrade(ItemRuntimeData itemData)
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned || manager.Phase.Value != SessionPhase.Event)
        {
            return false;
        }

        if (itemData == null || string.IsNullOrWhiteSpace(itemData.itemId))
        {
            Debug.LogWarning("[UI_EventPanel] 강화할 아이템 데이터가 없습니다.");
            return true;
        }

        if (!TryGetLocalNetworkRole(out NetCharacterRole localRole))
        {
            Debug.LogWarning("[UI_EventPanel] 로컬 플레이어 역할을 찾지 못해 아이템 강화를 요청할 수 없습니다.");
            return true;
        }

        pendingNetworkUpgradeRole = localRole;
        pendingNetworkUpgradeItemId = itemData.itemId;

        if (itemUpgradePanel != null)
        {
            itemUpgradePanel.Hide();
        }

        if (descriptionText != null)
        {
            descriptionText.text = "아이템 강화를 동기화하는 중...";
        }

        if (!manager.SubmitItemUpgrade(localRole, itemData.itemId))
        {
            if (descriptionText != null)
            {
                descriptionText.text = "아이템 강화 요청에 실패했다.";
            }

            FinishChoiceAfterItemUpgrade();
        }

        return true;
    }

    private bool TrySubmitNetworkShopPurchase(ShopItemDataSO shopItemData)
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned || manager.Phase.Value != SessionPhase.Event)
        {
            return false;
        }

        if (shopItemData == null || shopItemData.itemData == null || string.IsNullOrWhiteSpace(shopItemData.itemData.itemId))
        {
            Debug.LogWarning("[UI_EventPanel] 구매할 아이템 데이터가 없습니다.");
            return true;
        }

        if (!TryGetLocalNetworkRole(out NetCharacterRole localRole))
        {
            Debug.LogWarning("[UI_EventPanel] 로컬 플레이어 역할을 찾지 못해 상점 구매를 요청할 수 없습니다.");
            return true;
        }

        GameRuntime runtime = GameRuntime.EnsureInstance();
        if (runtime.currencyData == null)
        {
            runtime.currencyData = new CurrencyRuntimeData();
        }

        if (!runtime.currencyData.TrySpendGold(shopItemData.price))
        {
            if (descriptionText != null)
            {
                descriptionText.text = "골드가 부족합니다.";
            }
            return true;
        }

        pendingNetworkShopRole = localRole;
        pendingNetworkShopItemId = shopItemData.itemData.itemId;
        pendingNetworkShopPrice = shopItemData.price;
        pendingNetworkShopItemData = shopItemData;

        if (descriptionText != null)
        {
            descriptionText.text = "상점 구매를 동기화하는 중...";
        }

        if (!manager.SubmitShopPurchase(localRole, shopItemData.itemData.itemId))
        {
            runtime.currencyData.AddGold(pendingNetworkShopPrice);
            if (descriptionText != null)
            {
                descriptionText.text = "상점 구매 요청에 실패했다.";
            }
            ClearPendingNetworkShopPurchase();
        }

        return true;
    }

    private void HandleNetworkItemUpgradeApplied(NetCharacterRole ownerRole, string itemId, bool success)
    {
        if (ownerRole != pendingNetworkUpgradeRole || itemId != pendingNetworkUpgradeItemId)
        {
            return;
        }

        if (descriptionText != null)
        {
            descriptionText.text = success
                ? "아이템 강화가 완료되었다."
                : "아이템 강화에 실패했다.";
        }

        FinishChoiceAfterItemUpgrade();
    }

    private void HandleNetworkShopPurchaseApplied(NetCharacterRole ownerRole, string itemId, bool success)
    {
        if (ownerRole != pendingNetworkShopRole || itemId != pendingNetworkShopItemId)
        {
            return;
        }

        if (success)
        {
            success = ApplyPendingNetworkShopPurchase();
        }

        if (!success && GameRuntime.Inst != null && GameRuntime.Inst.currencyData != null)
        {
            // 구매 실패 시 선차감했던 개인 골드만 되돌린다.
            GameRuntime.Inst.currencyData.AddGold(pendingNetworkShopPrice);
        }

        if (shopPanel != null)
        {
            shopPanel.Refresh();
        }

        if (descriptionText != null)
        {
            descriptionText.text = success
                ? "상점 구매가 완료되었다."
                : "상점 구매에 실패했다.";
        }

        ClearPendingNetworkShopPurchase();
    }

    private bool ApplyPendingNetworkShopPurchase()
    {
        if (pendingNetworkShopItemData == null
            || pendingNetworkShopItemData.itemData == null
            || InventoryManager.Inst == null
            || !TryFindRuntimeCharacter(pendingNetworkShopRole, out CharacterRuntimeData owner))
        {
            return false;
        }

        // 서버 승인 후 구매한 클라이언트의 개인 인벤토리에만 아이템을 지급한다.
        if (pendingNetworkShopItemData.itemData.itemType == ItemType.Relic)
        {
            InventoryManager.Inst.AddRelic(pendingNetworkShopItemData.itemData, owner);
        }
        else
        {
            InventoryManager.Inst.AddToPersonalInventory(pendingNetworkShopItemData.itemData, owner, 1);
        }

        if (!pendingNetworkShopItemData.infiniteStock)
        {
            pendingNetworkShopItemData.stock = Mathf.Max(0, pendingNetworkShopItemData.stock - 1);
        }

        return true;
    }

    private bool TryFindRuntimeCharacter(NetCharacterRole role, out CharacterRuntimeData character)
    {
        character = null;
        if (role == NetCharacterRole.None || GameRuntime.Inst == null || GameRuntime.Inst.partyData == null || GameRuntime.Inst.partyData.members == null)
        {
            return false;
        }

        for (int i = 0; i < GameRuntime.Inst.partyData.members.Count; i++)
        {
            CharacterRuntimeData member = GameRuntime.Inst.partyData.members[i];
            if (member != null && member.role.ToString() == role.ToString())
            {
                character = member;
                return true;
            }
        }

        return false;
    }

    private void ClearPendingNetworkShopPurchase()
    {
        pendingNetworkShopRole = NetCharacterRole.None;
        pendingNetworkShopItemId = string.Empty;
        pendingNetworkShopPrice = 0;
        pendingNetworkShopItemData = null;
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            int hash = 23;
            if (string.IsNullOrEmpty(value))
            {
                return hash;
            }

            for (int i = 0; i < value.Length; i++)
            {
                hash = hash * 31 + value[i];
            }

            return hash;
        }
    }

    private bool TrySubmitNetworkChoiceVote(EventChoiceData choice)
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned || manager.Phase.Value != SessionPhase.Event || currentEventData == null)
        {
            return false;
        }

        int choiceIndex = FindChoiceIndex(choice);
        if (choiceIndex < 0)
        {
            Debug.LogWarning("[UI_EventPanel] 선택지 인덱스를 찾지 못했습니다.");
            return true;
        }

        manager.SubmitEventChoice(NormalizeEventId(currentEventData.eventId), choiceIndex);
        return true;
    }

    private int FindChoiceIndex(EventChoiceData choice)
    {
        if (currentEventData == null || currentEventData.choices == null || choice == null)
        {
            return -1;
        }

        for (int i = 0; i < currentEventData.choices.Length; i++)
        {
            if (ReferenceEquals(currentEventData.choices[i], choice))
            {
                return i;
            }
        }

        return -1;
    }

    private static string NormalizeEventId(string eventId)
    {
        return eventId?.Trim() ?? string.Empty;
    }

    private void ApplyResolvedChoice(EventChoiceData choice)
    {
        if (choice == null)
        {
            return;
        }

        Debug.Log($"[UI_EventPanel] 합의된 선택 적용: {choice.choiceText}");

        EventResultApplier.Apply(choice);

        ClearChoiceButtons();
        if (choice.resultType == EventResultType.StartBattle
            || (choice.resultType == EventResultType.StartBossBattle && HasBossEncounterData(choice)))
        {
            return;
        }
        if (choice.resultType == EventResultType.OpenItemUpgradePanel)
        {
            OpenItemUpgradePanel(choice);
            return;
        }
        if (choice.resultType == EventResultType.OpenShop)
        {
            OpenShopPanel(choice);
            return;
        }

        EventDataSO nextEventData = choice.ResolveNextEvent(BuildNextEventSeed(choice));
        if (nextEventData != null)
        {
            pendingNextEventData = nextEventData;

            if (choice.showResultBeforeNextEvent && descriptionText != null && !string.IsNullOrEmpty(choice.resultText))
            {
                descriptionText.text = choice.resultText;
                ShowContinueButton("다음");
            }
            else
            {
                if (!TryAdvanceNetworkEvent(nextEventData))
                {
                    ShowNextEvent();
                }
            }

            return;
        }

        if (descriptionText != null && !string.IsNullOrEmpty(choice.resultText))
            descriptionText.text = choice.resultText;

        if (choice.returnToMapAfterSelect)
        {
            ShowContinueButton("계속");
        }
        else if (choice.closeEventAfterSelect)
        {
            Hide();
        }
    }

    private void SubscribeNetworkEvents()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null)
        {
            return;
        }

        manager.EventChoiceResolved -= HandleNetworkEventChoiceResolved;
        manager.EventChoiceResolved += HandleNetworkEventChoiceResolved;
        manager.EventChoiceVoteChanged -= HandleNetworkEventChoiceVoteChanged;
        manager.EventChoiceVoteChanged += HandleNetworkEventChoiceVoteChanged;
        manager.EventContinueResolved -= HandleNetworkEventContinueResolved;
        manager.EventContinueResolved += HandleNetworkEventContinueResolved;
        manager.ItemUpgradeApplied -= HandleNetworkItemUpgradeApplied;
        manager.ItemUpgradeApplied += HandleNetworkItemUpgradeApplied;
        manager.ShopPurchaseApplied -= HandleNetworkShopPurchaseApplied;
        manager.ShopPurchaseApplied += HandleNetworkShopPurchaseApplied;
    }

    private void UnsubscribeNetworkEvents()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null)
        {
            return;
        }

        manager.EventChoiceResolved -= HandleNetworkEventChoiceResolved;
        manager.EventChoiceVoteChanged -= HandleNetworkEventChoiceVoteChanged;
        manager.EventContinueResolved -= HandleNetworkEventContinueResolved;
        manager.ItemUpgradeApplied -= HandleNetworkItemUpgradeApplied;
        manager.ShopPurchaseApplied -= HandleNetworkShopPurchaseApplied;
    }

    private void RefreshChoiceVoteIndicators()
    {
        for (int i = 0; i < choiceButtons.Count; i++)
        {
            if (choiceButtons[i] != null)
            {
                choiceButtons[i].SetVoteIconCount(CountChoiceVotes(i));
            }
        }
    }

    private int CountChoiceVotes(int choiceIndex)
    {
        if (networkChoiceVotes.Count == 0)
        {
            return 0;
        }

        int count = 0;
        foreach (KeyValuePair<ulong, int> vote in networkChoiceVotes)
        {
            if (vote.Value == choiceIndex)
            {
                count++;
            }
        }

        return count;
    }

    // 멀티 이벤트는 호스트가 진행 기준이 되고, 클라이언트는 동기화 결과만 반영한다.
    private bool CanControlNetworkEventFlow()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned)
        {
            return true;
        }

        return manager.IsHost;
    }

    private bool TryGetLocalNetworkRole(out NetCharacterRole role)
    {
        role = NetCharacterRole.None;

        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned || NetworkManager.Singleton == null)
        {
            return false;
        }

        role = manager.GetPlayer(NetworkManager.Singleton.LocalClientId).Role;
        return role != NetCharacterRole.None;
    }

    private static bool HasBossEncounterData(EventChoiceData choice)
    {
        return choice != null
               && ((choice.bossData != null && choice.bossData.HasEncounterData)
                   || (choice.eventBattleEnemies != null && choice.eventBattleEnemies.Length > 0)
                   || (choice.eventBattleEnemyIds != null && choice.eventBattleEnemyIds.Length > 0));
    }

    private bool TryAdvanceNetworkEvent(EventDataSO nextEventData)
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned || nextEventData == null)
        {
            return false;
        }

        return manager.AdvanceEvent(nextEventData.eventId);
    }
}
