using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.UI
{
    public class UI_ShopItemButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI priceText;
        [SerializeField] private TextMeshProUGUI stockText;

        private ShopItemDataSO shopItemData;
        private Action<ShopItemDataSO> onClicked;

        public void Setup(ShopItemDataSO data, Action<ShopItemDataSO> clickedCallback)
        {
            shopItemData = data;
            onClicked = clickedCallback;

            ApplyVisual();

            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(HandleClick);
            }
        }

        private void ApplyVisual()
        {
            if (shopItemData == null || shopItemData.itemData == null)
                return;

            ItemDataSO itemData = shopItemData.itemData;

            if (iconImage != null)
            {
                iconImage.sprite = itemData.iconSprite;
                iconImage.enabled = itemData.iconSprite != null;
            }

            if (nameText != null)
                nameText.text = itemData.itemName;

            if (descriptionText != null)
                descriptionText.text = itemData.description;

            if (priceText != null)
                priceText.text = $"{shopItemData.price}";

            if (stockText != null)
            {
                stockText.text = shopItemData.infiniteStock
                    ? "재고: ∞"
                    : $"재고: {shopItemData.stock}";
            }

            if (button != null)
            {
                button.interactable = shopItemData.infiniteStock || shopItemData.stock > 0;
            }
        }

        private void HandleClick()
        {
            onClicked?.Invoke(shopItemData);
        }
    }
}
