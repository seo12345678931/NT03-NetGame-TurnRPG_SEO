using TMPro;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using TurnRPG.Network;

namespace TurnRPG.UI
{
    public class UIGame_Result : MonoBehaviour
    {
        [Header("TMP")]
        [SerializeField] private TextMeshProUGUI KillCount_txt;
        [SerializeField] private TextMeshProUGUI GameClear_txt;
        [SerializeField] private TextMeshProUGUI CurrentGold_txt;
        [SerializeField] private TextMeshProUGUI FinalScore_txt;
        
        [Header("Lobby Scene Name")]
        [SerializeField] private string lobbySceneName;

        private void OnEnable()
        {
            RefreshResultUi();
        }

        public void RefreshResultUi()
        {
            RefreshGameClearCount();
            RefreshCurrentGold();
            RefreshKillCount();
            RefreshFinalScore();
        }

        public void RefreshGameClearCount()
        {
            if (GameClear_txt == null)
            {
                return;
            }

            int clearedBattleCount = 0;
            if (GameRuntime.Inst != null)
            {
                clearedBattleCount = GameRuntime.Inst.clearedBattleCount;
            }

            int clearScore = clearedBattleCount * 1000;
            GameClear_txt.text = $"{clearScore} ({clearedBattleCount}개 완료)";
        }

        public void RefreshKillCount()
        {
            if (KillCount_txt == null)
            {
                return;
            }

            int defeatedEnemyCount = 0;
            if (GameRuntime.Inst != null)
            {
                defeatedEnemyCount = GameRuntime.Inst.defeatedEnemyCount;
            }

            int killScore = defeatedEnemyCount * 100;
            KillCount_txt.text = $"{killScore} ({defeatedEnemyCount}명 처치)";
        }
        
        public void RefreshCurrentGold()
        {
            if (CurrentGold_txt == null)
            {
                return;
            }

            int gold = 0;

            if (GameRuntime.Inst != null && GameRuntime.Inst.currencyData != null)
            {
                gold = GameRuntime.Inst.currencyData.gold;
            }

            CurrentGold_txt.text = $"{gold} 골드";
        }

        public void RefreshFinalScore()
        {
            if (FinalScore_txt == null)
            {
                return;
            }

            int defeatedEnemyCount = 0;
            int clearedBattleCount = 0;
            int currentGold = 0;

            if (GameRuntime.Inst != null)
            {
                defeatedEnemyCount = GameRuntime.Inst.defeatedEnemyCount;
                clearedBattleCount = GameRuntime.Inst.clearedBattleCount;

                if (GameRuntime.Inst.currencyData != null)
                {
                    currentGold = GameRuntime.Inst.currencyData.gold;
                }
            }

            int killScore = defeatedEnemyCount * 100;
            int clearScore = clearedBattleCount * 1000;
            int finalScore = killScore + clearScore + currentGold;

            FinalScore_txt.text = $"최종점수 : {finalScore}점";
        }
        
        #region LobbyButton
        public void GotoLobby()
        {
            if (string.IsNullOrWhiteSpace(lobbySceneName))
            {
                Debug.LogWarning("[UIGame_Result] GotoLobby failed - lobbySceneName is empty.");
                return;
            }

            if (CoopSessionManager.Instance != null)
            {
                ReturnToLobbyWithNetwork();
                return;
            }

            GameRuntime.Inst?.ResetRun();
            SceneManager.LoadScene(lobbySceneName, LoadSceneMode.Single);
        }

        // 네트워크 세션이 있는 지 확인하는 함수.
        private void ReturnToLobbyWithNetwork()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            
            // 네트워크 세션이 없는 경우
            if (networkManager == null || !networkManager.IsListening)
            {
                GameRuntime.Inst?.ResetRun();
                SceneManager.LoadScene(lobbySceneName, LoadSceneMode.Single);
                return;
            }

            // 네트워크 세션이 있고 호스트 및 서버인 경우
            if (networkManager.IsServer)
            {
                GameRuntime.Inst?.ResetRun();

                if (!Application.CanStreamedLevelBeLoaded(lobbySceneName))
                {
                    Debug.LogError($"[UIGame_Result] GotoLobby failed - scene '{lobbySceneName}' is not in Build Settings.");
                    return;
                }

                networkManager.SceneManager?.LoadScene(lobbySceneName, LoadSceneMode.Single);
                return;
            }

            // 클라이언트인 경우
            networkManager.Shutdown();
            GameRuntime.Inst?.ResetRun();
            SceneManager.LoadScene(lobbySceneName, LoadSceneMode.Single);
        }
        #endregion
    }
}
