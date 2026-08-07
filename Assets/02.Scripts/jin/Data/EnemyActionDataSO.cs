using UnityEngine;

public enum EnemyIntentType
{
    Attack,
    Defend,
    Debuff,
    StatusAttack,
    Buff,
    Special
}

public enum EnemyActionTargetType
{
    SinglePlayer,
    AllPlayers,
    Self
}

public enum EnemyActionEffectType
{
    Damage,
    Shield,
    Buff,
    Debuff,
    Summon,
    Charge
}



[CreateAssetMenu(fileName = "EnemyActionData_", menuName = "Game Data/Enemy Action Data")]
public class EnemyActionDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string actionId;
    public string actionName;
    [TextArea] public string description;

    [Header("Intent")]
    public EnemyIntentType intentType;
    public Sprite intentIcon;

    [Header("Target")]
    public EnemyActionTargetType targetType;
    public bool isRangedAction = false;

    [Header("Effect")]
    public EnemyActionEffectType effectType = EnemyActionEffectType.Damage;

    [Header("Value")]
    public float power = 1f;

    [Header("Effect (Optional)")]
    public GameObject effectPrefab;
    public float effectDuration = 2f;

    [Header("Pattern")]
    public int weight = 1;

    [Header("Summon")]
    public EnemyDataSO[] summonPool;
    [Min(0)] public int summonCount = 0;

    [Header("Charge")]
    [Min(1)] public int chargeTurns = 1;
    public EnemyActionDataSO chargedAction;

    [Header("Status Effect (Optional)")]
    public StatusType statusType = StatusType.None;
    public int statusDuration = 0;
    public int statusValue = 0;
}
