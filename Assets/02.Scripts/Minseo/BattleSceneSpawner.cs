using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1000)]
public class BattleSceneSpawner : MonoBehaviour
{
    [Serializable]
    private class EnemyPrefabMapping
    {
        public EnemyDataSO enemyData;
        public GameObject battlePrefab;
    }

    [Header("Player Spawn Points")]
    [SerializeField] private Transform tankerSpawnPoint;
    [SerializeField] private Transform dealerSpawnPoint;
    [SerializeField] private Transform supporterSpawnPoint;

    [Header("Enemy Spawn Points")]
    [SerializeField] private Transform[] enemySpawnPoints;

    [Header("Player Prefabs")]
    [SerializeField] private GameObject knightPrefab;
    [SerializeField] private GameObject archerPrefab;
    [SerializeField] private GameObject pristPrefab;

    [Header("Enemy Prefab Mappings")]
    [SerializeField] private List<EnemyPrefabMapping> enemyPrefabMappings = new List<EnemyPrefabMapping>();

    [Header("Spawn Roots")]
    [SerializeField] private Transform playerRoot;
    [SerializeField] private Transform enemyRoot;

    [Header("Background Names")]
    [SerializeField] private string backgroundRootName = "Background";
    [SerializeField] private string ground1BackgroundName = "Ground1";
    [SerializeField] private string ground2BackgroundName = "Ground2";
    [SerializeField] private string eventBackgroundName = "Event";
    [SerializeField] private string bossBackgroundName = "Boss";

    private readonly Dictionary<CharacterRole, GameObject> playerPrefabByRole = new Dictionary<CharacterRole, GameObject>();
    private readonly Dictionary<EnemyDataSO, GameObject> enemyPrefabByData = new Dictionary<EnemyDataSO, GameObject>();
    private readonly List<GameObject> disabledTemplates = new List<GameObject>();
    private bool isSpawned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!string.Equals(scene.name, "GameScene", StringComparison.Ordinal))
        {
            return;
        }

        // 씬에 직렬화된 스포너가 있으면 프리팹 참조를 가진 기존 컴포넌트를 그대로 사용한다.
        if (FindFirstObjectByType<BattleSceneSpawner>() != null)
        {
            return;
        }

        TurnManager turnManager = FindFirstObjectByType<TurnManager>();
        if (turnManager == null)
        {
            return;
        }

        turnManager.gameObject.AddComponent<BattleSceneSpawner>();
    }

    private System.Collections.IEnumerator Start()
    {
        if (TryGetComponent(out BattleUnit _))
        {
            // 적/플레이어 전투 유닛 프리팹에 잘못 붙은 스포너는 중복 스폰을 막기 위해 실행하지 않는다.
            enabled = false;
            yield break;
        }

        // 씬 Awake 단계가 끝난 뒤 생성해야 로드 중 재귀 활성화를 피할 수 있다.
        yield return null;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            float waitElapsed = 0f;
            const float maxWait = 3f;
            while (waitElapsed < maxWait && (GameRuntime.Inst == null || !GameRuntime.Inst.hasActiveEncounter))
            {
                waitElapsed += Time.deltaTime;
                yield return null;
            }
        }

        TrySpawnBattleUnits();
    }

    // 맵 조우로 들어온 전투 씬만 런타임 데이터로 다시 배치한다.
    private void TrySpawnBattleUnits()
    {
        if (isSpawned)
        {
            return;
        }

        GameRuntime runtime = GameRuntime.Inst;
        if (runtime == null || !runtime.hasActiveEncounter)
        {
            return;
        }

        ApplyEncounterBackground(runtime.encounterBackgroundType);
        BuildPlayerPrefabMap();
        BuildEnemyPrefabMap();
        EnsureDefaultReferences();
        DisableSceneTemplates();

        SpawnPlayers(runtime.partyData);
        EnemyDataSO[] encounterEnemies = ResolveEncounterEnemiesForScene(runtime.currentEncounterEnemies, runtime.currentEncounterEnemyIds);
        SpawnEnemies(encounterEnemies);

        isSpawned = true;
    }

    private EnemyDataSO[] ResolveEncounterEnemiesForScene(EnemyDataSO[] fallbackEnemies, string[] enemyIds)
    {
        if (enemyIds == null || enemyIds.Length == 0)
        {
            return fallbackEnemies;
        }

        List<EnemyDataSO> resolvedEnemies = new List<EnemyDataSO>();
        for (int i = 0; i < enemyIds.Length; i++)
        {
            string enemyId = enemyIds[i]?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(enemyId))
            {
                continue;
            }

            if (TryFindMappedEnemyData(enemyId, out EnemyDataSO enemyData))
            {
                // 네트워크 이벤트 전투는 서버가 보낸 enemyId 순서를 기준으로 씬 매핑의 EnemyData를 사용한다.
                resolvedEnemies.Add(enemyData);
            }
            else if (fallbackEnemies != null && i < fallbackEnemies.Length && fallbackEnemies[i] != null)
            {
                resolvedEnemies.Add(fallbackEnemies[i]);
            }
        }

        return resolvedEnemies.Count > 0 ? resolvedEnemies.ToArray() : fallbackEnemies;
    }

    private bool TryFindMappedEnemyData(string enemyId, out EnemyDataSO enemyData)
    {
        enemyData = null;
        for (int i = 0; i < enemyPrefabMappings.Count; i++)
        {
            EnemyPrefabMapping mapping = enemyPrefabMappings[i];
            if (mapping == null || mapping.enemyData == null)
            {
                continue;
            }

            if (IsSameEnemyId(mapping.enemyData, enemyId))
            {
                enemyData = mapping.enemyData;
                return true;
            }
        }

        return false;
    }

    private bool IsSameEnemyId(EnemyDataSO enemyData, string enemyId)
    {
        if (enemyData == null || string.IsNullOrWhiteSpace(enemyId))
        {
            return false;
        }

        return string.Equals(enemyData.enemyId, enemyId, StringComparison.OrdinalIgnoreCase)
               || string.Equals(enemyData.enemyName, enemyId, StringComparison.OrdinalIgnoreCase)
               || string.Equals(enemyData.name, enemyId, StringComparison.OrdinalIgnoreCase);
    }

    public void RefreshEncounterBackground(EncounterBackgroundType backgroundType)
    {
        // 네트워크 배경 동기화가 늦게 도착해도 현재 전투 배경을 다시 맞춘다.
        ApplyEncounterBackground(backgroundType);
    }

    private void ApplyEncounterBackground(EncounterBackgroundType backgroundType)
    {
        Transform backgroundRoot = FindSceneTransformByName(backgroundRootName);
        if (backgroundRoot == null)
        {
            return;
        }

        Transform target = FindBackgroundTransform(backgroundRoot, backgroundType);
        for (int i = 0; i < backgroundRoot.childCount; i++)
        {
            Transform child = backgroundRoot.GetChild(i);
            if (child != null)
            {
                child.gameObject.SetActive(child == target);
            }
        }
    }

    private Transform FindBackgroundTransform(Transform root, EncounterBackgroundType backgroundType)
    {
        string preferredName = GetBackgroundName(backgroundType);
        Transform target = FindChildByName(root, preferredName);
        if (target != null)
        {
            return target;
        }

        target = FindChildByKeyword(root, backgroundType.ToString());
        if (target != null)
        {
            return target;
        }

        // 이름을 아직 안 맞춘 씬에서는 Background 자식 순서로 Ground1/Ground2/Event/Boss를 매핑한다.
        int fallbackIndex = Mathf.Clamp((int)backgroundType, 0, root.childCount - 1);
        return root.childCount > fallbackIndex ? root.GetChild(fallbackIndex) : null;
    }

    private string GetBackgroundName(EncounterBackgroundType backgroundType)
    {
        return backgroundType switch
        {
            EncounterBackgroundType.Ground2 => ground2BackgroundName,
            EncounterBackgroundType.Event => eventBackgroundName,
            EncounterBackgroundType.Boss => bossBackgroundName,
            _ => ground1BackgroundName
        };
    }

    private Transform FindSceneTransformByName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
        {
            return null;
        }

        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i] != null && transforms[i].name == objectName)
            {
                return transforms[i];
            }
        }

        return null;
    }

    private Transform FindChildByName(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
        {
            return null;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child != null && string.Equals(child.name, childName, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
        }

        return null;
    }

    private Transform FindChildByKeyword(Transform root, string keyword)
    {
        if (root == null || string.IsNullOrWhiteSpace(keyword))
        {
            return null;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child != null && child.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return child;
            }
        }

        return null;
    }

    private void BuildPlayerPrefabMap()
    {
        playerPrefabByRole.Clear();

        if (knightPrefab != null)
        {
            playerPrefabByRole[CharacterRole.Tanker] = knightPrefab;
        }

        if (archerPrefab != null)
        {
            playerPrefabByRole[CharacterRole.Dealer] = archerPrefab;
        }

        if (pristPrefab != null)
        {
            playerPrefabByRole[CharacterRole.Supporter] = pristPrefab;
        }
    }

    private void BuildEnemyPrefabMap()
    {
        enemyPrefabByData.Clear();

        for (int i = 0; i < enemyPrefabMappings.Count; i++)
        {
            EnemyPrefabMapping mapping = enemyPrefabMappings[i];
            if (mapping == null || mapping.enemyData == null || mapping.battlePrefab == null)
            {
                continue;
            }

            enemyPrefabByData[mapping.enemyData] = mapping.battlePrefab;
        }
    }

    private void EnsureDefaultReferences()
    {
        if (playerRoot == null)
        {
            GameObject playerObject = GameObject.Find("Player");
            if (playerObject != null)
            {
                playerRoot = playerObject.transform;
            }
        }

        if (enemyRoot == null)
        {
            GameObject enemyRootObject = new GameObject("RuntimeEnemies");
            enemyRoot = enemyRootObject.transform;
        }

        CachePlayerTemplatesFromScene();
        CacheEnemyTemplatesFromScene();
        EnsureSpawnPointDefaults();
    }

    // 씬에 이미 있는 전투 유닛을 템플릿으로 재사용한다.
    private void CachePlayerTemplatesFromScene()
    {
        if (playerRoot == null)
        {
            return;
        }

        BattleUnit[] units = playerRoot.GetComponentsInChildren<BattleUnit>(true);
        for (int i = 0; i < units.Length; i++)
        {
            BattleUnit unit = units[i];
            if (unit == null || unit.characterData == null)
            {
                continue;
            }

            CharacterRole role = unit.characterData.role;
            if (!playerPrefabByRole.ContainsKey(role))
            {
                playerPrefabByRole[role] = unit.gameObject;
            }
        }
    }

    private void CacheEnemyTemplatesFromScene()
    {
        BattleUnit[] units = FindAllSceneBattleUnits();
        for (int i = 0; i < units.Length; i++)
        {
            BattleUnit unit = units[i];
            if (unit == null || unit.isPlayer || unit.enemyData == null)
            {
                continue;
            }

            if (!enemyPrefabByData.ContainsKey(unit.enemyData))
            {
                enemyPrefabByData[unit.enemyData] = unit.gameObject;
            }
        }
    }

    private void EnsureSpawnPointDefaults()
    {
        if (tankerSpawnPoint == null)
        {
            tankerSpawnPoint = CreateSpawnPoint("TankerSpawnPoint", FindPlayerTemplatePosition(CharacterRole.Tanker, new Vector3(-1f, 0f, 0f)), playerRoot);
        }

        if (dealerSpawnPoint == null)
        {
            dealerSpawnPoint = CreateSpawnPoint("DealerSpawnPoint", FindPlayerTemplatePosition(CharacterRole.Dealer, new Vector3(-2f, -0.5f, 0f)), playerRoot);
        }

        if (supporterSpawnPoint == null)
        {
            supporterSpawnPoint = CreateSpawnPoint("SupporterSpawnPoint", FindPlayerTemplatePosition(CharacterRole.Supporter, new Vector3(-1.5f, 0f, 0f)), playerRoot);
        }

        if (enemySpawnPoints == null || enemySpawnPoints.Length == 0)
        {
            enemySpawnPoints = new[]
            {
                CreateSpawnPoint("EnemySpawnPoint_0", FindEnemyTemplatePosition(0, new Vector3(2f, 0f, 3.74f)), enemyRoot),
                CreateSpawnPoint("EnemySpawnPoint_1", FindEnemyTemplatePosition(1, new Vector3(2.81f, -1.82f, 3.7f)), enemyRoot),
                CreateSpawnPoint("EnemySpawnPoint_2", FindEnemyTemplatePosition(2, new Vector3(3.6f, 0f, 3.74f)), enemyRoot)
            };
        }
    }

    private Vector3 FindPlayerTemplatePosition(CharacterRole role, Vector3 fallback)
    {
        if (!playerPrefabByRole.TryGetValue(role, out GameObject template) || template == null)
        {
            return fallback;
        }

        return template.transform.position;
    }

    private Vector3 FindEnemyTemplatePosition(int index, Vector3 fallback)
    {
        BattleUnit[] enemyUnits = FindAllSceneBattleUnits()
            .Where(unit => unit != null && !unit.isPlayer)
            .OrderBy(unit => unit.transform.position.x)
            .ToArray();

        if (index < 0 || index >= enemyUnits.Length || enemyUnits[index] == null)
        {
            return fallback;
        }

        return enemyUnits[index].transform.position;
    }

    private Transform CreateSpawnPoint(string pointName, Vector3 worldPosition, Transform parent)
    {
        GameObject pointObject = new GameObject(pointName);
        Transform point = pointObject.transform;
        if (parent != null)
        {
            point.SetParent(parent, false);
        }

        point.position = worldPosition;
        return point;
    }

    private void DisableSceneTemplates()
    {
        if (playerRoot != null)
        {
            for (int i = 0; i < playerRoot.childCount; i++)
            {
                GameObject child = playerRoot.GetChild(i).gameObject;
                if (child.activeSelf)
                {
                    child.SetActive(false);
                    disabledTemplates.Add(child);
                }
            }
        }

        BattleUnit[] allUnits = FindAllSceneBattleUnits();
        for (int i = 0; i < allUnits.Length; i++)
        {
            BattleUnit unit = allUnits[i];
            if (unit == null || unit.isPlayer || unit.transform.parent == playerRoot)
            {
                continue;
            }

            if (unit.gameObject.activeSelf)
            {
                unit.gameObject.SetActive(false);
                disabledTemplates.Add(unit.gameObject);
            }
        }

        GameObject slimeObject = GameObject.Find("Slime");
        if (slimeObject != null && slimeObject.activeSelf)
        {
            slimeObject.SetActive(false);
            disabledTemplates.Add(slimeObject);
        }
    }

    private void SpawnPlayers(PartyRuntimeData partyData)
    {
        if (partyData == null || partyData.members == null || partyData.members.Count == 0)
        {
            Debug.LogWarning("[BattleSceneSpawner] 파티 데이터가 없어 플레이어를 생성하지 않습니다.");
            return;
        }

        CharacterRuntimeData tanker = partyData.members.FirstOrDefault(member => member != null && member.role == CharacterRole.Tanker);
        CharacterRuntimeData dealer = partyData.members.FirstOrDefault(member => member != null && member.role == CharacterRole.Dealer);
        CharacterRuntimeData supporter = partyData.members.FirstOrDefault(member => member != null && member.role == CharacterRole.Supporter);

        SpawnPlayerForRole(CharacterRole.Tanker, tanker, tankerSpawnPoint);
        SpawnPlayerForRole(CharacterRole.Dealer, dealer, dealerSpawnPoint);
        SpawnPlayerForRole(CharacterRole.Supporter, supporter, supporterSpawnPoint);
    }

    private void SpawnPlayerForRole(CharacterRole role, CharacterRuntimeData runtimeData, Transform spawnPoint)
    {
        if (runtimeData == null || spawnPoint == null)
        {
            return;
        }

        if (!playerPrefabByRole.TryGetValue(role, out GameObject prefab) || prefab == null)
        {
            Debug.LogWarning($"[BattleSceneSpawner] 플레이어 프리팹을 찾지 못했습니다. Role: {role}");
            return;
        }

        GameObject instance = PrepareUnitInstance(prefab, spawnPoint, playerRoot, prefab.name);
        if (instance == null)
        {
            Debug.LogWarning($"[BattleSceneSpawner] 플레이어 유닛 인스턴스 준비에 실패했습니다. Role: {role}");
            return;
        }

        BattleUnit unit = instance.GetComponent<BattleUnit>();
        if (unit == null)
        {
            Debug.LogWarning($"[BattleSceneSpawner] BattleUnit이 없는 플레이어 프리팹입니다. Name: {prefab.name}");
            return;
        }

        unit.ApplyRuntimeData(runtimeData);
        // 네트워크 전투에서 모든 클라이언트가 같은 유닛을 찾을 수 있게 고정 ID를 부여한다.
        unit.battleUnitId = $"player_{role.ToString().ToLowerInvariant()}";
    }

    private void SpawnEnemies(EnemyDataSO[] encounterEnemies)
    {
        if (encounterEnemies == null || encounterEnemies.Length == 0)
        {
            Debug.LogWarning("[BattleSceneSpawner] 조우 적 데이터가 없어 적을 생성하지 않습니다.");
            return;
        }

        for (int i = 0; i < encounterEnemies.Length; i++)
        {
            if (enemySpawnPoints == null || i >= enemySpawnPoints.Length)
            {
                Debug.LogWarning($"[BattleSceneSpawner] 적 스폰 포인트가 부족합니다. Index: {i}");
                continue;
            }

            EnemyDataSO enemyData = encounterEnemies[i];
            if (enemyData == null)
            {
                Debug.LogWarning($"[BattleSceneSpawner] 적 데이터가 비어 있습니다. Index: {i}");
                continue;
            }

            if (!enemyPrefabByData.TryGetValue(enemyData, out GameObject prefab) || prefab == null)
            {
                Debug.LogWarning($"[BattleSceneSpawner] 적 전투 프리팹 매핑이 없습니다. Enemy: {enemyData.enemyName}");
                continue;
            }

            Transform spawnPoint = enemySpawnPoints[i];
            string runtimeName = $"{prefab.name}_{i}";
            GameObject instance = PrepareUnitInstance(prefab, spawnPoint, enemyRoot, runtimeName);
            if (instance == null)
            {
                Debug.LogWarning($"[BattleSceneSpawner] 적 유닛 인스턴스 준비에 실패했습니다. Enemy: {enemyData.enemyName}");
                continue;
            }

            BattleUnit unit = instance.GetComponent<BattleUnit>();
            if (unit == null)
            {
                Debug.LogWarning($"[BattleSceneSpawner] BattleUnit이 없는 적 프리팹입니다. Name: {prefab.name}");
                continue;
            }

            unit.enemyData = enemyData;
            unit.isPlayer = false;
            // 적은 생성 순서를 기준으로 고정 ID를 맞춘다.
            unit.battleUnitId = $"enemy_{i}";
            unit.SetupUnit();
        }
    }

    // 씬 오브젝트를 템플릿으로 쓸 때는 복제하지 않고 재사용해 Awake 재귀를 피한다.
    public bool TrySpawnRuntimeEnemy(EnemyDataSO enemyData, out BattleUnit spawnedUnit)
    {
        spawnedUnit = null;

        if (enemyData == null)
        {
            return false;
        }

        if (enemyPrefabByData.Count == 0)
        {
            BuildEnemyPrefabMap();
            CacheEnemyTemplatesFromScene();
        }

        EnsureDefaultReferences();

        if (!enemyPrefabByData.TryGetValue(enemyData, out GameObject prefab) || prefab == null)
        {
            Debug.LogWarning($"[BattleSceneSpawner] 런타임 소환 실패 - 적 전투 프리팹 매핑 없음. Enemy: {enemyData.enemyName}");
            return false;
        }

        Transform spawnPoint = FindAvailableEnemySpawnPoint();
        if (spawnPoint == null)
        {
            Debug.LogWarning($"[BattleSceneSpawner] 런타임 소환 실패 - 사용 가능한 적 스폰 포인트 없음. Enemy: {enemyData.enemyName}");
            return false;
        }

        int enemyIndex = FindAllSceneBattleUnits().Count(unit => unit != null && !unit.isPlayer);
        GameObject instance = PrepareUnitInstance(prefab, spawnPoint, enemyRoot, $"{prefab.name}_Summon_{enemyIndex}");
        if (instance == null || !instance.TryGetComponent(out spawnedUnit))
        {
            Debug.LogWarning($"[BattleSceneSpawner] 런타임 소환 실패 - BattleUnit 준비 실패. Enemy: {enemyData.enemyName}");
            return false;
        }

        spawnedUnit.enemyData = enemyData;
        spawnedUnit.isPlayer = false;
        spawnedUnit.battleUnitId = $"enemy_{enemyIndex}";
        spawnedUnit.SetupUnit();
        return true;
    }

    private Transform FindAvailableEnemySpawnPoint()
    {
        if (enemySpawnPoints == null || enemySpawnPoints.Length == 0)
        {
            return null;
        }

        BattleUnit[] aliveEnemies = FindAllSceneBattleUnits()
            .Where(unit => unit != null && !unit.isPlayer && unit.currentHp > 0)
            .ToArray();

        for (int i = 0; i < enemySpawnPoints.Length; i++)
        {
            Transform spawnPoint = enemySpawnPoints[i];
            if (spawnPoint == null)
            {
                continue;
            }

            bool occupied = aliveEnemies.Any(unit => Vector3.Distance(unit.transform.position, spawnPoint.position) < 0.1f);
            if (!occupied)
            {
                return spawnPoint;
            }
        }

        return null;
    }

    private GameObject PrepareUnitInstance(GameObject source, Transform spawnPoint, Transform parent, string runtimeName)
    {
        if (source == null || spawnPoint == null)
        {
            return null;
        }

        GameObject instance;
        if (source.scene.IsValid())
        {
            instance = source;
            instance.transform.SetParent(parent, true);
        }
        else
        {
            instance = Instantiate(source, spawnPoint.position, spawnPoint.rotation, parent);
        }

        instance.transform.position = spawnPoint.position;
        instance.transform.rotation = spawnPoint.rotation;
        instance.name = runtimeName;
        instance.SetActive(true);
        return instance;
    }

    private BattleUnit[] FindAllSceneBattleUnits()
    {
        return Resources.FindObjectsOfTypeAll<BattleUnit>()
            .Where(unit => unit != null
                           && unit.gameObject.scene.IsValid()
                           && unit.gameObject.hideFlags == HideFlags.None)
            .ToArray();
    }
}
