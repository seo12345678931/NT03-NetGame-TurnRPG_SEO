using UnityEngine;

public class Sg_EventRuntime : MonoBehaviour
{
    public static Sg_EventRuntime Inst;

    public EventDataSO CurrentEventData { get; private set; }

    private void Awake()
    {
        if (Inst != null && Inst != this)
        {
            Destroy(gameObject);
            return;
        }

        Inst = this;
        DontDestroyOnLoad(gameObject);
    }

    public void SetEvent(EventDataSO eventData)
    {
        CurrentEventData = eventData;
    }

    public void ClearEvent()
    {
        CurrentEventData = null;
    }
}