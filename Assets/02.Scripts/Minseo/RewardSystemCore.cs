using UnityEngine;
using System.Collections.Generic;

public class RewardSystemCore : MonoBehaviour
{
    public static RewardSystemCore Inst { get; private set; }

    public RewardPoolSO currentRewardPool;

    private List<RewardDataSO> currentChoices = new List<RewardDataSO>();

    private void Awake()
    {
        if (Inst == null) Inst = this;
        else Destroy(gameObject);
    }

    // UI 호출 함수 1 : 보상을 뽑고 리스트를 넘겨준다.
    public List<RewardDataSO> RollAndGetRewards()
    {
        currentChoices.Clear();
        if (currentRewardPool == null || currentRewardPool.rewards.Length == 0) return currentChoices;

        List<RewardDataSO> shuffled = new List<RewardDataSO>(currentRewardPool.rewards);
        for (int i = 0; i < shuffled.Count; i++)
        {
            RewardDataSO temp = shuffled[i];
            int randomIndex = Random.Range(i, shuffled.Count);
            shuffled[i] = shuffled[randomIndex];
            shuffled[randomIndex] = temp;
        }

        int choiceCount = Mathf.Min(currentRewardPool.rewardChoiceCount, shuffled.Count);
        for (int i = 0; i < choiceCount; i++)
        {
            currentChoices.Add(shuffled[i]);
        }

        return currentChoices;
    }

    public List<RewardDataSO> RollAndGetRewardsWithRandom(System.Random random)
    {
        currentChoices.Clear();
        if (currentRewardPool == null || currentRewardPool.rewards == null || currentRewardPool.rewards.Length == 0)
        {
            return currentChoices;
        }

        List<RewardDataSO> shuffled = new List<RewardDataSO>(currentRewardPool.rewards);
        for (int i = 0; i < shuffled.Count; i++)
        {
            RewardDataSO temp = shuffled[i];
            int randomIndex = random != null ? random.Next(i, shuffled.Count) : Random.Range(i, shuffled.Count);
            shuffled[i] = shuffled[randomIndex];
            shuffled[randomIndex] = temp;
        }

        int choiceCount = Mathf.Min(currentRewardPool.rewardChoiceCount, shuffled.Count);
        for (int i = 0; i < choiceCount; i++)
        {
            currentChoices.Add(shuffled[i]);
        }

        return currentChoices;
    }

    public List<RewardDataSO> SetChoicesByIds(string[] rewardIds)
    {
        currentChoices.Clear();
        if (rewardIds == null)
        {
            return currentChoices;
        }

        for (int i = 0; i < rewardIds.Length; i++)
        {
            if (TryFindRewardById(rewardIds[i], out RewardDataSO reward))
            {
                currentChoices.Add(reward);
            }
        }

        return currentChoices;
    }

    public IReadOnlyList<RewardDataSO> CurrentChoices => currentChoices;

    public bool TryFindRewardById(string rewardId, out RewardDataSO reward)
    {
        reward = null;
        if (currentRewardPool == null || currentRewardPool.rewards == null || string.IsNullOrWhiteSpace(rewardId))
        {
            return false;
        }

        for (int i = 0; i < currentRewardPool.rewards.Length; i++)
        {
            RewardDataSO candidate = currentRewardPool.rewards[i];
            if (candidate == null)
            {
                continue;
            }

            if (candidate.rewardId == rewardId || candidate.name == rewardId)
            {
                reward = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// UI에서 보상 버튼을 클릭했을 때 호출합니다.
    /// claimingCharacter: 이 보상을 가져가는 캐릭터 (클릭한 플레이어의 CharacterRuntimeData).
    /// null이면 파티 전체 보상(AllParty 타입)만 정상 동작합니다.
    /// </summary>
    public void SelectRewardByIndex(int index, CharacterRuntimeData claimingCharacter = null)
    {
        if (index < 0 || index >= currentChoices.Count) return;

        RewardDataSO selectedReward = currentChoices[index];
        Debug.Log($"[RewardSystemCore] {index}번 보상 선택됨: {selectedReward.rewardName}" +
                  (claimingCharacter != null ? $" (획득자: {claimingCharacter.characterName})" : ""));

        PartyRuntimeData party = GameRuntime.Inst != null ? GameRuntime.Inst.partyData : null;
        RewardApplySystem.ApplyReward(selectedReward, party, claimingCharacter);

        Debug.Log("보상 획득 완료! 씬 이동 처리");
    }
}
