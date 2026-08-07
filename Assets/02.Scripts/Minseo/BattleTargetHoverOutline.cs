using System.Collections.Generic;
using UnityEngine;

public class BattleTargetHoverOutline : MonoBehaviour
{
    private const string OutlineRootName = "__TargetHoverOutline";
    private const string OutlineShaderName = "TurnRPG/SpriteHoverOutline";

    private readonly List<OutlineClone> clones = new List<OutlineClone>();

    private Color outlineColor = Color.yellow;
    private float outlineThickness = 0.05f;
    private Material outlineMaterial;
    private bool isHighlighted;

    public void Configure(Color color, float thickness)
    {
        outlineColor = color;
        outlineThickness = Mathf.Max(0.001f, thickness);
        if (outlineMaterial != null)
        {
            outlineMaterial.color = outlineColor;
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        if (highlighted)
        {
            EnsureClones();
        }

        isHighlighted = highlighted;
        for (int i = 0; i < clones.Count; i++)
        {
            if (clones[i].GameObject != null)
            {
                clones[i].GameObject.SetActive(highlighted);
            }
        }
    }

    private void LateUpdate()
    {
        if (!isHighlighted)
        {
            return;
        }

        SyncClones();
    }

    private void OnDisable()
    {
        SetHighlighted(false);
    }

    private void EnsureClones()
    {
        if (clones.Count > 0)
        {
            return;
        }

        Shader outlineShader = Shader.Find(OutlineShaderName);
        if (outlineShader == null)
        {
            Debug.LogWarning($"[BattleTargetHoverOutline] 셰이더를 찾지 못했습니다. 기본 Sprite 셰이더로 대체합니다. Shader: {OutlineShaderName}");
            outlineShader = Shader.Find("Sprites/Default");
            if (outlineShader == null)
            {
                return;
            }
        }

        outlineMaterial = new Material(outlineShader)
        {
            color = outlineColor
        };

        SpriteRenderer[] sourceRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        Vector3[] offsets =
        {
            new Vector3(-1f, 0f, 0f),
            new Vector3(1f, 0f, 0f),
            new Vector3(0f, -1f, 0f),
            new Vector3(0f, 1f, 0f),
            new Vector3(-1f, -1f, 0f),
            new Vector3(-1f, 1f, 0f),
            new Vector3(1f, -1f, 0f),
            new Vector3(1f, 1f, 0f)
        };

        for (int i = 0; i < sourceRenderers.Length; i++)
        {
            SpriteRenderer source = sourceRenderers[i];
            if (source == null)
            {
                continue;
            }

            Transform outlineRoot = new GameObject(OutlineRootName).transform;
            outlineRoot.SetParent(source.transform, false);
            outlineRoot.localPosition = Vector3.zero;
            outlineRoot.localRotation = Quaternion.identity;
            outlineRoot.localScale = Vector3.one;

            for (int offsetIndex = 0; offsetIndex < offsets.Length; offsetIndex++)
            {
                GameObject cloneObject = new GameObject($"Outline_{offsetIndex}");
                cloneObject.transform.SetParent(outlineRoot, false);
                cloneObject.transform.localPosition = offsets[offsetIndex].normalized * outlineThickness;
                cloneObject.transform.localRotation = Quaternion.identity;
                cloneObject.transform.localScale = Vector3.one;

                SpriteRenderer clone = cloneObject.AddComponent<SpriteRenderer>();
                clone.sharedMaterial = outlineMaterial;
                clones.Add(new OutlineClone(source, cloneObject, clone, offsets[offsetIndex].normalized));
            }
        }

        SyncClones();
    }

    private void SyncClones()
    {
        for (int i = 0; i < clones.Count; i++)
        {
            OutlineClone clone = clones[i];
            if (clone.Source == null || clone.Renderer == null)
            {
                continue;
            }

            clone.GameObject.transform.localPosition = clone.Direction * outlineThickness;
            clone.Renderer.sprite = clone.Source.sprite;
            clone.Renderer.flipX = clone.Source.flipX;
            clone.Renderer.flipY = clone.Source.flipY;
            clone.Renderer.drawMode = clone.Source.drawMode;
            clone.Renderer.size = clone.Source.size;
            clone.Renderer.tileMode = clone.Source.tileMode;
            clone.Renderer.sortingLayerID = clone.Source.sortingLayerID;
            clone.Renderer.sortingOrder = clone.Source.sortingOrder - 1;
            clone.Renderer.color = outlineColor;
            clone.Renderer.enabled = clone.Source.enabled && clone.Source.sprite != null;
        }
    }

    private readonly struct OutlineClone
    {
        public readonly SpriteRenderer Source;
        public readonly GameObject GameObject;
        public readonly SpriteRenderer Renderer;
        public readonly Vector3 Direction;

        public OutlineClone(SpriteRenderer source, GameObject gameObject, SpriteRenderer renderer, Vector3 direction)
        {
            Source = source;
            GameObject = gameObject;
            Renderer = renderer;
            Direction = direction;
        }
    }
}
