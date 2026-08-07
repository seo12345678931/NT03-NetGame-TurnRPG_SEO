using UnityEngine;

[CreateAssetMenu(fileName = "RewardPool_", menuName = "Game Data/Reward Pool")]
public class RewardPoolSO : ScriptableObject
{
    [Header("Reward List")]
    public RewardDataSO[] rewards;

    [Header("Choice Count")]
    public int rewardChoiceCount = 3;
}