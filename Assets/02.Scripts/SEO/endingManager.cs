using TMPro;
using UnityEngine;
using TurnRPG.Network;

namespace TurnRPG.Ending
{
    public class endingManager : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject CreditPanel;
        [SerializeField] private GameObject EndingPanel;
        [SerializeField] private GameObject ResultPanel;

        [Header("UserNames")] 
        [SerializeField] private TextMeshProUGUI userName_1;
        [SerializeField] private TextMeshProUGUI userName_2;
        [SerializeField] private TextMeshProUGUI userName_3;

        private void Start()
        {
            CreditPanel.SetActive(true);
            EndingPanel.SetActive(false);
            ResultPanel.SetActive(false);
            RefreshUserNames();
        }

        private void OnEnable()
        {
            Subscribe();
            RefreshUserNames();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.LobbyStateChanged += RefreshUserNames;
        }

        private void Unsubscribe()
        {
            if (CoopSessionManager.Instance == null)
            {
                return;
            }

            CoopSessionManager.Instance.LobbyStateChanged -= RefreshUserNames;
        }

        private void RefreshUserNames()
        {
            SetUserNameText(userName_1, 0);
            SetUserNameText(userName_2, 1);
            SetUserNameText(userName_3, 2);
        }

        private void SetUserNameText(TextMeshProUGUI targetText, int playerIndex)
        {
            if (targetText == null)
            {
                return;
            }

            targetText.text = GetPlayerDisplayName(playerIndex) + "님";
        }

        private string GetPlayerDisplayName(int playerIndex)
        {
            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || manager.Players == null || playerIndex < 0 || playerIndex >= manager.Players.Count)
            {
                return string.Empty;
            }

            string displayName = manager.Players[playerIndex].DisplayName.ToString();
            return string.IsNullOrWhiteSpace(displayName) ? string.Empty : displayName;
        }
    }
}
