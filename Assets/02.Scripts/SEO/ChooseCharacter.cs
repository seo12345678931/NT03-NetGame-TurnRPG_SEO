using System;
using UnityEngine;
using UnityEngine.UI;

namespace TurnRPG.Lobby
{
    public class ChooseCharacter : MonoBehaviour
    {
        [SerializeField] private GameObject SelectArlam;
        [SerializeField] private GameObject CharacterInfoPanel;
        [SerializeField] private GameObject[] Backgrounds;

        private void Start()
        {
            SelectArlam.SetActive(true);
            CharacterInfoPanel.SetActive(false);
            Backgrounds[0].SetActive(true);
            Backgrounds[1].SetActive(false);
            Backgrounds[2].SetActive(false);
            Backgrounds[3].SetActive(false);
        }
    }
}
