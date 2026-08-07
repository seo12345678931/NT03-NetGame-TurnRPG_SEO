using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using TurnRPG.Network;
using TurnRPG.UI;

namespace TurnRPG.FirebaseIntegration
{
    public class FirebaseAuthUiActions : MonoBehaviour
    {
        [Header("Login Input")]
        [SerializeField] private TMP_InputField loginEmailInput;
        [SerializeField] private TMP_InputField loginPasswordInput;

        [Header("Sign Up Input")]
        [SerializeField] private TMP_InputField signUpEmailInput;
        [SerializeField] private TMP_InputField signUpPasswordInput;
        [SerializeField] private TMP_InputField signUpDisplayNameInput;

        [Header("Output")]
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text userInfoText;
        [SerializeField] private TMP_Text userNicknameText;

        [Header("Success Navigation")]
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject loginPanel;
        [SerializeField] private GameObject registerPanel;

        [Header("Blur")] 
        [SerializeField] private GameObject Blur;

        [Header("PopupManager")]
        [SerializeField] private PopupManager popupManager;
        
        private void OnEnable()
        {
            Subscribe();
            RefreshUserInfo();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        public async void SignUp()
        {
            bool success = await ExecuteAuthActionAsync(
                "회원가입 요청",
                FirebaseAuthService.Instance != null
                    ? FirebaseAuthService.Instance.SignUpWithEmailAsync(GetSignUpEmail(), GetSignUpPassword(), GetSignUpDisplayName())
                    : Task.FromResult(false));
            if (success)
            {
                RefreshUserInfo();
                CoopSessionManager.Instance?.RefreshLocalPlayerIdentity();
                EnterLobby();
            }
        }

        public async void SignIn()
        {
            bool success = await ExecuteAuthActionAsync(
                "로그인 요청",
                FirebaseAuthService.Instance != null
                    ? FirebaseAuthService.Instance.SignInWithEmailAsync(GetLoginEmail(), GetLoginPassword())
                    : Task.FromResult(false));
            if (success)
            {
                RefreshUserInfo();
                CoopSessionManager.Instance?.RefreshLocalPlayerIdentity();
                EnterLobby();
            }
        }

        public async void SignInAsGuest()
        {
            if (FirebaseAuthService.Instance == null)
            {
                popupManager?.ShowError("FirebaseAuthService가 없습니다.");
                SetStatus("FirebaseAuthService가 없습니다.");
                return;
            }

            // 게스트 로그인은 이메일/비밀번호 입력 검증 없이 Firebase Anonymous Auth를 사용한다.
            Debug.Log("[FirebaseAuthUI] 게스트 로그인 요청");
            SetStatus("게스트 로그인 중...");
            bool success = await FirebaseAuthService.Instance.SignInAnonymouslyAsync();
            if (!success)
            {
                return;
            }

            SetStatus("게스트 로그인 완료");
            RefreshUserInfo();
            CoopSessionManager.Instance?.RefreshLocalPlayerIdentity();
            EnterLobby();
        }

        public void SignOut()
        {
            if (FirebaseAuthService.Instance == null)
            {
                popupManager.ShowError("FirebaseAuthService가 없습니다.");
                SetStatus("FirebaseAuthService가 없습니다.");
                return;
            }

            Debug.Log("[FirebaseAuthUI] 로그아웃 버튼 입력");
            FirebaseAuthService.Instance.SignOut();
            popupManager.ShowAlarm("로그아웃 완료");
            SetStatus("로그아웃 완료");
            loginPanel.SetActive(true);
            Blur.SetActive(true);
        }

        private async Task<bool> ExecuteAuthActionAsync(string actionName, Task<bool> task)
        {
            if (!TryGetAuthInput(actionName, out string email, out string password))
            {
                popupManager.ShowError("이메일과 비밀번호를 입력하세요.");
                SetStatus("이메일과 비밀번호를 입력하세요.");
                return false;
            }

            Debug.Log($"[FirebaseAuthUI] {actionName} - Email: {email}");
            SetStatus($"{actionName} 중...");
            bool success = await task;
            if (success)
            {
                SetStatus($"{actionName} 완료");
            }

            return success;
        }

        private void Subscribe()
        {
            if (FirebaseAuthService.Instance == null)
            {
                return;
            }

            FirebaseAuthService.Instance.AuthStateChanged += HandleAuthStateChanged;
            FirebaseAuthService.Instance.AuthFailed += HandleAuthFailed;
        }

        private void Unsubscribe()
        {
            if (FirebaseAuthService.Instance == null)
            {
                return;
            }

            FirebaseAuthService.Instance.AuthStateChanged -= HandleAuthStateChanged;
            FirebaseAuthService.Instance.AuthFailed -= HandleAuthFailed;
        }

        private void HandleAuthStateChanged(Firebase.Auth.FirebaseUser user)
        {
            RefreshUserInfo();
            CoopSessionManager.Instance?.RefreshLocalPlayerIdentity();
            if (user != null)
            {
                SetStatus($"인증 완료: {GetDisplayNickname(user)}");
            }
        }

        private void HandleAuthFailed(string message)
        {
            SetStatus(message);
        }

        private void RefreshUserInfo()
        {
            if (FirebaseAuthService.Instance == null || FirebaseAuthService.Instance.CurrentUser == null)
            {
                if (userInfoText != null)
                {
                    userInfoText.text = "Signed Out";
                }

                if (userNicknameText != null)
                {
                    userNicknameText.text = string.Empty;
                }
                return;
            }

            var user = FirebaseAuthService.Instance.CurrentUser;
            if (userInfoText != null)
            {
                userInfoText.text = $"{GetDisplayNickname(user)}\n{user.UserId}";
            }

            if (userNicknameText != null)
            {
                userNicknameText.text = GetDisplayNickname(user);
            }
        }

        public void RefreshLobbyUserInfo()
        {
            RefreshUserInfo();
        }

        private bool TryGetAuthInput(string actionName, out string email, out string password)
        {
            bool isSignUp = actionName.Contains("회원가입");
            email = isSignUp ? GetSignUpEmail() : GetLoginEmail();
            password = isSignUp ? GetSignUpPassword() : GetLoginPassword();
            return !string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password);
        }

        private string GetDisplayNickname(Firebase.Auth.FirebaseUser user)
        {
            if (FirebaseAuthService.Instance != null && !string.IsNullOrWhiteSpace(FirebaseAuthService.Instance.CurrentNickname))
            {
                return FirebaseAuthService.Instance.CurrentNickname;
            }

            if (user == null)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(user.DisplayName))
            {
                return user.DisplayName;
            }

            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                return user.Email;
            }

            return user.UserId ?? string.Empty;
        }

        private string GetLoginEmail()
        {
            return loginEmailInput != null ? loginEmailInput.text.Trim() : string.Empty;
        }

        private string GetLoginPassword()
        {
            return loginPasswordInput != null ? loginPasswordInput.text : string.Empty;
        }

        private string GetSignUpEmail()
        {
            return signUpEmailInput != null ? signUpEmailInput.text.Trim() : string.Empty;
        }

        private string GetSignUpPassword()
        {
            return signUpPasswordInput != null ? signUpPasswordInput.text : string.Empty;
        }

        private string GetSignUpDisplayName()
        {
            return signUpDisplayNameInput != null ? signUpDisplayNameInput.text.Trim() : string.Empty;
        }

        private void EnterLobby()
        {
            popupManager.ShowAlarm("로그인에 성공했습니다.");
            // 인증 성공 시에만 로그인/회원가입 창을 닫고 로비 패널을 연다.
            if (lobbyPanel != null)
            {
                lobbyPanel.SetActive(true);
            }

            if (loginPanel != null)
            {
                loginPanel.SetActive(false);
            }

            if (registerPanel != null)
            {
                registerPanel.SetActive(false);
            }

            if (Blur != null)
            {
                Blur.SetActive(false);
            }
        }

        private void SetStatus(string message)
        {
            Debug.Log($"[FirebaseAuthUI] {message}");
            if (statusText != null)
            {
                statusText.text = message;
            }
        }
    }
}
