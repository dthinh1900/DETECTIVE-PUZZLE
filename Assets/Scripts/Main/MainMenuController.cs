using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    public GameObject settingPanel;
    public GameObject collectionPanel;
    public GameObject guidePanel;

    [Header("Collection - Chapter 1")]
    [SerializeField] private Image c1BR01Image;
    [SerializeField] private Image c1BR02Image;
    [SerializeField] private Image c1BR03Image;

    [Header("Collection - Chapter 2")]
    [SerializeField] private Image c2BR01Image;
    [SerializeField] private Image c2BR02Image;
    [SerializeField] private Image c2BR03Image;

    [Header("Collection - Secret Information")]
    [SerializeField] private Button receiveInfoButton;
    [SerializeField] private Image secretInfoImage;

    [Header("Thông báo Chơi tiếp")]
    [SerializeField] private GameObject noSavePanel;
    [SerializeField] private TMP_Text noSaveDescription;
    [SerializeField] private Button noSaveContinueButton;

    private void Awake()
    {
        if (receiveInfoButton != null)
            receiveInfoButton.onClick.AddListener(OnClaimSecretInfo);
        if (noSavePanel != null) noSavePanel.SetActive(false);
        if (noSaveContinueButton != null)
            noSaveContinueButton.onClick.AddListener(CloseNoSaveNotice);
        RefreshCollectionPanel();
    }

    private void OnDestroy()
    {
        if (receiveInfoButton != null)
            receiveInfoButton.onClick.RemoveListener(OnClaimSecretInfo);
        if (noSaveContinueButton != null)
            noSaveContinueButton.onClick.RemoveListener(CloseNoSaveNotice);
    }

    public void OnNewGame()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.PrepareForNewGameSelection();
        else
            Debug.LogWarning("[NEW GAME] Không tìm thấy GameManager; thời gian sẽ được reset khi chọn Chapter.");

        SceneTransitionManager.Load("ChapterSelect");
    }

    public void OnContinue()
    {
        if (SceneTransitionManager.IsBusy || (noSavePanel != null && noSavePanel.activeSelf)) return;
        // ContinueGame đọc và kiểm tra Save một lần; không cần HasSave() rồi đọc lại.
        if (GameManager.Instance == null)
        {
            ShowNoSaveNotice("Không thể khôi phục lượt chơi trước.");
            return;
        }

        if (!GameManager.Instance.ContinueGame(OnContinuePreparationFailed))
            ShowNoSaveNotice("Không có dữ liệu về lượt chơi trước.");
    }

    private void OnContinuePreparationFailed()
    {
        // Có thể được gọi sau khi Loading đã hủy. Không hiển thị ở Scene khác.
        if (this == null || !isActiveAndEnabled || SceneManager.GetActiveScene().name != "MainMenu") return;
        ShowNoSaveNotice("Không thể khôi phục lượt chơi trước.\nDữ liệu hoặc tài nguyên không phù hợp.");
    }

    private void ShowNoSaveNotice(string message)
    {
        if (noSavePanel == null || noSaveContinueButton == null)
        {
            Debug.LogWarning("[CONTINUE] " + message);
            return;
        }

        if (noSaveDescription != null) noSaveDescription.text = message;
        noSavePanel.transform.SetAsLastSibling();
        noSavePanel.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(noSaveContinueButton.gameObject);
    }

    private void CloseNoSaveNotice()
    {
        if (noSavePanel != null) noSavePanel.SetActive(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void OnSettings()
    {
        if (settingPanel == null) return;
        AudioSettings.Bind(settingPanel);
        settingPanel.SetActive(true);
    }
    public void OnHowToPlay() { if (guidePanel != null) guidePanel.SetActive(true); }

    public void OnCollection()
    {
        if (collectionPanel != null) collectionPanel.SetActive(true);
        RefreshCollectionPanel();
    }

    public void OffPanel()
    {
        if (settingPanel != null) settingPanel.SetActive(false);
        if (guidePanel != null) guidePanel.SetActive(false);
        if (collectionPanel != null) collectionPanel.SetActive(false);
    }

    private void RefreshCollectionPanel()
    {
        RefreshBadge(c1BR01Image, 1, "BR01");
        RefreshBadge(c1BR02Image, 1, "BR02");
        RefreshBadge(c1BR03Image, 1, "BR03");
        RefreshBadge(c2BR01Image, 2, "BR01");
        RefreshBadge(c2BR02Image, 2, "BR02");
        RefreshBadge(c2BR03Image, 2, "BR03");

        bool claimed = CollectionProgress.IsSecretInfoClaimed;
        if (receiveInfoButton != null)
            receiveInfoButton.interactable = CollectionProgress.HasAllBadges() && !claimed && secretInfoImage != null;
        if (secretInfoImage != null)
            secretInfoImage.gameObject.SetActive(claimed);
    }

    private void RefreshBadge(Image image, int chapterId, string branchId)
    {
        if (image == null)
        {
            Debug.LogWarning("[COLLECTION] Chua gan Image: C" + chapterId + "_" + branchId);
            return;
        }
        string name = CollectionProgress.HasBadge(chapterId, branchId)
            ? "C" + chapterId + "_" + branchId : "Badge_Locked";
        Sprite sprite = GameResourceCache.Load<Sprite>("Collection/Badges/" + name);
        if (sprite == null)
        {
            Debug.LogError("[COLLECTION] Khong tim thay Sprite: " + name);
            return;
        }
        image.sprite = sprite;
    }

    private void OnClaimSecretInfo()
    {
        if (secretInfoImage == null || !CollectionProgress.ClaimSecretInfo()) return;
        RefreshCollectionPanel();
    }

#if UNITY_EDITOR
    [ContextMenu("TEST ONLY/Unlock all 6 collection badges")]
    private void DebugUnlockAllBadges()
    {
        for (int chapter = 1; chapter <= 2; chapter++)
            for (int branch = 1; branch <= 3; branch++)
                CollectionProgress.AwardBadge(chapter, "BR0" + branch);
        if (Application.isPlaying) RefreshCollectionPanel();
    }

    [ContextMenu("TEST ONLY/Reset collection badges")]
    private void DebugResetCollection()
    {
        CollectionProgress.ResetCollectionForTesting();
        if (Application.isPlaying) RefreshCollectionPanel();
    }
#endif

    public void OnExit()
    {
        if (SceneTransitionManager.IsBusy) return;
        ConfirmationDialog.Show(noSavePanel != null ? noSavePanel.transform : transform,
            "THOÁT TRÒ CHƠI",
            "Bạn có chắc chắn muốn thoát trò chơi không?",
            ConfirmExit);
    }

    private void ConfirmExit()
    {
        if (SceneTransitionManager.IsBusy) return;
        GameManager.Instance?.SaveGame();
        GameSaveManager.FlushPending();
        AudioManager.FlushIfExists();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
