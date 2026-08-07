using UnityEngine;

[CreateAssetMenu(
    fileName = "ShopItemData_",
    menuName = "Game Data/Shop Item Data"
)]
public class ShopItemDataSO : ScriptableObject
{
    [Header("Item")]
    public ItemDataSO itemData;

    [Header("Price")]
    public int price = 10;

    [Header("Stock")]
    public bool infiniteStock = false;
    public int stock = 1;
}