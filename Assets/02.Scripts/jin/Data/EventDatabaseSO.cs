using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "EventDatabase",
    menuName = "Game/Event/Event Database"
)]
public class EventDatabaseSO : ScriptableObject
{
    [SerializeField] private EventDataSO[] events;

    public bool TryFindById(string eventId, out EventDataSO eventData)
    {
        eventData = null;
        eventId = NormalizeEventId(eventId);

        if (string.IsNullOrWhiteSpace(eventId))
        {
            return false;
        }

        if (events != null)
        {
            HashSet<EventDataSO> visitedEvents = new HashSet<EventDataSO>();

            for (int i = 0; i < events.Length; i++)
            {
                if (TryFindByIdRecursive(events[i], eventId, visitedEvents, out eventData))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryFindByIdRecursive(EventDataSO sourceEvent, string eventId, HashSet<EventDataSO> visitedEvents, out EventDataSO eventData)
    {
        eventData = null;

        if (sourceEvent == null || visitedEvents.Contains(sourceEvent))
        {
            return false;
        }

        visitedEvents.Add(sourceEvent);

        if (NormalizeEventId(sourceEvent.eventId) == eventId)
        {
            eventData = sourceEvent;
            return true;
        }

        if (sourceEvent.choices == null)
        {
            return false;
        }

        // DB 배열에 빠진 후속 이벤트도 선택지 연결을 따라 찾아낸다.
        for (int i = 0; i < sourceEvent.choices.Length; i++)
        {
            EventChoiceData choice = sourceEvent.choices[i];
            if (choice == null)
            {
                continue;
            }

            if (TryFindByIdRecursive(choice.nextEventData, eventId, visitedEvents, out eventData))
            {
                return true;
            }

            if (choice.nextEventCandidates == null)
            {
                continue;
            }

            for (int j = 0; j < choice.nextEventCandidates.Length; j++)
            {
                if (TryFindByIdRecursive(choice.nextEventCandidates[j], eventId, visitedEvents, out eventData))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string NormalizeEventId(string eventId)
    {
        return eventId?.Trim() ?? string.Empty;
    }

    public EventDataSO PickByCategory(EventCategory category, int seed)
    {
        if (events == null || events.Length == 0)
        {
            return null;
        }

        int count = 0;

        for (int i = 0; i < events.Length; i++)
        {
            if (events[i] != null && events[i].category == category)
            {
                count++;
            }
        }

        if (count <= 0)
        {
            if (category == EventCategory.Boss)
            {
                return null;
            }

            return PickAny(seed);
        }

        int targetIndex = new System.Random(seed).Next(count);
        int currentIndex = 0;

        for (int i = 0; i < events.Length; i++)
        {
            if (events[i] == null || events[i].category != category)
            {
                continue;
            }

            if (currentIndex == targetIndex)
            {
                return events[i];
            }

            currentIndex++;
        }

        return null;
    }

    public EventDataSO PickAny(int seed)
    {
        if (events == null || events.Length == 0)
        {
            return null;
        }

        int startIndex = new System.Random(seed).Next(events.Length);

        for (int i = 0; i < events.Length; i++)
        {
            int index = (startIndex + i) % events.Length;
            if (events[index] != null)
            {
                return events[index];
            }
        }

        return null;
    }
}
