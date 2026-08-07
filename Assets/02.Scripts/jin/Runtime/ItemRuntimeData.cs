using System;
using UnityEngine;

[Serializable]
public class ItemRuntimeData
{
    public ItemDataSO originData;

    public string itemId;
    public string itemName;

    public int count;
    public int upgradeLevel;

    public ItemRuntimeData(ItemDataSO itemData, int count = 1)
    {
        originData = itemData;

        if (itemData != null)
        {
            itemId = itemData.itemId;
            itemName = itemData.itemName;
        }

        this.count = Mathf.Max(1, count);
        upgradeLevel = 0;
    }

    public int GetCurrentValue()
    {
        if (originData == null)
            return 0;

        return originData.baseValue + upgradeLevel * originData.valuePerUpgrade;
    }

    public bool CanUpgrade()
    {
        if (originData == null)
            return false;

        return originData.canUpgrade && upgradeLevel < originData.maxUpgradeLevel;
    }

    public bool TryUpgrade(int amount = 1)
    {
        if (!CanUpgrade())
            return false;

        int upgradeAmount = Mathf.Max(1, amount);
        upgradeLevel = Mathf.Min(upgradeLevel + upgradeAmount, originData.maxUpgradeLevel);

        Debug.Log($"[ItemRuntimeData] 아이템 강화 - {itemName} +{upgradeLevel}, CurrentValue: {GetCurrentValue()}");
        return true;
    }
}