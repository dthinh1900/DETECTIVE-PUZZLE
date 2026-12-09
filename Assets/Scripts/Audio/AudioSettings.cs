using UnityEngine;
using UnityEngine.UI;

// Reuse the existing Music/Sound sliders and icon buttons in both settings panels.
public sealed class AudioSettings : MonoBehaviour
{
    private Slider musicSlider, sfxSlider;
    private Button musicButton, sfxButton;
    private Color musicColor, sfxColor;
    private bool bound;

    public static void Bind(GameObject panel)
    {
        if (panel == null) return;
        var binding = panel.GetComponent<AudioSettings>();
        if (binding == null) binding = panel.AddComponent<AudioSettings>();
        binding.Setup();
        binding.Refresh();
    }

    private void OnEnable() { Setup(); Refresh(); }

    private void Setup()
    {
        if (bound) return;
        musicSlider = Find<Slider>("Music/Slider");
        sfxSlider = Find<Slider>("Sound/Slider");
        musicButton = Find<Button>("Music/Btn_Music");
        sfxButton = Find<Button>("Sound/Btn_Sound");
        if (musicSlider != null) { Configure(musicSlider); musicSlider.onValueChanged.AddListener(ChangeMusic); }
        if (sfxSlider != null) { Configure(sfxSlider); sfxSlider.onValueChanged.AddListener(ChangeSfx); }
        if (musicButton != null)
        {
            if (musicButton.targetGraphic != null) musicColor = musicButton.targetGraphic.color;
            musicButton.onClick.AddListener(ToggleMusic);
        }
        if (sfxButton != null)
        {
            if (sfxButton.targetGraphic != null) sfxColor = sfxButton.targetGraphic.color;
            sfxButton.onClick.AddListener(ToggleSfx);
        }
        bound = true;
    }

    private T Find<T>(string path) where T : Component
    {
        Transform t = transform.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    private static void Configure(Slider slider)
    {
        slider.wholeNumbers = false;
        slider.minValue = 0f;
        slider.maxValue = 1f;
    }

    private void ChangeMusic(float value) { AudioManager.Ensure().SetMusic(value); Refresh(); }
    private void ChangeSfx(float value) { AudioManager.Ensure().SetSfx(value); Refresh(); }

    private void ToggleMusic()
    {
        var a = AudioManager.Ensure();
        a.SetMusic(a.MusicVolume > 0 ? 0 : a.LastMusicVolume);
        Refresh();
        a.FlushSettings();
    }

    private void ToggleSfx()
    {
        var a = AudioManager.Ensure();
        a.SetSfx(a.SfxVolume > 0 ? 0 : a.LastSfxVolume);
        Refresh();
        a.FlushSettings();
    }

    private void Refresh()
    {
        var a = AudioManager.Ensure();
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(a.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(a.SfxVolume);
        Tint(musicButton, musicColor, a.MusicVolume);
        Tint(sfxButton, sfxColor, a.SfxVolume);
    }

    private static void Tint(Button button, Color original, float volume)
    {
        if (button == null || button.targetGraphic == null) return;
        button.targetGraphic.color = volume > 0f ? original : new Color(.48f, .48f, .48f, original.a);
    }

    private void OnDisable()
    {
        // No new settings or save-game fields are required.
        AudioManager.FlushIfExists();
    }

    private void OnDestroy()
    {
        if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(ChangeMusic);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(ChangeSfx);
        if (musicButton != null) musicButton.onClick.RemoveListener(ToggleMusic);
        if (sfxButton != null) sfxButton.onClick.RemoveListener(ToggleSfx);
    }
}
