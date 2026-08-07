using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TurnRPG.Network;

namespace TurnRPG.UI
{
    public class UI_Skillbutton_icon : MonoBehaviour
    {
        [SerializeField] private Image SkillIcon_1;
        [SerializeField] private Image SkillIcon_2;
        [SerializeField] private TextMeshProUGUI[] SkillNames_txt;
        [SerializeField] private TextMeshProUGUI[] SkillDescs_txt;

        private void OnEnable()
        {
            RefreshSkillIcons();
            ConfigureTouchDescriptionHandlers();
        }

        public void RefreshSkillIcons()
        {
            CharacterRuntimeData localCharacter = FindLocalCharacterRuntimeData();
            CharacterDataSO characterData = localCharacter != null ? localCharacter.originData : null;

            RefreshSkillIcon(SkillIcon_1, characterData, 0);
            RefreshSkillIcon(SkillIcon_2, characterData, 1);
            RefreshSkillText(SkillNames_txt, characterData, true);
            RefreshSkillText(SkillDescs_txt, characterData, false);
        }

        private void RefreshSkillIcon(Image targetImage, CharacterDataSO characterData, int skillIndex)
        {
            if (targetImage == null)
            {
                return;
            }

            Sprite skillIconSprite = null;
            if (characterData != null
                && characterData.skills != null
                && skillIndex >= 0
                && skillIndex < characterData.skills.Count
                && characterData.skills[skillIndex] != null)
            {
                skillIconSprite = characterData.skills[skillIndex].iconSprite;
            }

            targetImage.sprite = skillIconSprite;
            targetImage.enabled = skillIconSprite != null;
            targetImage.preserveAspect = true;
        }

        private void RefreshSkillText(TextMeshProUGUI[] targetTexts, CharacterDataSO characterData, bool useSkillName)
        {
            if (targetTexts == null)
            {
                return;
            }

            for (int i = 0; i < targetTexts.Length; i++)
            {
                if (targetTexts[i] == null)
                {
                    continue;
                }

                SkillDataSO skillData = null;
                if (characterData != null
                    && characterData.skills != null
                    && i >= 0
                    && i < characterData.skills.Count)
                {
                    skillData = characterData.skills[i];
                }

                targetTexts[i].text = useSkillName
                    ? (skillData != null ? skillData.skillName : string.Empty)
                    : (skillData != null ? skillData.description : string.Empty);
            }
        }

        private void ConfigureTouchDescriptionHandlers()
        {
            ConfigureTouchDescriptionHandler(SkillIcon_1, GetSkillDescriptionRoot(0));
            ConfigureTouchDescriptionHandler(SkillIcon_2, GetSkillDescriptionRoot(1));
        }

        private void ConfigureTouchDescriptionHandler(Image skillIcon, GameObject descriptionRoot)
        {
            if (skillIcon == null || descriptionRoot == null)
            {
                return;
            }

            Button button = skillIcon.GetComponentInParent<Button>(true);
            if (button == null)
            {
                return;
            }

            SkillTouchDescriptionHandler handler = button.GetComponent<SkillTouchDescriptionHandler>();
            if (handler == null)
            {
                handler = button.gameObject.AddComponent<SkillTouchDescriptionHandler>();
            }

            handler.SetDescriptionRoot(descriptionRoot);
        }

        private GameObject GetSkillDescriptionRoot(int index)
        {
            if (SkillDescs_txt == null || index < 0 || index >= SkillDescs_txt.Length || SkillDescs_txt[index] == null)
            {
                return null;
            }

            Transform descriptionTransform = SkillDescs_txt[index].transform;
            return descriptionTransform.parent != null
                ? descriptionTransform.parent.gameObject
                : descriptionTransform.gameObject;
        }

        private CharacterRuntimeData FindLocalCharacterRuntimeData()
        {
            if (CoopSessionManager.Instance == null || NetworkManager.Singleton == null || GameRuntime.Inst == null || GameRuntime.Inst.partyData == null)
            {
                return null;
            }

            PlayerSlotState localPlayer = CoopSessionManager.Instance.GetPlayer(NetworkManager.Singleton.LocalClientId);
            if (localPlayer.Role == TurnRPG.Network.CharacterRole.None)
            {
                return null;
            }

            string localRoleName = localPlayer.Role.ToString();
            for (int i = 0; i < GameRuntime.Inst.partyData.members.Count; i++)
            {
                CharacterRuntimeData member = GameRuntime.Inst.partyData.members[i];
                if (member == null)
                {
                    continue;
                }

                if (member.role.ToString() == localRoleName)
                {
                    return member;
                }
            }

            return null;
        }

        private class SkillTouchDescriptionHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            private GameObject descriptionRoot;

            public void SetDescriptionRoot(GameObject root)
            {
                descriptionRoot = root;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                // 모바일 터치에서는 누르는 동안 스킬 설명을 보여준다.
                SetDescriptionVisible(true);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                SetDescriptionVisible(false);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                SetDescriptionVisible(false);
            }

            private void SetDescriptionVisible(bool visible)
            {
                if (descriptionRoot != null && descriptionRoot.activeSelf != visible)
                {
                    descriptionRoot.SetActive(visible);
                }
            }
        }
    }
}
