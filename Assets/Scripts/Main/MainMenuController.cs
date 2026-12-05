using UnityEngine;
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

    private void Awake()
    {
        if (receiveInfoButton != null)
            receiveInfoButton.onClick.AddListener(OnClaimSecretInfo);
        RefreshCollectionPanel();
    }

    private void OnDestroy()
    {
        if (receiveInfoButton != null)
            receiveInfoButton.onClick.RemoveListener(OnClaimSecretInfo);
    }

    public void OnNewGame()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.PrepareForNewGameSelection();
        else
            Debug.LogWarning("[NEW GAME] Không tìm thấy GameManager; thời gian sẽ được reset khi chọn Chapter.");

        SceneManager.LoadScene("ChapterSelect");
    }

    public void OnContinue()
    {
        if (GameManager.Instance == null || !GameSaveManager.HasSave())
        {
            Debug.LogWarning("[CONTINUE] Chưa có dữ liệu để tiếp tục.");
            return;
        }
        if (!GameManager.Instance.ContinueGame()) Debug.LogError("[CONTINUE] Không thể khôi phục Save.");
    }

    public void OnSettings() { if (settingPanel != null) settingPanel.SetActive(true); }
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
        Sprite sprite = Resources.Load<Sprite>("Collection/Badges/" + name);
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
        GameManager.Instance?.SaveGame();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
