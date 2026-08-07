using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using UnityEngine;

namespace TurnRPG.FirebaseIntegration
{
    public class FirebaseAuthService : MonoBehaviour
    {
        public static FirebaseAuthService Instance { get; private set; }

        public FirebaseUser CurrentUser => auth?.CurrentUser;
        public string CurrentNickname { get; private set; }
        public bool IsSignedIn => CurrentUser != null;

        public event Action<FirebaseUser> AuthStateChanged;
        public event Action<string> AuthFailed;

        private FirebaseAuth auth;
        private FirebaseFirestore firestore;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private async void Start()
        {
            await EnsureReadyAsync();
            if (auth == null)
            {
                return;
            }

            auth.StateChanged -= HandleAuthStateChanged;
            auth.StateChanged += HandleAuthStateChanged;
            HandleAuthStateChanged(this, EventArgs.Empty);
        }

        private void OnDestroy()
        {
            if (auth != null)
            {
                auth.StateChanged -= HandleAuthStateChanged;
            }
        }

        public async Task<bool> SignUpWithEmailAsync(string email, string password, string displayName)
        {
            if (!await EnsureReadyAsync())
            {
                return false;
            }

            try
            {
                AuthResult result = await auth.CreateUserWithEmailAndPasswordAsync(email, password);
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    UserProfile profile = new UserProfile
                    {
                        DisplayName = displayName
                    };
                    await result.User.UpdateUserProfileAsync(profile);
                    await result.User.ReloadAsync();
                }

                CurrentNickname = ResolveNickname(result.User, displayName);
                await TryUpsertUserDocumentAsync(result.User, displayName, true);
                Debug.Log($"[FirebaseAuth] 이메일 회원가입 완료 - UserId: {result.User.UserId}, Email: {result.User.Email}");
                NotifyAuthStateChanged();
                return true;
            }
            catch (Exception exception)
            {
                ReportAuthFailure(BuildAuthErrorMessage("회원가입 실패", exception));
                return false;
            }
        }

        public async Task<bool> SignInWithEmailAsync(string email, string password)
        {
            if (!await EnsureReadyAsync())
            {
                return false;
            }

            try
            {
                AuthResult result = await auth.SignInWithEmailAndPasswordAsync(email, password);
                CurrentNickname = await RefreshNicknameAsync(result.User);
                await TryUpsertUserDocumentAsync(result.User, CurrentNickname, false);
                Debug.Log($"[FirebaseAuth] 이메일 로그인 완료 - UserId: {result.User.UserId}, Email: {result.User.Email}");
                NotifyAuthStateChanged();
                return true;
            }
            catch (Exception exception)
            {
                ReportAuthFailure(BuildAuthErrorMessage("로그인 실패", exception));
                return false;
            }
        }

        public async Task<bool> SignInAnonymouslyAsync()
        {
            if (!await EnsureReadyAsync())
            {
                return false;
            }

            try
            {
                AuthResult result = await auth.SignInAnonymouslyAsync();
                // 게스트도 로비 슬롯에서 안정적으로 표시될 닉네임을 가진다.
                CurrentNickname = ResolveGuestNickname(result.User);
                await TryUpsertUserDocumentAsync(result.User, CurrentNickname, false);
                Debug.Log($"[FirebaseAuth] 게스트 로그인 완료 - UserId: {result.User.UserId}");
                NotifyAuthStateChanged();
                return true;
            }
            catch (Exception exception)
            {
                ReportAuthFailure(BuildAuthErrorMessage("게스트 로그인 실패", exception));
                return false;
            }
        }

        public async Task<bool> UpdateNicknameAsync(string nickname)
        {
            if (!await EnsureReadyAsync())
            {
                return false;
            }

            if (CurrentUser == null)
            {
                ReportAuthFailure("로그인된 사용자가 없습니다.");
                return false;
            }

            string trimmedNickname = string.IsNullOrWhiteSpace(nickname) ? string.Empty : nickname.Trim();
            if (string.IsNullOrWhiteSpace(trimmedNickname))
            {
                ReportAuthFailure("변경할 닉네임을 입력하세요.");
                return false;
            }

            try
            {
                UserProfile profile = new UserProfile
                {
                    DisplayName = trimmedNickname
                };

                await CurrentUser.UpdateUserProfileAsync(profile);
                await CurrentUser.ReloadAsync();

                CurrentNickname = trimmedNickname;
                await TryUpsertUserDocumentAsync(CurrentUser, trimmedNickname, false);
                Debug.Log($"[FirebaseAuth] 닉네임 변경 완료 - UserId: {CurrentUser.UserId}, Nickname: {CurrentNickname}");
                NotifyAuthStateChanged();
                return true;
            }
            catch (Exception exception)
            {
                ReportAuthFailure(BuildAuthErrorMessage("닉네임 변경 실패", exception));
                return false;
            }
        }

        public async Task<bool> UpdatePasswordAsync(string password)
        {
            if (!await EnsureReadyAsync())
            {
                return false;
            }

            if (CurrentUser == null)
            {
                ReportAuthFailure("로그인한 사용자가 없습니다.");
                return false;
            }

            if (CurrentUser.IsAnonymous)
            {
                ReportAuthFailure("게스트 계정은 비밀번호를 변경할 수 없습니다.");
                return false;
            }

            string trimmedPassword = string.IsNullOrWhiteSpace(password) ? string.Empty : password.Trim();
            if (string.IsNullOrWhiteSpace(trimmedPassword))
            {
                ReportAuthFailure("변경할 비밀번호를 입력하세요.");
                return false;
            }

            try
            {
                await CurrentUser.UpdatePasswordAsync(trimmedPassword);
                await CurrentUser.ReloadAsync();
                Debug.Log($"[FirebaseAuth] 비밀번호 변경 완료 - UserId: {CurrentUser.UserId}");
                NotifyAuthStateChanged();
                return true;
            }
            catch (Exception exception)
            {
                ReportAuthFailure(BuildAuthErrorMessage("비밀번호 변경 실패", exception));
                return false;
            }
        }

        public void SignOut()
        {
            if (auth == null)
            {
                return;
            }

            auth.SignOut();
            CurrentNickname = string.Empty;
            Debug.Log("[FirebaseAuth] 로그아웃 완료");
        }

        private async Task<bool> EnsureReadyAsync()
        {
            if (auth != null && (ShouldUseFirestore() ? firestore != null : true))
            {
                return true;
            }

            if (FirebaseBootstrap.Instance == null)
            {
                ReportAuthFailure("FirebaseBootstrap 컴포넌트가 필요합니다.");
                return false;
            }

            await FirebaseBootstrap.Instance.EnsureInitializedAsync();
            if (!FirebaseBootstrap.Instance.IsInitialized)
            {
                ReportAuthFailure(FirebaseBootstrap.Instance.LastErrorMessage);
                return false;
            }

            auth = FirebaseAuth.DefaultInstance;
            if (ShouldUseFirestore())
            {
                firestore = FirebaseFirestore.DefaultInstance;
            }
            else
            {
                firestore = null;
            }

            return auth != null;
        }

        private async Task TryUpsertUserDocumentAsync(FirebaseUser user, string displayName, bool isNewUser)
        {
            if (user == null || firestore == null)
            {
                return;
            }

            try
            {
                DocumentReference userDocument = firestore.Collection("users").Document(user.UserId);
                Dictionary<string, object> payload = new Dictionary<string, object>
                {
                    { "uid", user.UserId },
                    { "email", user.Email ?? string.Empty },
                    { "displayName", string.IsNullOrWhiteSpace(displayName) ? string.Empty : displayName },
                    { "lastLoginAt", Timestamp.GetCurrentTimestamp() }
                };

                if (isNewUser)
                {
                    payload["createdAt"] = Timestamp.GetCurrentTimestamp();
                }

                // 로그인 자체와 프로필 동기화 실패를 분리해 Firestore 권한 문제로 Auth 흐름이 막히지 않게 한다.
                await userDocument.SetAsync(payload, SetOptions.MergeAll);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[FirebaseAuth] Firestore 사용자 문서 동기화 실패 - {BuildAuthErrorMessage("프로필 저장 실패", exception)}");
            }
        }

        private void HandleAuthStateChanged(object sender, EventArgs args)
        {
            if (CurrentUser == null)
            {
                CurrentNickname = string.Empty;
            }

            Debug.Log(CurrentUser != null
                ? $"[FirebaseAuth] 인증 상태 변경 - SignedIn: {CurrentUser.UserId}"
                : "[FirebaseAuth] 인증 상태 변경 - SignedOut");
            AuthStateChanged?.Invoke(CurrentUser);
        }

        private void NotifyAuthStateChanged()
        {
            AuthStateChanged?.Invoke(CurrentUser);
        }

        private async Task<string> RefreshNicknameAsync(FirebaseUser user)
        {
            if (user == null)
            {
                return string.Empty;
            }

            await user.ReloadAsync();
            string firestoreNickname = await TryLoadNicknameFromFirestoreAsync(user);
            return ResolveNickname(user, firestoreNickname);
        }

        private async Task<string> TryLoadNicknameFromFirestoreAsync(FirebaseUser user)
        {
            if (user == null || firestore == null)
            {
                return string.Empty;
            }

            try
            {
                DocumentSnapshot snapshot = await firestore.Collection("users").Document(user.UserId).GetSnapshotAsync();
                if (snapshot.Exists && snapshot.TryGetValue("displayName", out string displayName))
                {
                    return displayName;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[FirebaseAuth] Firestore 닉네임 조회 실패 - {BuildAuthErrorMessage("프로필 조회 실패", exception)}");
            }

            return string.Empty;
        }

        private bool ShouldUseFirestore()
        {
#if UNITY_EDITOR
            // 멀티플레이 보조 에디터에서는 Firestore 초기화가 네이티브 assert로 죽을 수 있어 우선 비활성화한다.
            return false;
#else
            return true;
#endif
        }

        private string ResolveNickname(FirebaseUser user, string preferredNickname)
        {
            // UI 표시명은 직접 입력한 닉네임, Firebase DisplayName, 이메일 순서로 안전하게 fallback 한다.
            if (!string.IsNullOrWhiteSpace(preferredNickname))
            {
                return preferredNickname;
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

        private string ResolveGuestNickname(FirebaseUser user)
        {
            string userId = user?.UserId ?? string.Empty;
            if (string.IsNullOrWhiteSpace(userId))
            {
                return "게스트";
            }

            string suffix = userId.Length > 6 ? userId.Substring(0, 6) : userId;
            return $"게스트-{suffix}";
        }

        private string BuildAuthErrorMessage(string prefix, Exception exception)
        {
            FirebaseException firebaseException = exception as FirebaseException;
            if (exception is AggregateException aggregateException && aggregateException.InnerException is FirebaseException innerFirebaseException)
            {
                firebaseException = innerFirebaseException;
            }

            if (firebaseException != null)
            {
                string errorName = Enum.IsDefined(typeof(AuthError), firebaseException.ErrorCode)
                    ? ((AuthError)firebaseException.ErrorCode).ToString()
                    : $"Unknown({firebaseException.ErrorCode})";
                return $"{prefix}: {errorName} / {firebaseException.Message} / AppId: {Application.identifier}";
            }

            return $"{prefix}: {exception.Message} / AppId: {Application.identifier}";
        }

        private void ReportAuthFailure(string message)
        {
            Debug.LogError($"[FirebaseAuth] {message}");
            AuthFailed?.Invoke(message);
        }
    }
}
