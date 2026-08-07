using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UI_ItemUpgradeButton : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI infoText;

    private ItemRuntimeData itemData;
    private Action<ItemRuntimeData> onClicked;

    public void Setup(ItemRuntimeData data, Action<ItemRuntimeData> clickedCallback)
    {
        itemData = data;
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
        if (itemData == null)
            return;

        ItemDataSO originData = itemData.originData;

        if (iconImage != null)
        {
            iconImage.sprite = originData != null ? originData.iconSprite : null;
            iconImage.enabled = originData != null && originData.iconSprite != null;
        }

        if (nameText != null)
        {
            nameText.text = $"{itemData.itemName} +{itemData.upgradeLevel}";
        }

        if (infoText != null)
        {
            int currentValue = itemData.GetCurrentValue();
            int nextValue = currentValue;

            if (originData != null)
            {
                nextValue = currentValue + originData.valuePerUpgrade;
            }

            infoText.text = $"현재 효과: {currentValue} → 강화 후: {nextValue}";
        }
    }

    private void HandleClick()
    {
        onClicked?.Invoke(itemData);
    }
}