using System;
using UnityEngine;

namespace TurnRPG.Network
{
    public class MapMonsterEncounter : MonoBehaviour
    {
        [SerializeField] private Vector2Int cell;
        [SerializeField] private Vector2Int spawnCell;
        [SerializeField] private EnemyDataSO[] encounterEnemies = Array.Empty<EnemyDataSO>();
        [SerializeField] private string[] encounterEnemyIds = Array.Empty<string>();

        public Vector2Int Cell => cell;
        public Vector2Int SpawnCell => spawnCell;
        public EnemyDataSO[] EncounterEnemies => encounterEnemies;
        public string[] EncounterEnemyIds => encounterEnemyIds;

        public void Initialize(Vector2Int encounterCell, EnemyDataSO[] enemies, string[] enemyIds)
        {
            cell = encounterCell;
            spawnCell = encounterCell;
            encounterEnemies = enemies ?? Array.Empty<EnemyDataSO>();
            encounterEnemyIds = enemyIds ?? Array.Empty<string>();
        }

        public void SetCell(Vector2Int nextCell)
        {
            cell = nextCell;
        }
    }
}
