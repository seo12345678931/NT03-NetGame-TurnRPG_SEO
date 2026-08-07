#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TurnRPG.FirebaseIntegration
{
    [InitializeOnLoad]
    public static class FirebaseEditorConfigGuard
    {
        private const string FirebaseConfigPath = "Assets/StreamingAssets/google-services.json";
        private const string FirebaseTempCopyPath = "Temp/copyassets/google-services.json";

        static FirebaseEditorConfigGuard()
        {
            EnsureFirebaseTempCopyIfNeeded();
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
        }

        private static void HandlePlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode)
            {
                return;
            }

            EnsureFirebaseTempCopyIfNeeded();
        }

        private static void EnsureFirebaseTempCopyIfNeeded()
        {
            if (!File.Exists(FirebaseConfigPath))
            {
                return;
            }

            try
            {
                // MPPM 가상 에디터에서 Firebase 설정 자동 복사 중 Temp 파일이 사라지는 경우를 방지한다.
                string directoryPath = Path.GetDirectoryName(FirebaseTempCopyPath);
                if (!string.IsNullOrEmpty(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                // 보조 에디터에서 반복 덮어쓰기를 피하고, 원본이 바뀐 경우에만 갱신한다.
                if (File.Exists(FirebaseTempCopyPath) && !IsSourceFileUpdated())
                {
                    return;
                }

                File.Copy(FirebaseConfigPath, FirebaseTempCopyPath, true);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[FirebaseEditorConfigGuard] Firebase 임시 설정 파일 준비 실패 - {exception.Message}");
            }
        }

        private static bool IsSourceFileUpdated()
        {
            FileInfo sourceInfo = new FileInfo(FirebaseConfigPath);
            FileInfo targetInfo = new FileInfo(FirebaseTempCopyPath);

            if (!targetInfo.Exists)
            {
                return true;
            }

            return sourceInfo.Length != targetInfo.Length
                   || sourceInfo.LastWriteTimeUtc > targetInfo.LastWriteTimeUtc;
        }
    }
}
#endif
