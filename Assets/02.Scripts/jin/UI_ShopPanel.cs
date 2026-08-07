using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.UI
{
    public class UI_ShopPanel : MonoBehaviour
    {
        [Header("Root")] [SerializeField] private GameObject root;

        [Header("UI")] [SerializeField] private TextMeshProUGUI shopNameText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI goldText;
        [SerializeField] private Transform itemButtonParent;
        [SerializeField] private UI_ShopItemButton itemButtonPrefab;
        [SerializeField] private Button closeButton;

        private ShopDataSO currentShopData;
        private Action onClosed;
        private Func<ShopItemDataSO, bool> networkBuyHandler;

        private void Awake()
        {
            Hide();

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }
        }

        public void Show(ShopDataSO shopData, Action closedCallback)
        {
            Show(shopData, closedCallback, null);
        }

        public void Show(ShopDataSO shopData, Action closedCallback, Func<ShopItemDataSO, bool> buyHandler)
        {
            currentShopData = shopData;
            onClosed = closedCallback;
            networkBuyHandler = buyHandler;

            if (root != null)
                root.SetActive(true);
            else
                gameObject.SetActive(true);

            Refresh();
        }

        public void Hide()
        {
            networkBuyHandler = null;
            if (root != null)
                root.SetActive(false);
            else
                gameObject.SetActive(false);
        }

        public void Refresh()
        {
            ClearButtons();
            RefreshGoldText();

            if (currentShopData == null)
            {
                Debug.Log("상점 데이터가 없습니다.");
                return;
            }

            if (shopNameText != null)
                shopNameText.text = currentShopData.shopName;

            if (descriptionText != null)
                descriptionText.text = currentShopData.description;

            if (currentShopData.shopItems == null || currentShopData.shopItems.Length == 0)
            {
                Debug.Log("판매 중인 아이템이 없습니다.");
                return;
            }

            for (int i = 0; i < currentShopData.shopItems.Length; i++)
            {
                ShopItemDataSO shopItemData = currentShopData.shopItems[i];

                if (shopItemData == null)
                    continue;

                UI_ShopItemButton button = Instantiate(itemButtonPrefab, itemButtonParent);
                button.Setup(shopItemData, HandleBuyClicked);
            }
        }

        private void HandleBuyClicked(ShopItemDataSO shopItemData)
        {
            if (shopItemData == null || shopItemData.itemData == null)
            {
                Debug.LogWarning("[UI_ShopPanel] 구매할 아이템 데이터가 없습니다.");
                return;
            }

            if (!shopItemData.infiniteStock && shopItemData.stock <= 0)
            {
                Debug.Log("[UI_ShopPanel] 품절된 상품입니다.");
                Refresh();
                return;
            }

            GameRuntime runtime = GameRuntime.Inst;

            if (runtime == null)
            {
                Debug.LogWarning("[UI_ShopPanel] GameRuntime이 없습니다.");
                return;
            }

            if (runtime.currencyData == null)
                runtime.currencyData = new CurrencyRuntimeData();

            if (InventoryManager.Inst == null)
            {
                Debug.LogWarning("[UI_ShopPanel] InventoryManager가 없습니다.");
                return;
            }

            CharacterRuntimeData buyer = GetDefaultBuyer(runtime);
            if (buyer == null)
            {
                Debug.LogWarning("[UI_ShopPanel] 구매 아이템을 받을 캐릭터가 없습니다.");
                return;
            }

            if (networkBuyHandler != null && networkBuyHandler(shopItemData))
            {
                RefreshGoldText();
                return;
            }

            if (!runtime.currencyData.TrySpendGold(shopItemData.price))
            {
                Debug.Log("[UI_ShopPanel] 골드가 부족합니다.");
                RefreshGoldText();
                return;
            }

            if (shopItemData.itemData.itemType == ItemType.Relic)
            {
                InventoryManager.Inst.AddRelic(shopItemData.itemData, buyer);
            }
            else
            {
                InventoryManager.Inst.AddToPersonalInventory(shopItemData.itemData, buyer, 1);
            }

            if (!shopItemData.infiniteStock)
            {
                shopItemData.stock = Mathf.Max(0, shopItemData.stock - 1);
            }

            Debug.Log($"[UI_ShopPanel] 아이템 구매 완료 - {shopItemData.itemData.itemName}, Price: {shopItemData.price}");

            Refresh();
        }

        private CharacterRuntimeData GetDefaultBuyer(GameRuntime runtime)
        {
            PartyRuntimeData party = runtime != null ? runtime.partyData : null;
            if (party == null || party.members == null || party.members.Count == 0)
            {
                return null;
            }

            return party.members[0];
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
}
