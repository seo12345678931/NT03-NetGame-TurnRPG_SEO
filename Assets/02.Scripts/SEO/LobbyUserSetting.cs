using UnityEngine;
using TMPro;
using UnityEngine.UI;
using Firebase.Auth;
using TurnRPG.FirebaseIntegration;
using UnityEngine.UI;

namespace TurnRPG.Lobby
{
    public class LobbyUserSetting : MonoBehaviour
    {
        [Header("Output")]
        [SerializeField] private TMP_Text userEmailText;
        [SerializeField] private TMP_Text userNicknameText;
        
        [Header("Change Input")]
        [SerializeField] private TMP_InputField changeNicknameInput;
        [SerializeField] private TMP_InputField changePasswordInput;
        
        [Header("Change Button")]
        [Tooltip("게스트 유/무 확인을 위해 추가함")]
        [SerializeField] private Button changePasswordButton;

        private void OnEnable()
        {
            Subscribe();
            RefreshUserInfo();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        public async void ChangeNickname()
        {
            if (FirebaseAuthService.Instance == null)
            {
                return;
            }

            string nickname = changeNicknameInput != null ? changeNicknameInput.text : string.Empty;
            bool success = await FirebaseAuthService.Instance.UpdateNicknameAsync(nickname);
            if (!success)
            {
                return;
            }

            if (changeNicknameInput != null)
            {
                changeNicknameInput.text = string.Empty;
            }

            RefreshUserInfo();
            RefreshFirebaseAuthUiActions();
        }

        public async void ChangePassword()
        {
            if (FirebaseAuthService.Instance == null)
            {
                return;
            }

            string password = changePasswordInput != null ? changePasswordInput.text : string.Empty;
            bool success = await FirebaseAuthService.Instance.UpdatePasswordAsync(password);
            if (!success)
            {
                return;
            }

            if (changePasswordInput != null)
            {
                changePasswordInput.text = string.Empty;
            }

            RefreshUserInfo();
        }

        private void Subscribe()
        {
            if (FirebaseAuthService.Instance == null)
            {
                return;
            }

            FirebaseAuthService.Instance.AuthStateChanged += HandleAuthStateChanged;
        }

        private void Unsubscribe()
        {
            if (FirebaseAuthService.Instance == null)
            {
                return;
            }

            FirebaseAuthService.Instance.AuthStateChanged -= HandleAuthStateChanged;
        }

        private void HandleAuthStateChanged(FirebaseUser user)
        {
            RefreshUserInfo();
        }

        private void RefreshUserInfo()
        {
            FirebaseAuthService authService = FirebaseAuthService.Instance;
            FirebaseUser user = authService != null ? authService.CurrentUser : null;
            bool isGuest = user != null && user.IsAnonymous;

            if (userEmailText != null)
            {
                userEmailText.text = user != null && !isGuest
                    ? user.Email ?? string.Empty
                    : string.Empty;
            }

            if (userNicknameText != null)
            {
                userNicknameText.text = authService != null
                    ? authService.CurrentNickname ?? string.Empty
                    : string.Empty;
            }

            if (changePasswordInput != null)
            {
                changePasswordInput.interactable = user != null && !isGuest;
                if (isGuest)
                {
                    changePasswordInput.text = string.Empty;
                }
            }

            if (changePasswordButton != null)
            {
                changePasswordButton.interactable = user != null && !isGuest;
            }
        }

        private void RefreshFirebaseAuthUiActions()
        {
            FirebaseAuthUiActions[] authUiActions = Resources.FindObjectsOfTypeAll<FirebaseAuthUiActions>();
            for (int i = 0; i < authUiActions.Length; i++)
            {
                FirebaseAuthUiActions authUi = authUiActions[i];
                if (authUi == null || !authUi.gameObject.scene.IsValid())
                {
                    continue;
                }

                authUi.RefreshLobbyUserInfo();
            }
        }
    }
}
