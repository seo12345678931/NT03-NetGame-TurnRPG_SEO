using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class CharacterRuntimeData
{
    public CharacterDataSO originData;

    public string characterId;
    public string characterName;
    public CharacterRole role;

    public int maxHp;
    public int currentHp;
    public int attackPower;
    public int defensePower;
    public int speed;

    public int startBattleShield;

    public int basicAttackPower;
    public int guardValue;

    // -----------------------------------------------------------------------
    // 유물 목록 — 획득한 유물 (중복 허용, 효과 즉시 반영)
    // -----------------------------------------------------------------------

    /// <summary>
    /// 이 캐릭터가 보유한 유물 목록입니다.
    /// 직접 수정하지 말고 InventoryManager.AddRelic() 을 사용하세요.
    /// </summary>
    public List<ItemRuntimeData> relics = new List<ItemRuntimeData>();

    // -----------------------------------------------------------------------
    // 개인 인벤토리 — 소모품 전용 (파티 간 공유 없음)
    // -----------------------------------------------------------------------

    /// <summary>
    /// 이 캐릭터의 개인 소모품 인벤토리입니다.
    /// 직접 수정하지 말고 InventoryManager.AddToPersonalInventory() 를 사용하세요.
    /// </summary>
    public InventoryRuntimeData personalInventory = new InventoryRuntimeData();

    public CharacterRuntimeData(CharacterDataSO data)
    {
        originData = data;

        characterId = data.characterId;
        characterName = data.characterName;
        role = data.role;

        maxHp = data.maxHp;
        currentHp = data.maxHp;
        attackPower = data.attackPower;
        defensePower = data.defensePower;
        speed = data.speed;

        startBattleShield = 0;

        basicAttackPower = data.basicAttackPower;
        guardValue = data.guardValue;

        relics = new List<ItemRuntimeData>();
        personalInventory = new InventoryRuntimeData();
    }

    // -----------------------------------------------------------------------
    // 유물 추가
    // -----------------------------------------------------------------------

    /// <summary>
    /// 유물을 이 캐릭터에게 부여하고 패시브 스탯을 즉시 반영합니다.
    /// 중복 획득 허용 — 같은 유물을 여러 번 가질 수 있습니다.
    /// </summary>
    public void AddRelic(ItemRuntimeData relic)
    {
        if (relic == null || relic.originData == null)
        {
            Debug.LogWarning("[CharacterRuntimeData] AddRelic 실패 - relic이 null입니다.");
            return;
        }

        if (relic.originData.itemType != ItemType.Relic)
        {
            Debug.LogWarning($"[CharacterRuntimeData] AddRelic 실패 - Relic 타입이 아닙니다: {relic.itemName}");
            return;
        }

        relics.Add(relic);
        ApplyRelicStat(relic.originData.effectType, relic.GetCurrentValue());

        Debug.Log($"[CharacterRuntimeData] {characterName} — 유물 획득: {relic.itemName} (총 {relics.Count}개)");
    }

    // -----------------------------------------------------------------------
    // 스탯 반영 내부 헬퍼
    // -----------------------------------------------------------------------

    private void ApplyRelicStat(ItemEffectType effectType, int value)
    {
        switch (effectType)
        {
            case ItemEffectType.IncreaseAttack:
                attackPower += value;
                break;
            case ItemEffectType.IncreaseDefense:
                defensePower += value;
                break;
            case ItemEffectType.IncreaseMaxHp:
                maxHp += value;
                currentHp += value;
                break;
            case ItemEffectType.IncreaseSpeed:
                speed += value;
                break;
            default:
                // Heal/Damage 등 전투 효과 유물은 별도 트리거 시 적용
                break;
        }
    }

    // -----------------------------------------------------------------------
    // 전투 메서드
    // -----------------------------------------------------------------------

    public void Heal(int amount)
    {
        currentHp = Mathf.Min(currentHp + amount, maxHp);
    }

    public void TakeDamage(int damage)
    {
        int finalDamage = Mathf.Max(1, damage - defensePower);
        currentHp = Mathf.Max(0, currentHp - finalDamage);
    }

    public void TakeFixedDamage(int damage)
    {
        int finalDamage = Mathf.Max(0, damage);
        currentHp = Mathf.Max(0, currentHp - finalDamage);
    }

    public bool IsDead()
    {
        return currentHp <= 0;
    }
}
