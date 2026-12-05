using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Timeline Chapter 1.
/// Inspector chỉ cần 3 reference: tiêu đề, ScrollRect và Content.
/// Toàn bộ Progress/Intro/Case/Evidence/Statement UI được tạo động trong Content.
/// Background có thể tùy biến bằng Sprite trong Resources/TimelineUI (xem README).
/// </summary>
public class TimelineController : MonoBehaviour
{
    [Header("3 thành phần có sẵn trong Scene")]
    [SerializeField] private TMP_Text timelineTitleText;
    [SerializeField] private ScrollRect timelineScrollRect;
    [SerializeField] private RectTransform timelineContent;

    private readonly List<GameObject> spawnedObjects = new List<GameObject>();
    private bool hasLoggedConfigurationError;

    private const string BackgroundResourcesFolder = "TimelineUI/";

    private static readonly Color CardBackground = new Color(1f, 0.949f, 0.825f, 0.94f);
    private static readonly Color SectionBackground = new Color(0.95f, 0.855f, 0.66f, 0.88f);
    private static readonly Color EvidenceBackground = new Color(1f, 0.949f, 0.825f, 0.94f);
    private static readonly Color PreviousAnswerBackground = new Color(0.95f, 0.8f, 0.73f, 0.95f);
    private static readonly Color UpdatedAnswerBackground = new Color(0.82f, 0.89f, 0.72f, 0.95f);
    private static readonly Color AccentGold = new Color(0.38f, 0.1f, 0.065f, 1f);
    private static readonly Color MutedText = new Color(0.43f, 0.28f, 0.14f, 1f);
    private static readonly Color SuccessGreen = new Color(0.21f, 0.38f, 0.22f, 1f);

    [Serializable]
    private class IntroSummaryData
    {
        public string chapterName;
        public string summary;
    }

    private void Awake()
    {
        TryAutoResolveReferences();
    }

    private void OnEnable()
    {
        TryAutoResolveReferences();
    }

    /// <summary>Được gọi khi mở tab Timeline.</summary>
    public void RefreshTimeline()
    {
        TryAutoResolveReferences();
        if (!ValidateReferences())
            return;

        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null) return;

        ClearGeneratedContent();
        timelineTitleText.text = "TIMELINE";

        BuildProgressSection(config);

        if (GameSessionData.IntroTimelineCompleted)
            BuildIntroSection(config);

        MainStoryData storyData = MainStoryLoader.LoadChapterData(chapterId);
        if (storyData == null)
        {
            Debug.LogError("[TIMELINE] Không tải được MainStory JSON của Chapter " + chapterId + ".");
            Canvas.ForceUpdateCanvases();
            return;
        }

        for (int caseNumber = 1; caseNumber <= config.investigationCaseCount; caseNumber++)
            BuildCaseSection(storyData, caseNumber, chapterId, config);

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(timelineContent);
        if (timelineScrollRect != null)
            timelineScrollRect.verticalNormalizedPosition = 1f;

        Debug.Log("[TIMELINE] Refresh hoàn tất. Branch=" + CaseSessionData.SelectedBranchId +
                  ", Intro=" + GameSessionData.IntroTimelineCompleted);
    }

    private void TryAutoResolveReferences()
    {
        if (timelineTitleText == null)
        {
            Transform title = transform.Find("Header_Timeline/Txt_Title");
            if (title == null) title = transform.Find("Header_Timeline/Txt_TimelineTitle");
            if (title != null) timelineTitleText = title.GetComponent<TMP_Text>();
        }

        if (timelineScrollRect == null)
        {
            Transform scroll = transform.Find("ScrollView_Timeline");
            if (scroll != null) timelineScrollRect = scroll.GetComponent<ScrollRect>();
        }

        if (timelineContent == null && timelineScrollRect != null && timelineScrollRect.content != null)
            timelineContent = timelineScrollRect.content;

        if (timelineContent == null)
        {
            Transform content = transform.Find("ScrollView_Timeline/Viewport/Content_Timeline");
            if (content != null) timelineContent = content.GetComponent<RectTransform>();
        }
    }

    private bool ValidateReferences()
    {
        List<string> missing = new List<string>();
        if (timelineTitleText == null) missing.Add("Txt_Title (TMP_Text)");
        if (timelineScrollRect == null) missing.Add("ScrollView_Timeline (ScrollRect)");
        if (timelineContent == null) missing.Add("Content_Timeline (RectTransform)");

        if (missing.Count > 0)
        {
            if (!hasLoggedConfigurationError)
            {
                Debug.LogError("[TIMELINE] Chưa gán đủ 3 reference: " + string.Join(", ", missing), this);
                hasLoggedConfigurationError = true;
            }
            return false;
        }

        hasLoggedConfigurationError = false;
        if (timelineScrollRect.content != timelineContent)
            timelineScrollRect.content = timelineContent;
        return true;
    }

    private void ClearGeneratedContent()
    {
        for (int i = timelineContent.childCount - 1; i >= 0; i--)
        {
            Transform child = timelineContent.GetChild(i);
            // Chỉ xóa các phần tử Timeline được code tạo; vẫn giữ object tĩnh mà người dùng có thể đặt trong Content.
            if (child.name.StartsWith("RuntimeTimeline_", StringComparison.Ordinal))
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }
        spawnedObjects.Clear();
    }

    private void BuildProgressSection(ChapterDefinition config)
    {
        int totalCases = Mathf.Max(0, config.investigationCaseCount);
        List<int> completed = GameSessionData.GetCompletedTimelineCases();
        int completedCount = completed != null ? Mathf.Clamp(completed.Count, 0, totalCases) : 0;

        int currentCase = CaseSessionData.CurrentCaseNumber;
        string status = totalCases > 0 && completedCount >= totalCases
            ? "ĐÃ HOÀN THÀNH TOÀN BỘ " + totalCases + " VỤ ÁN CHÍNH"
            : (currentCase >= 1 && currentCase <= totalCases
                ? "ĐANG ĐIỀU TRA VỤ ÁN " + currentCase.ToString("00")
                : "CHƯA BẮT ĐẦU ĐIỀU TRA");

        GameObject card = CreateCard("RuntimeTimeline_Progress", "BG_Progress", CardBackground, 0f);
        AddText(card.transform, "TỔNG QUAN ĐIỀU TRA", 17f, FontStyles.Bold, AccentGold);
        AddText(card.transform, "ĐÃ KHÉP LẠI " + completedCount + "/" + totalCases + " VỤ ÁN", 15f, FontStyles.Bold, new Color(0.25f, 0.12f, 0.06f));
        CreateProgressBar(card.transform, totalCases > 0 ? completedCount / (float)totalCases : 0f);
        AddText(card.transform, status, 12.5f, FontStyles.Normal, MutedText);
    }

    private void BuildIntroSection(ChapterDefinition config)
    {
        string title = GameSessionData.IntroTimelineTitle;
        string summary = GameSessionData.IntroTimelineSummary;
        LoadIntroFallback(config, ref title, ref summary);
        if (string.IsNullOrWhiteSpace(title)) title = "SỰ KIỆN BAN ĐẦU";
        if (string.IsNullOrWhiteSpace(summary)) summary = "Thông tin mở đầu chưa được lưu.";

        GameObject card = CreateCard("RuntimeTimeline_Intro", "BG_IntroCard", CardBackground, -1f);
        AddText(card.transform, "MỞ ĐẦU – " + title, 20f, FontStyles.Bold, AccentGold);
        AddText(card.transform, "SỰ KIỆN BAN ĐẦU", 12.5f, FontStyles.Bold, SuccessGreen);
        AddText(card.transform, summary, 15f, FontStyles.Normal, new Color(0.25f, 0.12f, 0.06f));
    }

    private void LoadIntroFallback(ChapterDefinition config, ref string title, ref string summary)
    {
        if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(summary)) return;
        if (config == null || string.IsNullOrWhiteSpace(config.timelineIntroResourcePath)) return;
        TextAsset introJson = Resources.Load<TextAsset>(config.timelineIntroResourcePath);
        if (introJson == null) return;
        IntroSummaryData data = JsonUtility.FromJson<IntroSummaryData>(introJson.text);
        if (data == null) return;
        if (string.IsNullOrWhiteSpace(title)) title = data.chapterName;
        if (string.IsNullOrWhiteSpace(summary)) summary = data.summary;
    }

    private void BuildCaseSection(MainStoryData storyData, int caseNumber, int chapterId, ChapterDefinition config)
    {
        MainStoryCaseData caseData = FindCaseData(storyData, caseNumber);
        if (caseData == null)
        {
            Debug.LogWarning("[TIMELINE] Không tìm thấy Case " + caseNumber + " cho Branch " + CaseSessionData.SelectedBranchId + ".");
            return;
        }

        bool completed = GameSessionData.IsTimelineCaseCompleted(chapterId, caseNumber);
        List<CollectedEvidenceInfo> correctEvidence = new List<CollectedEvidenceInfo>();
        List<CollectedEvidenceInfo> specialEvidence = new List<CollectedEvidenceInfo>();
        GetImportantEvidence(chapterId, caseNumber, config, correctEvidence, specialEvidence);
        List<TimelineStatementChangeSaveData> statementChanges =
            GameSessionData.GetTimelineStatementChanges(chapterId, caseNumber, CaseSessionData.SelectedBranchId);

        bool hasDiscovery = correctEvidence.Count > 0 || specialEvidence.Count > 0 || statementChanges.Count > 0;
        int currentCaseNumber = CaseSessionData.CurrentCaseNumber;
        bool unlocked = currentCaseNumber > 0 && caseNumber <= currentCaseNumber;
        bool locked = !completed && !unlocked && !hasDiscovery;

        GameObject card = CreateCard("RuntimeTimeline_Case_" + caseNumber.ToString("00"), "BG_CaseCard", CardBackground, -1f);
        string visibleTitle = completed ? caseData.title : (locked ? "VỤ ÁN " + caseNumber.ToString("00") : "HỒ SƠ VỤ ÁN " + caseNumber.ToString("00"));
        string status = completed ? "ĐÃ KHÉP LẠI" :
            (locked ? "CHƯA MỞ KHÓA" : (hasDiscovery ? "ĐANG ĐIỀU TRA – ĐÃ CÓ PHÁT HIỆN" : "ĐANG ĐIỀU TRA"));

        AddText(card.transform, visibleTitle, 19f, FontStyles.Bold, AccentGold);
        AddText(card.transform, status, 12.5f, FontStyles.Bold, completed ? SuccessGreen : MutedText);

        if (completed && !string.IsNullOrWhiteSpace(caseData.summary))
            CreateInfoSection(card.transform, "TÓM TẮT VỤ ÁN", caseData.summary, "BG_CaseSummary");

        if (correctEvidence.Count > 0)
            CreateEvidenceSection(card.transform, "VẬT CHỨNG ĐÚNG ĐÃ THU THẬP", correctEvidence, "VẬT CHỨNG ĐÚNG");
        if (specialEvidence.Count > 0)
            CreateEvidenceSection(card.transform, "VẬT CHỨNG ĐẶC BIỆT ĐÃ THU THẬP", specialEvidence, "VẬT CHỨNG ĐẶC BIỆT");
        if (statementChanges.Count > 0)
            CreateStatementSection(card.transform, statementChanges);
        if (chapterId == 1)
        {
            string outcome = GameSessionData.GetCipherOutcome(caseNumber);
            string outcomeText = outcome == "Caught" ? "Giải đúng; đã bắt được hung thủ." :
                outcome == "ProtectionFailed" ? "Giải đúng; không bảo vệ được mục tiêu, hung thủ chưa bị bắt." :
                outcome == "Wrong" ? "Giải sai mật mã." : "";
            if (!string.IsNullOrEmpty(outcomeText))
                CreateInfoSection(card.transform, "KẾT QUẢ GIẢI MẬT MÃ", outcomeText, "BG_CaseSummary");
        }

        string deadCharacterId = completed ? CaseSessionData.GetDeadCharacterAfterCase(caseNumber) : null;
        bool hasDeathEvent = !string.IsNullOrWhiteSpace(deadCharacterId) && GameSessionData.IsCharacterDead(chapterId, deadCharacterId);
        if (hasDeathEvent)
            CreateInfoSection(card.transform, "SỰ KIỆN SAU VỤ ÁN", GetCharacterDisplayName(deadCharacterId) + " đã bị sát hại.", "BG_DeathEvent");
    }

    private void CreateEvidenceSection(Transform parent, string heading, List<CollectedEvidenceInfo> evidenceList, string category)
    {
        GameObject section = CreateSection(parent, "RuntimeTimeline_" + (category.Contains("ĐẶC BIỆT") ? "SpecialEvidence" : "CorrectEvidence"), "BG_EvidenceSection");
        AddText(section.transform, heading, 14f, FontStyles.Bold, AccentGold);

        foreach (CollectedEvidenceInfo evidence in evidenceList)
        {
            if (evidence == null) continue;
            GameObject row = CreateRow(section.transform, "RuntimeTimeline_Evidence_" + evidence.evidenceId, "BG_EvidenceItem", 136f);
            Sprite sprite = evidence.evidenceImage != null ? evidence.evidenceImage : EvidenceSpawner.FindSprite(evidence.evidenceId, evidence.imageResourcePath);
            CreateThumbnail(row.transform, sprite);

            GameObject textColumn = CreateVerticalContainer(row.transform, "EvidenceText", null, 0f);
            AddText(textColumn.transform, evidence.evidenceName, 15f, FontStyles.Bold, new Color(0.25f, 0.12f, 0.06f));
            AddText(textColumn.transform, category, 11.5f, FontStyles.Bold, SuccessGreen);
            AddText(textColumn.transform, evidence.description, 12.5f, FontStyles.Normal, MutedText);
        }
    }

    private void CreateStatementSection(Transform parent, List<TimelineStatementChangeSaveData> changes)
    {
        GameObject section = CreateSection(parent, "RuntimeTimeline_StatementChanges", "BG_StatementSection");
        AddText(section.transform, "LỜI KHAI ĐÃ THAY ĐỔI SAU KHI ĐỐI CHIẾU", 14f, FontStyles.Bold, AccentGold);

        foreach (TimelineStatementChangeSaveData change in changes)
        {
            if (change == null) continue;
            GameObject item = CreateVerticalContainer(section.transform, "RuntimeTimeline_Statement_" + change.characterId, "BG_StatementItem", -1f);
            AddText(item.transform, GetCharacterDisplayName(change.characterId), 15f, FontStyles.Bold, new Color(0.25f, 0.12f, 0.06f));
            if (!string.IsNullOrWhiteSpace(change.question))
                AddText(item.transform, "CÂU HỎI: " + change.question, 12f, FontStyles.Normal, MutedText);
            CreateInfoSection(item.transform, "LỜI KHAI BAN ĐẦU", change.previousAnswer, "BG_PreviousAnswer");
            CreateInfoSection(item.transform, "LỜI KHAI SAU KHI THAY ĐỔI", change.updatedAnswer, "BG_UpdatedAnswer");
        }
    }

    private void CreateInfoSection(Transform parent, string heading, string body, string backgroundKey)
    {
        if (string.IsNullOrWhiteSpace(body)) return;
        Color tint = backgroundKey == "BG_PreviousAnswer" ? PreviousAnswerBackground :
            (backgroundKey == "BG_UpdatedAnswer" ? UpdatedAnswerBackground : SectionBackground);
        GameObject panel = CreateVerticalContainer(parent, "RuntimeTimeline_InfoSection", backgroundKey, -1f, tint);
        AddText(panel.transform, heading, 12.5f, FontStyles.Bold, AccentGold);
        AddText(panel.transform, body, 14f, FontStyles.Normal, new Color(0.25f, 0.12f, 0.06f));
    }

    private GameObject CreateCard(string objectName, string backgroundKey, Color fallbackColor, float preferredHeight)
    {
        GameObject card = CreateVerticalContainer(timelineContent, objectName, backgroundKey, preferredHeight, fallbackColor);
        Outline edge = card.AddComponent<Outline>();
        edge.effectColor = new Color(0.58f, 0.36f, 0.15f, 0.70f);
        edge.effectDistance = new Vector2(2f, -2f);
        return card;
    }

    private GameObject CreateSection(Transform parent, string objectName, string backgroundKey)
    {
        return CreateVerticalContainer(parent, objectName, backgroundKey, -1f, SectionBackground);
    }

    private GameObject CreateVerticalContainer(Transform parent, string objectName, string backgroundKey, float preferredHeight, Color? fallbackColor = null)
    {
        // Content_Timeline giữ ContentSizeFitter. Các card con do LayoutGroup của cha tính chiều cao.
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one;

        Image image = go.GetComponent<Image>();
        image.color = string.IsNullOrEmpty(backgroundKey) ? Color.clear : (fallbackColor ?? EvidenceBackground);
        image.raycastTarget = false;
        ApplyBackgroundSprite(image, backgroundKey);

        VerticalLayoutGroup layout = go.GetComponent<VerticalLayoutGroup>();
        layout.padding = string.IsNullOrEmpty(backgroundKey)
            ? new RectOffset(0, 0, 0, 0) : new RectOffset(24, 24, 20, 20);
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        LayoutElement element = go.GetComponent<LayoutElement>();
        element.flexibleWidth = 1f;
        if (string.IsNullOrEmpty(backgroundKey))
        {
            element.minWidth = 0f;
            element.preferredWidth = 0f;
        }
        if (preferredHeight > 0f)
            element.minHeight = preferredHeight;

        spawnedObjects.Add(go);
        return go;
    }

    private GameObject CreateRow(Transform parent, string objectName, string backgroundKey, float preferredHeight)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = EvidenceBackground;
        image.raycastTarget = false;
        ApplyBackgroundSprite(image, backgroundKey);

        HorizontalLayoutGroup layout = go.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 12, 12);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        LayoutElement element = go.GetComponent<LayoutElement>();
        element.minHeight = preferredHeight;
        element.flexibleWidth = 1f;
        spawnedObjects.Add(go);
        return go;
    }

    private void CreateThumbnail(Transform parent, Sprite sprite)
    {
        GameObject go = new GameObject("Image_Evidence", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.color = sprite != null ? Color.white : new Color(0.28f, 0.31f, 0.36f, 1f);
        image.raycastTarget = false;

        LayoutElement element = go.GetComponent<LayoutElement>();
        element.minWidth = 112f;
        element.preferredWidth = 112f;
        element.minHeight = 112f;
        element.preferredHeight = 112f;
        element.flexibleWidth = 0f;
        element.flexibleHeight = 0f;
    }

    private void CreateProgressBar(Transform parent, float progress)
    {
        GameObject background = new GameObject("ProgressBar_Background", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        background.transform.SetParent(parent, false);
        Image bgImage = background.GetComponent<Image>();
        bgImage.color = new Color(0.73f, 0.60f, 0.42f, 1f);
        bgImage.raycastTarget = false;
        LayoutElement bgLayout = background.GetComponent<LayoutElement>();
        bgLayout.minHeight = 16f;
        bgLayout.preferredHeight = 16f;
        bgLayout.flexibleWidth = 1f;

        GameObject fill = new GameObject("ProgressBar_Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(background.transform, false);
        RectTransform fillRect = fill.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImage = fill.GetComponent<Image>();
        fillImage.color = SuccessGreen;
        fillImage.type = Image.Type.Simple;
        fillImage.raycastTarget = false;
    }

    private TMP_Text AddText(Transform parent, string value, float fontSize, FontStyles style, Color color)
    {
        GameObject go = new GameObject("RuntimeText_" + parent.childCount, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = value ?? string.Empty;
        text.font = timelineTitleText != null && timelineTitleText.font != null ? timelineTitleText.font : TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize * 2f;
        text.lineSpacing = style == FontStyles.Normal ? 5f : 1f;
        text.paragraphSpacing = 5f;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.margin = new Vector4(0f, 0f, 0f, 0f);
        return text;
    }

    private void ApplyBackgroundSprite(Image image, string backgroundKey)
    {
        if (image == null || string.IsNullOrWhiteSpace(backgroundKey)) return;
        Sprite sprite = Resources.Load<Sprite>(BackgroundResourcesFolder + backgroundKey);
        if (sprite == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
    }

    private MainStoryCaseData FindCaseData(MainStoryData storyData, int caseNumber)
    {
        if (storyData == null) return null;
        MainStoryCaseData common = storyData.commonCases != null
            ? storyData.commonCases.Find(x => x != null && x.caseNumber == caseNumber)
            : null;
        if (common != null) return common;

        MainStoryBranchData selectedBranch = storyData.branches != null
            ? storyData.branches.Find(x => x != null && string.Equals(x.branchId, CaseSessionData.SelectedBranchId, StringComparison.OrdinalIgnoreCase))
            : null;
        return selectedBranch != null && selectedBranch.cases != null
            ? selectedBranch.cases.Find(x => x != null && x.caseNumber == caseNumber)
            : null;
    }

    private void GetImportantEvidence(int chapterId, int caseNumber, ChapterDefinition config,
        List<CollectedEvidenceInfo> correctEvidence, List<CollectedEvidenceInfo> specialEvidence)
    {
        if (config == null || correctEvidence == null || specialEvidence == null) return;
        string resourcePath = config.GetInvestigationResourcePath(caseNumber, CaseSessionData.SelectedBranchId);
        TextAsset json = string.IsNullOrWhiteSpace(resourcePath) ? null : Resources.Load<TextAsset>(resourcePath);
        if (json == null)
        {
            Debug.LogWarning("[TIMELINE] Không tìm thấy dữ liệu hiện trường: " + resourcePath);
            return;
        }
        ChapterData chapter = JsonUtility.FromJson<ChapterData>(json.text);
        ChapterDataLoader.NormalizeSessionEvidence(chapterId, caseNumber, chapter);
        if (chapter == null || chapter.branches == null) return;
        CaseBranchData branch = chapter.branches.Find(x => x != null &&
            string.Equals(x.branchId, CaseSessionData.SelectedBranchId, StringComparison.OrdinalIgnoreCase));
        if (branch == null) return;

        List<CollectedEvidenceInfo> collected = GameSessionData.GetCollectedEvidence(caseNumber);
        foreach (CollectedEvidenceInfo evidence in collected)
        {
            if (evidence == null || string.IsNullOrWhiteSpace(evidence.evidenceId)) continue;
            if (string.Equals(evidence.evidenceId, branch.specialEvidenceId, StringComparison.OrdinalIgnoreCase))
            {
                specialEvidence.Add(evidence);
                continue;
            }
            bool isCorrect = branch.correctEvidence != null && branch.correctEvidence.Exists(x => x != null &&
                string.Equals(x.itemId, evidence.evidenceId, StringComparison.OrdinalIgnoreCase));
            if (isCorrect) correctEvidence.Add(evidence);
        }
        correctEvidence.Sort((a, b) => string.Compare(a.evidenceId, b.evidenceId, StringComparison.OrdinalIgnoreCase));
        specialEvidence.Sort((a, b) => string.Compare(a.evidenceId, b.evidenceId, StringComparison.OrdinalIgnoreCase));
    }

    private string GetCharacterDisplayName(string characterId)
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        return CharacterDataRepository.GetDisplayName(chapterId, characterId);
    }
}
