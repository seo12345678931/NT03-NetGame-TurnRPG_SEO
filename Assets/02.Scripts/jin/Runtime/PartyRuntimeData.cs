using System.Collections.Generic;

[System.Serializable]
public class PartyRuntimeData
{
    public List<CharacterRuntimeData> members = new List<CharacterRuntimeData>();

    public void AddMember(CharacterDataSO characterData)
    {
        CharacterRuntimeData runtimeData = new CharacterRuntimeData(characterData);
        members.Add(runtimeData);
    }

    public bool IsAllDead()
    {
        foreach (CharacterRuntimeData member in members)
        {
            if (!member.IsDead())
                return false;
        }

        return true;
    }
}