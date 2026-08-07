using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 인벤토리의 순수 데이터 컨테이너입니다.
/// MonoBehaviour 없음 — 직렬화 가능, 서버 전송에 그대로 사용 가능합니다.
///
/// [팀원 가이드]
/// - 이 클래스는 데이터만 다룹니다. 직접 호출하지 마세요.
/// - 아이템 추가/제거/사용은 항상 InventoryManager를 통해 하세요.
///   예) InventoryManager.Inst.AddItem(itemData, 1);
/// </summary>
[System.Serializable]
public class InventoryRuntimeData
{
    public List<ItemRuntimeData> items = new List<ItemRuntimeData>();

    // -----------------------------------------------------------------------
    // 추가
    // -----------------------------------------------------------------------

    public void AddItem(ItemDataSO itemData, int count = 1)
    {
        if (itemData == null)
        {
            Debug.LogWarning("[InventoryRuntimeData] itemData가 null입니다.");
            return;
        }

        int addCount = Mathf.Max(1, count);

        if (itemData.canStack)
        {
            ItemRuntimeData existingItem = FindStackableItem(itemData.itemId);

            if (existingItem != null)
            {
                existingItem.count = Mathf.Min(existingItem.count + addCount, itemData.maxStack);
                Debug.Log($"[InventoryRuntimeData] 아이템 수량 증가 - {itemData.itemName} x{existingItem.count}");
                return;
            }
        }

        ItemRuntimeData newItem = new ItemRuntimeData(itemData, addCount);
        items.Add(newItem);

        Debug.Log($"[InventoryRuntimeData] 아이템 획득 - {itemData.itemName} x{addCount}");
    }

    // -----------------------------------------------------------------------
    // 제거
    // -----------------------------------------------------------------------

    /// <summary>
    /// 지정한 itemId의 아이템을 count만큼 차감합니다.
    /// 수량이 0 이하가 되면 슬롯 자체를 삭제합니다.
    /// </summary>
    /// <returns>실제로 차감된 수량 (보유량 부족 시 보유량만큼만 차감)</returns>
    public int RemoveItem(string itemId, int count = 1)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return 0;

        ItemRuntimeData item = FindItem(itemId);
        if (item == null)
        {
            Debug.LogWarning($"[InventoryRuntimeData] 제거 실패 - 아이템 없음: {itemId}");
            return 0;
        }

        int removeCount = Mathf.Min(count, item.count);
        item.count -= removeCount;

        if (item.count <= 0)
        {
            items.Remove(item);
            Debug.Log($"[InventoryRuntimeData] 아이템 슬롯 삭제 - {item.itemName}");
        }
        else
        {
            Debug.Log($"[InventoryRuntimeData] 아이템 수량 차감 - {item.itemName} x{item.count} (남은 수량)");
        }

        return removeCount;
    }

    /// <summary>
    /// consumeOnUse 아이템을 1개 소비합니다.
    /// originData.consumeOnUse == false 인 경우에는 수량을 차감하지 않습니다.
    /// </summary>
    public void ConsumeOne(string itemId)
    {
        ItemRuntimeData item = FindItem(itemId);
        if (item == null)
            return;

        if (item.originData != null && !item.originData.consumeOnUse)
        {
            Debug.Log($"[InventoryRuntimeData] {item.itemName}은(는) consumeOnUse=false → 소비하지 않음");
            return;
        }

        RemoveItem(itemId, 1);
    }

    // -----------------------------------------------------------------------
    // 강화
    // -----------------------------------------------------------------------

    public List<ItemRuntimeData> GetUpgradeableItems()
    {
        List<ItemRuntimeData> result = new List<ItemRuntimeData>();

        for (int i = 0; i < items.Count; i++)
        {
            ItemRuntimeData item = items[i];

            if (item != null && item.CanUpgrade())
            {
                result.Add(item);
            }
        }

        return result;
    }

    public bool TryUpgradeItem(ItemRuntimeData itemData, int amount = 1)
    {
        if (itemData == null)
        {
            Debug.LogWarning("[InventoryRuntimeData] 강화할 아이템이 null입니다.");
            return false;
        }

        return itemData.TryUpgrade(amount);
    }

    // -----------------------------------------------------------------------
    // 조회
    // -----------------------------------------------------------------------

    public bool HasItem(string itemId)
    {
        return FindItem(itemId) != null;
    }

    public ItemRuntimeData FindItem(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return null;

        for (int i = 0; i < items.Count; i++)
        {
            ItemRuntimeData item = items[i];

            if (item != null && item.itemId == itemId)
            {
                return item;
            }
        }

        return null;
    }

    // -----------------------------------------------------------------------
    // 내부 헬퍼
    // -----------------------------------------------------------------------

    private ItemRuntimeData FindStackableItem(string itemId)
    {
        for (int i = 0; i < items.Count; i++)
        {
            ItemRuntimeData item = items[i];

            if (item == null || item.originData == null)
                continue;

            if (item.itemId == itemId && item.originData.canStack)
            {
                return item;
            }
        }

        return null;
    }

    private ItemRuntimeData FindUpgradeableItem(string itemId)
    {
        for (int i = 0; i < items.Count; i++)
        {
            ItemRuntimeData item = items[i];

            if (item == null)
                continue;

            if (item.itemId == itemId && item.CanUpgrade())
            {
                return item;
            }
        }

        return null;
    }
}