public enum EventResultType
{
    None,

    HealParty,
    HealLowestHpMember,
    FullHealParty,

    DamageParty,
    DamageRandomMember,
    DamageLowestHpMember,

    GainGold,
    LoseGold,

    UpgradeAttack,
    UpgradeDefense,
    UpgradeMaxHp,
    UpgradeSpeed,

    GainReward,
    GainRelic,
    AddCurse,
    RemoveCurse,

    SacrificeHpForAttack,
    SacrificeHpForDefense,
    SacrificeHpForReward,

    RandomPositive,
    RandomNegative,
    RandomMixed,

    OpenShop,
    StartBattle,
    OpenItemUpgradePanel,

    GainItem,
    LoseItem,
    UpgradeItem,

    ReturnToMap,
    StartBossBattle
}
