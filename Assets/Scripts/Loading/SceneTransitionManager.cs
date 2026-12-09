using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class SceneTransitionManager : MonoBehaviour
{
    private static SceneTransitionManager instance;
    private CanvasGroup curtain;
    private bool busy, capture, activating;
    private string destination, redirect;
    private StartupLoadingController view, cachedView;
    private float elapsed, work;
    private int lastTickFrame = -1;
    private bool opening;
    private const float FakeOpeningSeconds = .85f;
    private const float MinimumVisibleSeconds = 2.1f;
    public static bool IsBusy => instance != null && instance.busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { instance = null; }
    private static SceneTransitionManager Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("SceneTransitionManager");
        return go.AddComponent<SceneTransitionManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        var canvasObject = new GameObject("FadeCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32761;
        curtain = canvasObject.GetComponent<CanvasGroup>();
        var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
        black.transform.SetParent(canvasObject.transform, false);
        var rect = (RectTransform)black.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        black.GetComponent<Image>().color = Color.black;
        curtain.alpha = 0; curtain.blocksRaycasts = false; curtain.interactable = false;
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    public static void Startup()
    {
        var m = Ensure();
        if (!m.busy) m.Begin("MainMenu", 0, true, null);
    }

    public static void Load(string scene)
    {
        var m = Ensure();
        // Existing ContinueGame retains its original routing/ending/save logic.
        if (m.capture) { m.destination = scene; return; }
        // Existing GameManager may redirect from a newly activated Scene (mandatory deduction).
        if (m.activating) { m.redirect = scene; return; }
        if (m.busy) return;
        m.Begin(scene, -1, false, null);
    }

    public static void NewChapter(int chapter, Func<bool> commit)
    {
        var m = Ensure();
        if (m.busy || (chapter != 1 && chapter != 2)) return;
        m.Begin("CaseIntro", chapter, false, commit);
    }

    public static void Continue(int chapter, Func<bool> restore, Action onFailure = null)
    {
        var m = Ensure();
        if (m.busy || (chapter != 1 && chapter != 2))
        {
            onFailure?.Invoke();
            return;
        }
        m.Begin(null, chapter, false, restore, onFailure);
    }

    private void Begin(string scene, int chapter, bool startup, Func<bool> commit, Action onFailure = null)
    {
        if (scene != null && !Application.CanStreamedLevelBeLoaded(scene))
        { Debug.LogError("[TRANSITION] Scene missing from Build: " + scene); return; }
        busy = true;
        destination = scene; redirect = null;
        curtain.blocksRaycasts = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        StartCoroutine(Run(chapter, startup, commit, onFailure));
    }

    private IEnumerator Run(int chapter, bool startup, Func<bool> commit, Action onFailure)
    {
        bool loading = chapter >= 0;
        float duration = FadeHalf(SceneManager.GetActiveScene().name, destination);
        bool success = false;
        try
        {
            if (!startup) yield return Fade(0f, 1f, duration);
            else curtain.alpha = 1f;
            if (loading)
            {
                if (cachedView == null)
                {
                    var go = new GameObject("LoadingView");
                    go.transform.SetParent(transform, false);
                    cachedView = go.AddComponent<StartupLoadingController>();
                }
                view = cachedView;
                view.gameObject.SetActive(true);
                view.Initialize();
                if (!startup) view.SetContext(destination == null);
                elapsed = work = 0f;
                lastTickFrame = -1;
                opening = true;
                curtain.alpha = 0f;
                // The higher canvas still blocks all mouse input even when transparent.
                yield return null;
                // Let the visible loading UI render and finish its fake opening segment
                // BEFORE any chapter resource work or session mutation starts.
                while (elapsed < FakeOpeningSeconds || view.Progress < .30f)
                {
                    Tick(.30f);
                    yield return null;
                }
                opening = false;
                IEnumerator job = startup ? GamePreloader.Startup(p => work = p)
                    : GamePreloader.Chapter(chapter, p => work = p);
                yield return Drive(job);
                if (!jobFailed && !startup)
                {
                    // Validate before committing or restoring; keep rendering between groups.
                    Tick(.86f);
                    yield return null;
                    bool valid = false;
                    yield return Drive(GamePreloader.ValidateChapterAsync(chapter, ok => valid = ok), .86f);
                    jobFailed = jobFailed || !valid;
                }
                if (!jobFailed && commit != null)
                {
                    Tick(.88f);
                    yield return null;
                    capture = true;
                    try { jobFailed = !commit(); }
                    catch (Exception e) { Debug.LogException(e); jobFailed = true; }
                    finally { capture = false; }
                }
                if (!jobFailed)
                {
                    Tick(.88f);
                    yield return null;
                }
                if (startup && jobFailed)
                {
                    Debug.LogWarning("[LOADING] Optional startup preload failed; opening MainMenu with lazy loading.");
                    jobFailed = false;
                    work = 1f;
                }
                if (jobFailed || string.IsNullOrEmpty(destination) ||
                    !Application.CanStreamedLevelBeLoaded(destination))
                {
                    Debug.LogError("[LOADING] Preparation failed. Returning to current screen.");
                    view.SetReveal(2f); view.SetError();
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield break;
                }
            }
            int redirects = 0;
            do
            {
                string target = destination;
                redirect = null;
                if (string.IsNullOrEmpty(target) || !Application.CanStreamedLevelBeLoaded(target))
                { Debug.LogError("[TRANSITION] Invalid destination: " + target); yield break; }
                AsyncOperation operation = SceneManager.LoadSceneAsync(target, LoadSceneMode.Single);
                if (operation == null) { Debug.LogError("[TRANSITION] Cannot load " + target); yield break; }
                operation.allowSceneActivation = false;
                while (operation.progress < .9f)
                {
                    if (view != null) Tick(.88f + .11f * Mathf.Clamp01(operation.progress / .9f));
                    yield return null;
                }
                if (view != null)
                {
                    while (elapsed < MinimumVisibleSeconds || view.Progress < .989f) { Tick(.99f); yield return null; }
                }
                activating = true;
                operation.allowSceneActivation = true;
                while (!operation.isDone) yield return null;
                // Keep the cover for two frames while Start/layout settles.
                yield return null;
                yield return null;
                activating = false;
                if (view != null && (string.IsNullOrEmpty(redirect) || redirect == SceneManager.GetActiveScene().name))
                {
                    while (view.Progress < 1f) { Tick(1f); yield return null; }
                    view.SetReady();
                    yield return new WaitForSecondsRealtime(.15f);
                    curtain.alpha = 1f;
                    HideLoadingView();
                }
                destination = redirect;
                if (++redirects > 4 && !string.IsNullOrEmpty(destination))
                { Debug.LogError("[TRANSITION] Too many scene redirects."); yield break; }
            } while (!string.IsNullOrEmpty(destination) && destination != SceneManager.GetActiveScene().name);

            if (SceneManager.GetActiveScene().name == "MainMenu")
            {
                GamePreloader.ReleaseImages();
                // No forced unload on each panel/scene hop; old assets release on next chapter load.
            }
            yield return Fade(1f, 0f, duration);
            success = true;
        }
        finally
        {
            HideLoadingView();
            curtain.alpha = 0f;
            curtain.blocksRaycasts = false;
            capture = activating = busy = false;
            destination = redirect = null;
            if (!success)
            {
                Debug.LogWarning("[TRANSITION] Transition aborted; input restored.");
                // Gọi sau khi đã tắt lớp chặn input của Loading/Fade.
                try { onFailure?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }

    private void HideLoadingView()
    {
        if (view == null) return;
        view.gameObject.SetActive(false);
        view = null;
    }

    private bool jobFailed;
    // Flatten nested coroutines so exceptions in preload cannot strand the black overlay.
    private IEnumerator Drive(IEnumerator root, float fixedTarget = -1f)
    {
        jobFailed = false;
        var stack = new System.Collections.Generic.Stack<IEnumerator>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            IEnumerator it = stack.Peek();
            bool next = false; object current = null;
            try { next = it.MoveNext(); if (next) current = it.Current; }
            catch (Exception e) { Debug.LogException(e); jobFailed = true; }
            if (jobFailed) yield break;
            if (!next) { (stack.Pop() as IDisposable)?.Dispose(); continue; }
            if (current is IEnumerator nested) { stack.Push(nested); continue; }
            // Poll async requests so the progress/logo continues animating during resource loads.
            if (current is AsyncOperation operation)
            {
                while (!operation.isDone) { Tick(fixedTarget >= 0f ? fixedTarget : .30f + .54f * Mathf.Clamp01(work)); yield return null; }
            }
            else
            {
                Tick(fixedTarget >= 0f ? fixedTarget : .30f + .54f * Mathf.Clamp01(work));
                yield return current;
            }
        }
        Tick(fixedTarget >= 0f ? fixedTarget : .30f + .54f * Mathf.Clamp01(work));
    }

    private void Tick(float target)
    {
        if (view == null || lastTickFrame == Time.frameCount) return;
        lastTickFrame = Time.frameCount;
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, .05f);
        elapsed += dt;
        view.SetReveal(elapsed);

        float desired;
        if (opening)
        {
            // A deterministic 0-30% animation, independent of Unity resource progress.
            desired = .30f * Mathf.Clamp01(elapsed / FakeOpeningSeconds);
        }
        else if (target >= 1f)
        {
            // This target is only used AFTER the destination scene has activated.
            desired = 1f;
        }
        else
        {
            // Fake a small, time-based lead when real progress pauses. Never let
            // fake progress reach 100%, or cross more than six percentage points
            // beyond the current real milestone. The final 99% requires scene readiness.
            float lead = .06f * (1f - Mathf.Exp(-(elapsed - FakeOpeningSeconds) / 2f));
            float cap = target >= .99f ? .99f : Mathf.Min(.97f, target + lead);
            desired = Mathf.Max(.30f, cap);
        }
        float gap = Mathf.Max(0f, desired - view.Progress);
        float speed = Mathf.Clamp(gap * 3f, .035f, .75f);
        if (opening) speed = .50f;
        if (target >= 1f) speed = .30f;
        view.SetProgress(Mathf.MoveTowards(view.Progress,
            Mathf.Max(view.Progress, desired), speed * dt));
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float t = 0f;
        curtain.alpha = from;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            curtain.alpha = Mathf.SmoothStep(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        curtain.alpha = to;
    }

    private static float FadeHalf(string from, string to)
    {
        if (from == "StartupLoading") return .40f;
        if (to == "CaseIntro" || to == "MainStory" || from == "MainStory") return .40f;
        if (to == "Deduction") return .25f;
        if (from == "MainMenu" || to == "MainMenu" || to == "ChapterSelect") return .25f;
        if (to == "Story" || from == "Story") return .20f;
        return .15f;
    }
}
