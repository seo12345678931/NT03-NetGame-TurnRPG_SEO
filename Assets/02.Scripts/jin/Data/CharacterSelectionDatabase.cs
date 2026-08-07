using System;
using UnityEngine;
using TurnRPG.Network;

[CreateAssetMenu(
    fileName = "CharacterSelectionDatabase",
    menuName = "Game Data/Character Selection Database"
)]
public class CharacterSelectionDatabase : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public TurnRPG.Network.CharacterRole role;
        public CharacterDataSO characterData;
    }

    [SerializeField] private Entry[] entries;

    public bool TryGetCharacterData(TurnRPG.Network.CharacterRole role, out CharacterDataSO characterData)
    {
        if (entries != null)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] != null && entries[i].role == role)
                {
                    characterData = entries[i].characterData;
                    return characterData != null;
                }
            }
        }

        characterData = null;
        return false;
    }
}