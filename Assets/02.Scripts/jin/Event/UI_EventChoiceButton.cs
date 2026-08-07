using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UI_EventChoiceButton : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TextMeshProUGUI choiceText;
    [Header("Vote Indicator")]
    [SerializeField] private Image[] voteCheckIcons;

    private EventChoiceData choiceData;
    private Action<EventChoiceData> onClicked;

    public void Setup(EventChoiceData data, Action<EventChoiceData> clickedCallback)
    {
        choiceData = data;
        onClicked = clickedCallback;

        if (choiceText != null)
            choiceText.text = choiceData.choiceText;

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(HandleClick);
        }

        SetVoteIconCount(0);
    }

    public void SetVoteIconCount(int count)
    {
        if (voteCheckIcons == null)
        {
            return;
        }

        // 선택 인원 수만큼 프리팹에 배치된 체크 아이콘을 앞에서부터 켠다.
        for (int i = 0; i < voteCheckIcons.Length; i++)
        {
            if (voteCheckIcons[i] != null)
                voteCheckIcons[i].gameObject.SetActive(i < count);
        }
    }

    private void HandleClick()
    {
        onClicked?.Invoke(choiceData);
    }
}
