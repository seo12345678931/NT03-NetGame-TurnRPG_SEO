using System;
using UnityEngine;

namespace TurnRPG.Network
{
    public class MapBossEncounter : MonoBehaviour
    {
        [Header("Boss Encounter")]
        [SerializeField] private BossDataSO bossData;
        [SerializeField] private EnemyDataSO[] bossEnemies = Array.Empty<EnemyDataSO>();
        [SerializeField] private string[] bossEnemyIds = Array.Empty<string>();

        public BossDataSO BossData => bossData;
        public EnemyDataSO[] BossEnemies => bossData != null && bossData.BossEnemies.Length > 0 ? bossData.BossEnemies : bossEnemies ?? Array.Empty<EnemyDataSO>();
        public string[] BossEnemyIds => bossData != null && bossData.BossEnemyIds.Length > 0 ? bossData.BossEnemyIds : bossEnemyIds ?? Array.Empty<string>();

        public bool HasEncounterData => BossEnemies.Length > 0 || BossEnemyIds.Length > 0;
    }
}
