using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainStory : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject storyPanel;
    [SerializeField] private GameObject endPanel;

    [Header("JSON Loader")]
    [SerializeField] private MainStoryLoader storyLoader;

    [Header("TMP - Nội dung")]
    [SerializeField] private TMP_Text caseSummaryText;
    [SerializeField] private TMP_Text dialogueText;

    [Header("Ảnh dùng GameImageLibrary")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image characterImage;

    [Header("Cipher Reward UI - thêm Image vào EndPanel và gán tại đây")]
    [SerializeField] private Image rewardCipherImage;

    [Header("Ending Panels - tự tìm theo tên trong Scene")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private GameObject losePanel;

    [Header("Thông báo huy hiệu")]
    [SerializeField] private GameObject badgeNoticePanel;
    [SerializeField] private TMP_Text badgeNoticeTitle;
    [SerializeField] private TMP_Text badgeNoticeDescription;
    [SerializeField] private Image badgeNoticeImage;
    [SerializeField] private Button badgeNoticeContinueButton;

    private MainStoryCaseData currentCaseData;
    private readonly List<MainStoryDialogueData> endingDialogues = new List<MainStoryDialogueData>();
    private int endingDialogueIndex;
    private bool isEndingMode;
    private int dialogueIndex;
    private bool isTransitioning;
    private bool isFinalChanceDialogue;

    private void Start()
    {
        isTransitioning = false;
        winPanel = winPanel != null ? winPanel : FindSceneObject("Panel_Win");
        losePanel = losePanel != null ? losePanel : FindSceneObject("Panel_Lose");
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
        if (badgeNoticePanel != null) badgeNoticePanel.SetActive(false);
        if (badgeNoticeContinueButton != null)
            badgeNoticeContinueButton.onClick.AddListener(CloseBadgeNotice);

        if (GameManager.Instance != null && GameManager.Instance.IsEndingPending)
        {
            StartEndingMode();
            return;
        }

        // Cả hai chương kết thúc điều tra ở Case 4, không mở vụ điều tra thứ năm.
        if (GameManager.Instance != null &&
            CaseSessionData.IsSessionStarted &&
            CaseSessionData.CurrentCaseNumber >= CaseSessionData.InvestigationCaseCount)
        {
            GameManager.Instance.BeginMandatoryDeduction();
            return;
        }

        isFinalChanceDialogue = GameManager.Instance != null &&
                                GameManager.Instance.IsFinalChancePending;
        dialogueIndex = GameManager.Instance != null
            ? GameManager.Instance.ConsumeStoryDialogueIndex()
            : 0;

        if (!CaseSessionData.IsSessionStarted)
        {
            Debug.LogError("[MAIN STORY] Không có phiên chơi hợp lệ.");
            ShowEndPanel();
            return;
        }

        ChapterDefinition chapterConfig = ChapterDefinition.Load(GameManager.Instance.SelectedChapter, true);
        if (chapterConfig == null) return;
        int currentCase = isFinalChanceDialogue
            ? chapterConfig.finalStoryCaseNumber
            : CaseSessionData.CurrentCaseNumber;
        string selectedBranch = CaseSessionData.SelectedBranchId;

        Debug.Log("[MAIN STORY] Nội dung số " + currentCase +
                  " | Branch: " + selectedBranch +
                  " | Cơ hội cuối: " + isFinalChanceDialogue);

        if (storyLoader == null)
            storyLoader = GetComponent<MainStoryLoader>();

        if (storyLoader == null)
        {
            Debug.LogError("[MAIN STORY] Chưa gắn MainStoryLoader.");
            return;
        }

        if (!storyLoader.LoadJson())
            return;

        currentCaseData = storyLoader.GetCase(currentCase, selectedBranch);

        if (currentCaseData == null)
        {
            Debug.LogError("[MAIN STORY] Không tìm thấy nội dung số " + currentCase);
            return;
        }

        if (currentCaseData.dialogues == null || currentCaseData.dialogues.Count == 0)
        {
            Debug.LogError("[MAIN STORY] Nội dung không có lời thoại.");
            return;
        }

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.IsCipherWrongTransition)
                currentCaseData.dialogues.Insert(0, new MainStoryDialogueData {
                    speaker = "Thịnh", speakerCharacterId = "THINH", backgroundId = "BG_PlayerRoom",
                    text = "Mình đã giải sai mật mã. Phải nhanh chóng kiểm tra tình hình mọi người." });
            else if (GameManager.Instance.IsCipherProtectionFailedTransition)
                currentCaseData.dialogues.Insert(0, new MainStoryDialogueData {
                    speaker = "Thịnh", speakerCharacterId = "THINH", backgroundId = "BG_PlayerRoom",
                    text = "Mình đã xác định đúng mục tiêu, nhưng không kịp bảo vệ người đó. Hung thủ vẫn chưa bị bắt." });
        }

        if (storyPanel != null)
            storyPanel.SetActive(true);

        if (endPanel != null)
            endPanel.SetActive(false);



        if (caseSummaryText != null)
            caseSummaryText.text = currentCaseData.summary;

        if (dialogueIndex < 0 || dialogueIndex >= currentCaseData.dialogues.Count)
        {
            dialogueIndex = 0;
            GameManager.Instance?.SetStoryDialogueIndex(0);
        }

        ShowDialogue();
    }

    // Hiển thị lời thoại hiện tại.
    private void ShowDialogue()
    {
        if (currentCaseData == null || currentCaseData.dialogues == null)
            return;
        if (dialogueIndex < 0 || dialogueIndex >= currentCaseData.dialogues.Count)
            return;
        DisplayDialogue(currentCaseData.dialogues[dialogueIndex]);
    }

    private void DisplayDialogue(MainStoryDialogueData dialogue)
    {
        if (dialogue == null) return;
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        string characterId = !string.IsNullOrWhiteSpace(dialogue.speakerCharacterId)
            ? dialogue.speakerCharacterId
            : (dialogue.speaker == "@KILLER" ? CaseSessionData.SelectedKillerCharacterId : null);

        // Thịnh là người chơi, không thuộc danh sách nghi phạm.
        bool isPlayer =
            string.Equals(characterId?.Trim(), "THINH", StringComparison.OrdinalIgnoreCase) ||
            (string.IsNullOrWhiteSpace(characterId) &&
             string.Equals(dialogue.speaker, "Thịnh", StringComparison.OrdinalIgnoreCase));
        if (isPlayer)
            characterId = "THINH";

        if (dialogueText != null)
        {
            string speakerName = isPlayer
                ? "Thịnh"
                : (!string.IsNullOrWhiteSpace(characterId)
                    ? CharacterDataRepository.GetDisplayName(chapterId, characterId)
                    : ResolveSpeakerName(dialogue.speaker));
            string displayText = dialogue.text ?? string.Empty;
            if (isEndingMode)
            {
                string killerName = CharacterDataRepository.GetDisplayName(chapterId, CaseSessionData.SelectedKillerCharacterId);
                string evidenceName = GameManager.Instance != null ? GameManager.Instance.EndingEvidenceName : null;
                displayText = displayText.Replace("@KILLER_NAME", killerName)
                    .Replace("@EVIDENCE_NAME", string.IsNullOrWhiteSpace(evidenceName) ? "Vật chứng đã chọn" : evidenceName);
            }
            dialogueText.text = "<b>" + speakerName + "</b>\n\n" + displayText;
        }

        if (backgroundImage != null && !string.IsNullOrWhiteSpace(dialogue.backgroundId))
        {
            Sprite bg = GameImageLibrary.GetBackground(chapterId, dialogue.backgroundId, "Story");
            if (bg != null) backgroundImage.sprite = bg;
            else Debug.LogError("[MAIN STORY] Không tìm thấy Background ID: " + dialogue.backgroundId);
        }

        if (characterImage != null)
        {
            Sprite portrait = !string.IsNullOrWhiteSpace(characterId)
                ? GameImageLibrary.GetCharacter(chapterId, characterId)
                : null;
            characterImage.sprite = portrait;
            characterImage.gameObject.SetActive(portrait != null);
        }
    }

    private string ResolveSpeakerName(string speaker)
    {
        if (speaker != "@KILLER")
            return speaker;

        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        return CharacterDataRepository.GetDisplayName(chapterId, CaseSessionData.SelectedKillerCharacterId);
    }

    // Gắn vào nút Next Dialogue.
    public void OnNextDialogue()
    {
        if (isTransitioning)
            return;

        if (isEndingMode)
        {
            if (endingDialogueIndex < endingDialogues.Count - 1)
            {
                endingDialogueIndex++;
                ShowEndingDialogue();
            }
            else
            {
                FinishEndingMode();
            }
            return;
        }

        if (currentCaseData == null || currentCaseData.dialogues == null ||
            currentCaseData.dialogues.Count == 0)
        {
            Debug.LogError("[MAIN STORY] Không có dữ liệu lời thoại.");
            return;
        }

        int totalDialogues = currentCaseData.dialogues.Count;
        if (dialogueIndex < totalDialogues - 1)
        {
            dialogueIndex++;
            GameManager.Instance?.SetStoryDialogueIndex(dialogueIndex);
            ShowDialogue();

            Debug.Log("[MAIN STORY] Đang hiển thị lời thoại " +
                      (dialogueIndex + 1) + "/" + totalDialogues);
            return;
        }

        Debug.Log("[MAIN STORY] Đã hoàn thành toàn bộ lời thoại.");
        FinishMainStory();
    }

    // Gắn vào nút Skip.
    public void OnSkipStory()
    {
        if (isTransitioning)
            return;

        if (isEndingMode)
        {
            FinishEndingMode();
            return;
        }

        GameManager.Instance?.SetStoryDialogueIndex(dialogueIndex);
        FinishMainStory();
    }

    private static GameObject FindSceneObject(string objectName)
    {
        GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (GameObject item in allObjects)
        {
            if (item != null && item.scene.IsValid() && item.scene.isLoaded && item.name == objectName)
                return item;
        }
        return null;
    }

    private void StartEndingMode()
    {
        isEndingMode = true;
        isFinalChanceDialogue = false;
        endingDialogueIndex = 0;
        endingDialogues.Clear();

        if (storyPanel != null) storyPanel.SetActive(true);
        if (endPanel != null) endPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
        if (caseSummaryText != null) caseSummaryText.text = string.Empty;

        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        string resourcePath = "Chapters/Chapter" + chapterId.ToString("00") + "/EndingDialogue";
        TextAsset json = GameResourceCache.Load<TextAsset>(resourcePath);
        EndingDialogueData data = json != null ? JsonUtility.FromJson<EndingDialogueData>(json.text) : null;
        string endingType = GameManager.Instance != null ? GameManager.Instance.EndingType : string.Empty;

        if (data == null)
        {
            Debug.LogError("[ENDING] Không tải được Resources/" + resourcePath + ".json");
        }
        else if (data.chapterId != 0 && data.chapterId != chapterId)
        {
            Debug.LogError("[ENDING] chapterId trong EndingDialogue không khớp.");
            data = null;
        }

        if (endingType.EndsWith("Lose", StringComparison.OrdinalIgnoreCase))
        {
            if (endingType == "FinalLose")
            {
                EndingBranchLoseData branchLose = data != null && data.branchLoseDialogues != null
                    ? data.branchLoseDialogues.Find(x => x != null &&
                        string.Equals(x.branchId, CaseSessionData.SelectedBranchId, StringComparison.OrdinalIgnoreCase))
                    : null;
                if (branchLose != null && branchLose.dialogues != null && branchLose.dialogues.Count > 0)
                    AddDialogues(branchLose.dialogues);
                else
                    AddDialogues(data != null ? data.loseDialogues : null);
            }
            else
                AddDialogues(data != null ? data.loseDialogues : null);
        }
        else
        {
            // Mở đầu -> thú nhận theo nhánh -> các vụ đã xảy ra -> chốt.
            EndingBranchWinData branchWin = data != null && data.branchWinDialogues != null
                ? data.branchWinDialogues.Find(x => x != null && string.Equals(x.branchId, CaseSessionData.SelectedBranchId, StringComparison.OrdinalIgnoreCase))
                : null;
            bool useBranchWin = branchWin != null && branchWin.dialogues != null && branchWin.dialogues.Count > 0;
            if (endingType == "CipherWin")
                AddDialogues(data != null ? data.cipherTrapDialogues : null);
            else if (useBranchWin && endingType == "DeductionWin")
                AddDialogues(data.deductionFinalDialogues);
            if (useBranchWin) AddDialogues(branchWin.dialogues);

            if (data != null && data.caseExplanations != null)
            {
                EndingCaseExplanationData introExplanation = data.caseExplanations.Find(x =>
                    x != null && string.Equals(x.targetId, chapterId == 1 ? "MINH" : "KHAI", StringComparison.OrdinalIgnoreCase));
                if (introExplanation != null) AddDialogues(introExplanation.dialogues);
            }

            // Cả hai kiểu Win đều ghép lời giải thích theo deathOrder của Branch đang chơi.
            List<string> deathOrder = CaseSessionData.GetDeathOrder();
            // Khi giải Cipher trong Investigation, Case hiện tại vẫn đang diễn ra;
            // chỉ giải thích các Case đã hoàn tất trước đó. Deduction chỉ xuất hiện sau Case cuối.
            int completedCases = Mathf.Max(0, CaseSessionData.CurrentCaseNumber - 1);
            int casesToExplain = Mathf.Min(completedCases, deathOrder.Count);
            for (int i = 0; i < casesToExplain; i++)
            {
                string targetId = deathOrder[i];
                EndingCaseExplanationData explanation = data != null && data.caseExplanations != null
                    ? data.caseExplanations.Find(x => x != null && string.Equals(x.targetId, targetId, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (explanation != null)
                    AddDialogues(explanation.dialogues);
                else
                    Debug.LogWarning("[ENDING] Thiếu phần giải thích mục tiêu " + targetId + " trong EndingDialogue.json");
            }

            // Deduction kết thúc bằng lời chốt hung thủ; Cipher đã có đoạn giăng bẫy riêng.
            if (useBranchWin) AddDialogues(data.winClosingDialogues);
            else if (endingType == "DeductionWin")
                AddDialogues(data != null ? data.deductionFinalDialogues : null);
        }

        if (endingDialogues.Count == 0)
        {
            endingDialogues.Add(new MainStoryDialogueData
            {
                speaker = "Thịnh",
                backgroundId = "BG_Story1",
                text = "[NỘI DUNG HỘI THOẠI KẾT THÚC CHƯA ĐƯỢC ĐIỀN. Hãy bổ sung trong EndingDialogue.json.]"
            });
        }

        ConfigureNextButton();
        ShowEndingDialogue();
        Debug.Log("[ENDING] " + endingType + " | Branch: " + CaseSessionData.SelectedBranchId +
                  " | Số lời thoại: " + endingDialogues.Count + " | Case hiện tại: " + CaseSessionData.CurrentCaseNumber);
    }

    private void AddDialogues(List<MainStoryDialogueData> source)
    {
        if (source == null) return;
        foreach (MainStoryDialogueData item in source)
            if (item != null) endingDialogues.Add(item);
    }

    private void ShowEndingDialogue()
    {
        if (endingDialogueIndex < 0 || endingDialogueIndex >= endingDialogues.Count) return;
        DisplayDialogue(endingDialogues[endingDialogueIndex]);
    }

    private void FinishEndingMode()
    {
        if (isTransitioning) return;
        isTransitioning = true;
        if (storyPanel != null) storyPanel.SetActive(false);
        if (endPanel != null) endPanel.SetActive(false);

        if (GameManager.Instance != null &&
            GameManager.Instance.EndingType == "FinalLose")
        {
            string finalTarget = CaseSessionData.GetDeadCharacterAfterCase(CaseSessionData.InvestigationCaseCount);
            if (!string.IsNullOrWhiteSpace(finalTarget))
                GameSessionData.MarkCharacterDead(GameManager.Instance.SelectedChapter, finalTarget);
        }

        bool won = GameManager.Instance != null && GameManager.Instance.IsEndingWin;
        AudioManager.EndingMusic(won);
        if (winPanel != null) winPanel.SetActive(won);
        if (losePanel != null) losePanel.SetActive(!won);
        if (winPanel == null && won)
            Debug.LogError("[ENDING] Không tìm thấy Panel_Win trong MainStory.");
        if (losePanel == null && !won)
            Debug.LogError("[ENDING] Không tìm thấy Panel_Lose trong MainStory.");

        if (won) ShowBadgeNotice();
        Debug.Log("[ENDING] Đã hoàn thành hội thoại. Hiển thị " + (won ? "Panel_Win" : "Panel_Lose"));
    }

    private void ShowBadgeNotice()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || badgeNoticePanel == null || badgeNoticeContinueButton == null ||
            badgeNoticeTitle == null || badgeNoticeDescription == null || badgeNoticeImage == null) return;
        if (!gm.TryConsumeBadgeNotice(out int chapterId, out string branchId, out bool firstAward)) return;

        int index = CollectionProgress.GetBadgeIndex(chapterId, branchId);
        if (index < 0) return;
        string badgeId = CollectionProgress.GetBadgeId(index);
        Sprite sprite = GameResourceCache.Load<Sprite>("Collection/Badges/" + badgeId);
        badgeNoticeImage.sprite = sprite;
        badgeNoticeImage.gameObject.SetActive(sprite != null);
        badgeNoticeTitle.text = firstAward ? "NHẬN HUY HIỆU MỚI" : "NHẬN HUY HIỆU";
        string badgeName = "Chương " + chapterId + " – Nhánh " + (index % 3 + 1);
        badgeNoticeDescription.text = firstAward
            ? badgeName + "\nHuy hiệu đã được thêm vào sổ sưu tầm."
            : badgeName + "\n(Đã sở hữu trong sổ sưu tầm)";
        badgeNoticePanel.transform.SetAsLastSibling();
        badgeNoticePanel.SetActive(true);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(badgeNoticeContinueButton.gameObject);
    }

    private void CloseBadgeNotice()
    {
        if (badgeNoticePanel != null) badgeNoticePanel.SetActive(false);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
    }

    private void OnDestroy()
    {
        if (badgeNoticeContinueButton != null)
            badgeNoticeContinueButton.onClick.RemoveListener(CloseBadgeNotice);
    }

    private void ConfigureNextButton()
    {
        if (winPanel == null) return;
        Button next = FindButton(winPanel, "BTN_Next");
        if (next == null) return;
        next.interactable = GetNextPlayableChapter() != null;
    }

    // Chương kế tiếp là tùy chọn, không phải dữ liệu bắt buộc của kết thúc.
    private static ChapterDefinition GetNextPlayableChapter()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsEndingWin) return null;

        int nextChapterId = gm.SelectedChapter + 1;
        if (GameResourceCache.Load<TextAsset>("ChapterConfig/Chapter" + nextChapterId) == null)
            return null;

        ChapterDefinition nextConfig = ChapterDefinition.Load(nextChapterId);
        return nextConfig != null && nextConfig.isPlayable ? nextConfig : null;
    }

    private static Button FindButton(GameObject panel, string buttonName)
    {
        if (panel == null) return null;
        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        foreach (Button button in buttons)
            if (button != null && button.gameObject.name == buttonName) return button;
        return null;
    }

    public void RetryCurrentChapter()
    {
        if (GameManager.Instance != null) GameManager.Instance.RestartCurrentChapter();
    }

    public void BackToMainMenu()
    {
        if (SceneTransitionManager.IsBusy) return;
        ConfirmationDialog.Show(transform,
            "VỀ MENU",
            "Bạn có muốn trở về màn hình bắt đầu không?",
            () =>
            {
                if (!SceneTransitionManager.IsBusy &&
                    (GameManager.Instance == null || !GameManager.Instance.IsMandatoryDeduction))
                    SceneTransitionManager.Load("MainMenu");
            });
    }

    // Giữ nguyên OnClick đã gán trong Scene.
    // Panel_Win về MainMenu; Panel_Lose vẫn xem lại màn điều tra như trước.
    public void BackToInvestigationFromEnding()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsEndingWin)
        {
            BackToMainMenu();
            return;
        }

        if (GameManager.Instance != null)
            GameManager.Instance.ReturnToInvestigationAfterEnding();
        else
            SceneTransitionManager.Load("Investigation");
    }

    public void StartNextChapter()
    {
        ChapterDefinition nextConfig = GetNextPlayableChapter();
        if (nextConfig == null) return;
        GameManager.Instance.StartChapterDirect(nextConfig.chapterId);
    }

    private void FinishMainStory()
    {
        if (currentCaseData == null || isTransitioning)
            return;

        isTransitioning = true;

        if (isFinalChanceDialogue)
        {
            Debug.Log("[MAIN STORY] Hoàn thành hội thoại cơ hội cuối. Chuyển sang Deduction.");
            if (GameManager.Instance != null)
                GameManager.Instance.CompleteFinalChance();

            SceneTransitionManager.Load("Deduction");
            return;
        }

        Debug.Log("[MAIN STORY] Hoàn thành Vụ án " + CaseSessionData.CurrentCaseNumber);
        ShowEndPanel();
    }

    // Chuyển sang hiện trường của vụ án kế tiếp (Case 1 -> 2 -> 3 -> 4).
    public void StartNextInvestigation()
    {
        if (isTransitioning)
            return;

        if (!CaseSessionData.IsSessionStarted)
        {
            Debug.LogError("[MAIN STORY] Không có phiên chơi hợp lệ.");
            return;
        }

        int currentCase = CaseSessionData.CurrentCaseNumber;
        ChapterDefinition config = ChapterDefinition.Load(GameManager.Instance.SelectedChapter, true);
        if (config == null) return;
        if (currentCase >= config.investigationCaseCount)
        {
            ShowEndPanel();
            return;
        }

        if (GameManager.Instance == null)
        {
            Debug.LogError("[MAIN STORY] Không tìm thấy GameManager.");
            return;
        }

        ChapterDataLoader loader = GameManager.Instance.GetComponent<ChapterDataLoader>();
        if (loader == null)
        {
            Debug.LogError("[MAIN STORY] GameManager chưa có ChapterDataLoader.");
            return;
        }

        int chapterNumber = GameManager.Instance.SelectedChapter;
        int nextCaseNumber = currentCase + 1;
        ChapterData nextChapter = loader.LoadCase(chapterNumber, nextCaseNumber);

        if (nextChapter == null)
        {
            Debug.LogError("[MAIN STORY] Không tải được Vụ án " + nextCaseNumber);
            return;
        }

        if (!CaseSessionData.LoadNextCase(nextChapter, nextCaseNumber))
        {
            Debug.LogError("[MAIN STORY] Không thể chuyển dữ liệu vụ án.");
            return;
        }

        isTransitioning = true;
        GameManager.Instance.StartNewTimer();
        GameManager.Instance.ResetStoryDialogueIndex();
        GameManager.Instance.SaveGame("Investigation");

        Debug.Log("[MAIN STORY] Bắt đầu Vụ án " + nextCaseNumber +
                  " | Branch: " + CaseSessionData.SelectedBranchId);
        SceneTransitionManager.Load("Investigation");
    }

    // PUBLIC: gắn hàm này vào Button trong EndPanel để quay về Investigation.
    // Case 1-3: mở Case kế tiếp. Case 4: mở lượt điều tra cuối cùng, vẫn dùng dữ liệu Case 4.
    public void ReturnToInvestigationFromEndPanel()
    {
        if (isTransitioning == false && currentCaseData == null)
            return;

        if (!CaseSessionData.IsSessionStarted)
        {
            Debug.LogError("[MAIN STORY] Không có phiên chơi hợp lệ.");
            return;
        }

        int currentCase = CaseSessionData.CurrentCaseNumber;
        ChapterDefinition config = ChapterDefinition.Load(GameManager.Instance.SelectedChapter, true);
        if (config == null) return;
        Debug.Log("[MAIN STORY] Quay lại Investigation sau Case " + currentCase);

        if (currentCase < config.investigationCaseCount)
        {
            isTransitioning = false;
            StartNextInvestigation();
            return;
        }

        if (currentCase == config.investigationCaseCount)
        {
            if (GameManager.Instance == null)
            {
                Debug.LogError("[MAIN STORY] Không tìm thấy GameManager.");
                return;
            }

            GameManager.Instance.BeginMandatoryDeduction();
            return;
        }

        Debug.LogWarning("[MAIN STORY] Tiến trình Case không hợp lệ: " + currentCase);
    }

    // Giữ tên hàm cũ để những Button đã gán OnStartInvestigationFromEndPanel không bị mất liên kết.
    public void OnStartInvestigationFromEndPanel()
    {
        ReturnToInvestigationFromEndPanel();
    }

    public void ShowEndPanel()
    {
        if (storyPanel != null)
            storyPanel.SetActive(false);

        if (endPanel == null)
        {
            Debug.LogError("[MAIN STORY] Chưa gắn EndPanel trong Inspector; chưa ghi nhận nhân vật chết.");
            return;
        }

        endPanel.SetActive(true);

        // Timeline chỉ ghi nhận MainStory sau khi EndPanel thực sự xuất hiện.
        // Không ghi nhận ở Intro hoặc hội thoại Cơ hội cuối cùng.
        if (!isFinalChanceDialogue && currentCaseData != null && CaseSessionData.IsSessionStarted && GameManager.Instance != null)
        {
            GameSessionData.MarkTimelineCaseCompleted(
                GameManager.Instance.SelectedChapter, CaseSessionData.CurrentCaseNumber
            );
        }

        // Chỉ ghi nhận cái chết khi EndPanel của Case 1-4 thực sự được bật.
        // Trong hội thoại, nhân vật vẫn được xem là còn sống.
        RegisterCharacterDeathForCompletedCase();
        ShowCipherRewardForCompletedCase();
    }

    private void ShowCipherRewardForCompletedCase()
    {
        if (isFinalChanceDialogue || GameManager.Instance == null || !CaseSessionData.IsSessionStarted)
            return;

        int chapterId = GameManager.Instance.SelectedChapter;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null) return;
        int completedCase = CaseSessionData.CurrentCaseNumber;

        if (!config.HasCipherRewardAfterCase(completedCase))
        {
            if (rewardCipherImage != null) rewardCipherImage.gameObject.SetActive(false);
            if (caseSummaryText != null)
                caseSummaryText.text = "VỤ ÁN ĐÃ KHÉP LẠI.\n\nHãy tiếp tục để chuyển sang giai đoạn tiếp theo.";
            return;
        }

        CipherEntryData cipher = CipherDataLoader.GetStoryCipher(
            chapterId, CaseSessionData.SelectedBranchId, completedCase);

        if (cipher == null)
        {
            Debug.LogError("[MAIN STORY CIPHER] Không tìm thấy mật mã cho Branch " +
                           CaseSessionData.SelectedBranchId + " sau Case " + completedCase);
            if (caseSummaryText != null)
                caseSummaryText.text = "Không thể tải dữ liệu mật mã. Vui lòng kiểm tra Cipher JSON của Chapter.";
            if (rewardCipherImage != null)
                rewardCipherImage.gameObject.SetActive(false);
            return;
        }

        bool newlyCollected = GameSessionData.CollectCipher(cipher.cipherId);
        Sprite sprite = CipherDataLoader.LoadCipherImage(cipher);

        if (rewardCipherImage != null)
        {
            rewardCipherImage.sprite = sprite;
            rewardCipherImage.preserveAspect = true;
            rewardCipherImage.gameObject.SetActive(sprite != null);
        }

        if (caseSummaryText != null)
        {
            string description = string.IsNullOrWhiteSpace(cipher.description)
                ? ""
                : "\n\n" + cipher.description;

            caseSummaryText.text =
                (newlyCollected ? "ĐÃ NHẬN ĐƯỢC MẬT MÃ MỚI!\n\n" : "MẬT MÃ ĐÃ ĐƯỢC LƯU\n\n") +
                cipher.title + description;
        }

        Debug.Log("[MAIN STORY CIPHER] " + (newlyCollected ? "Đã nhận " : "Đã có sẵn ") +
                  cipher.cipherId + " | Mục tiêu: " + cipher.targetCharacterId);
    }

    private void RegisterCharacterDeathForCompletedCase()
    {
        if (!CaseSessionData.IsSessionStarted || isFinalChanceDialogue || GameManager.Instance == null)
            return;

        int completedCase = CaseSessionData.CurrentCaseNumber;
        string deadCharacterId = CaseSessionData.GetDeadCharacterAfterCase(completedCase);

        if (string.IsNullOrWhiteSpace(deadCharacterId))
        {
            ChapterDefinition config = ChapterDefinition.Load(GameManager.Instance.SelectedChapter);
            if (config != null && completedCase >= 1 && completedCase <= config.investigationCaseCount)
                Debug.LogWarning("[MAIN STORY] Không tìm thấy nhân vật cần ghi nhận đã chết sau Case " + completedCase);
            return;
        }

        // Chỉ ghi nhận sau khi EndPanel xuất hiện; nhân vật vẫn sống trong hội thoại.
        bool newlyMarked = GameSessionData.MarkCharacterDead(GameManager.Instance.SelectedChapter, deadCharacterId);
        if (newlyMarked)
        {
            Debug.Log("[MAIN STORY] EndPanel xuất hiện sau Case " +
                      completedCase + " | Nhân vật đã chết: " + deadCharacterId);
        }
    }
}
