using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[System.Serializable]
public class SimpleStatus
{
    public StatusType type;
    public int duration;
    public int value;
}

public class BattleUnit : MonoBehaviour
{
    private class TimedBattleBuff
    {
        public int AttackBonus;
        public int MaxHpBonus;
        public int ExpireRound;
    }

    public static event Action<BattleUnit> HpChanged;
    public static event Action<BattleUnit> StatsChanged;

    [Header("Visual & Setup")]
    public CharacterVisual visual; // 애니메이션 담당 스크립트
    public bool isPlayer;

    [Header("Data Source")]
    public CharacterDataSO characterData; // 플레이어일 경우 연결
    public EnemyDataSO enemyData;         // 적일 경우 연결

    /// <summary>
    /// 런타임 캐릭터 데이터 참조. ApplyRuntimeData()로 설정됩니다.
    /// 개인 인벤토리 및 유물 접근에 사용합니다.
    /// </summary>
    [HideInInspector]
    public CharacterRuntimeData characterRuntimeData;

    [Header("In-Game Stats")]
    public string battleUnitId;
    public string unitName;
    public bool isMelee = true;
    public int currentHp;
    public int maxHp;
    public int speed;
    public int attackPower;
    public int defensePower;
    public bool suppressHurtAnimation;

    public List<SimpleStatus> activeStatuses = new List<SimpleStatus>(); // 활성화된 상태이상 목록

    public void AddStatus(StatusType type, int duration, int value = 0)
    {
        SimpleStatus newStatus = new SimpleStatus { type = type, duration = duration, value = value };
        activeStatuses.Add(newStatus);
        Debug.Log($"{unitName} 상태이상 부여: {type} ({duration}턴)");
    }

    public BattleUnit protector;
    private bool hasRuntimeData;
    private int shieldDefenseBonus;
    private int shieldExpireRound = -1;
    private readonly List<TimedBattleBuff> timedBattleBuffs = new List<TimedBattleBuff>();

    private void Start()
    {
        SetupUnit();
    }

    private void OnEnable()
    {
        // 유물 획득 이벤트 구독 — 전투 중 스탯 즉시 반영
        InventoryManager.OnRelicAdded += HandleRelicAdded;
    }

    private void OnDisable()
    {
        InventoryManager.OnRelicAdded -= HandleRelicAdded;
    }

    // 런타임 파티 데이터를 전투 유닛 스탯에 반영한다.
    public void ApplyRuntimeData(CharacterRuntimeData runtimeData)
    {
        if (runtimeData == null)
        {
            return;
        }

        characterRuntimeData = runtimeData;
        characterData = runtimeData.originData;
        isPlayer = true;
        hasRuntimeData = true;

        unitName = runtimeData.characterName;
        maxHp = runtimeData.maxHp;
        if (runtimeData.currentHp <= 0 && runtimeData.maxHp > 0)
        {
            // 전투 재진입 시 쓰러진 아군은 최소 1 HP로 부활시킨다.
            runtimeData.currentHp = 1;
        }

        currentHp = runtimeData.currentHp;
        speed = runtimeData.speed;
        attackPower = runtimeData.attackPower;
        defensePower = runtimeData.defensePower;
        NotifyHpChanged();
        NotifyStatsChanged();
    }

    public void SetupUnit()
    {
        visual = GetComponentInChildren<CharacterVisual>(); 

        if (isPlayer && characterData != null)
        {
            if (!hasRuntimeData)
            {
                unitName = characterData.characterName; 
                maxHp = characterData.maxHp; 
                speed = characterData.speed; 
                attackPower = characterData.attackPower; 
                defensePower = characterData.defensePower;
            }
        }
        else if (!isPlayer && enemyData != null)
        {
            unitName = enemyData.enemyName; 
            maxHp = enemyData.maxHp;
            speed = enemyData.speed;
            attackPower = enemyData.attackPower;
            defensePower = enemyData.defensePower;
        }

        // runtimeData가 있는 플레이어는 ApplyRuntimeData()에서 이미 currentHp를 설정했으므로 초기화하지 않는다.
        if (!isPlayer || !hasRuntimeData)
        {
            currentHp = maxHp;
        }

        Debug.Log($"[{unitName}] 셋업 완료! 체력: {currentHp}, 속도: {speed}");
        NotifyHpChanged();
        NotifyStatsChanged();
    }

    public void ApplyShield(BattleUnit caster, int defenseBonus = 0, int expireRound = -1)
    {
        protector = caster;
        shieldExpireRound = Mathf.Max(shieldExpireRound, expireRound);
        if (caster != null)
        {
            caster.ApplyShieldDefenseBonus(defenseBonus);
            caster.shieldExpireRound = Mathf.Max(caster.shieldExpireRound, expireRound);
        }
        Debug.Log($"{unitName}은(는) 이번 턴에 {caster.unitName}이(가) 대신 맞습니다!");
    }

    public void ClearShieldProtection()
    {
        protector = null;
        shieldExpireRound = -1;
        ClearShieldDefenseBonus();
    }

    public void ClearShieldProtectionIfExpired(int currentRound)
    {
        if (shieldExpireRound >= 0 && currentRound > shieldExpireRound)
        {
            // Defend는 발동한 라운드 동안만 유지하고, 다음 라운드 시작 시 해제한다.
            ClearShieldProtection();
        }
    }

    public void ClearTimedBattleBuffsIfExpired(int currentRound)
    {
        bool changed = false;
        for (int i = timedBattleBuffs.Count - 1; i >= 0; i--)
        {
            TimedBattleBuff buff = timedBattleBuffs[i];
            if (buff == null || currentRound <= buff.ExpireRound)
            {
                continue;
            }

            attackPower = Mathf.Max(0, attackPower - buff.AttackBonus);
            maxHp = Mathf.Max(1, maxHp - buff.MaxHpBonus);
            currentHp = Mathf.Min(currentHp, maxHp);
            timedBattleBuffs.RemoveAt(i);
            changed = true;
            Debug.Log($"{unitName} 버프 해제! 공격력 -{buff.AttackBonus}, 최대 체력 -{buff.MaxHpBonus}");
        }

        if (changed)
        {
            NotifyHpChanged();
            NotifyStatsChanged();
        }
    }

    private void ApplyShieldDefenseBonus(int defenseBonus)
    {
        int nextBonus = Mathf.Max(shieldDefenseBonus, Mathf.Max(0, defenseBonus));
        int delta = nextBonus - shieldDefenseBonus;
        if (delta <= 0)
        {
            return;
        }

        shieldDefenseBonus = nextBonus;
        defensePower += delta;
        Debug.Log($"{unitName} 쉴드 방어력 증가 +{delta} (현재 방어력: {defensePower})");
        // 방어 스킬로 변한 방어력 수치를 전투 UI에 즉시 반영한다.
        NotifyStatsChanged();
    }

    private void ClearShieldDefenseBonus()
    {
        if (shieldDefenseBonus <= 0)
        {
            return;
        }

        defensePower = Mathf.Max(0, defensePower - shieldDefenseBonus);
        Debug.Log($"{unitName} 쉴드 방어력 증가 해제 -{shieldDefenseBonus} (현재 방어력: {defensePower})");
        shieldDefenseBonus = 0;
        // 방어력 증가 해제도 전투 UI에 즉시 반영한다.
        NotifyStatsChanged();
    }

    public void TakeDamage(int damage, bool bypassShield = false, bool ignoreDefense = false)
    {
        if (!bypassShield && protector != null && protector.currentHp > 0)
        {
            Debug.Log($"[쉴드 발동] {protector.unitName}이(가) {unitName} 대신 맞았습니다!");
            protector.TakeDamage(damage, true);
            return;
        }
        int appliedDamage = CalculateAppliedDamage(damage, ignoreDefense);
        currentHp -= appliedDamage;
        ShowDamageText(appliedDamage);
        Debug.Log($"{unitName}이(가) {appliedDamage}의 피해를 입었습니다! (남은 체력: {currentHp}/{maxHp})");

        if (currentHp <= 0)
        {
            currentHp = 0;
            suppressHurtAnimation = false;
            ClearShieldProtection();
            visual.PlayDeath();
        }
        else if (!suppressHurtAnimation)
        {
            visual.PlayHurt();
        }

        NotifyHpChanged();
    }

    private void SyncStatsFromRuntimeData()
    {
        if (characterRuntimeData == null)
        {
            return;
        }

        maxHp = characterRuntimeData.maxHp;
        currentHp = characterRuntimeData.currentHp;
        speed = characterRuntimeData.speed;
        attackPower = characterRuntimeData.attackPower;
        defensePower = characterRuntimeData.defensePower;
    }

    private int CalculateAppliedDamage(int damage, bool ignoreDefense)
    {
        if (damage <= 0)
        {
            return 0;
        }

        if (ignoreDefense)
        {
            return damage;
        }

        return Mathf.Max(1, damage - defensePower);
    }

    public void Heal(int healAmount)
    {
        visual?.StopHurtSound();

        currentHp += healAmount;
        if (currentHp > maxHp)
            currentHp = maxHp;

        Debug.Log($"{unitName}이(가) {healAmount}만큼 회복! (현재 체력: {currentHp})");
        NotifyHpChanged();
    }

    public void ApplyBattleBuff(int value, int expireRound = -1)
    {
        int buffValue = Mathf.Max(0, value);
        if (buffValue <= 0)
        {
            return;
        }

        attackPower += buffValue;
        maxHp += buffValue;
        currentHp = Mathf.Min(currentHp + buffValue, maxHp);
        RegisterTimedBattleBuff(buffValue, buffValue, expireRound);

        Debug.Log($"{unitName} 버프 적용! 공격력 +{buffValue}, 최대 체력 +{buffValue}");
        NotifyHpChanged();
        NotifyStatsChanged();
    }

    public void ApplyBattleBuffPercent(float ratio, int expireRound = -1)
    {
        float safeRatio = Mathf.Max(0f, ratio);
        int attackBonus = Mathf.Max(0, Mathf.RoundToInt(attackPower * safeRatio));
        int maxHpBonus = Mathf.Max(0, Mathf.RoundToInt(maxHp * safeRatio));
        if (attackBonus <= 0 && maxHpBonus <= 0)
        {
            return;
        }

        attackPower += attackBonus;
        maxHp += maxHpBonus;
        currentHp = Mathf.Min(currentHp + maxHpBonus, maxHp);
        RegisterTimedBattleBuff(attackBonus, maxHpBonus, expireRound);

        // SkillDataSO의 Buff power는 0.3 = 30%처럼 비율로 해석한다.
        Debug.Log($"{unitName} 버프 적용! 공격력 +{attackBonus}, 최대 체력 +{maxHpBonus}");
        NotifyHpChanged();
        NotifyStatsChanged();
    }

    private void RegisterTimedBattleBuff(int attackBonus, int maxHpBonus, int expireRound)
    {
        if (expireRound < 0)
        {
            return;
        }

        // Buff는 각 적용량을 따로 저장해 만료 라운드에 정확히 되돌린다.
        timedBattleBuffs.Add(new TimedBattleBuff
        {
            AttackBonus = Mathf.Max(0, attackBonus),
            MaxHpBonus = Mathf.Max(0, maxHpBonus),
            ExpireRound = expireRound
        });
    }

    public void ApplyBattleItemStatEffect(ItemEffectType effectType, int value)
    {
        int effectValue = Mathf.Max(0, value);
        if (effectValue <= 0)
        {
            return;
        }

        switch (effectType)
        {
            case ItemEffectType.IncreaseAttack:
                attackPower += effectValue;
                break;
            case ItemEffectType.IncreaseDefense:
                defensePower += effectValue;
                break;
            case ItemEffectType.IncreaseMaxHp:
                maxHp += effectValue;
                currentHp = Mathf.Min(currentHp + effectValue, maxHp);
                NotifyHpChanged();
                break;
            case ItemEffectType.IncreaseSpeed:
                speed += effectValue;
                break;
        }

        Debug.Log($"{unitName} 아이템 효과 적용: {effectType} +{effectValue}");
        NotifyStatsChanged();
    }

    // -----------------------------------------------------------------------
    // 유물 획득 이벤트 핸들러
    // -----------------------------------------------------------------------

    /// <summary>
    /// InventoryManager.OnRelicAdded 수신.
    /// 자신에게 해당하는 유물일 때 전투 중 스탯을 즉시 업데이트합니다.
    /// </summary>
    private void HandleRelicAdded(CharacterRuntimeData character, ItemRuntimeData relic)
    {
        if (!IsMyCharacter(character)) return;

        ApplyRelicStatToBattleUnit(relic.originData.effectType, relic.GetCurrentValue());
        Debug.Log($"[BattleUnit] {unitName} 유물 스탯 반영: {relic.itemName} (+{relic.GetCurrentValue()})");
    }

    private bool IsMyCharacter(CharacterRuntimeData character)
    {
        if (!isPlayer || characterData == null || character == null)
            return false;

        return characterData.characterId == character.characterId;
    }

    private void ApplyRelicStatToBattleUnit(ItemEffectType effectType, int value)
    {
        switch (effectType)
        {
            case ItemEffectType.IncreaseAttack:
                attackPower += value;
                break;
            case ItemEffectType.IncreaseMaxHp:
                maxHp += value;
                currentHp = Mathf.Min(currentHp + value, maxHp);
                NotifyHpChanged();
                break;
            case ItemEffectType.IncreaseSpeed:
                speed += value;
                break;
            case ItemEffectType.IncreaseDefense:
                defensePower += value;
                break;
        }

        NotifyStatsChanged();
    }

    private void NotifyHpChanged()
    {
        HpChanged?.Invoke(this);
    }

    private void NotifyStatsChanged()
    {
        // 전투 HUD의 공격/방어/속도 표시를 즉시 갱신하기 위한 스탯 변경 알림이다.
        StatsChanged?.Invoke(this);
    }

    private void ShowDamageText(int damage)
    {
        if (damage <= 0)
        {
            return;
        }

        // 실제 피격 유닛의 머리 위에 데미지 숫자를 월드 텍스트로 띄운다.
        BattleDamageTextSettings settings = TurnManager.DamageTextSettings;
        GameObject textObject = new GameObject($"DamageText_{damage}", typeof(TextMeshPro));
        textObject.transform.position = transform.position + settings.Offset;

        TextMeshPro damageText = textObject.GetComponent<TextMeshPro>();
        damageText.text = damage.ToString();
        damageText.alignment = TextAlignmentOptions.Center;
        damageText.fontSize = settings.FontSize;
        damageText.color = settings.Color;

        if (settings.Font != null)
        {
            damageText.font = settings.Font;
        }

        Renderer textRenderer = damageText.GetComponent<Renderer>();
        textRenderer.sortingLayerName = settings.SortingLayerName;
        textRenderer.sortingOrder = settings.SortingOrder;

        StartCoroutine(AnimateDamageText(textObject, damageText));
    }

    private System.Collections.IEnumerator AnimateDamageText(GameObject textObject, TextMeshPro damageText)
    {
        BattleDamageTextSettings settings = TurnManager.DamageTextSettings;
        Vector3 startPosition = textObject.transform.position;
        Vector3 endPosition = startPosition + settings.FloatOffset;
        float elapsed = 0f;
        float lifetime = Mathf.Max(0.01f, settings.Lifetime);
        Color startColor = damageText.color;

        while (elapsed < lifetime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / lifetime);
            textObject.transform.position = Vector3.Lerp(startPosition, endPosition, t);
            damageText.color = new Color(startColor.r, startColor.g, startColor.b, startColor.a * (1f - t));
            yield return null;
        }

        Destroy(textObject);
    }
}
