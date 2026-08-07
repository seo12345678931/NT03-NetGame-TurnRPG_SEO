using UnityEngine;

public enum RewardType
{
    IncreaseMaxHp,
    IncreaseAttack,
    IncreaseDefense,
    IncreaseSpeed,
    StartBattleShield,
    EnhanceSkill,
    GainItem,
    GainGold
}

public enum RewardTargetType
{
    SingleCharacter,
    AllParty,
    SpecificRole,
    Inventory
}

[CreateAssetMenu(fileName = "RewardData_", menuName = "Game Data/Reward Data")]
public class RewardDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string rewardId;
    public string rewardName;
    [TextArea] public string description;
    public Sprite iconSprite;

    [Header("Reward Setting")]
    public RewardType rewardType;
    public RewardTargetType targetType;

    [Header("Value")]
    public int value;

    [Header("Optional Target")]
    public CharacterRole targetRole;

    [Header("Skill Enhance")]
    public SkillDataSO targetSkill;

    [Header("Item Reward")]
    public ItemDataSO itemReward;
    public int itemCount = 1;
}