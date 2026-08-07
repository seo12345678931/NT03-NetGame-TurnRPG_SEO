using System.Collections.Generic;
using TurnRPG.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EventResultApplier
{
    public static void Apply(EventChoiceData choice)
    {
        if (choice == null)
            return;

        switch (choice.resultType)
        {
            case EventResultType.None:
                Debug.Log("[EventResult] No effect.");
                break;

            case EventResultType.HealParty:
                HealParty(choice.value);
                break;

            case EventResultType.DamageParty:
                DamageParty(choice.value);
                break;

            case EventResultType.GainGold:
                GainGold(choice.value);
                break;

            case EventResultType.LoseGold:
                LoseGold(choice.value);
                break;

            case EventResultType.GainReward:
                GainReward();
                break;

            case EventResultType.GainRelic:
                GainRelic();
                break;

            case EventResultType.AddCurse:
                AddCurse();
                break;

            case EventResultType.RemoveCurse:
                RemoveCurse();
                break;

            case EventResultType.UpgradeAttack:
                UpgradeAttack(choice.value);
                break;

            case EventResultType.UpgradeDefense:
                UpgradeDefense(choice.value);
                break;

            case EventResultType.HealLowestHpMember:
                HealLowestHpMember(choice.value);
                break;

            case EventResultType.DamageLowestHpMember:
                DamageLowestHpMember(choice.value);
                break;

            case EventResultType.UpgradeMaxHp:
                UpgradeMaxHp(choice.value);
                break;

            case EventResultType.UpgradeSpeed:
                UpgradeSpeed(choice.value);
                break;

            case EventResultType.SacrificeHpForAttack:
                SacrificeHpForAttack(choice.value);
                break;

            case EventResultType.OpenShop:
                OpenShop();
                break;

            case EventResultType.StartBattle:
                StartBattle(choice);
                break;

            case EventResultType.StartBossBattle:
                StartBossBattle(choice);
                break;

            case EventResultType.GainItem:
                GainItem(choice.itemReward, choice.itemCount);
                break;

            case EventResultType.ReturnToMap:
                Debug.Log("[EventResult] Return to map.");
                break;

            default:
                Debug.LogWarning($"[EventResult] Unhandled result type: {choice.resultType}");
                break;
        }
    }

    private static void HealLowestHpMember(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null || partyData.members.Count == 0)
        {
            Debug.LogWarning("[EventResult] HealLowestHpMember 실패 - 파티 데이터가 없습니다.");
            return;
        }

        CharacterRuntimeData target = partyData.members[0];

        for (int i = 1; i < partyData.members.Count; i++)
        {
            if (partyData.members[i].currentHp < target.currentHp)
            {
                target = partyData.members[i];
            }
        }

        target.Heal(value);
        Debug.Log($"[EventResult] Heal lowest HP member: {target.characterName}, Value: {value}");
    }

    private static void DamageLowestHpMember(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null || partyData.members.Count == 0)
        {
            Debug.LogWarning("[EventResult] DamageLowestHpMember 실패 - 파티 데이터가 없습니다.");
            return;
        }

        CharacterRuntimeData target = partyData.members[0];

        for (int i = 1; i < partyData.members.Count; i++)
        {
            if (partyData.members[i].currentHp < target.currentHp)
            {
                target = partyData.members[i];
            }
        }

        target.TakeFixedDamage(value);
        Debug.Log($"[EventResult] Damage lowest HP member: {target.characterName}, Value: {value}");
    }

    private static void UpgradeMaxHp(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null)
        {
            Debug.LogWarning("[EventResult] UpgradeMaxHp 실패 - PartyRuntimeData가 없습니다.");
            return;
        }

        for (int i = 0; i < partyData.members.Count; i++)
        {
            partyData.members[i].maxHp += value;
            partyData.members[i].currentHp += value;
        }

        Debug.Log($"[EventResult] Upgrade max HP all party: {value}");
    }

    private static void UpgradeSpeed(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null)
        {
            Debug.LogWarning("[EventResult] UpgradeSpeed 실패 - PartyRuntimeData가 없습니다.");
            return;
        }

        for (int i = 0; i < partyData.members.Count; i++)
        {
            partyData.members[i].speed += value;
        }

        Debug.Log($"[EventResult] Upgrade speed all party: {value}");
    }

    private static void SacrificeHpForAttack(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null)
        {
            Debug.LogWarning("[EventResult] SacrificeHpForAttack 실패 - PartyRuntimeData가 없습니다.");
            return;
        }

        int damageValue = Mathf.Max(1, value);
        int attackValue = Mathf.Max(1, value / 2);

        for (int i = 0; i < partyData.members.Count; i++)
        {
            partyData.members[i].TakeFixedDamage(damageValue);
            partyData.members[i].attackPower += attackValue;
        }

        Debug.Log($"[EventResult] Sacrifice HP for attack. Damage: {damageValue}, Attack: {attackValue}");
    }

    private static void HealParty(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null)
        {
            Debug.LogWarning("[EventResult] HealParty 실패 - PartyRuntimeData가 없습니다.");
            return;
        }

        for (int i = 0; i < partyData.members.Count; i++)
        {
            partyData.members[i].Heal(value);
        }

        Debug.Log($"[EventResult] Heal party: {value}");
    }

    private static void DamageParty(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null)
        {
            Debug.LogWarning("[EventResult] DamageParty 실패 - PartyRuntimeData가 없습니다.");
            return;
        }

        for (int i = 0; i < partyData.members.Count; i++)
        {
            partyData.members[i].TakeFixedDamage(value);
        }

        Debug.Log($"[EventResult] Damage party: {value}");
    }

    private static void UpgradeAttack(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null)
        {
            Debug.LogWarning("[EventResult] UpgradeAttack 실패 - PartyRuntimeData가 없습니다.");
            return;
        }

        for (int i = 0; i < partyData.members.Count; i++)
        {
            partyData.members[i].attackPower += value;
        }

        Debug.Log($"[EventResult] Upgrade attack all party: {value}");
    }

    private static void UpgradeDefense(int value)
    {
        PartyRuntimeData partyData = GetPartyData();
        if (partyData == null)
        {
            Debug.LogWarning("[EventResult] UpgradeDefense 실패 - PartyRuntimeData가 없습니다.");
            return;
        }

        for (int i = 0; i < partyData.members.Count; i++)
        {
            partyData.members[i].defensePower += value;
        }

        Debug.Log($"[EventResult] Upgrade defense all party: {value}");
    }

    private static PartyRuntimeData GetPartyData()
    {
        if (GameRuntime.Inst == null)
        {
            return null;
        }

        return GameRuntime.Inst.partyData;
    }

    private static void GainGold(int value)
    {
        if (GameRuntime.Inst == null)
        {
            Debug.LogWarning("[EventResult] GainGold 실패 - GameRuntime이 없습니다.");
            return;
        }

        if (GameRuntime.Inst.currencyData == null)
        {
            GameRuntime.Inst.currencyData = new CurrencyRuntimeData();
        }

        GameRuntime.Inst.currencyData.AddGold(value);

        Debug.Log($"[EventResult] Gain gold: {value}");
    }

    private static void LoseGold(int value)
    {
        if (GameRuntime.Inst == null)
        {
            Debug.LogWarning("[EventResult] LoseGold 실패 - GameRuntime이 없습니다.");
            return;
        }

        if (GameRuntime.Inst.currencyData == null)
        {
            GameRuntime.Inst.currencyData = new CurrencyRuntimeData();
        }

        bool success = GameRuntime.Inst.currencyData.TrySpendGold(value);

        if (success)
        {
            Debug.Log($"[EventResult] Lose gold: {value}");
        }
        else
        {
            Debug.LogWarning($"[EventResult] LoseGold 실패 - 골드 부족. Need: {value}, Current: {GameRuntime.Inst.currencyData.gold}");
        }
    }

    private static void GainReward()
    {
        Debug.Log("[EventResult] Gain reward.");
        // TODO: 보상 선택 UI 연결
    }

    private static void GainRelic()
    {
        Debug.Log("[EventResult] Gain relic.");
        // TODO: RelicRuntime.AddRelic()
    }

    private static void AddCurse()
    {
        Debug.Log("[EventResult] Add curse.");
        // TODO: CurseRuntime.AddCurse()
    }

    private static void RemoveCurse()
    {
        Debug.Log("[EventResult] Remove curse.");
        // TODO: CurseRuntime.RemoveRandomCurse()
    }

    private static void UpgradeSkill()
    {
        Debug.Log("[EventResult] Upgrade skill.");
        // TODO: SkillUpgradeRuntime 연결
    }

    private static void OpenShop()
    {
        Debug.Log("[EventResult] Open shop.");
        // TODO: ShopPanel 열기
    }

    private static void StartBattle(EventChoiceData choice)
    {
        if (choice == null)
        {
            Debug.LogWarning("[EventResult] StartBattle 실패 - choice가 null입니다.");
            return;
        }

        EnemyDataSO[] encounterEnemies = BuildEventEncounterEnemies(choice.eventBattleEnemies);
        if (encounterEnemies.Length == 0)
        {
            Debug.LogWarning("[EventResult] StartBattle 실패 - eventBattleEnemies가 비어 있습니다.");
            return;
        }

        string[] encounterEnemyIds = BuildEnemyIds(encounterEnemies, choice.eventBattleEnemyIds);

        // 네트워크 세션이 살아 있으면 CoopSessionManager가 전투씬 로드를 담당한다.
        if (CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsSpawned)
        {
            if (!CoopSessionManager.Instance.IsHost)
            {
                return;
            }

            CoopSessionManager.Instance.StartEventBattle(encounterEnemies, encounterEnemyIds);
            return;
        }

        // 이벤트 신 단독 테스트용 fallback.
        GameRuntime runtime = GameRuntime.EnsureInstance();
        runtime.SetEncounter(
            encounterEnemies,
            encounterEnemyIds,
            Vector3Int.zero,
            string.IsNullOrWhiteSpace(choice.battleReturnSceneName) ? "Map" : choice.battleReturnSceneName,
            EncounterBackgroundType.Event
        );

        string sceneName = string.IsNullOrWhiteSpace(choice.battleSceneName)
            ? "GameScene"
            : choice.battleSceneName;

        SceneManager.LoadScene(sceneName);

        Debug.Log($"[EventResult] 이벤트 전투 시작 - Scene: {sceneName}, EnemyCount: {encounterEnemies.Length}");
    }

    private static void StartBossBattle(EventChoiceData choice)
    {
        if (choice == null)
        {
            Debug.LogWarning("[EventResult] StartBossBattle failed - choice is null.");
            return;
        }

        BossDataSO bossData = choice.bossData;
        EnemyDataSO[] bossEnemies = BuildBossEncounterEnemies(choice);
        if (bossEnemies.Length == 0)
        {
            Debug.LogWarning("[EventResult] StartBossBattle failed - BossDataSO or encounter data is missing.");
            return;
        }

        string[] bossEnemyIds = BuildEnemyIds(bossEnemies, BuildBossEncounterEnemyIds(choice));
        string returnSceneName = bossData != null && !string.IsNullOrWhiteSpace(bossData.battleReturnSceneName)
            ? bossData.battleReturnSceneName
            : (!string.IsNullOrWhiteSpace(choice.battleReturnSceneName) ? choice.battleReturnSceneName : "Map");

        if (CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsSpawned)
        {
            if (!CoopSessionManager.Instance.IsHost)
            {
                return;
            }

            CoopSessionManager.Instance.StartEventBossBattle(bossEnemies, bossEnemyIds);
            return;
        }

        GameRuntime runtime = GameRuntime.EnsureInstance();
        runtime.SetEncounter(bossEnemies, bossEnemyIds, Vector3Int.zero, returnSceneName, true);

        string sceneName = bossData != null && !string.IsNullOrWhiteSpace(bossData.battleSceneName)
            ? bossData.battleSceneName
            : (!string.IsNullOrWhiteSpace(choice.battleSceneName) ? choice.battleSceneName : "GameScene");

        SceneManager.LoadScene(sceneName);

        string bossName = bossData != null && !string.IsNullOrWhiteSpace(bossData.bossName) ? bossData.bossName : "Event Boss";
        Debug.Log($"[EventResult] Boss battle started - Boss: {bossName}, Scene: {sceneName}, EnemyCount: {bossEnemies.Length}");
    }

    private static string[] BuildEnemyIds(EnemyDataSO[] enemies, string[] overrideIds)
    {
        if (enemies == null)
        {
            return System.Array.Empty<string>();
        }

        string[] ids = new string[enemies.Length];

        for (int i = 0; i < enemies.Length; i++)
        {
            if (overrideIds != null
                && i < overrideIds.Length
                && IsValidEnemyIdOverride(overrideIds[i]))
            {
                ids[i] = overrideIds[i];
                continue;
            }

            EnemyDataSO enemy = enemies[i];

            if (enemy == null)
            {
                ids[i] = string.Empty;
                continue;
            }

            ids[i] = !string.IsNullOrWhiteSpace(enemy.enemyId)
                ? enemy.enemyId
                : enemy.enemyName;
        }

        return ids;
    }

    private static bool IsValidEnemyIdOverride(string enemyId)
    {
        return !string.IsNullOrWhiteSpace(enemyId) && enemyId != "0";
    }

    private static EnemyDataSO[] BuildBossEncounterEnemies(EventChoiceData choice)
    {
        const int maxBossEnemyCount = 3;
        List<EnemyDataSO> encounterEnemies = new List<EnemyDataSO>(maxBossEnemyCount);

        if (choice?.bossData != null)
        {
            EnemyDataSO[] bossEnemies = choice.bossData.BossEnemies;
            for (int i = 0; i < bossEnemies.Length && encounterEnemies.Count < maxBossEnemyCount; i++)
            {
                AddEnemyIfValid(encounterEnemies, bossEnemies[i]);
            }
        }

        if (choice?.eventBattleEnemies != null)
        {
            for (int i = 0; i < choice.eventBattleEnemies.Length && encounterEnemies.Count < maxBossEnemyCount; i++)
            {
                AddEnemyIfValid(encounterEnemies, choice.eventBattleEnemies[i]);
            }
        }

        return encounterEnemies.ToArray();
    }

    private static string[] BuildBossEncounterEnemyIds(EventChoiceData choice)
    {
        const int maxBossEnemyCount = 3;
        List<string> enemyIds = new List<string>(maxBossEnemyCount);

        if (choice?.bossData != null)
        {
            AddEnemyIdsForCount(enemyIds, choice.bossData.BossEnemyIds, choice.bossData.BossEnemies.Length, maxBossEnemyCount);
        }

        AddEnemyIdsForCount(enemyIds, choice?.eventBattleEnemyIds, choice?.eventBattleEnemies?.Length ?? 0, maxBossEnemyCount);
        return enemyIds.ToArray();
    }

    private static void AddEnemyIdsForCount(List<string> enemyIds, string[] sourceIds, int sourceCount, int maxCount)
    {
        for (int i = 0; i < sourceCount && enemyIds.Count < maxCount; i++)
        {
            enemyIds.Add(sourceIds != null && i < sourceIds.Length ? sourceIds[i] : string.Empty);
        }
    }

    private static EnemyDataSO[] BuildEventEncounterEnemies(EnemyDataSO[] configuredEnemies)
    {
        const int maxEventEnemyCount = 3;

        if (configuredEnemies == null || configuredEnemies.Length == 0)
        {
            return System.Array.Empty<EnemyDataSO>();
        }

        List<EnemyDataSO> encounterEnemies = new List<EnemyDataSO>(maxEventEnemyCount);

        for (int i = 0; i < configuredEnemies.Length && encounterEnemies.Count < maxEventEnemyCount; i++)
        {
            AddEnemyIfValid(encounterEnemies, configuredEnemies[i]);
        }

        if (encounterEnemies.Count >= maxEventEnemyCount)
        {
            return encounterEnemies.ToArray();
        }

        List<EnemyDataSO> candidateEnemies = CollectAdditionalEventEnemies(encounterEnemies);
        while (encounterEnemies.Count < maxEventEnemyCount && candidateEnemies.Count > 0)
        {
            int candidateIndex = UnityEngine.Random.Range(0, candidateEnemies.Count);
            EnemyDataSO enemy = candidateEnemies[candidateIndex];
            candidateEnemies.RemoveAt(candidateIndex);
            AddEnemyIfValid(encounterEnemies, enemy);
        }

        return encounterEnemies.ToArray();
    }

    private static List<EnemyDataSO> CollectAdditionalEventEnemies(List<EnemyDataSO> selectedEnemies)
    {
        EnemyDataSO[] loadedEnemies = Resources.FindObjectsOfTypeAll<EnemyDataSO>();
        List<EnemyDataSO> candidates = new List<EnemyDataSO>();

        for (int i = 0; i < loadedEnemies.Length; i++)
        {
            EnemyDataSO enemy = loadedEnemies[i];
            if (enemy == null || enemy.enemyType == EnemyType.Boss || selectedEnemies.Contains(enemy) || candidates.Contains(enemy))
            {
                continue;
            }

            candidates.Add(enemy);
        }

        return candidates;
    }

    private static void AddEnemyIfValid(List<EnemyDataSO> enemies, EnemyDataSO enemy)
    {
        if (enemy == null || enemies.Contains(enemy))
        {
            return;
        }

        enemies.Add(enemy);
    }

    private static void GainItem(ItemDataSO itemData, int count)
    {
        if (GameRuntime.Inst == null)
        {
            Debug.LogWarning("[EventResult] GainItem 실패 - GameRuntime이 없습니다.");
            return;
        }

        if (itemData == null)
        {
            Debug.LogWarning("[EventResult] GainItem 실패 - itemData가 없습니다.");
            return;
        }

        if (InventoryManager.Inst == null)
        {
            Debug.LogWarning("[EventResult] GainItem - InventoryManager가 없습니다.");
            return;
        }

        // 이벤트에서는 claiming character를 특정하기 어려우므로 파티 첫 번째 멤버에게 귀속
        // TODO: 이벤트 씬에서 캐릭터 선택 UI 구현 후 claimingCharacter를 전달하세요
        PartyRuntimeData party = GameRuntime.Inst.partyData;
        if (party == null || party.members.Count == 0)
        {
            Debug.LogWarning("[EventResult] GainItem 실패 - 파티 데이터가 없습니다.");
            return;
        }

        CharacterRuntimeData target = party.members[0];

        if (itemData.itemType == ItemType.Relic)
            InventoryManager.Inst.AddRelic(itemData, target);
        else
            InventoryManager.Inst.AddToPersonalInventory(itemData, target, count);

        Debug.Log($"[EventResult] Gain item: {itemData.itemName} x{count} → {target.characterName}");
    }
}
