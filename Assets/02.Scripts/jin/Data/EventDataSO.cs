using UnityEngine;

[CreateAssetMenu(
    fileName = "EventData_",
    menuName = "Game/Event/Event Data"
)]
public class EventDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string eventId;

    public EventCategory category;

    public string eventTitle;

    [TextArea(4, 8)]
    public string eventDescription;

    [Header("Visual")]
    public Sprite backgroundImage;

    [Header("Map Footprint")]
    // 맵에서는 기준 셀에서 offset만큼 이동한 직사각형 영역을 이벤트 판정 범위로 사용한다.
    [Min(1)] public int footprintWidth = 1;
    [Min(1)] public int footprintHeight = 1;
    public Vector2Int footprintOffset = Vector2Int.zero;

    [Header("Choices")]
    public EventChoiceData[] choices;
}
