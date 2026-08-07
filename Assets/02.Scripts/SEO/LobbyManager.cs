using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TurnRPG.Lobby
{
    public class LobbyManager : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject LoginPanel;
        [SerializeField] private GameObject RegisterPanel;
        [SerializeField] private GameObject LobbyPanel;
        [SerializeField] private GameObject UserSettingsPanel;
        [SerializeField] private GameObject SettingsPanel;
        [SerializeField] private GameObject CreditsPanel;
        [SerializeField] private GameObject ChooseCharacterPanel;
        [SerializeField] private GameObject JoinGamePanel;
        
        [Header("ExitButtons")]
        [SerializeField] private Button ExitButton_UserSettings;
        [SerializeField] private Button ExitButton_JoinGame;
        [SerializeField] private Button ExitButton_Settings;
        [SerializeField] private Button ExitButton_Credits;

        public GameObject JoinPanel => JoinGamePanel;
        public GameObject ChooseCharacterPanelObject => ChooseCharacterPanel;
        
        // 첫 실행 시, 로그인 화면만 띄우게
        private void Start()
        {
            Into();
        }
        private void Into()
        {
            LoginPanel.SetActive(true);
            RegisterPanel.SetActive(false);
            LobbyPanel.SetActive(false);
            UserSettingsPanel.SetActive(false);
            SettingsPanel.SetActive(false);
            CreditsPanel.SetActive(false);
            ChooseCharacterPanel.SetActive(false);
            JoinGamePanel.SetActive(false);
        }

        private void Update()
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame && UserSettingsPanel.activeSelf)
            {
                ExitButton_UserSettings.onClick.Invoke();
            }
            
            if (Keyboard.current.escapeKey.wasPressedThisFrame && JoinGamePanel.activeSelf)
            {
                ExitButton_JoinGame.onClick.Invoke();
            }
            
            if (Keyboard.current.escapeKey.wasPressedThisFrame && SettingsPanel.activeSelf)
            {
                ExitButton_Settings.onClick.Invoke();
            }
            
            if (Keyboard.current.escapeKey.wasPressedThisFrame && CreditsPanel.activeSelf)
            {
                ExitButton_Credits.onClick.Invoke();
            }
        }
        
        
        public void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
        }

        public void OpenJoinGamePanel()
        {
            if (JoinGamePanel == null)
            {
                return;
            }

            // 참가 코드를 입력할 때만 패널을 연다.
            JoinGamePanel.SetActive(true);
        }

        public void CloseJoinGamePanel()
        {
            if (JoinGamePanel == null)
            {
                return;
            }

            JoinGamePanel.SetActive(false);
        }

        public void OpenChooseCharacterPanel()
        {
            if (ChooseCharacterPanel == null)
            {
                return;
            }

            // 참가 성공 후 캐릭터 선택 단계로 넘어간다.
            LoginPanel.SetActive(false);
            RegisterPanel.SetActive(false);
            LobbyPanel.SetActive(false);
            UserSettingsPanel.SetActive(false);
            SettingsPanel.SetActive(false);
            CreditsPanel.SetActive(false);
            JoinGamePanel.SetActive(false);
            ChooseCharacterPanel.SetActive(true);
            SetChooseCharacterImagesEnabled(true);
        }

        public void ShowChooseCharacterLoadingView()
        {
            OpenChooseCharacterPanel();
            SetChooseCharacterImagesEnabled(true);
        }

        public void SetChooseCharacterImagesEnabled(bool isEnabled)
        {
            if (ChooseCharacterPanel == null)
            {
                return;
            }

            Image[] images = ChooseCharacterPanel.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null)
                {
                    // 접속 대기 중에도 선택 화면 배경/슬롯 이미지는 보이게 유지한다.
                    images[i].enabled = isEnabled;
                }
            }
        }
    }
}
