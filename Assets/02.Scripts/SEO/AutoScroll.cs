using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace TurnRPG.Lobby
{
    public class AutoScroll : MonoBehaviour
    {
        public ScrollRect scrollRect;
        public float scrollSpeed = 0.1f;

        void Start()
        {
            scrollRect.verticalNormalizedPosition = 1;
            StartCoroutine(AutoScrollRoutine());
        }

        IEnumerator AutoScrollRoutine()
        {
            while (true)
            {
                // 수직 위치를 점진적으로 감소 (아래로 이동)
                scrollRect.verticalNormalizedPosition -= scrollSpeed * Time.deltaTime;
            
                // 0에 도달하면 종료
                if (scrollRect.verticalNormalizedPosition <= 0)
                {
                    break;
                }
                yield return null;
            }
        }
    }
}
