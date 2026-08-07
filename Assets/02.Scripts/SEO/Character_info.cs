using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 임시방편. 캐릭터 스크립터블 오브젝트가 나오면 그걸 맞게 수정할 예정.
namespace TurnRPG.Lobby
{
    public class Character_info : MonoBehaviour
    {
        [Header("Character infomation")]
        [SerializeField] private Toggle[] CharacterToggles;
        [SerializeField] private TextMeshProUGUI CharacterName;
        [SerializeField] private TextMeshProUGUI CharacterInfomation;
        [SerializeField] private TextMeshProUGUI HealthNum;
        [SerializeField] private TextMeshProUGUI AttackNum;
        [SerializeField] private TextMeshProUGUI DefenseNum;
        [SerializeField] private TextMeshProUGUI SpeedNum;
        
        [Header("Character Data")]
        [SerializeField] private CharacterDataSO[] CharacterData;

        private void Update()
        {
            if (CharacterToggles[0].isOn)
            {
                CharacterName.text = CharacterData[0].characterName;
                CharacterInfomation.text = CharacterData[0].description;
                HealthNum.text = CharacterData[0].maxHp.ToString();
                AttackNum.text = CharacterData[0].attackPower.ToString();
                DefenseNum.text = CharacterData[0].defensePower.ToString();
                SpeedNum.text = CharacterData[0].speed.ToString();
            }
            else if (CharacterToggles[1].isOn)
            {
                CharacterName.text = CharacterData[1].characterName;
                CharacterInfomation.text = CharacterData[1].description;
                HealthNum.text = CharacterData[1].maxHp.ToString();
                AttackNum.text = CharacterData[1].attackPower.ToString();
                DefenseNum.text = CharacterData[1].defensePower.ToString();
                SpeedNum.text = CharacterData[1].speed.ToString();
            }
            else if (CharacterToggles[2].isOn)
            {
                CharacterName.text = CharacterData[2].characterName;
                CharacterInfomation.text = CharacterData[2].description;
                HealthNum.text = CharacterData[2].maxHp.ToString();
                AttackNum.text = CharacterData[2].attackPower.ToString();
                DefenseNum.text = CharacterData[2].defensePower.ToString();
                SpeedNum.text = CharacterData[2].speed.ToString();
            }
        }
    }
}
