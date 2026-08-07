using UnityEngine;

public static class RewardApplySystem
{
    public static void ApplyReward(RewardDataSO rewardData, PartyRuntimeData partyData, CharacterRuntimeData selectedCharacter = null)
    {
        if (rewardData == null)
        {
            Debug.LogWarning("[RewardApplySystem] rewardData is null.");
            return;
        }
        if (rewardData.rewardType == RewardType.GainItem)
        {
            ApplyItemReward(rewardData, partyData, selectedCharacter);
            return;
        }
        if (rewardData.rewardType == RewardType.GainGold)
        {
            ApplyGoldReward(rewardData.value);
            return;
        }
        if (partyData == null)
        {
            Debug.LogWarning("[RewardApplySystem] partyData is null.");
            return;
        }

        switch (rewardData.targetType)
        {

            case RewardTargetType.SingleCharacter:
                ApplyToSingleCharacter(rewardData, selectedCharacter);
                break;

            case RewardTargetType.AllParty:
                ApplyToAllParty(rewardData, partyData);
                break;

            case RewardTargetType.SpecificRole:
                ApplyToSpecificRole(rewardData, partyData);
                break;
        }
    }

    private static void ApplyToSingleCharacter(RewardDataSO rewardData, CharacterRuntimeData characterData)
    {
        if (characterData == null)
        {
            Debug.LogWarning("[RewardApplySystem] selectedCharacter is null.");
            return;
        }

        ApplyRewardEffect(rewardData, characterData);
    }

    private static void ApplyToAllParty(RewardDataSO rewardData, PartyRuntimeData partyData)
    {
        for (int i = 0; i < partyData.members.Count; i++)
        {
            ApplyRewardEffect(rewardData, partyData.members[i]);
        }
    }

    private static void ApplyToSpecificRole(RewardDataSO rewardData, PartyRuntimeData partyData)
    {
        for (int i = 0; i < partyData.members.Count; i++)
        {
            CharacterRuntimeData member = partyData.members[i];

            if (member.role == rewardData.targetRole)
            {
                ApplyRewardEffect(rewardData, member);
            }
        }
    }

    private static void ApplyRewardEffect(RewardDataSO rewardData, CharacterRuntimeData characterData)
    {
        switch (rewardData.rewardType)
        {
            case RewardType.IncreaseMaxHp:
                characterData.maxHp += rewardData.value;
                characterData.currentHp += rewardData.value;
                break;

            case RewardType.IncreaseAttack:
                characterData.attackPower += rewardData.value;
                break;

            case RewardType.IncreaseDefense:
                characterData.defensePower += rewardData.value;
                break;

            case RewardType.IncreaseSpeed:
                characterData.speed += rewardData.value;
                break;

            case RewardType.StartBattleShield:
                characterData.startBattleShield += rewardData.value;
                break;

            case RewardType.GainItem:
                ApplyItemReward(rewardData, null, characterData);
                break;

            case RewardType.GainGold:
                ApplyGoldReward(rewardData.value);
                break;

            case RewardType.EnhanceSkill:
                Debug.Log("[RewardApplySystem] Skill enhance reward is not implemented yet.");
                break;
        }

        Debug.Log($"[RewardApplySystem] Applied reward: {rewardData.rewardName} -> {characterData.characterName}");
    }
    private static void ApplyItemReward(RewardDataSO rewardData, PartyRuntimeData partyData, CharacterRuntimeData selectedCharacter)
    {
        if (rewardData == null)
        {
            return;
        }

        if (rewardData.itemReward == null)
        {
            Debug.LogWarning("[RewardApplySystem] itemReward가 비어 있습니다.");
            return;
        }

        if (InventoryManager.Inst == null)
        {
            Debug.LogWarning("[RewardApplySystem] InventoryManager가 없습니다.");
            return;
        }

        CharacterRuntimeData target = selectedCharacter ?? GetDefaultRewardOwner(partyData);
        if (target == null)
        {
            Debug.LogWarning("[RewardApplySystem] 아이템 보상을 받을 캐릭터가 없습니다.");
            return;
        }

        int count = Mathf.Max(1, rewardData.itemCount);
        if (rewardData.itemReward.itemType == ItemType.Relic)
        {
            InventoryManager.Inst.AddRelic(rewardData.itemReward, target);
        }
        else
        {
            InventoryManager.Inst.AddToPersonalInventory(rewardData.itemReward, target, count);
        }

        Debug.Log($"[RewardApplySystem] 아이템 보상 적용 - {rewardData.itemReward.itemName} x{count} -> {target.characterName}");
    }
    private static CharacterRuntimeData GetDefaultRewardOwner(PartyRuntimeData partyData)
    {
        PartyRuntimeData party = partyData ?? GameRuntime.Inst?.partyData;
        if (party == null || party.members == null || party.members.Count == 0)
        {
            return null;
        }

        return party.members[0];
    }

    private static void ApplyGoldReward(int value)
    {
        if (GameRuntime.Inst == null)
        {
            Debug.LogWarning("[RewardApplySystem] GameRuntime이 없습니다.");
            return;
        }

        if (GameRuntime.Inst.currencyData == null)
        {
            GameRuntime.Inst.currencyData = new CurrencyRuntimeData();
        }

        GameRuntime.Inst.currencyData.AddGold(value);
        Debug.Log($"[RewardApplySystem] 골드 보상 적용: {value}");
    }
}
