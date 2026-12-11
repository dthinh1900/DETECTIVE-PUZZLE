using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// First scene only. Does not touch GameManager, save data or gameplay timers.
public sealed class StartupLoadingController : MonoBehaviour
{
    private const string ArtPath = "StartupLoading/";
    private CanvasGroup screen, logoGroup, details;
    private RawImage fill, status;
    private Text percent, contextText;
    private float shown;
    private int displayedPercent = -1;

    // Existing StartupLoading scene keeps its serialized component and GUID.
    private void Start()
    {
        if (transform.parent == null && SceneManager.GetActiveScene().name == "StartupLoading")
            SceneTransitionManager.Startup();
    }

    public void Initialize()
    {
        if (screen == null) BuildUI();
        SetOpacity(1f);
        SetReveal(0f);
        if (contextText != null) contextText.enabled = false;
        SetTexture(status, "Status");
        SetProgress(0f);
    }

    public void SetReveal(float elapsed)
    {
        logoGroup.alpha = Mathf.SmoothStep(0f, 1f, elapsed / .85f);
        details.alpha = Mathf.SmoothStep(0f, 1f, (elapsed - .18f) / .55f);
    }

    public void SetContext(bool continuing)
    {
        status.enabled = false;
        if (contextText == null)
        {
            RectTransform r = Rect("Context", status.transform.parent, 800, 615, 780, 62);
            contextText = r.gameObject.AddComponent<Text>();
            contextText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            contextText.fontSize = 28;
            contextText.fontStyle = FontStyle.Bold;
            contextText.alignment = TextAnchor.MiddleCenter;
            contextText.color = new Color32(255, 224, 162, 255);
            contextText.raycastTarget = false;
        }
        contextText.enabled = true;
        contextText.text = continuing ? "Đang khôi phục cuộc điều tra..." : "Đang chuẩn bị hồ sơ vụ án...";
    }

    public void SetReady()
    {
        if (contextText != null) contextText.enabled = false;
        SetTexture(status, "Ready");
    }
    public void SetError()
    {
        if (contextText != null) contextText.enabled = false;
        SetTexture(status, "Error");
    }
    public void SetOpacity(float alpha) { screen.alpha = alpha; }
    public float Progress => shown;

    private void BuildUI()
    {
        var canvasObject = new GameObject("StartupCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        screen = canvasObject.GetComponent<CanvasGroup>();
        var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
        black.transform.SetParent(canvasObject.transform, false);
        var blackRect = (RectTransform)black.transform;
        blackRect.anchorMin = Vector2.zero; blackRect.anchorMax = Vector2.one;
        blackRect.offsetMin = blackRect.offsetMax = Vector2.zero;
        black.GetComponent<Image>().color = Color.black;
        // Fixed design area centered within the fully black screen.
        RectTransform design = Rect("Design", canvasObject.transform, 800, 450, 1600, 900);
        var logo = Art("Logo", design, 800, 375, 710, 356);
        logoGroup = logo.gameObject.AddComponent<CanvasGroup>(); logoGroup.alpha = 0;
        RectTransform detailRect = Rect("Details", design, 800, 450, 1600, 900);
        details = detailRect.gameObject.AddComponent<CanvasGroup>(); details.alpha = 0;
        status = Art("Status", detailRect, 800, 615, 780, 62);
        Art("Ornament", detailRect, 360, 615, 102, 12);
        Art("Ornament", detailRect, 1240, 615, 102, 12);
        Art("BarFrame", detailRect, 800, 685, 760, 34);
        fill = Art("BarFill", detailRect, 800, 685, 744, 18);
        fill.rectTransform.pivot = new Vector2(0f, .5f);
        fill.rectTransform.anchoredPosition = new Vector2(428f - 800f, 450f - 685f);
        var pr = Rect("Percentage", detailRect, 1240, 685, 112, 56);
        percent = pr.gameObject.AddComponent<Text>();
        percent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        percent.fontSize = 31; percent.fontStyle = FontStyle.Bold;
        percent.alignment = TextAnchor.MiddleCenter;
        percent.color = new Color32(255, 224, 162, 255);
        percent.raycastTarget = false;
        Art("Tip", detailRect, 800, 790, 1180, 60);
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
        r.pivot = new Vector2(.5f, .5f);
        r.anchoredPosition = new Vector2(x - 800f, 450f - y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    private static RawImage Art(string name, Transform parent, float x, float y, float w, float h)
    {
        RawImage image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        SetTexture(image, name);
        return image;
    }

    private static void SetTexture(RawImage image, string name)
    {
        string path = ArtPath + name;
        image.texture = GameResourceCache.Load<Texture2D>(path);
        // Also accept a single Sprite if Unity imported the PNG as Sprite (2D and UI).
        if (image.texture == null)
        {
            Sprite sprite = GameResourceCache.Load<Sprite>(path);
            if (sprite != null) image.texture = sprite.texture;
        }
        image.enabled = image.texture != null;
        if (!image.enabled)
            Debug.LogError("[STARTUP LOADING] Missing image: " + path +
                ". Check Assets/Resources/" + path + ".png, then run Install Startup Loading again.");
    }

    public void SetProgress(float p)
    {
        shown = Mathf.Clamp01(p);
        fill.rectTransform.sizeDelta = new Vector2(744f * shown, 18f);
        fill.uvRect = new UnityEngine.Rect(0f, 0f, shown, 1f);
        int value = Mathf.FloorToInt(shown * 100f + .0001f);
        if (value != displayedPercent)
        {
            displayedPercent = value;
            percent.text = value + "%";
        }
    }
}
