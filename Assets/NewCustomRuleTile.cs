using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(menuName = "Tiles/Compatible Rule Tile")]
public class CompatibleRuleTile : RuleTile
{
    [SerializeField] private TileBase[] compatibleTiles;

    public override bool RuleMatch(int neighbor, TileBase tile)
    {
        if (neighbor == TilingRule.Neighbor.This)
        {
            return tile == this || IsCompatible(tile);
        }

        if (neighbor == TilingRule.Neighbor.NotThis)
        {
            return tile != this && !IsCompatible(tile);
        }

        return base.RuleMatch(neighbor, tile);
    }

    private bool IsCompatible(TileBase tile)
    {
        if (tile == null || compatibleTiles == null)
        {
            return false;
        }

        for (int i = 0; i < compatibleTiles.Length; i++)
        {
            if (compatibleTiles[i] == tile)
            {
                return true;
            }
        }

        return false;
    }
}
