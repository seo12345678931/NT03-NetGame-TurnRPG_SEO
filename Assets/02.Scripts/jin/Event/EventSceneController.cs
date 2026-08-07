using UnityEngine;
using TurnRPG.Network;

public class EventSceneController : MonoBehaviour
{
    [Header("Event Database")]
    [SerializeField] private EventDatabaseSO eventDatabase;

    [Header("Scene")]
    [SerializeField] private string runMapSceneName = "Map";

    [Header("Test")]
    [SerializeField] private bool useTestEventInEditor = true;
    [SerializeField] private EventDataSO testEventData;

    [Header("UI")]
    [SerializeField] private UI_EventPanel eventPanel;

    private EventDataSO currentEventData;

    private void OnEnable()
    {
        SubscribeSessionEvents();
    }

    private void OnDisable()
    {
        UnsubscribeSessionEvents();
    }

    private void Start()
    {
        LoadCurrentEvent();
    }

    private void LoadCurrentEvent()
    {
        currentEventData = null;

        // 멀티 이벤트 진행 중에는 서버가 동기화한 activeEventId를 가장 먼저 반영한다.
        bool loadedFromCoopSession = TryLoadEventFromCoopSession();

        if (!loadedFromCoopSession && Sg_EventRuntime.Inst != null)
        {
            currentEventData = Sg_EventRuntime.Inst.CurrentEventData;
        }

        if (currentEventData == null && useTestEventInEditor)
        {
            currentEventData = testEventData;
            Debug.Log("[EventSceneController] Test EventDataSO를 사용합니다.");
        }

        if (currentEventData == null)
        {
            Debug.LogWarning("[EventSceneController] 사용할 EventDataSO가 없습니다.");
            return;
        }

        ShowEventByCategory(currentEventData);
    }

    private void HandleSessionStateChanged()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null || !manager.IsSpawned || manager.Phase.Value != SessionPhase.Event)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(manager.ActiveEventId))
        {
            // 이벤트 전투/맵 전환 중 activeEventId가 비는 신호는 새 이벤트 로드로 처리하지 않는다.
            return;
        }

        EventDataSO previousEvent = currentEventData;
        LoadCurrentEvent();
        if (currentEventData != null && currentEventData != previousEvent)
        {
            Debug.Log($"[EventSceneController] 동기화된 이벤트 갱신 - EventId: {currentEventData.eventId}");
        }
    }

    private bool TryLoadEventFromCoopSession()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;

        if (manager == null || eventDatabase == null)
        {
            return false;
        }

        string activeEventId = manager.ActiveEventId;

        if (string.IsNullOrWhiteSpace(activeEventId))
        {
            return false;
        }

        if (eventDatabase.TryFindById(activeEventId, out EventDataSO eventData))
        {
            currentEventData = eventData;

            if (Sg_EventRuntime.Inst != null)
            {
                Sg_EventRuntime.Inst.SetEvent(eventData);
            }

            Debug.Log($"[EventSceneController] CoopSession 이벤트 로드 - EventId: {activeEventId}");
            return true;
        }

        EventDataSO linkedEventData = TryFindLinkedEventData(activeEventId);
        if (linkedEventData != null)
        {
            currentEventData = linkedEventData;

            if (Sg_EventRuntime.Inst != null)
            {
                Sg_EventRuntime.Inst.SetEvent(linkedEventData);
            }

            Debug.Log($"[EventSceneController] 연결된 이벤트 로드 - EventId: {activeEventId}");
            return true;
        }

        return false;
    }

    private EventDataSO TryFindLinkedEventData(string eventId)
    {
        EventDataSO sourceEventData = Sg_EventRuntime.Inst != null ? Sg_EventRuntime.Inst.CurrentEventData : null;
        if (sourceEventData == null || sourceEventData.choices == null || string.IsNullOrWhiteSpace(eventId))
        {
            return null;
        }

        // EventDatabase에 빠진 후속 이벤트는 현재 이벤트 선택지의 연결 정보에서 보조 탐색한다.
        for (int i = 0; i < sourceEventData.choices.Length; i++)
        {
            EventChoiceData choice = sourceEventData.choices[i];
            if (choice == null)
            {
                continue;
            }

            if (IsSameEventId(choice.nextEventData, eventId))
            {
                return choice.nextEventData;
            }

            if (choice.nextEventCandidates == null)
            {
                continue;
            }

            for (int j = 0; j < choice.nextEventCandidates.Length; j++)
            {
                EventDataSO candidate = choice.nextEventCandidates[j];
                if (IsSameEventId(candidate, eventId))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private bool IsSameEventId(EventDataSO eventData, string eventId)
    {
        return eventData != null
               && string.Equals(NormalizeEventId(eventData.eventId), NormalizeEventId(eventId), System.StringComparison.Ordinal);
    }

    private static string NormalizeEventId(string eventId)
    {
        return eventId?.Trim() ?? string.Empty;
    }

    private void ShowEventByCategory(EventDataSO eventData)
    {
        switch (eventData.category)
        {
            case EventCategory.Story:
                ShowStoryEvent(eventData);
                break;

            case EventCategory.Shop:
                ShowShopEvent(eventData);
                break;

            case EventCategory.Trap:
                ShowTrapEvent(eventData);
                break;

            case EventCategory.Treasure:
                ShowTreasureEvent(eventData);
                break;

            case EventCategory.Shrine:
                ShowShrineEvent(eventData);
                break;

            case EventCategory.Camp:
                ShowCampEvent(eventData);
                break;

            case EventCategory.Boss:
                ShowBossEvent(eventData);
                break;

            default:
                ShowStoryEvent(eventData);
                break;
        }
    }

    private void ShowStoryEvent(EventDataSO eventData)
    {
        eventPanel.Show(eventData, ReturnToMap);
    }

    private void ShowShopEvent(EventDataSO eventData)
    {
        eventPanel.Show(eventData, ReturnToMap);
    }

    private void ShowTrapEvent(EventDataSO eventData)
    {
        eventPanel.Show(eventData, ReturnToMap);
    }

    private void ShowTreasureEvent(EventDataSO eventData)
    {
        eventPanel.Show(eventData, ReturnToMap);
    }

    private void ShowShrineEvent(EventDataSO eventData)
    {
        eventPanel.Show(eventData, ReturnToMap);
    }

    private void ShowCampEvent(EventDataSO eventData)
    {
        eventPanel.Show(eventData, ReturnToMap);
    }

    private void ShowBossEvent(EventDataSO eventData)
    {
        eventPanel.Show(eventData, ReturnToMap);
    }

    public void ReturnToMap()
    {
        if (Sg_EventRuntime.Inst != null)
        {
            Sg_EventRuntime.Inst.ClearEvent();
        }

        if (CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsSpawned)
        {
            CoopSessionManager.Instance.ReturnFromEvent();
            return;
        }

        SceneFadeController.LoadSceneWithFade(runMapSceneName);
    }

    private void SubscribeSessionEvents()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null)
        {
            return;
        }

        manager.MapStateChanged -= HandleSessionStateChanged;
        manager.MapStateChanged += HandleSessionStateChanged;
    }

    private void UnsubscribeSessionEvents()
    {
        CoopSessionManager manager = CoopSessionManager.Instance;
        if (manager == null)
        {
            return;
        }

        manager.MapStateChanged -= HandleSessionStateChanged;
    }
}
