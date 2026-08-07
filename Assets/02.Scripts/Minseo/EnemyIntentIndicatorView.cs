using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EnemyIntentIndicatorView : MonoBehaviour
{
    [Header("Icon")]
    [SerializeField] private SpriteRenderer iconSpriteRenderer;
    [SerializeField] private Image iconImage;

    [Header("Text")]
    [SerializeField] private TextMeshPro damageText;
    [SerializeField] private TextMeshProUGUI damageTextUI;
    [SerializeField] private TextMeshPro fallbackText;
    [SerializeField] private TextMeshProUGUI fallbackTextUI;

    private Transform followTarget;
    private Vector3 followOffset;
    private Canvas followCanvas;
    private Camera followCamera;
    private RectTransform rectTransform;

    public void BindToTarget(Transform target, Vector3 offset, Canvas canvas, Camera camera)
    {
        // Canvas UI는 적 월드 위치를 화면 좌표로 변환해서 따라가게 한다.
        followTarget = target;
        followOffset = offset;
        followCanvas = canvas;
        followCamera = camera;
        rectTransform = transform as RectTransform;
        UpdateFollowPosition();
    }

    private void LateUpdate()
    {
        UpdateFollowPosition();
    }

    public void SetIntent(Sprite intentIcon, string fallbackLabel, bool showDamage, int damageValue, Color textColor)
    {
        if (transform is not RectTransform)
        {
            EnsureWorldSpaceElements();
        }

        // 프리팹 레이아웃은 유지하고 표시 데이터만 갱신한다.
        SetIcon(intentIcon);
        SetFallbackText(intentIcon == null ? fallbackLabel : string.Empty);
        SetTextColor(textColor);
        SetDamageText(showDamage ? damageValue.ToString() : string.Empty);
    }

    private void EnsureWorldSpaceElements()
    {
        // 월드 공간 프리팹에 표시 요소가 비어 있으면 기본 레이아웃을 자동으로 만든다.
        if (iconSpriteRenderer == null && iconImage == null)
        {
            GameObject iconObject = new GameObject("Icon", typeof(SpriteRenderer));
            iconObject.transform.SetParent(transform, false);
            iconObject.transform.localPosition = new Vector3(-0.18f, 0f, 0f);
            iconObject.transform.localScale = Vector3.one * 0.35f;
            iconSpriteRenderer = iconObject.GetComponent<SpriteRenderer>();
            iconSpriteRenderer.sortingLayerName = "Player";
            iconSpriteRenderer.sortingOrder = 600;
        }

        if (damageText == null && damageTextUI == null)
        {
            damageText = CreateWorldText("DamageText", new Vector3(0.22f, 0.02f, 0f), "25", 2f, 601);
        }

        if (fallbackText == null && fallbackTextUI == null)
        {
            fallbackText = CreateWorldText("FallbackText", Vector3.zero, "공격", 1.4f, 600);
            fallbackText.gameObject.SetActive(false);
        }
    }

    private void UpdateFollowPosition()
    {
        if (followTarget == null)
        {
            return;
        }

        Vector3 worldPosition = followTarget.position + followOffset;
        if (rectTransform == null)
        {
            transform.position = worldPosition;
            return;
        }

        Camera camera = followCamera != null ? followCamera : Camera.main;
        Vector3 screenPosition = RectTransformUtility.WorldToScreenPoint(camera, worldPosition);
        if (followCanvas != null && followCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            RectTransform canvasRect = followCanvas.transform as RectTransform;
            if (canvasRect != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, camera, out Vector2 localPoint))
            {
                rectTransform.anchoredPosition = localPoint;
                return;
            }
        }

        rectTransform.position = screenPosition;
    }

    private TextMeshPro CreateWorldText(string objectName, Vector3 localPosition, string previewText, float fontSize, int sortingOrder)
    {
        GameObject textObject = new GameObject(objectName, typeof(TextMeshPro));
        textObject.transform.SetParent(transform, false);
        textObject.transform.localPosition = localPosition;

        TextMeshPro text = textObject.GetComponent<TextMeshPro>();
        text.text = previewText;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.sortingLayerID = SortingLayer.NameToID("Player");
        text.sortingOrder = sortingOrder;
        return text;
    }

    private void SetIcon(Sprite icon)
    {
        if (iconSpriteRenderer != null)
        {
            iconSpriteRenderer.sprite = icon;
            iconSpriteRenderer.enabled = icon != null;
        }

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
            iconImage.preserveAspect = true;
        }
    }

    private void SetDamageText(string text)
    {
        if (damageText != null)
        {
            damageText.text = text;
            damageText.gameObject.SetActive(!string.IsNullOrWhiteSpace(text));
        }

        if (damageTextUI != null)
        {
            damageTextUI.text = text;
            damageTextUI.gameObject.SetActive(!string.IsNullOrWhiteSpace(text));
        }
    }

    private void SetTextColor(Color color)
    {
        // 행동 타입에 따라 숫자와 fallback 텍스트 색을 함께 맞춘다.
        if (damageText != null)
        {
            damageText.color = color;
        }

        if (damageTextUI != null)
        {
            damageTextUI.color = color;
        }

        if (fallbackText != null)
        {
            fallbackText.color = color;
        }

        if (fallbackTextUI != null)
        {
            fallbackTextUI.color = color;
        }
    }

    private void SetFallbackText(string text)
    {
        if (fallbackText != null)
        {
            fallbackText.text = text;
            fallbackText.gameObject.SetActive(!string.IsNullOrWhiteSpace(text));
        }

        if (fallbackTextUI != null)
        {
            fallbackTextUI.text = text;
            fallbackTextUI.gameObject.SetActive(!string.IsNullOrWhiteSpace(text));
        }
    }
}
