using UnityEngine;

[System.Serializable]
public class CurrencyRuntimeData
{
    public int gold=100;

    public void AddGold(int amount)
    {
        int addAmount = Mathf.Max(0, amount);
        gold += addAmount;

        Debug.Log($"[CurrencyRuntimeData] 골드 획득: +{addAmount}, 현재 골드: {gold}");
    }

    public bool CanSpendGold(int amount)
    {
        return gold >= amount;
    }

    public bool TrySpendGold(int amount)
    {
        int spendAmount = Mathf.Max(0, amount);

        if (gold < spendAmount)
        {
            Debug.Log($"[CurrencyRuntimeData] 골드 부족 - 필요: {spendAmount}, 보유: {gold}");
            return false;
        }

        gold -= spendAmount;
        Debug.Log($"[CurrencyRuntimeData] 골드 사용: -{spendAmount}, 현재 골드: {gold}");
        return true;
    }
}