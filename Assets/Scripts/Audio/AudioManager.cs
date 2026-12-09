using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Independent audio service: no Scene, Prefab or gameplay state changes.
[DefaultExecutionOrder(-100)]
public sealed class AudioManager : MonoBehaviour
{
    private static AudioManager instance;
    private AudioSource effects, clickSource, pageSource;
    private float lastPage = -10f;
    private readonly List<RaycastResult> pointerHits = new List<RaycastResult>();

    // One source per requested track (created lazily, at most five tracks).
    // Keep the current mix when a new request interrupts an unfinished fade.
    private sealed class MusicVoice
    {
        public AudioSource source;
        public float gain, startGain;
    }

    private readonly Dictionary<string, MusicVoice> musicVoices =
        new Dictionary<string, MusicVoice>();
    private const float MusicFadeSeconds = 1.5f;
    private float musicFadeElapsed;
    private bool musicFading;
    private AudioListener fallbackListener;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private string musicKey;
    private float lastFeedback = -10f;
    private int lastClock = -1;
    private bool prefsDirty, timerScene;
    private float saveAt;
    public float MusicVolume { get; private set; }
    public float SfxVolume { get; private set; }
    public float LastMusicVolume { get; private set; }
    public float LastSfxVolume { get; private set; }
    public const float DefaultMusic = .4f, DefaultSfx = .7f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot() { Ensure(); }

    public static AudioManager Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("AudioManager");
        return go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("DP.Audio.Music", DefaultMusic));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("DP.Audio.SFX", DefaultSfx));
        LastMusicVolume = Mathf.Clamp(PlayerPrefs.GetFloat("DP.Audio.LastMusic", DefaultMusic), .01f, 1f);
        LastSfxVolume = Mathf.Clamp(PlayerPrefs.GetFloat("DP.Audio.LastSFX", DefaultSfx), .01f, 1f);
        if (MusicVolume > 0) LastMusicVolume = MusicVolume;
        if (SfxVolume > 0) LastSfxVolume = SfxVolume;
        effects = CreateSfxSource();
        clickSource = CreateSfxSource();
        pageSource = CreateSfxSource();
        SceneManager.sceneLoaded += SceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= SceneLoaded;
        FlushSettings();
        instance = null;
    }

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        EnsureListener(); // Keep one listener even during silent startup.
        if (scene.name == "StartupLoading") return; // Silent until MainMenu is active.
        switch (scene.name)
        {
            case "MainMenu": case "ChapterSelect": PlayMusic("BGM_Menu"); break;
            case "CaseIntro": case "MainStory": case "Story": PlayMusic("BGM_Story"); break;
            default: PlayMusic("BGM_Investigation"); break;
        }
        timerScene = scene.name == "Investigation" || scene.name == "Explore" ||
            scene.name == "Interrogate" || scene.name == "CaseFile" ||
            scene.name == "Story" || scene.name == "Deduction";
        if (!timerScene) lastClock = -1;

    }

    private void EnsureListener()
    {
        bool other = false;
        foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (listener != fallbackListener && listener.isActiveAndEnabled) { other = true; break; }
        if (!other && fallbackListener == null)
            fallbackListener = gameObject.AddComponent<AudioListener>();
        if (fallbackListener != null) fallbackListener.enabled = !other;
    }

    private void Update()
    {
        UpdateMusicFade();
        PollClick();
        if (prefsDirty && Time.unscaledTime >= saveAt) FlushSettings();
        var gm = GameManager.Instance;
        if (SceneTransitionManager.IsBusy || !timerScene || gm == null || !gm.IsTimerRunning || gm.RemainingTime <= 0f || gm.RemainingTime > 30f)
        {
            if (!timerScene || gm == null || gm.RemainingTime > 30f || gm.RemainingTime <= 0f) lastClock = -1;
            return;
        }
        int second = Mathf.CeilToInt(gm.RemainingTime);
        if (second != lastClock)
        {
            lastClock = second;
            OneShot("SFX_Clock", .65f, false);
        }
    }

    private AudioSource CreateSfxSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = SfxVolume;
        return source;
    }

    // Raycast on mouse-down rather than appending a listener after potentially expensive UI callbacks.
    // Also works for dynamic Buttons immediately, without scanning every Scene every .25s.
    private void PollClick()
    {
        if (SceneTransitionManager.IsBusy || EventSystem.current == null) return;
        Vector2 position;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        position = Mouse.current.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (!Input.GetMouseButtonDown(0)) return;
        position = Input.mousePosition;
#else
        return;
#endif
        pointerHits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, pointerHits);
        if (pointerHits.Count == 0) return;
        var button = pointerHits[0].gameObject.GetComponentInParent<Button>();
        if (button == null || !button.IsActive() || !button.IsInteractable()) return;
        // Tab buttons play only the page cue, and only when CaseFile actually changes panel.
        if (SceneManager.GetActiveScene().name == "CaseFile")
        {
            var tabs = FindFirstObjectByType<CaseFileController>();
            if (tabs != null && tabs.IsPageTab(button)) return;
        }
        PlayClick();
    }

    public IEnumerator PreloadAudio(Action<float> progress)
    {
        string[] sfx = { "SFX_Click", "SFX_Clock", "SFX_Collect", "SFX_Correct",
            "SFX_Notification", "SFX_Page", "SFX_Unlock", "SFX_Wrong" };
        string[] bgm = { "BGM_Menu", "BGM_Investigation", "BGM_Story", "BGM_Win", "BGM_Lose" };
        int count = 0, total = sfx.Length + bgm.Length;
        foreach (string key in sfx)
        {
            yield return GameResourceCache.Warm<AudioClip>("Audio/SFX/" + key);
            AudioClip clip = Clip("SFX", key);
            if (clip != null)
            {
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                float deadline = Time.realtimeSinceStartup + 10f;
                while (clip.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartup < deadline) yield return null;
                if (clip.loadState != AudioDataLoadState.Loaded)
                    Debug.LogWarning("[AUDIO] Failed to preload " + key);
            }
            progress?.Invoke((float)++count / total);
        }
        foreach (string key in bgm)
        {
            yield return GameResourceCache.Warm<AudioClip>("Audio/BGM/" + key);
            Clip("BGM", key); // retain clip reference; streaming music does not decode all PCM
            progress?.Invoke((float)++count / total);
        }
    }

    public static void PlayPage()
    {
        var a = Ensure();
        if (a.SfxVolume <= 0f || Time.unscaledTime - a.lastPage < .12f) return;
        AudioClip clip = a.Clip("SFX", "SFX_Page");
        if (clip == null) return;
        a.lastPage = Time.unscaledTime;
        a.pageSource.Stop();
        a.pageSource.clip = clip;
        a.pageSource.volume = a.SfxVolume;
        a.pageSource.Play();
    }

    private AudioClip Clip(string folder, string key)
    {
        string path = "Audio/" + folder + "/" + key;
        if (!clips.TryGetValue(path, out AudioClip clip))
        {
            clip = GameResourceCache.Load<AudioClip>(path);
            clips[path] = clip;
            if (clip == null) Debug.LogWarning("[AUDIO] Missing Resources/" + path);
        }
        return clip;
    }

    private void PlayMusic(string key)
    {
        if (musicKey == key &&
            musicVoices.TryGetValue(key, out MusicVoice current) &&
            current.source.isPlaying) return;

        AudioClip clip = Clip("BGM", key);
        // A missing resource should not interrupt the track already playing.
        if (clip == null) return;

        if (!musicVoices.TryGetValue(key, out MusicVoice next))
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = true;
            source.volume = 0f;
            source.clip = clip;
            next = new MusicVoice { source = source };
            musicVoices.Add(key, next);
        }

        if (!next.source.isPlaying)
        {
            next.gain = 0f;
            next.source.volume = 0f;
            next.source.Play();
        }

        // Snapshot the current gains. Rapid scene changes won't reset the
        // mix or abruptly cut a partially faded track.
        foreach (var voice in musicVoices.Values)
            voice.startGain = voice.gain;

        musicKey = key;
        musicFadeElapsed = 0f;
        musicFading = true;
        ApplyMusicVolumes();
    }

    private void UpdateMusicFade()
    {
        if (!musicFading) return;
        // Continue fading even when a settings panel pauses the game.
        musicFadeElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(musicFadeElapsed / MusicFadeSeconds);
        float blend = t * t * (3f - 2f * t);
        foreach (var entry in musicVoices)
        {
            float targetGain = entry.Key == musicKey ? 1f : 0f;
            entry.Value.gain = Mathf.Lerp(entry.Value.startGain, targetGain, blend);
        }
        ApplyMusicVolumes();

        if (t < 1f) return;
        musicFading = false;
        foreach (var entry in musicVoices)
            if (entry.Key != musicKey && entry.Value.source.isPlaying)
                entry.Value.source.Stop();
    }

    private void ApplyMusicVolumes()
    {
        // The Music slider/mute applies to every track, including fading ones.
        foreach (var voice in musicVoices.Values)
            voice.source.volume = MusicVolume * voice.gain;
    }

    public static void EndingMusic(bool won)
    {
        Ensure().PlayMusic(won ? "BGM_Win" : "BGM_Lose");
    }

    public static void PlayEffect(string key)
    {
        if (key == "SFX_Page") { PlayPage(); return; }
        Ensure().OneShot(key, 1f, true);
    }

    public static void PlayClick()
    {
        var a = Ensure();
        if (a.SfxVolume <= 0f) return;
        AudioClip clip = a.Clip("SFX", "SFX_Click");
        if (clip == null) return;
        a.clickSource.Stop();
        a.clickSource.clip = clip;
        a.clickSource.volume = a.SfxVolume * .75f;
        a.clickSource.Play();
    }

    private void OneShot(string key, float gain, bool feedback)
    {
        if (feedback) lastFeedback = Time.unscaledTime;
        if (SfxVolume <= 0f) return;
        AudioClip clip = Clip("SFX", key);
        if (clip != null) effects.PlayOneShot(clip, gain);
    }

    public static void EvidenceCollected(bool unlockedStory)
    {
        var a = Ensure();
        a.OneShot("SFX_Collect", 1f, true);
        if (unlockedStory) a.StartCoroutine(a.UnlockAfterCollect());
    }

    private IEnumerator UnlockAfterCollect()
    {
        yield return new WaitForSecondsRealtime(.24f);
        OneShot("SFX_Unlock", 1f, true);
    }

    // Read-only comparison of the same conditions StoryController uses.
    // Failure to read optional audio cue data must never block evidence collection.
    public static int CountUnlockedStories()
    {
        try
        {
            if (GameManager.Instance == null || !CaseSessionData.IsSessionStarted) return 0;
            var config = ChapterDefinition.Load(GameManager.Instance.SelectedChapter);
            if (config == null || string.IsNullOrWhiteSpace(config.storyResourcePath)) return 0;
            var asset = GameResourceCache.Load<TextAsset>(config.storyResourcePath);
            if (asset == null) return 0;
            var data = JsonUtility.FromJson<StoryDetailController.ChapterStoryData>(asset.text);
            if (data == null || data.branches == null) return 0;
            var branch = Array.Find(data.branches, x => x != null &&
                string.Equals(x.branchId, CaseSessionData.SelectedBranchId, StringComparison.OrdinalIgnoreCase));
            if (branch == null || branch.stories == null) return 0;
            int count = 0;
            foreach (var story in branch.stories)
            {
                if (story == null) continue;
                if (story.storyType == "special")
                {
                    if (!string.IsNullOrWhiteSpace(story.requiredEvidenceId) &&
                        GameSessionData.IsEvidenceCollectedInAnyCase(story.requiredEvidenceId)) count++;
                }
                else if (story.storyType == "normal" && story.candidateEvidenceIds != null)
                {
                    var ids = new HashSet<string>();
                    foreach (string id in story.candidateEvidenceIds)
                        if (!string.IsNullOrWhiteSpace(id) && GameSessionData.IsEvidenceCollectedInAnyCase(id))
                            ids.Add(id);
                    if (ids.Count >= Mathf.Max(1, story.requiredEvidenceCount)) count++;
                }
            }
            return count;
        }
        catch (Exception e) { Debug.LogWarning("[AUDIO] Story cue: " + e.Message); return 0; }
    }

    public void SetMusic(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        if (MusicVolume > 0) LastMusicVolume = MusicVolume;
        ApplyMusicVolumes();
        StoreSettings();
    }

    public void SetSfx(float value)
    {
        SfxVolume = Mathf.Clamp01(value);
        if (SfxVolume > 0) LastSfxVolume = SfxVolume;
        effects.volume = SfxVolume;
        clickSource.volume = SfxVolume * .75f;
        pageSource.volume = SfxVolume;
        if (SfxVolume <= 0f) { effects.Stop(); clickSource.Stop(); pageSource.Stop(); }
        StoreSettings();
    }

    private void StoreSettings()
    {
        PlayerPrefs.SetFloat("DP.Audio.Music", MusicVolume);
        PlayerPrefs.SetFloat("DP.Audio.SFX", SfxVolume);
        PlayerPrefs.SetFloat("DP.Audio.LastMusic", LastMusicVolume);
        PlayerPrefs.SetFloat("DP.Audio.LastSFX", LastSfxVolume);
        prefsDirty = true;
        saveAt = Time.unscaledTime + .5f;
    }

    public static void FlushIfExists() { if (instance != null) instance.FlushSettings(); }

    public void FlushSettings()
    {
        if (!prefsDirty) return;
        PlayerPrefs.Save();
        prefsDirty = false;
    }
    private void OnApplicationPause(bool paused) { if (paused) FlushSettings(); }
    private void OnApplicationQuit() { FlushSettings(); }
}
