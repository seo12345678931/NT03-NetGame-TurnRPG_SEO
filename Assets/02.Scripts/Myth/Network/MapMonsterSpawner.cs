using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TurnRPG.Network
{
    public class MapMonsterSpawner : MonoBehaviour
    {
        [Serializable]
        private class MonsterPoolEntry
        {
            public GameObject prefab = null;
            public EnemyDataSO enemyData = null;
            [Tooltip("맵 몬스터가 등장 가능한 최소 지형 단계입니다. 1단계 몬스터는 모든 지형, 3단계 몬스터는 3단계 지형에서만 등장합니다.")]
            [Range(1, 3)] public int terrainTier = 1;
        }

        [Header("World")]
        [SerializeField] private ProceduralWorldTilemap worldTilemap;

        [Header("Monsters")]
        [SerializeField] private MonsterPoolEntry[] monsterPool;
        [SerializeField] private GameObject[] monsterPrefabs;
        [SerializeField] private EnemyDataSO[] monsterEncounterEnemies;
        [SerializeField] private Transform monsterRoot;
        [SerializeField] private int monsterCount = 8;
        [SerializeField] private int monsterNodeSafeRadius = 2;
        [SerializeField] private int monsterSpacing = 4;
        [SerializeField] private bool monstersOnlyInside = true;
        [SerializeField] private Vector3 monsterWorldOffset = new Vector3(0f, 0.25f, 0f);

        [Header("Enemy Turn")]
        [SerializeField] private int detectionRange = 5;
        [SerializeField] private int chaseStepCount = 1;
        [SerializeField] private float enemyMoveAnimationDuration = 0.25f;

        private readonly List<GameObject> spawnedMonsters = new List<GameObject>();
        private readonly Dictionary<Vector2Int, MapMonsterEncounter> spawnedMonsterEncounters = new Dictionary<Vector2Int, MapMonsterEncounter>();
        private static readonly int IsWalkingHash = Animator.StringToHash("isWalking");

        private bool HasSpawnConfig => HasMonsterPoolEntries() || (monsterPrefabs != null && monsterPrefabs.Length > 0);

        public void BindWorld(ProceduralWorldTilemap world)
        {
            if (worldTilemap == null)
            {
                worldTilemap = world;
            }
        }

        public void ApplyLegacySettingsIfEmpty(
            GameObject[] legacyMonsterPrefabs,
            EnemyDataSO[] legacyEncounterEnemies,
            Transform legacyMonsterRoot,
            int legacyMonsterCount,
            int legacyNodeSafeRadius,
            int legacyMonsterSpacing,
            bool legacyOnlyInside)
        {
            if (HasSpawnConfig)
            {
                return;
            }

            monsterPrefabs = legacyMonsterPrefabs;
            monsterEncounterEnemies = legacyEncounterEnemies;
            monsterRoot = legacyMonsterRoot;
            monsterCount = legacyMonsterCount;
            monsterNodeSafeRadius = legacyNodeSafeRadius;
            monsterSpacing = legacyMonsterSpacing;
            monstersOnlyInside = legacyOnlyInside;
        }

        public void Spawn(System.Random random)
        {
            if (worldTilemap == null || !HasSpawnConfig || monsterCount <= 0)
            {
                return;
            }

            List<Vector2Int> candidates = CollectMonsterCandidates();
            List<Vector2Int>[] candidatesByTier = GroupCandidatesByTerrainTier(candidates, random);
            int[] tierSpawnTargets = CalculateTierSpawnTargets(candidatesByTier, monsterCount);
            List<Vector2Int> spawnedCells = new List<Vector2Int>();

            for (int tier = 1; tier <= 3 && spawnedCells.Count < monsterCount; tier++)
            {
                SpawnMonstersFromCandidates(candidatesByTier[tier], tierSpawnTargets[tier], spawnedCells, random);
            }

            Shuffle(candidates, random);
            SpawnMonstersFromCandidates(candidates, monsterCount - spawnedCells.Count, spawnedCells, random);

            if (spawnedCells.Count < monsterCount)
            {
                Debug.Log($"[MapMonsterSpawner] 몬스터 생성 수 부족 - Requested: {monsterCount}, Created: {spawnedCells.Count}");
            }
        }

        private void SpawnMonstersFromCandidates(List<Vector2Int> candidates, int targetCount, List<Vector2Int> spawnedCells, System.Random random)
        {
            if (candidates == null || targetCount <= 0)
            {
                return;
            }

            int createdCount = 0;
            for (int i = 0; i < candidates.Count && createdCount < targetCount && spawnedCells.Count < monsterCount; i++)
            {
                Vector2Int cell = candidates[i];
                if (spawnedCells.Contains(cell) || IsTooCloseToSpawnedMonster(cell, spawnedCells))
                {
                    continue;
                }

                if (SpawnMonster(cell, random))
                {
                    spawnedCells.Add(cell);
                    createdCount++;
                    worldTilemap.OccupyObjectCell(cell);
                }
            }
        }

        private List<Vector2Int>[] GroupCandidatesByTerrainTier(List<Vector2Int> candidates, System.Random random)
        {
            List<Vector2Int>[] candidatesByTier =
            {
                new List<Vector2Int>(),
                new List<Vector2Int>(),
                new List<Vector2Int>(),
                new List<Vector2Int>()
            };

            for (int i = 0; i < candidates.Count; i++)
            {
                Vector2Int cell = candidates[i];
                int tier = Mathf.Clamp(worldTilemap.GetTerrainTier(cell), 1, 3);
                candidatesByTier[tier].Add(cell);
            }

            // 각 지형 단계 안에서만 먼저 섞어 단계별 목표 수를 균등하게 소화한다.
            for (int tier = 1; tier <= 3; tier++)
            {
                Shuffle(candidatesByTier[tier], random);
            }

            return candidatesByTier;
        }

        private int[] CalculateTierSpawnTargets(List<Vector2Int>[] candidatesByTier, int totalSpawnCount)
        {
            int[] spawnTargets = new int[4];
            int totalCandidateCount = 0;
            for (int tier = 1; tier <= 3; tier++)
            {
                totalCandidateCount += candidatesByTier[tier].Count;
            }

            if (totalCandidateCount == 0)
            {
                return spawnTargets;
            }

            float[] remainders = new float[4];
            int assignedCount = 0;
            for (int tier = 1; tier <= 3; tier++)
            {
                float exactTarget = totalSpawnCount * (candidatesByTier[tier].Count / (float)totalCandidateCount);
                spawnTargets[tier] = Mathf.Min(candidatesByTier[tier].Count, Mathf.FloorToInt(exactTarget));
                remainders[tier] = exactTarget - spawnTargets[tier];
                assignedCount += spawnTargets[tier];
            }

            while (assignedCount < totalSpawnCount && TryAddLargestRemainderTier(candidatesByTier, spawnTargets, remainders))
            {
                assignedCount++;
            }

            return spawnTargets;
        }

        private bool TryAddLargestRemainderTier(List<Vector2Int>[] candidatesByTier, int[] spawnTargets, float[] remainders)
        {
            int bestTier = 0;
            float bestRemainder = -1f;
            for (int tier = 1; tier <= 3; tier++)
            {
                if (spawnTargets[tier] >= candidatesByTier[tier].Count)
                {
                    continue;
                }

                if (remainders[tier] > bestRemainder)
                {
                    bestTier = tier;
                    bestRemainder = remainders[tier];
                }
            }

            if (bestTier == 0)
            {
                return false;
            }

            spawnTargets[bestTier]++;
            remainders[bestTier] = 0f;
            return true;
        }

        public void ClearSpawnedMonsters()
        {
            for (int i = spawnedMonsters.Count - 1; i >= 0; i--)
            {
                if (spawnedMonsters[i] != null)
                {
                    Destroy(spawnedMonsters[i]);
                }
            }

            spawnedMonsters.Clear();
            spawnedMonsterEncounters.Clear();
        }

        public bool TryGetMonsterEncounter(Vector3Int cell, out MapMonsterEncounter encounter)
        {
            return spawnedMonsterEncounters.TryGetValue(new Vector2Int(cell.x, cell.y), out encounter);
        }

        public bool RemoveMonsterAtCell(Vector3Int cell)
        {
            Vector2Int key = new Vector2Int(cell.x, cell.y);
            if (!spawnedMonsterEncounters.TryGetValue(key, out MapMonsterEncounter encounter))
            {
                return false;
            }

            spawnedMonsterEncounters.Remove(key);
            worldTilemap?.ReleaseObjectCell(key);

            if (encounter != null)
            {
                spawnedMonsters.Remove(encounter.gameObject);
                Destroy(encounter.gameObject);
                return true;
            }

            return false;
        }

        public IEnumerator RunEnemyTurnRoutine(Vector3Int partyCell, Action<bool> onComplete)
        {
            if (worldTilemap == null || spawnedMonsters.Count == 0)
            {
                onComplete?.Invoke(false);
                yield break;
            }

            Vector2Int partyCell2D = new Vector2Int(partyCell.x, partyCell.y);
            bool didAct = false;

            for (int i = 0; i < spawnedMonsters.Count; i++)
            {
                GameObject monsterObject = spawnedMonsters[i];
                if (monsterObject == null || !monsterObject.TryGetComponent(out MapMonsterEncounter encounter))
                {
                    continue;
                }

                Vector2Int currentCell = encounter.Cell;
                if (!CanDetectParty(currentCell, partyCell2D))
                {
                    // 감지 범위 밖이면 이번 적 턴에는 대기한다.
                    continue;
                }

                Vector2Int nextCell = currentCell;
                for (int step = 0; step < chaseStepCount; step++)
                {
                    if (!TryGetNextChaseCell(nextCell, partyCell2D, out Vector2Int stepCell))
                    {
                        break;
                    }

                    nextCell = stepCell;
                    if (nextCell == partyCell2D)
                    {
                        break;
                    }
                }

                if (nextCell == currentCell)
                {
                    continue;
                }

                yield return MoveMonsterRoutine(encounter, currentCell, nextCell);
                didAct = true;

                if (nextCell == partyCell2D)
                {
                    CoopSessionManager.Instance?.TryStartMonsterEncounterAtCell(new Vector3Int(nextCell.x, nextCell.y, 0));
                    break;
                }
            }

            onComplete?.Invoke(didAct);
        }

        private List<Vector2Int> CollectMonsterCandidates()
        {
            List<Vector2Int> candidates = new List<Vector2Int>();
            for (int x = 1; x < worldTilemap.Width - 1; x++)
            {
                for (int y = 1; y < worldTilemap.Height - 1; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (CanSpawnMonsterAt(cell))
                    {
                        candidates.Add(cell);
                    }
                }
            }

            return candidates;
        }

        private bool CanSpawnMonsterAt(Vector2Int cell)
        {
            if (!worldTilemap.CanPlaceWorldObject(cell, monsterNodeSafeRadius, monstersOnlyInside))
            {
                return false;
            }

            if (!HasMonsterForTerrainTier(worldTilemap.GetTerrainTier(cell)))
            {
                return false;
            }

            return CoopSessionManager.Instance == null || !CoopSessionManager.Instance.IsMonsterCellDefeated(cell);
        }

        private bool IsTooCloseToSpawnedMonster(Vector2Int cell, List<Vector2Int> spawnedCells)
        {
            if (monsterSpacing <= 0)
            {
                return false;
            }

            for (int i = 0; i < spawnedCells.Count; i++)
            {
                if (Vector2Int.Distance(cell, spawnedCells[i]) < monsterSpacing)
                {
                    return true;
                }
            }

            return false;
        }

        private bool CanDetectParty(Vector2Int monsterCell, Vector2Int partyCell)
        {
            if (worldTilemap.IsPlayerHiddenAtCell(partyCell))
            {
                return false;
            }

            return detectionRange > 0 && GetManhattanDistance(monsterCell, partyCell) <= detectionRange;
        }

        private bool TryGetNextChaseCell(Vector2Int startCell, Vector2Int partyCell, out Vector2Int nextCell)
        {
            nextCell = startCell;

            if (startCell == partyCell)
            {
                return false;
            }

            Queue<Vector2Int> openCells = new Queue<Vector2Int>();
            Dictionary<Vector2Int, Vector2Int> previousCells = new Dictionary<Vector2Int, Vector2Int>();
            HashSet<Vector2Int> visitedCells = new HashSet<Vector2Int>();

            openCells.Enqueue(startCell);
            visitedCells.Add(startCell);

            while (openCells.Count > 0)
            {
                Vector2Int currentCell = openCells.Dequeue();
                if (currentCell == partyCell)
                {
                    nextCell = ResolveFirstStep(startCell, partyCell, previousCells);
                    return nextCell != startCell;
                }

                foreach (Vector2Int direction in GetCardinalDirections())
                {
                    Vector2Int candidateCell = currentCell + direction;
                    if (visitedCells.Contains(candidateCell) || !CanMoveThroughCell(candidateCell, startCell, partyCell))
                    {
                        continue;
                    }

                    visitedCells.Add(candidateCell);
                    previousCells[candidateCell] = currentCell;
                    openCells.Enqueue(candidateCell);
                }
            }

            return false;
        }

        private Vector2Int ResolveFirstStep(Vector2Int startCell, Vector2Int targetCell, Dictionary<Vector2Int, Vector2Int> previousCells)
        {
            Vector2Int currentCell = targetCell;
            while (previousCells.TryGetValue(currentCell, out Vector2Int previousCell) && previousCell != startCell)
            {
                currentCell = previousCell;
            }

            return currentCell;
        }

        private bool CanMoveThroughCell(Vector2Int cell, Vector2Int startCell, Vector2Int partyCell)
        {
            if (cell == partyCell)
            {
                return worldTilemap.CanMoveBetweenCells(startCell, cell);
            }

            if (cell != startCell && spawnedMonsterEncounters.ContainsKey(cell))
            {
                return false;
            }

            return worldTilemap.CanMoveBetweenCells(startCell, cell);
        }

        private IEnumerable<Vector2Int> GetCardinalDirections()
        {
            yield return Vector2Int.up;
            yield return Vector2Int.right;
            yield return Vector2Int.down;
            yield return Vector2Int.left;
        }

        private int GetManhattanDistance(Vector2Int from, Vector2Int to)
        {
            return Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y);
        }

        private IEnumerator MoveMonsterRoutine(MapMonsterEncounter encounter, Vector2Int fromCell, Vector2Int toCell)
        {
            spawnedMonsterEncounters.Remove(fromCell);
            worldTilemap.ReleaseObjectCell(fromCell);

            encounter.SetCell(toCell);
            spawnedMonsterEncounters[toCell] = encounter;
            worldTilemap.OccupyObjectCell(toCell);

            // 적도 플레이어체럼 타일 중앙까지 보간 이동해 순간이동체럼 보이지 않게 한다.
            Vector3 startPosition = encounter.transform.position;
            Vector3 targetPosition = worldTilemap.GetCellCenterWorld(toCell) + monsterWorldOffset;
            float duration = Mathf.Max(0f, enemyMoveAnimationDuration);
            float elapsed = 0f;

            // 수평 이동이 있을 때만 스프라이트 방향을 바꾼다.
            if (toCell.x != fromCell.x)
            {
                SetMonsterFacing(encounter, toCell.x > fromCell.x);
            }

            SetMonsterWalking(encounter, true);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
                encounter.transform.position = Vector3.Lerp(startPosition, targetPosition, t);
                yield return null;
            }

            encounter.transform.position = targetPosition;
            SetMonsterWalking(encounter, false);
            Debug.Log($"[MapMonsterSpawner] 적 추적 이동 - From: {fromCell}, To: {toCell}");
        }

        private void SetMonsterWalking(MapMonsterEncounter encounter, bool isWalking)
        {
            if (encounter == null)
            {
                return;
            }

            // Animator가 루트 또는 자식 어디에 있어도 잡을 수 있도록 GetComponentInChildren을 사용한다.
            Animator animator = encounter.GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            animator.SetBool(IsWalkingHash, isWalking);
        }

        // 이동 방향에 따라 스프라이트를 좌우 반전한다.
        // facingRight = true 이면 오른쪽으로 이동 중 이므로 flipX = true로 반전, false 면 원래 방향으로 복원한다.
        private void SetMonsterFacing(MapMonsterEncounter encounter, bool facingRight)
        {
            if (encounter == null)
            {
                return;
            }

            SpriteRenderer[] renderers = encounter.GetComponentsInChildren<SpriteRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].flipX = !facingRight;
            }
        }

        private bool SpawnMonster(Vector2Int cell, System.Random random)
        {
            int terrainTier = worldTilemap.GetTerrainTier(cell);
            MonsterPoolEntry poolEntry = PickMonsterPoolEntry(terrainTier, random);
            int prefabIndex = -1;
            GameObject prefab = poolEntry != null ? poolEntry.prefab : null;
            EnemyDataSO encounterEnemy = poolEntry != null ? poolEntry.enemyData : null;
            EnemyDataSO[] encounterEnemies = null;
            string[] encounterEnemyIds = null;

            if (prefab == null)
            {
                prefabIndex = PickRandomIndex(monsterPrefabs, random);
                prefab = prefabIndex >= 0 ? monsterPrefabs[prefabIndex] : null;
                encounterEnemy = PickEncounterEnemy(prefabIndex);
            }
            else
            {
                encounterEnemies = BuildPoolEncounterEnemyArray(poolEntry, terrainTier, random);
                encounterEnemyIds = BuildEncounterEnemyIds(encounterEnemies);
            }

            if (prefab == null)
            {
                return false;
            }

            Transform parent = GetMonsterRoot();
            // 플레이어 맵 스프라이트와 같은 타일 기준점에 몬스터를 배치한다.
            Vector3 spawnPosition = worldTilemap.GetCellCenterWorld(cell) + monsterWorldOffset;

            // 월드 몬스터는 타일맵과 분리된 오브젝트로 생성하고, 전투 진입에 필요한 조우 데이터를 붙인다.
            GameObject monsterObject = Instantiate(prefab, spawnPosition, Quaternion.identity, parent);
            monsterObject.name = $"{prefab.name}_{cell.x}_{cell.y}";
            spawnedMonsters.Add(monsterObject);

            MapMonsterEncounter encounter = monsterObject.GetComponent<MapMonsterEncounter>();
            if (encounter == null)
            {
                encounter = monsterObject.AddComponent<MapMonsterEncounter>();
            }

            encounterEnemies ??= BuildEncounterEnemyArray(encounterEnemy);
            encounterEnemyIds ??= BuildEncounterEnemyIds(prefab, encounterEnemy);
            encounter.Initialize(cell, encounterEnemies, encounterEnemyIds);
            spawnedMonsterEncounters[cell] = encounter;

            // 스폰 직후 Idle 상태로 초기화한다.
            SetMonsterWalking(encounter, false);
            return true;
        }

        private MonsterPoolEntry PickMonsterPoolEntry(int terrainTier, System.Random random)
        {
            if (!HasMonsterPoolEntries())
            {
                return null;
            }

            List<MonsterPoolEntry> tierEntries = new List<MonsterPoolEntry>();
            for (int i = 0; i < monsterPool.Length; i++)
            {
                MonsterPoolEntry entry = monsterPool[i];
                if (!CanSpawnMapMonsterInTerrainTier(entry, terrainTier) || entry.enemyData == null)
                {
                    continue;
                }

                tierEntries.Add(entry);
            }

            if (tierEntries.Count == 0)
            {
                return null;
            }

            return tierEntries[random.Next(0, tierEntries.Count)];
        }

        private EnemyDataSO PickEncounterEnemy(int prefabIndex)
        {
            return monsterEncounterEnemies != null && prefabIndex >= 0 && prefabIndex < monsterEncounterEnemies.Length
                ? monsterEncounterEnemies[prefabIndex]
                : null;
        }

        private bool HasMonsterForTerrainTier(int terrainTier)
        {
            if (HasMonsterPoolEntries())
            {
                for (int i = 0; i < monsterPool.Length; i++)
                {
                    MonsterPoolEntry entry = monsterPool[i];
                    if (CanSpawnMapMonsterInTerrainTier(entry, terrainTier) && entry.enemyData != null)
                    {
                        return true;
                    }
                }

                return false;
            }

            return monsterPrefabs != null && monsterPrefabs.Length > 0;
        }

        private bool HasMonsterPoolEntries()
        {
            if (monsterPool == null)
            {
                return false;
            }

            for (int i = 0; i < monsterPool.Length; i++)
            {
                if (monsterPool[i] != null && monsterPool[i].prefab != null)
                {
                    return true;
                }
            }

            return false;
        }

        private bool CanSpawnMapMonsterInTerrainTier(MonsterPoolEntry entry, int terrainTier)
        {
            // 높은 지형에서는 낮은 티어의 맵 몬스터도 등장할 수 있게 허용한다.
            return entry != null && entry.prefab != null && entry.terrainTier <= Mathf.Clamp(terrainTier, 1, 3);
        }

        private EnemyDataSO[] BuildPoolEncounterEnemyArray(MonsterPoolEntry selectedEntry, int terrainTier, System.Random random)
        {
            if (selectedEntry == null || selectedEntry.enemyData == null)
            {
                return Array.Empty<EnemyDataSO>();
            }

            List<MonsterPoolEntry> availableEntries = CollectBattleReadyPoolEntries(terrainTier);
            if (availableEntries.Count == 0)
            {
                return new[] { selectedEntry.enemyData };
            }

            // 조우한 맵 몬스터는 반드시 포함하고, 나머지는 같은 풀에서 중복 허용으로 채운다.
            int enemyCount = random.Next(2, 4);
            EnemyDataSO[] enemies = new EnemyDataSO[enemyCount];
            enemies[0] = selectedEntry.enemyData;

            for (int i = 1; i < enemyCount; i++)
            {
                MonsterPoolEntry randomEntry = availableEntries[random.Next(0, availableEntries.Count)];
                enemies[i] = randomEntry.enemyData;
            }

            return enemies;
        }

        private List<MonsterPoolEntry> CollectBattleReadyPoolEntries(int terrainTier)
        {
            List<MonsterPoolEntry> entries = new List<MonsterPoolEntry>();
            if (monsterPool == null)
            {
                return entries;
            }

            for (int i = 0; i < monsterPool.Length; i++)
            {
                MonsterPoolEntry entry = monsterPool[i];
                if (CanSpawnMapMonsterInTerrainTier(entry, terrainTier) && entry.enemyData != null)
                {
                    entries.Add(entry);
                }
            }

            return entries;
        }

        private Transform GetMonsterRoot()
        {
            if (monsterRoot != null)
            {
                return monsterRoot;
            }

            GameObject rootObject = new GameObject("Monsters");
            rootObject.transform.SetParent(transform, false);
            monsterRoot = rootObject.transform;
            return monsterRoot;
        }

        private void Shuffle(List<Vector2Int> cells, System.Random random)
        {
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int swapIndex = random.Next(0, i + 1);
                (cells[i], cells[swapIndex]) = (cells[swapIndex], cells[i]);
            }
        }

        private int PickRandomIndex<T>(T[] values, System.Random random)
        {
            if (values == null || values.Length == 0)
            {
                return -1;
            }

            return random.Next(0, values.Length);
        }

        private EnemyDataSO[] BuildEncounterEnemyArray(EnemyDataSO enemyData)
        {
            if (enemyData == null)
            {
                return Array.Empty<EnemyDataSO>();
            }

            return new[] { enemyData };
        }

        private string[] BuildEncounterEnemyIds(GameObject prefab, EnemyDataSO enemyData)
        {
            if (enemyData != null)
            {
                string preferredId = !string.IsNullOrWhiteSpace(enemyData.enemyId) ? enemyData.enemyId : enemyData.enemyName;
                if (!string.IsNullOrWhiteSpace(preferredId))
                {
                    return new[] { preferredId };
                }
            }

            if (prefab == null)
            {
                return Array.Empty<string>();
            }

            string normalizedName = NormalizeEncounterId(prefab.name);
            return string.IsNullOrWhiteSpace(normalizedName) ? Array.Empty<string>() : new[] { normalizedName };
        }

        private string[] BuildEncounterEnemyIds(EnemyDataSO[] enemies)
        {
            if (enemies == null || enemies.Length == 0)
            {
                return Array.Empty<string>();
            }

            List<string> enemyIds = new List<string>();
            for (int i = 0; i < enemies.Length && i < 3; i++)
            {
                EnemyDataSO enemyData = enemies[i];
                if (enemyData == null)
                {
                    continue;
                }

                string preferredId = !string.IsNullOrWhiteSpace(enemyData.enemyId) ? enemyData.enemyId : enemyData.enemyName;
                if (!string.IsNullOrWhiteSpace(preferredId))
                {
                    enemyIds.Add(preferredId);
                }
            }

            return enemyIds.ToArray();
        }

        private string NormalizeEncounterId(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return string.Empty;
            }

            string normalized = source.Replace("(Clone)", string.Empty).Trim();
            if (normalized.EndsWith("_Map", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(0, normalized.Length - 4);
            }

            return normalized.Trim();
        }

    }
}
