using UnityEngine;

public enum ItemType
{
    Consumable,     // 소모품 (포션 등, 개인 인벤토리에 저장)
    Relic,          // 유물 (획득 즉시 패시브 효과 적용, 슬롯 없음)
    Material,       // 재료
    KeyItem         // 이벤트/퀘스트 아이템
}

public enum ItemUseTargetType
{
    None,
    SingleAlly,
    AllParty,
    Self,
    SingleEnemy,
    // 적 하나를 선택하면 살아있는 적 전체에게 효과를 적용한다.
    AllEnemies
}

public enum ItemEffectType
{
    None,
    Heal,
    Damage,
    IncreaseAttack,
    IncreaseDefense,
    IncreaseMaxHp,
    IncreaseSpeed
}

[CreateAssetMenu(
    fileName = "ItemData_",
    menuName = "Game Data/Item Data"
)]
public class ItemDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string itemId;
    public string itemName;

    [TextArea(2, 5)]
    public string description;

    public Sprite iconSprite;

    [Header("Type")]
    public ItemType itemType = ItemType.Consumable;
    public ItemUseTargetType targetType = ItemUseTargetType.None;
    public ItemEffectType effectType = ItemEffectType.None;

    [Header("Value")]
    public int baseValue = 0;

    [Header("Effect (Optional)")]
    [Tooltip("공격 아이템이 대상에게 적중할 때 생성할 이펙트 프리팹")]
    public GameObject effectPrefab;
    [Tooltip("이펙트가 자동으로 파괴되는 시간 (0이면 자동 파괴 안 함)")]
    public float effectDuration = 2f;

    [Header("Stack (소모품 전용)")]
    public bool canStack = true;
    public int maxStack = 99;

    [Header("Upgrade (유물 전용)")]
    public bool canUpgrade = false;
    public int maxUpgradeLevel = 5;
    public int valuePerUpgrade = 1;

    [Header("Use (소모품 전용)")]
    public bool canUseInEvent = false;
    public bool canUseInBattle = true;
    public bool consumeOnUse = true;
}
