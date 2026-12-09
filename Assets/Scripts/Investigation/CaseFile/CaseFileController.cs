using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CaseFileController : MonoBehaviour
{
    [Header("Các Panel nội dung")]
    public GameObject panelEvidence;
    public GameObject panelStatements;
    public GameObject panelCipher;
    public GameObject panelTimeline;

    [Header("Các nút Tab")]
    public Button btnEvidence;
    public Button btnStatements;
    public Button btnCipher;
    public Button btnTimeline;

    private bool audioTabsReady;

    public bool IsPageTab(Button button)
    {
        return button != null && (button == btnEvidence || button == btnStatements ||
            button == btnCipher || button == btnTimeline);
    }

    private void Start()
    {
        if (btnEvidence != null) btnEvidence.onClick.AddListener(ShowEvidence);
        if (btnStatements != null) btnStatements.onClick.AddListener(ShowStatements);
        if (btnCipher != null) btnCipher.onClick.AddListener(ShowCipher);
        if (btnTimeline != null) btnTimeline.onClick.AddListener(ShowTimeline);

        ShowEvidence();
        audioTabsReady = true;
    }

    public void ShowEvidence()
    {
        ShowPanel(panelEvidence);
    }

    public void ShowStatements()
    {
        ShowPanel(panelStatements);
    }

    public void ShowCipher()
    {
        ShowPanel(panelCipher);
    }

    public void ShowTimeline()
    {
        if (panelTimeline == null)
        {
            Debug.LogError("[TIMELINE] Chưa gán Panel_Timeline trong CaseFileController.");
            return;
        }

        ShowPanel(panelTimeline);

        // TimelineController phải được gắn sẵn trên Panel_Timeline trong Scene.
        // Không tự AddComponent và không tự tạo giao diện khi chạy game.
        TimelineController timeline = panelTimeline.GetComponent<TimelineController>();
        if (timeline == null)
        {
            Debug.LogError("[TIMELINE] Panel_Timeline chưa được gắn TimelineController.", panelTimeline);
            return;
        }

        timeline.RefreshTimeline();
    }

    private void ShowPanel(GameObject selectedPanel)
    {
        if (audioTabsReady && selectedPanel != null && !selectedPanel.activeSelf)
            AudioManager.PlayPage();
        if (panelEvidence != null) panelEvidence.SetActive(selectedPanel == panelEvidence);
        if (panelStatements != null) panelStatements.SetActive(selectedPanel == panelStatements);
        if (panelCipher != null) panelCipher.SetActive(selectedPanel == panelCipher);
        if (panelTimeline != null) panelTimeline.SetActive(selectedPanel == panelTimeline);
    }

    public void OnBack()
    {
        SceneTransitionManager.Load("Investigation");
    }
}
