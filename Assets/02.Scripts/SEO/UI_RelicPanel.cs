using System.Collections.Generic;
using TurnRPG.Network;
using Unity.Netcode;
using UnityEngine;

using NetCharacterRole = TurnRPG.Network.CharacterRole;

// 패시브 아이템 유물(Relic) 소지 갯수를 표시관리하는 UI 스크립트
// 로컬 플레이어가 획득한 유물만 나열하고, 유물을 얻을 때마다 표시할 RelicList_Prefab 갯수또한 증가하는 구조로 가짐.
namespace TurnRPG.UI
{
    public class UI_RelicPanel : MonoBehaviour
    {
        [SerializeField] private Transform RelicPanelParent;
        [SerializeField] private GameObject RelicList_Prefab;

        private void OnEnable()
        {
            InventoryManager.OnRelicAdded += HandleRelicAdded;
            RefreshRelicList();
        }

        private void OnDisable()
        {
            InventoryManager.OnRelicAdded -= HandleRelicAdded;
        }

        private void HandleRelicAdded(CharacterRuntimeData character, ItemRuntimeData relic)
        {
            RefreshRelicList();
        }

        private void RefreshRelicList()
        {
            if (RelicPanelParent == null || RelicList_Prefab == null)
            {
                return;
            }

            ClearRelicList();

            List<ItemRuntimeData> allRelics = GetAllRelics();
            for (int relicIndex = 0; relicIndex < allRelics.Count; relicIndex++)
            {
                GameObject relicObject = Instantiate(RelicList_Prefab, RelicPanelParent);
                UI_Relic_List relicListUi = relicObject.GetComponent<UI_Relic_List>();
                if (relicListUi != null)
                {
                    relicListUi.Bind(allRelics[relicIndex]);
                }
            }
        }

        private List<ItemRuntimeData> GetAllRelics()
        {
            List<ItemRuntimeData> allRelics = new List<ItemRuntimeData>();
            PartyRuntimeData partyData = GameRuntime.Inst != null ? GameRuntime.Inst.partyData : null;
            if (partyData == null || partyData.members == null)
            {
                return allRelics;
            }

            CharacterRuntimeData localCharacter = FindLocalCharacter(partyData);
            if (localCharacter != null)
            {
                if (localCharacter.relics != null)
                {
                    allRelics.AddRange(localCharacter.relics);
                }

                return allRelics;
            }

            for (int memberIndex = 0; memberIndex < partyData.members.Count; memberIndex++)
            {
                CharacterRuntimeData member = partyData.members[memberIndex];
                if (member == null || member.relics == null || member.relics.Count == 0)
                {
                    continue;
                }

                allRelics.AddRange(member.relics);
            }

            return allRelics;
        }

        private CharacterRuntimeData FindLocalCharacter(PartyRuntimeData partyData)
        {
            if (!TryGetLocalNetworkRole(out NetCharacterRole localRole) || partyData == null || partyData.members == null)
            {
                return null;
            }

            for (int memberIndex = 0; memberIndex < partyData.members.Count; memberIndex++)
            {
                CharacterRuntimeData member = partyData.members[memberIndex];
                if (member != null && member.role.ToString() == localRole.ToString())
                {
                    return member;
                }
            }

            return null;
        }

        private bool TryGetLocalNetworkRole(out NetCharacterRole role)
        {
            role = NetCharacterRole.None;

            CoopSessionManager manager = CoopSessionManager.Instance;
            if (manager == null || !manager.IsSpawned || NetworkManager.Singleton == null)
            {
                return false;
            }

            role = manager.GetPlayer(NetworkManager.Singleton.LocalClientId).Role;
            return role != NetCharacterRole.None;
        }

        private void ClearRelicList()
        {
            for (int i = RelicPanelParent.childCount - 1; i >= 0; i--)
            {
                Destroy(RelicPanelParent.GetChild(i).gameObject);
            }
        }
    }
}
