using UnityEngine;

[CreateAssetMenu(
    fileName = "ShopData_",
    menuName = "Game Data/Shop Data"
)]
public class ShopDataSO : ScriptableObject
{
    [Header("Basic Info")]
    public string shopId;
    public string shopName;

    [TextArea(2, 5)]
    public string description;

    [Header("Items")]
    public ShopItemDataSO[] shopItems;
}