using UnityEngine;

public enum SkillTargetType
{
    SingleEnemy,
    AllEnemies,
    SingleAlly,
    AllAllies,
    Self
}

public enum SkillEffectType
{
    Damage,
    Heal,
    Shield,
    Buff,
    Debuff
}

public enum StatusType
{
    None,
    Poison,
    Stun,
}

[CreateAssetMenu(fileName = "SkillData_", menuName = "Game Data/Skill Data")]
public class SkillDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string skillId;
    public string skillName;
    [TextArea] public string description;

    [Header("Icon")]
    public Sprite iconSprite;

    [Header("Skill Setting")]
    public SkillTargetType targetType;
    public SkillEffectType effectType;

    [Header("Value")]
    [Tooltip("Damage/Shield는 배율, Heal/Buff는 비율로 사용합니다. 예: Heal 0.3 = 최대 체력의 30% 회복")]
    public float power = 1f;
    public int cooldown = 0;

    [Header("Multi Hit")]
    [Min(1)] public int hitCount = 1;
    public bool randomTargetEachHit = false;

    [Header("Effect (Optional)")]
    [Tooltip("스킬 사용 시 대상 위치에 생성할 이펙트 프리팹")]
    public GameObject effectPrefab;
    [Tooltip("이펙트가 자동으로 파괴되는 시간 (0이면 자동 파괴 안 함)")]
    public float effectDuration = 2f;

    [Header("Status Effect (Optional)")]
    public StatusType statusType = StatusType.None; // 부여할 상태이상
    public int statusDuration = 0;                  // 유지 턴 수
    public int statusValue = 0;                     // 독 데미지 등 추가 수치
}
