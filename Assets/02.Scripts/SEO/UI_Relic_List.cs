using UnityEngine;
using UnityEngine.UI;

public class UI_Relic_List : MonoBehaviour
{
    [SerializeField] private Image Relicicon;

    public void Bind(ItemRuntimeData relic)
    {
        if (Relicicon == null)
        {
            return;
        }

        Sprite iconSprite = relic != null && relic.originData != null
            ? relic.originData.iconSprite
            : null;

        Relicicon.sprite = iconSprite;
        Relicicon.enabled = iconSprite != null;
        Relicicon.preserveAspect = true;
    }
}
