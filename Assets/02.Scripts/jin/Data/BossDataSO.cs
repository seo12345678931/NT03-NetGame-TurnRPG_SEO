using System;
using UnityEngine;

[CreateAssetMenu(fileName = "BossData_", menuName = "Game Data/Boss Data")]
public class BossDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string bossId;
    public string bossName;

    [TextArea(2, 5)]
    public string description;

    [Header("Encounter")]
    public EnemyDataSO[] bossEnemies = Array.Empty<EnemyDataSO>();
    public string[] bossEnemyIds = Array.Empty<string>();

    [Header("Battle Scene")]
    public string battleSceneName = "GameScene";
    public string battleReturnSceneName = "Map";

    [Header("Future Visual")]
    public Sprite portraitSprite;
    public RuntimeAnimatorController animatorController;

    public EnemyDataSO[] BossEnemies => bossEnemies ?? Array.Empty<EnemyDataSO>();
    public string[] BossEnemyIds => bossEnemyIds ?? Array.Empty<string>();
    public bool HasEncounterData => BossEnemies.Length > 0 || BossEnemyIds.Length > 0;
}
