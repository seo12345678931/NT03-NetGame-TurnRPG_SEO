using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ============================================================
///  InventoryManager — 유물/인벤토리 시스템의 유일한 진입점
/// ============================================================
///
/// [아키텍처]
///   각 CharacterRuntimeData가 개인 인벤토리(소모품)와 유물 목록을 보유합니다.
///   파티 간 아이템 공유 없음.
///
/// [팀원 사용법]
///
///   UI팀:
///     - OnRelicAdded         → 유물 아이콘 HUD 갱신
///     - OnPersonalItemAdded  → 개인 인벤토리 UI 갱신
///     - OnPersonalItemRemoved→ 개인 인벤토리 UI 갱신
///     - OnPersonalItemUsed   → 아이템 사용 연출
///
///   전투팀 (TurnManager):
///     - UsePersonalItem(itemId, ownerCharacter, target) 호출
///
///   보상 시스템 (RewardApplySystem):
///     - AddRelic(itemData, character)                   — 유물 획득
///     - AddToPersonalInventory(itemData, character, count) — 소모품 획득
///
///   멀티 담당자:
///     - 각 메서드를 서버 RPC로 래핑하세요. 내부 수정 금지.
///
/// ============================================================
/// </summary>
public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Inst { get; private set; }

    // -----------------------------------------------------------------------
    // 이벤트 (UI / 멀티 담당자가 구독)
    // -----------------------------------------------------------------------

    /// <summary>캐릭터가 유물을 획득했을 때 발행됩니다. UI팀: 유물 HUD 아이콘 추가에 사용하세요.</summary>
    public static event Action<CharacterRuntimeData, ItemRuntimeData> OnRelicAdded;

    /// <summary>캐릭터의 개인 인벤토리에 소모품이 추가되었을 때 발행됩니다.</summary>
    public static event Action<CharacterRuntimeData, ItemRuntimeData> OnPersonalItemAdded;

    /// <summary>캐릭터의 개인 인벤토리에서 소모품이 제거(소비 포함)되었을 때 발행됩니다.</summary>
    public static event Action<CharacterRuntimeData, ItemRuntimeData> OnPersonalItemRemoved;

    /// <summary>캐릭터가 소모품을 사용했을 때 발행됩니다.</summary>
    public static event Action<CharacterRuntimeData, ItemRuntimeData, BattleUnit> OnPersonalItemUsed;

    // -----------------------------------------------------------------------
    // 생명주기
    // -----------------------------------------------------------------------

    private void Awake()
    {
        if (Inst != null && Inst != this)
        {
            Destroy(gameObject);
            return;
        }

        Inst = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Inst == this)
            Inst = null;
    }

    // -----------------------------------------------------------------------
    // 공개 API — 유물 (Relic)
    // -----------------------------------------------------------------------

    /// <summary>
    /// 유물 아이템을 캐릭터에게 부여합니다.
    /// - ItemType.Relic 여부를 확인합니다.
    /// - 스탯을 즉시 반영하고 OnRelicAdded 이벤트를 발행합니다.
    /// - 중복 획득 허용 (같은 유물 여러 번 가능).
    /// </summary>
    public bool AddRelic(ItemDataSO itemData, CharacterRuntimeData character)
    {
        if (!ValidateCharacter(character, "AddRelic")) return false;
        if (!ValidateItemData(itemData, "AddRelic")) return false;

        if (itemData.itemType != ItemType.Relic)
        {
            Debug.LogWarning($"[InventoryManager] AddRelic 실패 - Relic 타입이 아닙니다: {itemData.itemName}");
            return false;
        }

        ItemRuntimeData relic = new ItemRuntimeData(itemData, 1);
        character.AddRelic(relic);

        OnRelicAdded?.Invoke(character, relic);
        Debug.Log($"[InventoryManager] {character.characterName} 유물 획득: {itemData.itemName}");
        return true;
    }

    /// <summary>캐릭터의 유물 목록을 반환합니다 (읽기 전용).</summary>
    public IReadOnlyList<ItemRuntimeData> GetRelics(CharacterRuntimeData character)
    {
        if (character == null) return Array.Empty<ItemRuntimeData>();
        return character.relics.AsReadOnly();
    }

    // -----------------------------------------------------------------------
    // 공개 API — 개인 인벤토리 (소모품)
    // -----------------------------------------------------------------------

    /// <summary>
    /// 소모품을 캐릭터의 개인 인벤토리에 추가합니다.
    /// - ItemType.Consumable 여부를 확인합니다.
    /// </summary>
    public void AddToPersonalInventory(ItemDataSO itemData, CharacterRuntimeData character, int count = 1)
    {
        if (!ValidateCharacter(character, "AddToPersonalInventory")) return;
        if (!ValidateItemData(itemData, "AddToPersonalInventory")) return;

        if (itemData.itemType == ItemType.Relic)
        {
            Debug.LogWarning($"[InventoryManager] AddToPersonalInventory 실패 - Relic은 AddRelic()을 사용하세요: {itemData.itemName}");
            return;
        }

        character.personalInventory.AddItem(itemData, count);

        ItemRuntimeData added = character.personalInventory.FindItem(itemData.itemId);
        if (added != null)
            OnPersonalItemAdded?.Invoke(character, added);
    }

    /// <summary>
    /// 캐릭터의 개인 인벤토리에서 소모품을 사용합니다.
    /// - 효과를 target에 즉시 적용합니다.
    /// - consumeOnUse == true 이면 1개 차감됩니다.
    /// </summary>
    public void UsePersonalItem(string itemId, CharacterRuntimeData owner, BattleUnit target = null)
    {
        if (!ValidateCharacter(owner, "UsePersonalItem")) return;

        ItemRuntimeData item = owner.personalInventory.FindItem(itemId);
        if (item == null)
        {
            Debug.LogWarning($"[InventoryManager] UsePersonalItem 실패 - 아이템 없음: {itemId} (소유자: {owner.characterName})");
            return;
        }

        if (item.originData == null)
        {
            Debug.LogWarning($"[InventoryManager] UsePersonalItem 실패 - originData 없음: {itemId}");
            return;
        }

        // 효과 적용
        if (target != null)
            ApplyItemEffect(item, target);

        // 소비
        ItemRuntimeData snapshot = item;
        owner.personalInventory.ConsumeOne(itemId);

        OnPersonalItemUsed?.Invoke(owner, snapshot, target);
    }

    public void UsePersonalItem(string itemId, CharacterRuntimeData owner, IReadOnlyList<BattleUnit> targets)
    {
        if (!ValidateCharacter(owner, "UsePersonalItem")) return;

        ItemRuntimeData item = owner.personalInventory.FindItem(itemId);
        if (item == null)
        {
            Debug.LogWarning($"[InventoryManager] UsePersonalItem 실패 - 아이템 없음: {itemId} (소유자: {owner.characterName})");
            return;
        }

        if (item.originData == null)
        {
            Debug.LogWarning($"[InventoryManager] UsePersonalItem 실패 - originData 없음: {itemId}");
            return;
        }

        if (targets != null)
        {
            // 전체 대상 아이템은 효과는 여러 대상에게 적용하고 소비는 한 번만 처리한다.
            for (int i = 0; i < targets.Count; i++)
            {
                BattleUnit target = targets[i];
                if (target != null && target.currentHp > 0)
                {
                    ApplyItemEffect(item, target);
                }
            }
        }

        ItemRuntimeData snapshot = item;
        owner.personalInventory.ConsumeOne(itemId);

        OnPersonalItemUsed?.Invoke(owner, snapshot, null);
    }

    /// <summary>캐릭터의 개인 인벤토리에서 아이템을 count만큼 제거합니다.</summary>
    public int RemovePersonalItem(string itemId, CharacterRuntimeData owner, int count = 1)
    {
        if (!ValidateCharacter(owner, "RemovePersonalItem")) return 0;

        ItemRuntimeData snapshot = owner.personalInventory.FindItem(itemId);
        if (snapshot == null)
        {
            Debug.LogWarning($"[InventoryManager] RemovePersonalItem 실패 - 아이템 없음: {itemId}");
            return 0;
        }

        int removed = owner.personalInventory.RemoveItem(itemId, count);
        if (removed > 0)
            OnPersonalItemRemoved?.Invoke(owner, snapshot);

        return removed;
    }

    // -----------------------------------------------------------------------
    // 공개 API — 조회
    // -----------------------------------------------------------------------

    /// <summary>캐릭터의 개인 인벤토리에 해당 itemId 아이템이 있는지 확인합니다.</summary>
    public bool HasPersonalItem(string itemId, CharacterRuntimeData owner)
    {
        return owner != null && owner.personalInventory.HasItem(itemId);
    }

    /// <summary>캐릭터의 개인 인벤토리에서 itemId의 런타임 데이터를 반환합니다.</summary>
    public ItemRuntimeData GetPersonalItem(string itemId, CharacterRuntimeData owner)
    {
        return owner?.personalInventory.FindItem(itemId);
    }

    /// <summary>캐릭터의 개인 인벤토리 전체 목록을 반환합니다 (읽기 전용).</summary>
    public IReadOnlyList<ItemRuntimeData> GetPersonalItems(CharacterRuntimeData owner)
    {
        if (owner?.personalInventory == null) return Array.Empty<ItemRuntimeData>();
        return owner.personalInventory.items.AsReadOnly();
    }

    // -----------------------------------------------------------------------
    // 내부 헬퍼
    // -----------------------------------------------------------------------

    private void ApplyItemEffect(ItemRuntimeData item, BattleUnit target)
    {
        int effectValue = item.GetCurrentValue();

        switch (item.originData.effectType)
        {
            case ItemEffectType.Heal:
                target.Heal(effectValue);
                Debug.Log($"[InventoryManager] {target.unitName} HP +{effectValue} 회복! (아이템: {item.itemName})");
                break;

            case ItemEffectType.Damage:
                SpawnItemEffect(item.originData, target);
                // 아이템 피해는 방어력으로 감소하지 않는 고정 피해로 적용한다.
                target.TakeDamage(effectValue, false, true);
                break;

            case ItemEffectType.IncreaseAttack:
            case ItemEffectType.IncreaseDefense:
            case ItemEffectType.IncreaseMaxHp:
            case ItemEffectType.IncreaseSpeed:
                target.ApplyBattleItemStatEffect(item.originData.effectType, effectValue);
                break;

            default:
                Debug.LogWarning($"[InventoryManager] {item.itemName}의 effectType({item.originData.effectType})은 전투 중 직접 사용 불가입니다.");
                break;
        }
    }

    private void SpawnItemEffect(ItemDataSO itemData, BattleUnit target)
    {
        if (itemData == null || itemData.effectPrefab == null || target == null)
        {
            return;
        }

        // 공격 아이템 이펙트는 피해를 받는 대상 위치에 생성한다.
        GameObject fx = Instantiate(itemData.effectPrefab, target.transform.position, Quaternion.identity);
        if (itemData.effectDuration > 0f)
        {
            Destroy(fx, itemData.effectDuration);
        }
    }

    private bool ValidateCharacter(CharacterRuntimeData character, string callerName)
    {
        if (character != null) return true;
        Debug.LogWarning($"[InventoryManager] {callerName} 실패 - character가 null입니다.");
        return false;
    }

    private bool ValidateItemData(ItemDataSO itemData, string callerName)
    {
        if (itemData != null) return true;
        Debug.LogWarning($"[InventoryManager] {callerName} 실패 - itemData가 null입니다.");
        return false;
    }
}
