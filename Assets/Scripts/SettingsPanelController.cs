using UnityEngine;

public class SettingsPanelController : MonoBehaviour
{
    [Header("Settings Panel")]
    [SerializeField] private GameObject settingsPanel;

    private bool settingsOpen;
    private bool resumeTimerOnClose;

    private void Start()
    {
        // Các Scene hiện tại có Panel_Settings đang active khi nạp.
        // Không đóng nhầm nếu OpenSettings đã được gọi trước Start.
        if (settingsPanel != null && !settingsOpen)
            settingsPanel.SetActive(false);
    }

    public void OpenSettings()
    {
        var gm = GameManager.Instance;
        if (settingsPanel == null || settingsOpen || SceneTransitionManager.IsBusy ||
            (gm != null && gm.IsMandatoryDeduction)) return;

        settingsOpen = true;
        resumeTimerOnClose = gm != null && gm.IsTimerRunning;
        if (resumeTimerOnClose) gm.PauseAndSaveTimer();

        AudioSettings.Bind(settingsPanel);
        settingsPanel.SetActive(true);
        settingsPanel.transform.SetAsLastSibling();
    }

    public void ResumeGame()
    {
        if (!settingsOpen || ConfirmationDialog.IsOpen || SceneTransitionManager.IsBusy) return;
        bool shouldResume = resumeTimerOnClose;
        settingsOpen = false;
        resumeTimerOnClose = false;
        if (settingsPanel != null) settingsPanel.SetActive(false);

        var gm = GameManager.Instance;
        if (shouldResume && gm != null && !gm.IsMandatoryDeduction)
            gm.ResumeTimer();
    }

    public void ReturnToMainMenu()
    {
        var gm = GameManager.Instance;
        if (!settingsOpen || SceneTransitionManager.IsBusy ||
            (gm != null && gm.IsMandatoryDeduction)) return;

        ConfirmationDialog.Show(settingsPanel.transform,
            "VỀ MENU",
            "Bạn có muốn trở về màn hình bắt đầu không?\nTiến trình điều tra sẽ được lưu nếu lượt chơi còn hiệu lực.",
            ConfirmReturnToMainMenu);
    }

    private void ConfirmReturnToMainMenu()
    {
        var gm = GameManager.Instance;
        if (SceneTransitionManager.IsBusy || (gm != null && gm.IsMandatoryDeduction)) return;
        if (!Application.CanStreamedLevelBeLoaded("MainMenu"))
        {
            Debug.LogError("[SETTINGS] Không tìm thấy MainMenu trong Build.");
            return;
        }

        gm?.PauseAndSaveTimer();
        if (!GameSaveManager.FlushPending())
        {
            Debug.LogError("[SETTINGS] Chưa ghi được bản lưu; vẫn ở màn hình cài đặt.");
            return;
        }
        AudioManager.FlushIfExists();
        // Không gọi ResumeGame khi rời Scene.
        SceneTransitionManager.Load("MainMenu");
    }
}
