using System.Collections.Generic;
using UnityEngine;

public enum EnemyType
{
    Normal,
    Status,
    Defensive,
    Boss
}

[CreateAssetMenu(fileName = "EnemyData_", menuName = "Game Data/Enemy Data")]
public class EnemyDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string enemyId;
    public string enemyName;
    [TextArea] public string description;
    public EnemyType enemyType;

    [Header("Pixel Visual")]
    public Sprite portraitSprite;
    public Sprite battleIdleSprite;
    public Sprite battleAttackSprite;
    public Sprite battleHitSprite;
    public Sprite enemyIconSprite;

    [Header("Base Stats")]
    public int maxHp = 50;
    public int attackPower = 8;
    public int defensePower = 2;
    public int speed = 5;

    [Header("Reward")]
    public RewardPoolSO rewardPool;
    public int goldDropAmount = 0;

    [Header("Actions")]
    public List<EnemyActionDataSO> actions;
}
