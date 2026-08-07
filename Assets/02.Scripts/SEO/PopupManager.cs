using System.Collections;
using TMPro;
using UnityEngine;

namespace TurnRPG.UI
{
    public class PopupManager : MonoBehaviour
    {
        [Header("Popup_Alarm")]
        public GameObject popupPanel_Alarm;
        public TextMeshProUGUI messageText_alarm;
        [Header("Popup_Error")]
        public GameObject popupPanel_Error;
        public TextMeshProUGUI messageText_error;

        private Coroutine alarmCoroutine;
        private Coroutine errorCoroutine;
        
        public void ShowAlarm(string message)
        {
            if (alarmCoroutine != null)
            {
                StopCoroutine(alarmCoroutine);
            }

            alarmCoroutine = StartCoroutine(OpenPopup_Alarm(message));
        }

        public void ShowError(string message)
        {
            if (errorCoroutine != null)
            {
                StopCoroutine(errorCoroutine);
            }

            errorCoroutine = StartCoroutine(OpenPopup_Error(message));
        }
        
        private IEnumerator OpenPopup_Alarm(string message)
        {
            popupPanel_Alarm.SetActive(true);
            messageText_alarm.text = message;
            yield return new WaitForSeconds(2f);
            popupPanel_Alarm.SetActive(false);
        }
        private IEnumerator OpenPopup_Error(string message)
        {
            popupPanel_Error.SetActive(true);
            messageText_error.text = message;
            yield return new WaitForSeconds(2f);
            popupPanel_Error.SetActive(false);
        }
    }
}
