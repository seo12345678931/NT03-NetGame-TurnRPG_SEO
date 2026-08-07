using System;
using UnityEngine;

public enum EventNextRouteMode
{
    Fixed,
    RandomCandidate
}

[Serializable]
public class EventChoiceData
{
    [Header("Choice Text")]
    public string choiceText;

    [TextArea(2, 4)]
    public string resultText;

    [Header("Result")]
    public EventResultType resultType = EventResultType.None;

    public int value;

    [Header("Item Reward")]
    public ItemDataSO itemReward;
    public int itemCount = 1;

    [Header("Shop")]
    public ShopDataSO shopData;

    [Header("Battle")]
    public EnemyDataSO[] eventBattleEnemies;
    public string[] eventBattleEnemyIds;
    public BossDataSO bossData;
    public string battleSceneName = "GameScene";
    public string battleReturnSceneName = "Map";

    [Header("Next Event")]
    public EventDataSO nextEventData;
    public EventNextRouteMode nextRouteMode = EventNextRouteMode.Fixed;
    public EventDataSO[] nextEventCandidates;
    public bool showResultBeforeNextEvent = true;

    [Header("Flow")]
    public bool closeEventAfterSelect = true;
    public bool returnToMapAfterSelect = true;

    public EventDataSO ResolveNextEvent(int seed)
    {
        if (nextRouteMode != EventNextRouteMode.RandomCandidate || nextEventCandidates == null || nextEventCandidates.Length == 0)
        {
            return nextEventData;
        }

        int validCount = 0;
        for (int i = 0; i < nextEventCandidates.Length; i++)
        {
            if (nextEventCandidates[i] != null)
            {
                validCount++;
            }
        }

        if (validCount <= 0)
        {
            return nextEventData;
        }

        int targetIndex = Mathf.Abs(seed) % validCount;
        int currentIndex = 0;

        for (int i = 0; i < nextEventCandidates.Length; i++)
        {
            if (nextEventCandidates[i] == null)
            {
                continue;
            }

            if (currentIndex == targetIndex)
            {
                return nextEventCandidates[i];
            }

            currentIndex++;
        }

        return nextEventData;
    }
}
