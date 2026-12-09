
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

public class CaseIntroController : MonoBehaviour
{

    [Serializable]
    public class IntroDialogueLine
    {
        public string speaker;
        public string speakerCharacterId;
        public string text;
        // Chỉ giữ để đọc JSON cũ; cơ chế mới không sử dụng backgroundIndex.
        public int backgroundIndex = -1;
        public string backgroundId;
    }
    [Serializable]
    public class IntroDialogueData
    {
        public IntroDialogueLine[] dialogues;
    }
    [Serializable]
    public class ChapterSummary
    {
        public string chapterName;
        public string summary;
    }
    // Intro và Summary được tải hoàn toàn theo đường dẫn trong ChapterConfig.
    [Header("Background - dùng GameImageLibrary")]
    [SerializeField] private Image backgroundImage;

    /*
     * CƠ CHẾ ẢNH CŨ ĐÃ TẠM KHÓA ĐỂ KIỂM THỬ THƯ VIỆN ẢNH MỚI.
     * [SerializeField] private Sprite[] backgrounds;
     */

    [Header("Dialogue UI")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private Image characterImage;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button nextDialogueButton;

    /*
     * CƠ CHẾ ẢNH NHÂN VẬT CŨ ĐÃ TẠM KHÓA.
     * Ảnh Thịnh và các nhân vật đều lấy từ GameImageLibrary.
     *
     * [Header("Character Portraits")]
     * [SerializeField] private Sprite thinhPortrait;
     * [SerializeField] private Sprite giangPortrait;
     * [SerializeField] private Sprite baoPortrait;
     * [SerializeField] private Sprite chiPortrait;
     * [SerializeField] private Sprite dungPortrait;
     * [SerializeField] private Sprite haiPortrait;
     */

    [Header("Intro Cipher Reward UI - xuất hiện sau hội thoại Intro")]
    [SerializeField] private GameObject introCipherRewardPanel;
    [SerializeField] private Image introCipherRewardImage;
    [SerializeField] private TMP_Text introCipherRewardDescriptionText;

    [Header("Case Summary UI")]
    [SerializeField] private GameObject caseSummaryPanel;
    [SerializeField] private TMP_Text caseSummaryText;

    [Header("Dialogue Animation")]
    [SerializeField] private RectTransform dialogueGroup;
    [SerializeField] private CanvasGroup dialogueGroupCanvas;
    [SerializeField] private float animationDuration = 0.4f;
    [SerializeField] private float slideDistance = 80f;


    private IntroDialogueData dialogueData;
    private ChapterSummary summaryData;
    private int dialogueIndex = 0;
    private int selectedChapter = 1;

    private void Start()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("[INTRO] Không tìm thấy GameManager.");
            return;
        }

        selectedChapter = GameManager.Instance.SelectedChapter;
        Debug.Log("CaseIntro đang chạy Chapter: " + selectedChapter);

        LoadIntroData();
        if (dialogueData == null || dialogueData.dialogues == null || dialogueData.dialogues.Length == 0)
        {
            Debug.LogError("Không có dữ liệu Intro cho Chapter " + selectedChapter);
            return;
        }

        LoadSummaryData();
        dialogueIndex = 0;

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (caseSummaryPanel != null) caseSummaryPanel.SetActive(false);
        if (introCipherRewardPanel != null) introCipherRewardPanel.SetActive(false);

        if (dialogueGroup != null)
            dialogueGroupOriginalPosition = dialogueGroup.anchoredPosition;

        // Tự random Branch ngay khi mở Intro của mọi Chapter có cấu hình playable.
        // Branch và hung thủ được lưu trước hội thoại để mật mã Intro lấy đúng dữ liệu.
        // Nếu phiên chơi đã được khởi tạo (ví dụ quay lại/reload Intro), giữ nguyên Branch cũ.
        ChapterDefinition selectedConfig = ChapterDefinition.Load(selectedChapter, true);
        if (selectedConfig == null) return;

        if (!CaseSessionData.IsSessionStarted)
        {
            ChapterDataLoader loader = GameManager.Instance.GetComponent<ChapterDataLoader>();
            if (loader == null)
            {
                Debug.LogError("[INTRO] GameManager chưa có ChapterDataLoader.");
                return;
            }

            if (!GamePreloader.ValidateChapter(selectedChapter))
            {
                Debug.LogError("[INTRO] Dữ liệu Chapter " + selectedChapter + " chưa vượt qua kiểm tra toàn bộ Case/Branch. Chưa random Branch.");
                return;
            }

            ChapterData chapter = loader.LoadCase(selectedChapter, 1);
            if (chapter == null)
            {
                Debug.LogError("[INTRO] Không tải được dữ liệu Chapter " + selectedChapter + " - Case 1 để random Branch.");
                return;
            }

#if UNITY_EDITOR
            if (!string.IsNullOrWhiteSpace(selectedConfig.testBranchId) && selectedConfig.ContainsBranch(selectedConfig.testBranchId))
                CaseSessionData.StartNewSession(chapter, 1, selectedConfig.testBranchId);
            else
#endif
                CaseSessionData.StartNewSession(chapter, 1);
            if (!CaseSessionData.IsSessionStarted ||
                string.IsNullOrWhiteSpace(CaseSessionData.SelectedBranchId))
            {
                Debug.LogError("[INTRO] Không thể random và khởi tạo Branch cho Chapter " + selectedChapter + ".");
                return;
            }

            Debug.Log("[INTRO] Đã random Branch khi mở Intro: " +
                CaseSessionData.SelectedBranchId +
                " | Hung thủ: " + CaseSessionData.SelectedKillerCharacterId);
        }

        if (!CaseSessionData.IsSessionStarted || CaseSessionData.CurrentCaseNumber != 1 ||
            string.IsNullOrWhiteSpace(CaseSessionData.SelectedBranchId))
        {
            Debug.LogError("[INTRO] Trạng thái Branch của Chapter hiện tại không hợp lệ.");
            return;
        }

        // Sau khi random (hoặc khôi phục) Branch, bắt đầu hội thoại Intro ngay.
        BeginIntroDialogue();
    }

    private void BeginIntroDialogue()
    {
        dialogueIndex = 0;
        if (caseSummaryPanel != null)
            caseSummaryPanel.SetActive(false);
        if (introCipherRewardPanel != null)
            introCipherRewardPanel.SetActive(false);
        if (dialoguePanel != null)
            dialoguePanel.SetActive(true);

        ShowDialogue();
    }

    private void LoadIntroData()
    {
        TextAsset selectedIntroJson = null;


        // Chapter 1
        ChapterDefinition config = ChapterDefinition.Load(selectedChapter, true);
        if (config != null && !string.IsNullOrWhiteSpace(config.introDialogueResourcePath))
            selectedIntroJson = GameResourceCache.Load<TextAsset>(config.introDialogueResourcePath);

        if (selectedIntroJson == null)
        {
            Debug.LogError(
                "Chưa gán Intro JSON cho Chapter "
                + selectedChapter
                + " theo introDialogueResourcePath trong ChapterConfig!"
            );

            return;
        }

        dialogueData =
            JsonUtility.FromJson<IntroDialogueData>(
                selectedIntroJson.text
            );


        if (dialogueData == null ||
            dialogueData.dialogues == null)
        {
            Debug.LogError(
                "Intro JSON của Chapter "
                + selectedChapter
                + " không hợp lệ!"
            );

            return;
        }


        Debug.Log(
            "Đã load Intro JSON Chapter "
            + selectedChapter
        );
    }

    private void LoadSummaryData()
    {
        TextAsset selectedSummaryJson = null;
        ChapterDefinition config = ChapterDefinition.Load(selectedChapter, true);
        if (config != null && !string.IsNullOrWhiteSpace(config.introSummaryResourcePath))
            selectedSummaryJson = GameResourceCache.Load<TextAsset>(config.introSummaryResourcePath);


        if (selectedSummaryJson == null)
        {
            Debug.LogError(
                "Chưa gán Summary JSON cho Chapter "
                + selectedChapter
                + " theo introSummaryResourcePath trong ChapterConfig!"
            );

            return;
        }

        summaryData =
            JsonUtility.FromJson<ChapterSummary>(
                selectedSummaryJson.text
            );


        if (summaryData == null)
        {
            Debug.LogError(
                "Summary JSON của Chapter "
                + selectedChapter
                + " không hợp lệ!"
            );

            return;
        }


        Debug.Log(
            "Đã load Summary JSON Chapter "
            + selectedChapter
        );
    }

    /*
     * CƠ CHẾ ẢNH CŨ ĐÃ TẠM KHÓA ĐỂ KIỂM THỬ THƯ VIỆN MỚI.
     * Không dùng backgrounds[] hoặc các Sprite Portrait kéo thả trong Inspector.
     *
     * public void ChangeBackground(int index) { ... }
     * private Sprite GetLegacyPortrait(string speaker) { ... }
     */

    public void OnNextDialogue()
    {
        if (dialogueData == null ||
            dialogueData.dialogues == null)
        {
            return;
        }


        dialogueIndex++;


        if (dialogueIndex >=
            dialogueData.dialogues.Length)
        {
            ShowIntroCipherRewardPanel();

            return;
        }

        ShowDialogue();
    }

    private void ShowDialogue()
    {
        if (dialogueData == null ||
            dialogueData.dialogues == null)
        {
            return;
        }


        if (dialogueIndex < 0 ||
            dialogueIndex >=
            dialogueData.dialogues.Length)
        {
            return;
        }


        IntroDialogueLine line =
            dialogueData.dialogues[dialogueIndex];



        if (dialogueText != null)
        {
            dialogueText.text = line.text;
        }

        // Background chỉ lấy từ ImageLibrary. Nếu dòng thoại không có backgroundId,
        // giữ nguyên Background của dòng trước; tuyệt đối không dùng backgroundIndex cũ.
        if (!string.IsNullOrWhiteSpace(line.backgroundId))
        {
            Sprite chapterBackground = GameImageLibrary.GetBackground(
                selectedChapter,
                line.backgroundId,
                "Story"
            );

            if (chapterBackground != null && backgroundImage != null)
            {
                backgroundImage.sprite = chapterBackground;
            }
            else
            {
                Debug.LogError(
                    "[INTRO] Không tải được Background ID '" + line.backgroundId +
                    "' trong ImageLibrary Chapter " + selectedChapter + "."
                );
            }

            PlayDialogueGroupAnimation();
        }

        Sprite portrait = null;
        if (string.Equals(line.speakerCharacterId?.Trim(), "THINH", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(line.speaker, "Thịnh", StringComparison.OrdinalIgnoreCase))
        {
            // Người chơi dùng ảnh riêng, không thuộc Characters.json.
            portrait = GameImageLibrary.GetCharacter(selectedChapter, "THINH");
        }
        else if (!string.Equals(line.speaker, "Người dẫn chuyện", StringComparison.OrdinalIgnoreCase))
        {
            string characterId = !string.IsNullOrWhiteSpace(line.speakerCharacterId)
                ? line.speakerCharacterId
                : CharacterDataRepository.GetCharacterIdByName(selectedChapter, line.speaker);

            portrait = CharacterDataRepository.LoadPortrait(selectedChapter, characterId);

            if (portrait == null)
            {
                Debug.LogError(
                    "[INTRO] Không tải được ảnh nhân vật '" + line.speaker +
                    "' (ID: " + characterId + ") từ ImageLibrary Chapter " + selectedChapter + "."
                );
            }
        }

        if (characterImage != null)
        {
            characterImage.sprite = portrait;

            characterImage.gameObject.SetActive(
                portrait != null
            );
        }

        if (nextDialogueButton != null)
        {
            nextDialogueButton.gameObject.SetActive(true);
            nextDialogueButton.interactable = true;
        }
        PlayDialogueGroupAnimation();
    }

    private void ShowIntroCipherRewardPanel()
    {
        ChapterDefinition config = ChapterDefinition.Load(selectedChapter, true);
        if (config == null || string.IsNullOrWhiteSpace(config.cipherResourcePath))
        {
            ShowCaseSummary();
            return;
        }

        if (!CaseSessionData.IsSessionStarted || string.IsNullOrWhiteSpace(CaseSessionData.SelectedBranchId))
        {
            Debug.LogError("[CIPHER INTRO] Branch chưa được random/lưu khi mở Intro.");
            return;
        }

        CipherEntryData cipher = CipherDataLoader.GetIntroCipher(selectedChapter, CaseSessionData.SelectedBranchId);

        if (cipher == null)
        {
            Debug.LogError("[CIPHER INTRO] Không tải được mật mã đầu tiên cho Branch " + CaseSessionData.SelectedBranchId + ".");
            ShowCaseSummary();
            return;
        }

        // Ghi nhận ngay khi Panel phần thưởng xuất hiện, không chờ nút Tiếp tục.
        GameSessionData.CollectCipher(cipher.cipherId);

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
        if (caseSummaryPanel != null)
            caseSummaryPanel.SetActive(false);

        Sprite sprite = CipherDataLoader.LoadCipherImage(selectedChapter, cipher);
        if (introCipherRewardImage != null)
        {
            introCipherRewardImage.sprite = sprite;
            introCipherRewardImage.preserveAspect = true;
            introCipherRewardImage.gameObject.SetActive(sprite != null);
        }

        

        if (introCipherRewardDescriptionText != null)
            introCipherRewardDescriptionText.text = cipher.description;

        if (introCipherRewardPanel == null)
        {
            Debug.LogError("[CIPHER INTRO] Chưa gán Intro Cipher Reward Panel trong Inspector.");
            ShowCaseSummary();
            return;
        }

        introCipherRewardPanel.SetActive(true);
        Debug.Log("[CIPHER INTRO] Đã nhận mật mã đầu tiên: " + cipher.cipherId);
    }

    // Gắn vào nút TIẾP TỤC trên Intro Cipher Reward Panel.
    public void OnContinueFromIntroCipherReward()
    {
        if (introCipherRewardPanel != null)
            introCipherRewardPanel.SetActive(false);
        ShowCaseSummary();
    }

    private void ShowCaseSummary()
    {
        if (introCipherRewardPanel != null)
            introCipherRewardPanel.SetActive(false);

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(false);
        }

        if (caseSummaryPanel != null)
        {
            caseSummaryPanel.SetActive(true);
        }

        if (summaryData == null)
        {
            Debug.LogError(
                "Không có dữ liệu tóm tắt cho Chapter "
                + selectedChapter
            );

            return;
        }

        if (caseSummaryText != null)
        {
            caseSummaryText.text =
                summaryData.chapterName
                + "\n\n"
                + summaryData.summary;
        }

        // Ghi nhận Intro sau khi phần tóm tắt được đưa ra cho người chơi.
        // Timeline sẽ dùng chính dữ liệu tóm tắt này, không tự viết lại nội dung.
        GameSessionData.MarkIntroTimelineCompleted(
            selectedChapter,
            summaryData.chapterName,
            summaryData.summary
        );
    }

    public void OnSkipDialogue()
    {
        // Skip chỉ bỏ qua lời thoại; vẫn phải nhận mật mã đầu tiên như luồng bình thường.
        ShowIntroCipherRewardPanel();
    }




    public void OnStartInvestigation()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("Không tìm thấy GameManager.");
            return;
        }

        int chapterNumber = GameManager.Instance.SelectedChapter;
        int caseNumber = 1;

        ChapterDataLoader loader = GameManager.Instance.GetComponent<ChapterDataLoader>();
        if (loader == null)
        {
            Debug.LogError("GameManager chưa có ChapterDataLoader.");
            return;
        }

        ChapterData chapter = loader.LoadCase(chapterNumber, caseNumber);
        if (chapter == null)
        {
            Debug.LogError("Không thể tải dữ liệu Vụ án 1.");
            return;
        }

        // Branch đã được random và lưu ngay khi mở Intro của Chapter hiện tại.
        // Tuyệt đối không random lại khi người chơi bấm Bắt đầu điều tra.
        if (!CaseSessionData.IsSessionStarted ||
            CaseSessionData.CurrentCaseNumber != caseNumber ||
            string.IsNullOrWhiteSpace(CaseSessionData.SelectedBranchId))
        {
            Debug.LogError("[INTRO] Không tìm thấy Branch đã được khởi tạo khi mở Intro Chapter " + chapterNumber + ".");
            return;
        }

        GameManager.Instance.StartNewTimer();

        Debug.Log(
            $"Bắt đầu Chapter {chapterNumber} - Vụ án {CaseSessionData.CurrentCaseNumber} - " +
            $"Branch {CaseSessionData.SelectedBranchId} - Hung thủ {CaseSessionData.SelectedKillerCharacterId}"
        );

        SceneTransitionManager.Load("Investigation");
    }

    private Coroutine dialogueAnimationCoroutine;
    private Vector2 dialogueGroupOriginalPosition;
    private void PlayDialogueGroupAnimation()
    {
        if (dialogueGroup == null || dialogueGroupCanvas == null)
            return;

        if (dialogueAnimationCoroutine != null)
        {
            StopCoroutine(dialogueAnimationCoroutine);
        }

        dialogueAnimationCoroutine =
            StartCoroutine(AnimateDialogueGroup());
    }

    private IEnumerator AnimateDialogueGroup()
    {
        Vector2 endPosition = dialogueGroupOriginalPosition;

        Vector2 startPosition =
            endPosition + Vector2.down * slideDistance;

        dialogueGroup.anchoredPosition = startPosition;
        dialogueGroupCanvas.alpha = 0f;

        float elapsed = 0f;

        while (elapsed < animationDuration)
        {
            elapsed += Time.deltaTime;

            float t = elapsed / animationDuration;

            t = Mathf.SmoothStep(0f, 1f, t);

            dialogueGroup.anchoredPosition =
                Vector2.Lerp(
                    startPosition,
                    endPosition,
                    t
                );

            dialogueGroupCanvas.alpha = t;

            yield return null;
        }

        // Đảm bảo cuối animation luôn về đúng vị trí gốc
        dialogueGroup.anchoredPosition =
            dialogueGroupOriginalPosition;

        dialogueGroupCanvas.alpha = 1f;

        dialogueAnimationCoroutine = null;
    }

}
