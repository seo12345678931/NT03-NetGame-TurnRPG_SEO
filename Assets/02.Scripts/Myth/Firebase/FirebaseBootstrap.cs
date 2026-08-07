using System;
using System.Threading.Tasks;
using Firebase;
using Firebase.Extensions;
using UnityEngine;

namespace TurnRPG.FirebaseIntegration
{
    public class FirebaseBootstrap : MonoBehaviour
    {
        public static FirebaseBootstrap Instance { get; private set; }

        public bool IsInitialized { get; private set; }
        public DependencyStatus DependencyStatus { get; private set; }
        public string LastErrorMessage { get; private set; }

        public event Action Initialized;
        public event Action<string> InitializationFailed;

        private Task initializationTask;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            initializationTask ??= InitializeAsync();
        }

        public Task EnsureInitializedAsync()
        {
            initializationTask ??= InitializeAsync();
            return initializationTask;
        }

        private Task InitializeAsync()
        {
            return FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    LastErrorMessage = task.Exception?.Flatten().Message ?? "Firebase dependency check failed.";
                    Debug.LogError($"[FirebaseBootstrap] 초기화 실패 - {LastErrorMessage}");
                    InitializationFailed?.Invoke(LastErrorMessage);
                    return;
                }

                DependencyStatus = task.Result;
                if (DependencyStatus != DependencyStatus.Available)
                {
                    LastErrorMessage = $"Dependency status: {DependencyStatus}";
                    Debug.LogError($"[FirebaseBootstrap] 의존성 해결 실패 - {LastErrorMessage}");
                    InitializationFailed?.Invoke(LastErrorMessage);
                    return;
                }

                IsInitialized = true;
                LastErrorMessage = string.Empty;
                Debug.Log("[FirebaseBootstrap] Firebase 초기화 완료");
                Initialized?.Invoke();
            });
        }
    }
}
