using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class ExploreController : MonoBehaviour
{
    [Header("Sinh vật phẩm")]
    [SerializeField] private EvidenceSpawner evidenceSpawner;
    private const string STORY_SCENE_NAME = "Story";

    [System.Serializable]
    public class LocationData
    {
        [Header("Tên hiện trường / Case")]
        public string locationName;
        [Header("Nút chọn hiện trường trong LocationListPanel")]
        public Button locationButton;
        [Header("Background tùy chọn")]
        public Sprite background;
        [Header("EvidenceGroup tương ứng Case")]
        public GameObject evidenceGroup;
    }

    [Header("Các hiện trường: Element 0 tương ứng Case 1, Element 1 tương ứng Case 2...")]
    public LocationData[] locations;
    [Header("Background")]
    public Image backgroundImage;
    [Header("Tên hiện trường")]
    public TMP_Text currentLocationText;
    [Header("Danh sách hiện trường")]
    public GameObject locationListPanel;
    public Button toggleLocationListButton;
    [Header("Thông tin vật chứng")]
    public GameObject evidenceDetailPanel;
    public Image evidenceImage;
    public TMP_Text evidenceNameText;
    public TMP_Text evidenceDescriptionText;
    public Button collectButton;
    public Button closeDetailButton;
    [Header("Bộ đếm vật chứng")]
    public TMP_Text evidenceCountText;
    [Header("Trạng thái tương thích")]
    public int currentLocationIndex;

    [Header("Thông báo hết lượt")]
    [SerializeField] private GameObject limitNoticePanel;
    [SerializeField] private TMP_Text limitNoticeDescription;
    [SerializeField] private Button limitNoticeCloseButton;

    private bool IsLimitNoticeOpen => limitNoticePanel != null && limitNoticePanel.activeSelf;

    private EvidenceItemData currentEvidence;
    private int currentCaseIndex;
    private ChapterDataLoader chapterDataLoader;

    private void Start()
    {
        if (!CaseSessionData.IsSessionStarted)
        {
            Debug.LogError("[EXPLORE] Chưa có phiên chơi.");
            return;
        }

        ChapterDefinition chapterConfig = ChapterDefinition.Load(GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0, true);
        if (chapterConfig == null) return;
        if (locations == null || locations.Length < chapterConfig.investigationCaseCount)
        {
            Debug.LogError("[EXPLORE] Cần tối thiểu " + chapterConfig.investigationCaseCount +
                " LocationData trong Inspector cho Chapter " + chapterConfig.chapterId + ". Hiện có " + (locations == null ? 0 : locations.Length) + ".");
            return;
        }

        if (GameManager.Instance == null)
        {
            Debug.LogError("[EXPLORE] Không tìm thấy GameManager.");
            return;
        }

        chapterDataLoader = GameManager.Instance.GetComponent<ChapterDataLoader>();
        if (chapterDataLoader == null)
        {
            Debug.LogError("[EXPLORE] GameManager chưa có ChapterDataLoader.");
            return;
        }

        evidenceSpawner = evidenceSpawner != null
            ? evidenceSpawner
            : FindFirstObjectByType<EvidenceSpawner>();

        if (evidenceSpawner == null)
        {
            Debug.LogError("[EXPLORE] Chưa gắn EvidenceSpawner.");
            return;
        }

        InitializeLimitNotice();
        SetupButtons();

        if (locationListPanel != null)
            locationListPanel.SetActive(false);

        if (toggleLocationListButton != null)
            toggleLocationListButton.gameObject.SetActive(true);

        if (evidenceDetailPanel != null)
            evidenceDetailPanel.SetActive(false);

        if (collectButton != null)
        {
            collectButton.onClick.RemoveListener(CollectCurrentEvidence);
            collectButton.onClick.AddListener(CollectCurrentEvidence);
        }

        if (closeDetailButton != null)
        {
            closeDetailButton.onClick.RemoveListener(CloseEvidenceDetail);
            closeDetailButton.onClick.AddListener(CloseEvidenceDetail);
        }

        int initialCase = CaseSessionData.ViewingCaseNumber > 0
            ? CaseSessionData.ViewingCaseNumber
            : CaseSessionData.CurrentCaseNumber;

        RefreshLocationButtons();
        LoadAndShowCase(initialCase);
    }

    private void SetupButtons()
    {
        if (toggleLocationListButton != null &&
            toggleLocationListButton.onClick.GetPersistentEventCount() == 0)
        {
            toggleLocationListButton.onClick.AddListener(ToggleLocationList);
        }

        for (int i = 0; i < locations.Length; i++)
        {
            if (locations[i] == null || locations[i].locationButton == null)
                continue;

            int caseIndex = i;
            Button button = locations[i].locationButton;

            // Nếu Button chưa được gán OnClick trong Inspector, tự kết nối bằng code.
            // Nếu đã gán OnClick trong Inspector, giữ nguyên kết nối hiện tại.
            if (button.onClick.GetPersistentEventCount() == 0)
                button.onClick.AddListener(() => SelectLocation(caseIndex));
        }
    }

    private void RefreshLocationButtons()
    {
        int highestUnlockedCase = CaseSessionData.CurrentCaseNumber;

        for (int i = 0; i < locations.Length; i++)
        {
            if (locations[i] == null || locations[i].locationButton == null)
                continue;

            bool unlocked = (i + 1) <= highestUnlockedCase;
            locations[i].locationButton.gameObject.SetActive(unlocked);
            locations[i].locationButton.interactable = unlocked;

            // Chỉ đổi tên các hiện trường đã mở để không tiết lộ nạn nhân tiếp theo.
            if (unlocked && GameManager.Instance != null)
            {
                if (TryGetVictimLocation(i + 1, out _, out string locationName))
                {
                    TMP_Text label = locations[i].locationButton.GetComponentInChildren<TMP_Text>(true);
                    if (label != null)
                        label.text = locationName;
                    else
                    {
                        Text legacyLabel = locations[i].locationButton.GetComponentInChildren<Text>(true);
                        if (legacyLabel != null) legacyLabel.text = locationName;
                    }
                }
            }
        }
    }

    // Nút trong danh sách gọi hàm này với index 0, 1, 2 hoặc 3.
    public void SelectLocation(int index)
    {
        ChapterDefinition config = ChapterDefinition.Load(GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0, true);
        if (config == null || index < 0 || index >= config.investigationCaseCount || index >= (locations != null ? locations.Length : 0))
            return;

        int caseNumber = index + 1;
        if (caseNumber > CaseSessionData.CurrentCaseNumber)
        {
            Debug.LogWarning("[EXPLORE] Case " + caseNumber + " chưa được mở khóa.");
            return;
        }

        if (locationListPanel != null)
            locationListPanel.SetActive(false);

        LoadAndShowCase(caseNumber);
    }

    private void LoadAndShowCase(int caseNumber)
    {
        ChapterDefinition config = ChapterDefinition.Load(GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0, true);
        if (config == null || caseNumber < 1 || caseNumber > CaseSessionData.CurrentCaseNumber ||
            caseNumber > config.investigationCaseCount || caseNumber > locations.Length)
            return;

        LocationData location = locations[caseNumber - 1];
        if (location == null || location.evidenceGroup == null)
        {
            Debug.LogError("[EXPLORE] Chưa gán EvidenceGroup cho Case " + caseNumber + ".");
            return;
        }

        ChapterData chapter = chapterDataLoader.LoadCase(
            GameManager.Instance.SelectedChapter,
            caseNumber
        );

        if (chapter == null)
            return;

        if (!CaseSessionData.SetViewingCase(chapter, caseNumber))
            return;

        // Chỉ bật EvidenceGroup của hiện trường đang xem.
        for (int i = 0; i < locations.Length; i++)
        {
            if (locations[i] != null && locations[i].evidenceGroup != null)
                locations[i].evidenceGroup.SetActive(i == caseNumber - 1);
        }

        currentCaseIndex = caseNumber - 1;
        currentLocationIndex = currentCaseIndex;

        CloseEvidenceDetail();

        int chapterId = GameManager.Instance.SelectedChapter;
        string backgroundId = "BG_Explore" + caseNumber;
        string locationName = string.IsNullOrWhiteSpace(location.locationName)
            ? "Hiện trường vụ án " + caseNumber
            : location.locationName;

        // Ảnh và tên hiện trường của cả hai chương theo nạn nhân, không theo số thứ tự cố định.
        {
            if (!TryGetVictimLocation(caseNumber, out backgroundId, out locationName))
            {
                // Không hiển thị nhầm hiện trường fake khi dữ liệu nhánh bị thiếu.
                Debug.LogError("[EXPLORE] Không xác định được hiện trường, Branch " +
                    CaseSessionData.SelectedBranchId + ", Case " + caseNumber + ". Kiểm tra deathOrder trong MainStory.json.");
                backgroundId = null;
                locationName = "Hiện trường vụ án " + caseNumber;
            }
        }

        if (backgroundImage != null)
        {
            Sprite chapterBackground = GameImageLibrary.GetBackground(chapterId, backgroundId, "Explore");
            backgroundImage.sprite = chapterBackground;
            if (chapterBackground == null && !string.IsNullOrWhiteSpace(backgroundId))
                Debug.LogError("[EXPLORE] Không tìm thấy Background " + backgroundId + " trong ImageLibrary của Chapter " + chapterId + ".");
        }

        if (currentLocationText != null)
            currentLocationText.text = locationName;

        evidenceSpawner.SpawnEvidence(
            this,
            location.evidenceGroup.transform,
            CaseSessionData.ViewingChapter,
            CaseSessionData.ViewingBranch,
            caseNumber
        );

        RefreshLocationButtons();
        UpdateEvidenceCount();

        GameManager.Instance.SaveGame();
    }

    // Case 1 điều tra cái chết của Minh trong Intro.
    // Case N (N > 1) điều tra nạn nhân xuất hiện ở MainStory sau Case N - 1.
    // Dùng caseNumber đang xem, không dùng CurrentCaseNumber (tiến trình cao nhất).
    private static bool TryGetVictimLocation(int caseNumber, out string backgroundId, out string locationName)
    {
        backgroundId = null;
        locationName = null;
        if (caseNumber < 1) return false;

        string victimId = caseNumber == 1
            ? (GameManager.Instance.SelectedChapter == 1 ? "MINH" : "KHAI")
            : CaseSessionData.GetDeadCharacterAfterCase(caseNumber - 1);

        switch ((victimId ?? "").Trim().ToUpperInvariant())
        {
            case "MINH":
                backgroundId = "BG_Explore_Minh";
                locationName = "Phòng ngủ của Minh";
                return true;
            case "GIANG":
                backgroundId = "BG_Explore_Giang";
                locationName = "Nhà kho";
                return true;
            case "HAI":
                backgroundId = "BG_Explore_Hai";
                locationName = "Sân sau";
                return true;
            case "DUNG":
                backgroundId = "BG_Explore_Dung";
                locationName = "Phòng giải trí";
                return true;
            case "CHI":
                backgroundId = "BG_Explore_Chi";
                locationName = "Thư viện";
                return true;
            case "BAO":
                backgroundId = "BG_Explore_Bao";
                locationName = "Nhà vệ sinh";
                return true;
            case "KHAI": backgroundId = "BG_Explore_KHAI"; locationName = "Phòng giám đốc"; return true;
            case "TUAN": backgroundId = "BG_Explore_TUAN"; locationName = "Bãi đỗ xe"; return true;
            case "HANH": backgroundId = "BG_Explore_HANH"; locationName = "Phòng lưu trữ"; return true;
            case "PHUC": backgroundId = "BG_Explore_PHUC"; locationName = "Phòng an ninh"; return true;
            case "SON": backgroundId = "BG_Explore_SON"; locationName = "Phòng họp pháp lý"; return true;
            case "LINH": backgroundId = "BG_Explore_LINH"; locationName = "Phòng y tế"; return true;
            default:
                return false;
        }
    }

    private int GetCollectedEvidenceCount()
    {
        return GameSessionData.GetCollectedEvidenceCount(CaseSessionData.ViewingCaseNumber);
    }

    private int GetMaxEvidencePerCase()
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0;
        ChapterDefinition config = ChapterDefinition.Load(chapterId);
        return config != null ? Mathf.Max(0, config.maxCollectedEvidencePerCase) : 0;
    }

    private void UpdateEvidenceCount()
    {
        if (evidenceCountText == null)
            return;

        evidenceCountText.gameObject.SetActive(true);
        int maxEvidence = GetMaxEvidencePerCase();
        evidenceCountText.text = $"Đã thu thập: {GetCollectedEvidenceCount()}/{maxEvidence}";
    }

    public void ToggleLocationList()
    {
        if (locationListPanel == null)
        {
            Debug.LogWarning("[EXPLORE] Chưa gán Location List Panel.");
            return;
        }

        RefreshLocationButtons();
        locationListPanel.SetActive(!locationListPanel.activeSelf);
    }

    public void ShowEvidence(EvidenceItemData evidence)
    {
        int caseNumber = CaseSessionData.ViewingCaseNumber;

        if (IsLimitNoticeOpen || SceneTransitionManager.IsBusy ||
            evidence == null || evidenceDetailPanel == null ||
            evidence.isCollected ||
            GameSessionData.IsEvidenceCollected(caseNumber, evidence.evidenceId))
            return;

        currentEvidence = evidence;
        evidenceDetailPanel.SetActive(true);

        if (evidenceNameText != null)
            evidenceNameText.text = evidence.evidenceName;

        if (evidenceDescriptionText != null)
            evidenceDescriptionText.text = evidence.description;

        if (evidenceImage != null)
        {
            evidenceImage.sprite = evidence.evidenceImage;
            evidenceImage.gameObject.SetActive(evidence.evidenceImage != null);
        }

        if (collectButton != null)
        {
            // Vẫn cho bấm để nhận thông báo khi đã hết lượt.
            // Việc thu thập thực sự được kiểm tra trong CollectCurrentEvidence.
            collectButton.gameObject.SetActive(true);
            collectButton.interactable = true;
        }
    }

    private bool IsCurrentViewingBranchSpecialEvidence(EvidenceItemData evidence)
    {
        return evidence != null && CaseSessionData.ViewingBranch != null &&
               CaseSessionData.ViewingBranch.specialEvidenceId == evidence.evidenceId;
    }

    public void CollectCurrentEvidence()
    {
        if (IsLimitNoticeOpen || SceneTransitionManager.IsBusy || currentEvidence == null)
            return;

        int caseNumber = CaseSessionData.ViewingCaseNumber;
        int maxEvidence = GetMaxEvidencePerCase();
        if (GetCollectedEvidenceCount() >= maxEvidence)
        {
            UpdateEvidenceCount();
            ShowLimitNotice("Bạn đã hết lượt thu thập vật chứng tại hiện trường này.\n" +
                "Mỗi hiện trường chỉ được thu thập tối đa " + maxEvidence + " vật chứng.");
            return;
        }

        EvidenceItemData item = currentEvidence;
        bool isSpecial = IsCurrentViewingBranchSpecialEvidence(item);

        int audioUnlockedBefore = AudioManager.CountUnlockedStories();
        if (!GameSessionData.CollectEvidence(item, caseNumber))
        {
            item.gameObject.SetActive(false);
            CloseEvidenceDetail();
            UpdateEvidenceCount();
            return;
        }

        AudioManager.EvidenceCollected(AudioManager.CountUnlockedStories() > audioUnlockedBefore);
        item.isCollected = true;
        item.gameObject.SetActive(false);
        UpdateEvidenceCount();
        CloseEvidenceDetail();
        GameManager.Instance?.SaveGame();

        // Timeline tự đọc từ danh sách Evidence đã lưu và chỉ lọc Correct/Special.
        // Vật chứng giả không tạo mục Timeline.
        if (GameManager.Instance != null && CaseSessionData.ViewingBranch != null)
        {
            bool isCorrectEvidence = CaseSessionData.ViewingBranch.correctEvidence != null &&
                CaseSessionData.ViewingBranch.correctEvidence.Exists(x =>
                    x != null && string.Equals(x.itemId, item.evidenceId, System.StringComparison.OrdinalIgnoreCase));

            if (isSpecial || isCorrectEvidence)
            {
                Debug.Log("[TIMELINE] Evidence quan trọng đã thu thập: " +
                    item.evidenceId + (isSpecial ? " (SPECIAL)" : " (CORRECT)"));
            }
        }

        if (isSpecial)
        {
            GameSessionData.SetPendingSpecialEvidenceId(item.evidenceId);
            GameManager.Instance?.SaveGame();
            SceneTransitionManager.Load(STORY_SCENE_NAME);
        }
    }

    public void CloseEvidenceDetail()
    {
        if (evidenceDetailPanel != null)
            evidenceDetailPanel.SetActive(false);

        currentEvidence = null;
    }

    public void OnBack()
    {
        GameManager.Instance?.SaveGame();
        SceneTransitionManager.Load("Investigation");
    }

    private void InitializeLimitNotice()
    {
        if (limitNoticePanel != null) limitNoticePanel.SetActive(false);
        if (limitNoticeCloseButton != null)
        {
            limitNoticeCloseButton.onClick.RemoveListener(CloseLimitNotice);
            limitNoticeCloseButton.onClick.AddListener(CloseLimitNotice);
        }
    }

    private void ShowLimitNotice(string message)
    {
        if (limitNoticePanel == null || limitNoticeDescription == null || limitNoticeCloseButton == null)
        {
            Debug.LogError("[LIMIT NOTICE] Chưa gán Panel thông báo hoặc các thành phần trong Inspector.");
            return;
        }

        limitNoticeDescription.text = message;
        limitNoticePanel.transform.SetAsLastSibling();
        limitNoticePanel.SetActive(true);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(limitNoticeCloseButton.gameObject);
    }

    private void CloseLimitNotice()
    {
        if (limitNoticePanel != null) limitNoticePanel.SetActive(false);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
    }

    private void OnDestroy()
    {
        if (limitNoticeCloseButton != null)
            limitNoticeCloseButton.onClick.RemoveListener(CloseLimitNotice);
    }
}
