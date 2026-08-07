using System.Collections.Generic;
using UnityEngine;

public enum CharacterRole
{
    Tanker,
    Dealer,
    Supporter
}

[CreateAssetMenu(fileName = "CharacterData_", menuName = "Game Data/Character Data")]
public class CharacterDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string characterId;
    public string characterName;
    [TextArea] public string description;
    public CharacterRole role;

    [Header("Pixel Visual")]
    public Sprite portraitSprite;
    public Sprite battleIdleSprite;
    public Sprite battleAttackSprite;
    public Sprite battleHitSprite;
    public Sprite characterIconSprite;

    [Header("Base Stats")]
    public int maxHp = 100;
    public int attackPower = 10;
    public int defensePower = 5;
    public int speed = 10;

    [Header("Battle Values")]
    public int basicAttackPower = 10;
    public int guardValue = 5;

    [Header("Skills")]
    public List<SkillDataSO> skills;
}
