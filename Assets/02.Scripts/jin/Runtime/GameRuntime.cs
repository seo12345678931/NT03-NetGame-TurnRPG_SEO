using UnityEngine;

public enum EncounterBackgroundType
{
    Ground1 = 0,
    Ground2 = 1,
    Event = 2,
    Boss = 3
}

public class GameRuntime : MonoBehaviour
{
    public static GameRuntime Inst { get; private set; }

    [Header("Runtime Data")]
    public PartyRuntimeData partyData;

    [Header("Inventory")]
    public InventoryRuntimeData inventoryData;

    [Header("Currency")]
    public CurrencyRuntimeData currencyData;

    [Header("Progress")]
    public int currentNodeIndex = 0;
    public bool isRunStarted = false;
    public int defeatedEnemyCount = 0;
    public int clearedBattleCount = 0;

    [Header("Encounter")]
    public EnemyDataSO[] currentEncounterEnemies;
    public string[] currentEncounterEnemyIds;
    public Vector3Int currentEncounterCell;
    public string encounterReturnSceneName = string.Empty;
    public bool currentEncounterIsBoss = false;
    public EncounterBackgroundType encounterBackgroundType = EncounterBackgroundType.Ground1;
    public bool hasActiveEncounter = false;
    public bool lastEncounterWon = false;

    public static GameRuntime EnsureInstance()
    {
        if (Inst != null)
        {
            return Inst;
        }

        GameObject runtimeObject = new GameObject("GameRuntime");
        return runtimeObject.AddComponent<GameRuntime>();
    }

    private void Awake()
    {
        if (Inst != null && Inst != this)
        {
            Destroy(gameObject);
            return;
        }

        Inst = this;
        DontDestroyOnLoad(gameObject);

        if (partyData == null)
            partyData = new PartyRuntimeData();

        if (inventoryData == null)
            inventoryData = new InventoryRuntimeData();

        if (currencyData == null)
            currencyData = new CurrencyRuntimeData();
    }

    public void StartNewRun()
    {
        partyData = new PartyRuntimeData();
        inventoryData = new InventoryRuntimeData();
        currencyData = new CurrencyRuntimeData();
        currentNodeIndex = 0;
        isRunStarted = true;
        defeatedEnemyCount = 0;
        clearedBattleCount = 0;

        Debug.Log("[GameRuntime] New run started.");
    }

    public void SetParty(PartyRuntimeData newPartyData)
    {
        partyData = newPartyData;
        Debug.Log("[GameRuntime] Party data set.");
    }

    public void MoveToNextNode()
    {
        currentNodeIndex++;
        Debug.Log($"[GameRuntime] Move to node index: {currentNodeIndex}");
    }

    public void ResetRun()
    {
        partyData = new PartyRuntimeData();
        inventoryData = new InventoryRuntimeData();
        currencyData = new CurrencyRuntimeData();
        currentNodeIndex = 0;
        isRunStarted = false;
        defeatedEnemyCount = 0;
        clearedBattleCount = 0;
        ClearEncounter();

        Debug.Log("[GameRuntime] Run reset.");
    }

    public void SetEncounter(EnemyDataSO[] enemies, string[] enemyIds, Vector3Int encounterCell, string returnSceneName, bool isBossEncounter = false)
    {
        SetEncounter(enemies, enemyIds, encounterCell, returnSceneName, isBossEncounter ? EncounterBackgroundType.Boss : EncounterBackgroundType.Ground1);
    }

    public void SetEncounter(EnemyDataSO[] enemies, string[] enemyIds, Vector3Int encounterCell, string returnSceneName, EncounterBackgroundType backgroundType)
    {
        currentEncounterEnemies = enemies ?? System.Array.Empty<EnemyDataSO>();
        currentEncounterEnemyIds = enemyIds ?? System.Array.Empty<string>();
        currentEncounterCell = encounterCell;
        encounterReturnSceneName = returnSceneName ?? string.Empty;
        encounterBackgroundType = backgroundType;
        currentEncounterIsBoss = backgroundType == EncounterBackgroundType.Boss;
        hasActiveEncounter = true;
        lastEncounterWon = false;

        Debug.Log($"[GameRuntime] Encounter set. Cell: {currentEncounterCell}, EnemyCount: {currentEncounterEnemies.Length}, EnemyIdCount: {currentEncounterEnemyIds.Length}, Background: {encounterBackgroundType}");
    }

    public void MarkEncounterVictory()
    {
        lastEncounterWon = true;
        Debug.Log($"[GameRuntime] Encounter victory marked. Cell: {currentEncounterCell}");
    }

    public void ClearEncounter()
    {
        currentEncounterEnemies = System.Array.Empty<EnemyDataSO>();
        currentEncounterEnemyIds = System.Array.Empty<string>();
        currentEncounterCell = default;
        encounterReturnSceneName = string.Empty;
        currentEncounterIsBoss = false;
        encounterBackgroundType = EncounterBackgroundType.Ground1;
        hasActiveEncounter = false;
        lastEncounterWon = false;
    }
}
