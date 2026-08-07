using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-900)]
public class SceneFadeController : MonoBehaviour
{
    public static SceneFadeController Inst { get; private set; }

    [Header("Fade Settings")]
    [SerializeField] private Color fadeColor = Color.black;
    [SerializeField] private float fadeInDuration = 1f;
    [SerializeField] private float fadeOutDuration = 1f;
    [SerializeField] private float fadeOutHoldDuration = 0.1f;
    [SerializeField] private bool fadeInOnSceneLoaded = true;
    [SerializeField] private int sortingOrder = 5000;

    private Canvas fadeCanvas;
    private CanvasGroup fadeCanvasGroup;
    private Image fadeImage;
    private Coroutine fadeRoutine;
    private bool isTransitioning;

    public bool IsTransitioning => isTransitioning;
    public float LoadingProgress { get; private set; }
    public float FadeOutTotalDuration => fadeOutDuration + fadeOutHoldDuration;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureRuntimeExists()
    {
        if (Inst != null)
        {
            return;
        }

        GameObject runtimeObject = new GameObject("SceneFadeController");
        runtimeObject.AddComponent<SceneFadeController>();
    }

    public static SceneFadeController EnsureInstance()
    {
        if (Inst != null)
        {
            return Inst;
        }

        GameObject runtimeObject = new GameObject("SceneFadeController");
        return runtimeObject.AddComponent<SceneFadeController>();
    }

    public static bool LoadSceneWithFade(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("[SceneFade] 씬 이름이 비어 있어 전환할 수 없습니다.");
            return false;
        }

        return EnsureInstance().TryLoadSceneWithFadeInternal(sceneName, LoadSceneMode.Single);
    }

    public static bool LoadSceneWithFade(string sceneName, LoadSceneMode loadSceneMode)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("[SceneFade] 씬 이름이 비어 있어 전환할 수 없습니다.");
            return false;
        }

        return EnsureInstance().TryLoadSceneWithFadeInternal(sceneName, loadSceneMode);
    }

    public static void FadeOutOnly()
    {
        EnsureInstance().StartFadeOutOnly();
    }

    public static float GetFadeOutTotalDuration()
    {
        return EnsureInstance().FadeOutTotalDuration;
    }

    private void Awake()
    {
        if (Inst != null && Inst != this)
        {
            Destroy(gameObject);
            return;
        }

        Inst = this;
        DontDestroyOnLoad(gameObject);

        CreateFadeOverlay();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Inst == this)
        {
            Inst = null;
        }
    }

    private bool TryLoadSceneWithFadeInternal(string sceneName, LoadSceneMode loadSceneMode)
    {
        if (isTransitioning)
        {
            Debug.LogWarning("[SceneFade] 이미 씬 전환 중입니다.");
            return false;
        }

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        fadeRoutine = StartCoroutine(LoadSceneRoutine(sceneName, loadSceneMode));
        return true;
    }

    private void StartFadeOutOnly()
    {
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        fadeRoutine = StartCoroutine(FadeOutOnlyRoutine());
    }

    public IEnumerator FadeOutOnlyAndWait()
    {
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        yield return FadeOutOnlyRoutine();
    }

    private IEnumerator FadeOutOnlyRoutine()
    {
        isTransitioning = true;
        LoadingProgress = 1f;

        // 네트워크 씬 전환 전에는 각 클라이언트가 먼저 검은 화면으로 덮는다.
        yield return FadeRoutine(fadeCanvasGroup.alpha, 1f, fadeOutDuration);

        if (fadeOutHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(fadeOutHoldDuration);
        }

        fadeRoutine = null;
    }

    private IEnumerator LoadSceneRoutine(string sceneName, LoadSceneMode loadSceneMode)
    {
        isTransitioning = true;
        LoadingProgress = 0f;

        // 시간 정지 상태에서도 자연스럽게 전환되도록 unscaled time 기준으로 페이드한다.
        yield return FadeRoutine(fadeCanvasGroup.alpha, 1f, fadeOutDuration);

        // 씬 로딩은 검은 화면 뒤에서 비동기로 처리하고, 준비가 끝난 뒤에만 활성화한다.
        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(sceneName, loadSceneMode);
        if (loadOperation == null)
        {
            Debug.LogWarning($"[SceneFade] 씬 비동기 로드를 시작하지 못했습니다. Scene: {sceneName}");
            yield return FadeRoutine(1f, 0f, fadeInDuration);
            isTransitioning = false;
            LoadingProgress = 0f;
            fadeRoutine = null;
            yield break;
        }

        loadOperation.allowSceneActivation = false;

        while (loadOperation.progress < 0.9f)
        {
            LoadingProgress = Mathf.Clamp01(loadOperation.progress / 0.9f);
            yield return null;
        }

        LoadingProgress = 1f;

        if (fadeOutHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(fadeOutHoldDuration);
        }

        loadOperation.allowSceneActivation = true;

        while (!loadOperation.isDone)
        {
            yield return null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
    {
        if (!fadeInOnSceneLoaded)
        {
            isTransitioning = false;
            LoadingProgress = 0f;
            SetAlpha(0f);
            return;
        }

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        // 새 씬이 보이기 전에 검은 화면을 유지한 뒤 천천히 걷어낸다.
        SetAlpha(1f);
        fadeRoutine = StartCoroutine(FadeInAfterSceneLoadRoutine());
    }

    private IEnumerator FadeInAfterSceneLoadRoutine()
    {
        yield return null;
        yield return FadeRoutine(1f, 0f, fadeInDuration);
        isTransitioning = false;
        LoadingProgress = 0f;
        fadeRoutine = null;
    }

    private IEnumerator FadeRoutine(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            SetAlpha(to);
            yield break;
        }

        float elapsed = 0f;
        SetAlpha(from);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetAlpha(Mathf.Lerp(from, to, t));
            yield return null;
        }

        SetAlpha(to);
    }

    private void CreateFadeOverlay()
    {
        fadeCanvas = gameObject.GetComponent<Canvas>();
        if (fadeCanvas == null)
        {
            fadeCanvas = gameObject.AddComponent<Canvas>();
        }

        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = sortingOrder;

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        fadeCanvasGroup = gameObject.GetComponent<CanvasGroup>();
        if (fadeCanvasGroup == null)
        {
            fadeCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.blocksRaycasts = false;

        Transform overlayTransform = transform.Find("FadeOverlay");
        if (overlayTransform == null)
        {
            GameObject overlayObject = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image));
            overlayTransform = overlayObject.transform;
            overlayTransform.SetParent(transform, false);
        }

        RectTransform overlayRect = overlayTransform as RectTransform;
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        fadeImage = overlayTransform.GetComponent<Image>();
        fadeImage.color = fadeColor;
        fadeImage.raycastTarget = false;

        SetAlpha(1f);
    }

    private void SetAlpha(float alpha)
    {
        if (fadeCanvasGroup == null)
        {
            return;
        }

        fadeCanvasGroup.alpha = Mathf.Clamp01(alpha);
    }
}
