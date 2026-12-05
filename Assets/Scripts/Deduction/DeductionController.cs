using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Events;

/// <summary>
/// Điều khiển màn hình suy luận cuối cùng.
/// Dữ liệu nghi phạm, vật chứng, động cơ và đáp án được đọc từ Deduction JSON.
/// UI được tạo thủ công trong Scene Deduction bằng 3 TMP_Dropdown xếp dọc.
/// </summary>
public class DeductionController : MonoBehaviour
{
    [Header("Panel và kết quả")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private GameObject losePanel;
    [SerializeField] private GameObject deductionChoicesPanel;

    [Header("Ba khu vực lựa chọn (xếp dọc trong Unity)")]
    [SerializeField] private TMP_Dropdown suspectDropdown;
    [SerializeField] private TMP_Dropdown evidenceDropdown;
    [SerializeField] private TMP_Dropdown motiveDropdown;

    [Header("Hai nút phía dưới")]
    [SerializeField] private Button backButton;
    [SerializeField] private Button submitButton;

    [Header("Nút kết quả - gán trong Panel_Win / Panel_Lose")]
    [SerializeField] private Button winRetryButton;
    [SerializeField] private Button winBackToMenuButton;
    [SerializeField] private Button chapter2Button;
    [SerializeField] private Button loseRetryButton;
    [SerializeField] private Button loseBackToMenuButton;



    private TMP_Text mandatoryTimerText;
    private bool IsMandatory => GameManager.Instance != null && GameManager.Instance.IsMandatoryDeduction;
    private bool isGameOver;
    private bool deductionDataReady;
    private string deductionDataError;
    private int chapterId;
    private DeductionBranchData selectedBranchData;

    private readonly List<ChoiceOption> suspectOptions = new List<ChoiceOption>();
    private readonly List<ChoiceOption> evidenceOptions = new List<ChoiceOption>();
    private readonly List<ChoiceOption> motiveOptions = new List<ChoiceOption>();

    private sealed class ChoiceOption
    {
        public string id;
        public string label;
        public string description;
        public string imageResourcePath;
        public Sprite image;
    }

    private void Start()
    {
        isGameOver = false;
        ResolveSceneReferences();

        // Win/Lose Panel đã được chuyển sang MainStory. Deduction chỉ còn xử lý lựa chọn suy luận.
        if (deductionChoicesPanel != null) deductionChoicesPanel.SetActive(true);

        if (GameManager.Instance == null || !CaseSessionData.IsSessionStarted)
        {
            SetFeedback("Không tìm thấy phiên điều tra hợp lệ.");
            SetSubmitInteractable(false);
            Debug.LogError("[DEDUCTION] Thiếu GameManager hoặc CaseSessionData.");
            return;
        }

        chapterId = GameManager.Instance.SelectedChapter;
        LoadDeductionData();
        BuildChoiceOptions();
        ValidateLoadedAnswerOptions();
        PopulateSelectionDropdowns();
        BindDropdownEvents();
        BindFallbackButtonEvents();
        if (IsMandatory)
        {
            // Không có bất kỳ vật chứng đúng nào: kết thúc ngay.
            // Chỉ áp dụng khi đã tải được cấu hình của nhánh hiện tại.
            if (selectedBranchData != null && evidenceOptions.Count == 0)
            {
                isGameOver = true;
                SetSubmitInteractable(false);
                Debug.Log("[DEDUCTION] Suy luận bắt buộc không có vật chứng đúng. Thua game.");
                GameManager.Instance.LoseChapterOneFinal();
                return;
            }

            SetupMandatoryMode();
        }

        if (!deductionDataReady)
            SetFeedback(deductionDataError);
        else
            SetFeedback(string.Empty);

        UpdateSubmitButton();
    }

    private void SetupMandatoryMode()
    {
        if (backButton != null)
        {
            backButton.gameObject.SetActive(true);
            backButton.interactable = false;
        }
        // Existing canvas/font: no additional scene or Inspector assignment needed.
        Canvas canvas = deductionChoicesPanel != null ? deductionChoicesPanel.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) { Debug.LogError("[DEDUCTION] Không tìm thấy Canvas để hiển thị đồng hồ cuối."); return; }
        GameObject timer = new GameObject("MandatoryDeductionTimer", typeof(RectTransform), typeof(TextMeshProUGUI));
        timer.transform.SetParent(canvas.transform, false);
        timer.transform.SetAsLastSibling();
        RectTransform rect = timer.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-18f, -12f);
        rect.sizeDelta = new Vector2(360f, 52f);
        mandatoryTimerText = timer.GetComponent<TMP_Text>();
        if (suspectDropdown != null && suspectDropdown.captionText != null)
            mandatoryTimerText.font = suspectDropdown.captionText.font;
        mandatoryTimerText.fontSize = 23;
        mandatoryTimerText.alignment = TextAlignmentOptions.Right;
        mandatoryTimerText.color = new Color(1f, 0.78f, 0.28f);
        mandatoryTimerText.raycastTarget = false;
        UpdateMandatoryTimer(GameManager.Instance.RemainingTime);
        GameManager.Instance.OnTimerUpdated += UpdateMandatoryTimer;
    }

    private void UpdateMandatoryTimer(float remaining)
    {
        if (mandatoryTimerText == null) return;
        int seconds = Mathf.Max(0, Mathf.CeilToInt(remaining));
        mandatoryTimerText.text = "SUY LUẬN CUỐI  " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        if (evidenceOptions.Count == 0) mandatoryTimerText.text += "\nThiếu vật chứng đúng.";
        mandatoryTimerText.color = seconds <= 10 ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.78f, 0.28f);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnTimerUpdated -= UpdateMandatoryTimer;
    }

    private void ResolveSceneReferences()
    {
        if (winPanel == null) winPanel = FindGameObject("Panel_Win");
        if (losePanel == null) losePanel = FindGameObject("Panel_Lose");
        if (deductionChoicesPanel == null) deductionChoicesPanel = FindGameObject("Panel_SuyLuan");

        if (deductionChoicesPanel != null)
        {
            if (suspectDropdown == null)
                suspectDropdown = FindComponentInChildren<TMP_Dropdown>(deductionChoicesPanel.transform, "Dropdown_Suspect");
            if (evidenceDropdown == null)
                evidenceDropdown = FindComponentInChildren<TMP_Dropdown>(deductionChoicesPanel.transform, "Dropdown_Evidence");
            if (motiveDropdown == null)
                motiveDropdown = FindComponentInChildren<TMP_Dropdown>(deductionChoicesPanel.transform, "Dropdown_Motive");

            if (backButton == null)
                backButton = FindComponentInChildren<Button>(deductionChoicesPanel.transform, "BTN_BackToInvestigation");
            if (submitButton == null)
                submitButton = FindComponentInChildren<Button>(deductionChoicesPanel.transform, "BTN_Chot");
        }

        if (backButton == null) backButton = FindGameObject("BTN_BackToInvestigation")?.GetComponent<Button>();
        if (submitButton == null) submitButton = FindGameObject("BTN_Chot")?.GetComponent<Button>();

        if (winPanel != null)
        {
            if (winRetryButton == null) winRetryButton = FindComponentInChildren<Button>(winPanel.transform, "BTN_Retry");
            if (winBackToMenuButton == null) winBackToMenuButton = FindComponentInChildren<Button>(winPanel.transform, "BTN_BackToMenu");
            if (chapter2Button == null) chapter2Button = FindComponentInChildren<Button>(winPanel.transform, "BTN_Chapter2");
        }

        if (losePanel != null)
        {
            if (loseRetryButton == null) loseRetryButton = FindComponentInChildren<Button>(losePanel.transform, "BTN_Retry");
            if (loseBackToMenuButton == null) loseBackToMenuButton = FindComponentInChildren<Button>(losePanel.transform, "BTN_BackToMenu");
        }
    }

    private static GameObject FindGameObject(string objectName)
    {
        GameObject found = GameObject.Find(objectName);
        return found;
    }

    private static T FindComponentInChildren<T>(Transform root, string objectName) where T : Component
    {
        if (root == null) return null;
        if (string.Equals(root.name, objectName, StringComparison.Ordinal))
        {
            T component = root.GetComponent<T>();
            if (component != null) return component;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            T found = FindComponentInChildren<T>(root.GetChild(i), objectName);
            if (found != null) return found;
        }
        return null;
    }

    private void BindResultButtonEvents()
    {
        EnsureButtonHasAction(winRetryButton, RetryCurrentChapter);
        EnsureButtonHasAction(loseRetryButton, RetryCurrentChapter);
        EnsureButtonHasAction(winBackToMenuButton, BackToMainMenu);
        EnsureButtonHasAction(loseBackToMenuButton, BackToMainMenu);
        EnsureButtonHasAction(chapter2Button, StartChapter2);
    }

    private void ShowWinPanel()
    {
        isGameOver = true;
        if (deductionChoicesPanel != null) deductionChoicesPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(true);
        else Debug.LogError("[DEDUCTION] Chưa gán Win Panel trong Inspector.");
    }

    private void ShowLosePanel()
    {
        isGameOver = true;
        if (deductionChoicesPanel != null) deductionChoicesPanel.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(true);
        else Debug.LogError("[DEDUCTION] Chưa gán Lose Panel trong Inspector.");
    }

    public void RetryCurrentChapter()
    {
        if (IsMandatory) return;
        if (GameManager.Instance == null)
        {
            Debug.LogError("[DEDUCTION] Không tìm thấy GameManager để chơi lại.");
            return;
        }
        GameManager.Instance.RestartCurrentChapter();
    }

    public void BackToMainMenu()
    {
        if (IsMandatory) return;
        SceneManager.LoadScene("MainMenu");
    }

    public void StartChapter2()
    {
        if (IsMandatory) return;
        if (GameManager.Instance == null)
        {
            Debug.LogError("[DEDUCTION] Không tìm thấy GameManager để mở Chapter 2.");
            return;
        }
        GameManager.Instance.StartChapterDirect(2);
    }

    private void LoadDeductionData()
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || string.IsNullOrWhiteSpace(config.deductionResourcePath))
        {
            SetDataError("Chapter này chưa cấu hình dữ liệu suy luận cuối cùng.");
            return;
        }

        TextAsset json = Resources.Load<TextAsset>(config.deductionResourcePath);
        if (json == null)
        {
            SetDataError("Không tìm thấy Deduction JSON: " + config.deductionResourcePath);
            Debug.LogError("[DEDUCTION] Không tìm thấy Resources/" + config.deductionResourcePath + ".json");
            return;
        }

        DeductionChapterData data = JsonUtility.FromJson<DeductionChapterData>(json.text);
        if (data == null || data.chapterId != chapterId || data.branches == null || data.branches.Count != config.branchCount)
        {
            SetDataError("Deduction JSON không đúng cấu trúc hoặc số Branch không khớp ChapterConfig.");
            Debug.LogError("[DEDUCTION] JSON không hợp lệ cho Chapter " + chapterId);
            return;
        }

        HashSet<string> branchIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DeductionBranchData branch in data.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) ||
                !branchIds.Add(branch.branchId.Trim()) || !config.ContainsBranch(branch.branchId))
            {
                SetDataError("Deduction JSON có Branch ID rỗng, trùng hoặc không tồn tại trong ChapterConfig.");
                return;
            }
        }

        foreach (string expectedBranch in config.branchIds)
        {
            if (!branchIds.Contains(expectedBranch))
            {
                SetDataError("Deduction JSON thiếu Branch " + expectedBranch + ".");
                return;
            }
        }

        selectedBranchData = data.branches.Find(branch => branch != null &&
            string.Equals(branch.branchId, CaseSessionData.SelectedBranchId, StringComparison.OrdinalIgnoreCase));

        if (selectedBranchData == null)
        {
            SetDataError("Không tìm thấy cấu hình suy luận cho Branch " + CaseSessionData.SelectedBranchId + ".");
            Debug.LogError("[DEDUCTION] Thiếu Branch trong Deduction JSON: " + CaseSessionData.SelectedBranchId);
        }
    }

    private void SetDataError(string message)
    {
        deductionDataReady = false;
        deductionDataError = message;
    }

    // Chapter 1: tất cả vật chứng đúng của nhánh, theo ID phiên chơi A-D.
    // Không tính vật chứng đặc biệt hoặc vật chứng giả.
    private HashSet<string> GetAllCorrectEvidenceIds()
    {
        HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null) return result;
        string branchId = CaseSessionData.SelectedBranchId;
        for (int caseNumber = 1; caseNumber <= config.investigationCaseCount; caseNumber++)
        {
            string path = config.GetInvestigationResourcePath(caseNumber, branchId);
            TextAsset json = string.IsNullOrWhiteSpace(path) ? null : Resources.Load<TextAsset>(path);
            if (json == null)
            {
                Debug.LogError("[DEDUCTION] Không tìm thấy dữ liệu hiện trường: " + path);
                continue;
            }
            ChapterData chapter = JsonUtility.FromJson<ChapterData>(json.text);
            if (chapter == null || chapter.items == null || chapter.branches == null) continue;
            ChapterDataLoader.NormalizeSessionEvidence(chapterId, caseNumber, chapter);
            CaseBranchData branch = chapter.branches.Find(x => x != null &&
                string.Equals(x.branchId, branchId, StringComparison.OrdinalIgnoreCase));
            if (branch == null || branch.correctEvidence == null) continue;
            foreach (CorrectEvidenceData correct in branch.correctEvidence)
                if (correct != null && !string.IsNullOrWhiteSpace(correct.itemId))
                    result.Add(correct.itemId.Trim());
        }
        return result;
    }

    private void BuildChoiceOptions()
    {
        suspectOptions.Clear();
        evidenceOptions.Clear();
        motiveOptions.Clear();
        if (selectedBranchData == null) return;

        // 1. Nghi phạm: đọc Character ID từ Deduction JSON; nếu để trống, lấy toàn bộ Characters.json.
        List<string> suspectIds = selectedBranchData.suspectCharacterIds;
        if (suspectIds == null || suspectIds.Count == 0)
            suspectIds = CharacterDataRepository.GetCharacterIds(chapterId);

        HashSet<string> seenSuspects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in suspectIds)
        {
            if (string.IsNullOrWhiteSpace(id) || !seenSuspects.Add(id.Trim()))
            {
                Debug.LogError("[DEDUCTION] suspectCharacterIds có ID rỗng hoặc trùng: " + id);
                continue;
            }

            // Chỉ hiển thị nghi phạm còn sống trong phiên chơi hiện tại.
            if (GameSessionData.IsCharacterDead(chapterId, id))
            {
                Debug.Log("[DEDUCTION] Ẩn nghi phạm đã chết: " + id);
                continue;
            }

            CaseCharacterInfo character = CharacterDataRepository.Get(chapterId, id);
            if (character == null)
            {
                Debug.LogError("[DEDUCTION] Không tìm thấy nhân vật " + id + " trong Characters.json.");
                continue;
            }

            suspectOptions.Add(new ChoiceOption
            {
                id = id.Trim(),
                label = character.characterName,
                description = character.characterDescription,
                imageResourcePath = character.portraitResourcePath,
                image = CharacterDataRepository.LoadPortrait(chapterId, id)
            });
        }

        // 2. Suy luận thường: giữ danh sách xác đáng như cũ.
        // Suy luận bắt buộc: hiển thị mọi vật chứng đúng đã thu thập.
        List<CollectedEvidenceInfo> collected = GameSessionData.GetCollectedEvidence();
        HashSet<string> seenEvidence = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> correctEvidenceSet = IsMandatory
            ? GetAllCorrectEvidenceIds()
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!IsMandatory && selectedBranchData.correctEvidenceIds != null)
        {
            foreach (string correctId in selectedBranchData.correctEvidenceIds)
            {
                if (!string.IsNullOrWhiteSpace(correctId))
                    correctEvidenceSet.Add(correctId.Trim());
            }
        }

        foreach (CollectedEvidenceInfo evidence in collected)
        {
            if (evidence == null || string.IsNullOrWhiteSpace(evidence.evidenceId) ||
                !seenEvidence.Add(evidence.evidenceId.Trim()))
                continue;

            // Không đưa vật chứng nhiễu hoặc vật chứng của Branch khác vào Dropdown.
            if (!correctEvidenceSet.Contains(evidence.evidenceId.Trim()))
                continue;

            // Nếu JSON có khai báo evidenceOptionIds thì tiếp tục áp dụng giới hạn đó.
            if (!IsMandatory && selectedBranchData.evidenceOptionIds != null && selectedBranchData.evidenceOptionIds.Count > 0 &&
                !selectedBranchData.evidenceOptionIds.Exists(id =>
                    string.Equals(id, evidence.evidenceId, StringComparison.OrdinalIgnoreCase)))
                continue;

            Sprite evidenceSprite = evidence.evidenceImage != null
                ? evidence.evidenceImage
                : EvidenceSpawner.FindSprite(evidence.evidenceId, evidence.imageResourcePath);

            evidenceOptions.Add(new ChoiceOption
            {
                id = evidence.evidenceId.Trim(),
                label = string.IsNullOrWhiteSpace(evidence.evidenceName) ? evidence.evidenceId : evidence.evidenceName,
                description = evidence.description,
                imageResourcePath = evidence.imageResourcePath,
                image = evidenceSprite
            });
        }

        // 3. Động cơ: đọc hoàn toàn từ motiveOptions của Branch trong Deduction JSON.
        if (selectedBranchData.motiveOptions != null)
        {
            HashSet<string> seenMotives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DeductionMotiveOptionData motive in selectedBranchData.motiveOptions)
            {
                if (motive == null || string.IsNullOrWhiteSpace(motive.optionId) || !seenMotives.Add(motive.optionId.Trim()))
                {
                    Debug.LogError("[DEDUCTION] motiveOptions có optionId rỗng hoặc trùng.");
                    continue;
                }

                Sprite motiveSprite = string.IsNullOrWhiteSpace(motive.imageResourcePath)
                    ? null
                    : Resources.Load<Sprite>(motive.imageResourcePath.Trim());

                motiveOptions.Add(new ChoiceOption
                {
                    id = motive.optionId.Trim(),
                    label = string.IsNullOrWhiteSpace(motive.title) ? motive.optionId : motive.title,
                    description = motive.description,
                    imageResourcePath = motive.imageResourcePath,
                    image = motiveSprite
                });
            }
        }
    }

    private void ValidateLoadedAnswerOptions()
    {
        deductionDataReady = false;
        deductionDataError = string.Empty;

        if (selectedBranchData == null)
        {
            SetDataError("Chưa có cấu hình suy luận cho Branch hiện tại.");
            return;
        }

        string killerId = CaseSessionData.SelectedKillerCharacterId;
        if (string.IsNullOrWhiteSpace(killerId) ||
            !suspectOptions.Exists(option => string.Equals(option.id, killerId, StringComparison.OrdinalIgnoreCase)))
        {
            SetDataError("Danh sách nghi phạm không chứa hung thủ đã lưu của Branch này.");
            Debug.LogError("[DEDUCTION] suspectCharacterIds không chứa hung thủ " + killerId + ".");
            return;
        }

        if (evidenceOptions.Count == 0)
        {
            SetDataError(IsMandatory
                ? "Không có vật chứng đúng. Không thể quay lại điều tra trong lượt suy luận cuối."
                : "Bạn chưa thu thập vật chứng nào để đưa ra kết luận. Hãy quay lại điều tra.");
            return;
        }

        if (selectedBranchData.correctEvidenceIds == null || selectedBranchData.correctEvidenceIds.Count == 0)
        {
            SetDataError("Deduction JSON chưa cấu hình correctEvidenceIds.");
            Debug.LogError("[DEDUCTION] Chưa cấu hình correctEvidenceIds cho " + selectedBranchData.branchId + ".");
            return;
        }

        bool hasCollectedCorrectEvidence = evidenceOptions.Exists(option =>
            selectedBranchData.correctEvidenceIds.Exists(id =>
                string.Equals(id, option.id, StringComparison.OrdinalIgnoreCase)));
        // Ở lượt cuối, có vật chứng đúng là đủ để được đưa ra lựa chọn.
        // Đáp án thắng vẫn kiểm tra correctEvidenceIds trong SubmitFinalDeduction.
        if (!IsMandatory && !hasCollectedCorrectEvidence)
        {
            SetDataError("Bạn chưa thu thập được vật chứng cần thiết để chứng minh kết luận. Hãy quay lại điều tra.");
            return;
        }

        if (motiveOptions.Count == 0)
        {
            SetDataError("Chưa cấu hình danh sách động cơ trong Deduction JSON cho Branch " + selectedBranchData.branchId + ".");
            Debug.LogWarning("[DEDUCTION] motiveOptions đang trống cho " + selectedBranchData.branchId + ".");
            return;
        }

        if (selectedBranchData.correctMotiveIds == null || selectedBranchData.correctMotiveIds.Count == 0)
        {
            SetDataError("Chưa cấu hình correctMotiveIds trong Deduction JSON cho Branch " + selectedBranchData.branchId + ".");
            Debug.LogWarning("[DEDUCTION] correctMotiveIds đang trống cho " + selectedBranchData.branchId + ".");
            return;
        }

        foreach (string correctMotiveId in selectedBranchData.correctMotiveIds)
        {
            if (!motiveOptions.Exists(option => string.Equals(option.id, correctMotiveId, StringComparison.OrdinalIgnoreCase)))
            {
                SetDataError("correctMotiveIds đang tham chiếu động cơ không tồn tại: " + correctMotiveId);
                Debug.LogError("[DEDUCTION] Không tìm thấy motive option " + correctMotiveId + ".");
                return;
            }
        }

        deductionDataReady = true;
        deductionDataError = string.Empty;
    }

    private void PopulateSelectionDropdowns()
    {
        PopulateDropdown(suspectDropdown, suspectOptions, "-- Chọn nghi phạm --");
        PopulateDropdown(evidenceDropdown, evidenceOptions, "-- Chọn vật chứng --");
        PopulateDropdown(motiveDropdown, motiveOptions, "-- Chọn động cơ --");

        if (suspectDropdown == null)
            Debug.LogError("[DEDUCTION] Chưa gán TMP_Dropdown Dropdown_Suspect trong Inspector.");
        if (evidenceDropdown == null)
            Debug.LogError("[DEDUCTION] Chưa gán TMP_Dropdown Dropdown_Evidence trong Inspector.");
        if (motiveDropdown == null)
            Debug.LogError("[DEDUCTION] Chưa gán TMP_Dropdown Dropdown_Motive trong Inspector.");
    }

    private void PopulateDropdown(TMP_Dropdown dropdown, List<ChoiceOption> options, string placeholder)
    {
        if (dropdown == null) return;

        List<TMP_Dropdown.OptionData> dropdownOptions = new List<TMP_Dropdown.OptionData>
        {
            new TMP_Dropdown.OptionData(placeholder)
        };

        if (options != null)
        {
            foreach (ChoiceOption option in options)
            {
                if (option == null) continue;
                // Sprite được truyền vào OptionData nếu TMP_Dropdown có Item Image/Caption Image.
                dropdownOptions.Add(new TMP_Dropdown.OptionData(option.label, option.image, Color.white));
            }
        }

        dropdown.ClearOptions();
        dropdown.AddOptions(dropdownOptions);
        dropdown.value = 0;
        dropdown.RefreshShownValue();
        dropdown.interactable = options != null && options.Count > 0;
    }

    private void BindDropdownEvents()
    {
        if (suspectDropdown != null)
        {
            suspectDropdown.onValueChanged.RemoveListener(OnDropdownValueChanged);
            suspectDropdown.onValueChanged.AddListener(OnDropdownValueChanged);
        }
        if (evidenceDropdown != null)
        {
            evidenceDropdown.onValueChanged.RemoveListener(OnDropdownValueChanged);
            evidenceDropdown.onValueChanged.AddListener(OnDropdownValueChanged);
        }
        if (motiveDropdown != null)
        {
            motiveDropdown.onValueChanged.RemoveListener(OnDropdownValueChanged);
            motiveDropdown.onValueChanged.AddListener(OnDropdownValueChanged);
        }
    }

    private void BindFallbackButtonEvents()
    {
        // Scene hiện tại đã có OnClick cố định. Chỉ thêm listener bằng code nếu Button chưa có OnClick.
        EnsureButtonHasAction(submitButton, SubmitFinalDeduction);
        EnsureButtonHasAction(backButton, BackToInvestigation);
    }

    private static void EnsureButtonHasAction(Button button, UnityAction action)
    {
        if (button == null || action == null) return;
        if (button.onClick.GetPersistentEventCount() == 0)
        {
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }
    }

    private void OnDropdownValueChanged(int _)
    {
        if (!isGameOver)
        {
            SetFeedback(deductionDataReady ? string.Empty : deductionDataError);
            UpdateSubmitButton();
        }
    }

    private string GetSelectedId(TMP_Dropdown dropdown, List<ChoiceOption> options)
    {
        if (dropdown == null || options == null) return null;
        int index = dropdown.value - 1; // Giá trị 0 luôn là placeholder, buộc người chơi chọn thủ công.
        if (index < 0 || index >= options.Count) return null;
        return options[index].id;
    }

    private void UpdateSubmitButton()
    {
        if (submitButton == null) return;
        bool hasAllSelections =
            !string.IsNullOrWhiteSpace(GetSelectedId(suspectDropdown, suspectOptions)) &&
            !string.IsNullOrWhiteSpace(GetSelectedId(evidenceDropdown, evidenceOptions)) &&
            !string.IsNullOrWhiteSpace(GetSelectedId(motiveDropdown, motiveOptions));
        submitButton.interactable = !isGameOver && deductionDataReady && hasAllSelections;
    }

    public void SubmitFinalDeduction()
    {
        if (isGameOver) return;
        if (IsMandatory && GameManager.Instance.RemainingTime <= 0f)
        {
            isGameOver = true;
            GameManager.Instance.LoseChapterOneFinal();
            return;
        }

        if (!deductionDataReady)
        {
            SetFeedback(string.IsNullOrWhiteSpace(deductionDataError)
                ? "Dữ liệu suy luận chưa đầy đủ."
                : deductionDataError);
            return;
        }

        string suspectId = GetSelectedId(suspectDropdown, suspectOptions);
        string evidenceId = GetSelectedId(evidenceDropdown, evidenceOptions);
        string motiveId = GetSelectedId(motiveDropdown, motiveOptions);

        if (string.IsNullOrWhiteSpace(suspectId) || string.IsNullOrWhiteSpace(evidenceId) || string.IsNullOrWhiteSpace(motiveId))
        {
            SetFeedback("Hãy chọn đầy đủ nghi phạm, vật chứng chứng minh và động cơ.");
            return;
        }

        bool suspectCorrect = string.Equals(
            suspectId,
            CaseSessionData.SelectedKillerCharacterId,
            StringComparison.OrdinalIgnoreCase);

        bool evidenceCorrect = selectedBranchData.correctEvidenceIds.Exists(id =>
            string.Equals(id, evidenceId, StringComparison.OrdinalIgnoreCase));

        bool motiveCorrect = selectedBranchData.correctMotiveIds.Exists(id =>
            string.Equals(id, motiveId, StringComparison.OrdinalIgnoreCase));

        if (suspectCorrect && evidenceCorrect && motiveCorrect)
        {
            isGameOver = true;
            if (GameManager.Instance != null) GameManager.Instance.WinImmediatelyFromFinalDeduction();
            return;
        }

        // Ở các lượt thông thường, suy luận sai chỉ giảm 50% thời gian còn lại.
        // Chỉ lượt cuối sau MainStory mới kết thúc game và hiện Lose Panel.
        if (IsMandatory)
        {
            isGameOver = true;
            GameManager.Instance.LoseChapterOneFinal();
            return;
        }
        if (GameManager.Instance != null && !GameManager.Instance.IsFinalChancePending)
        {
            GameManager.Instance.ApplyWrongDeductionPenalty();
            SetFeedback("Suy luận chưa chính xác. Thời gian còn lại đã giảm một nửa. Hãy thử lại.");
            UpdateSubmitButton();
            return;
        }

        isGameOver = true;
        if (GameManager.Instance != null) GameManager.Instance.LoseImmediately();
    }

    // Giữ tương thích với OnClick cũ của BTN_Chot trong Deduction.unity.
    public void OnWrongDeductionAnswer()
    {
        SubmitFinalDeduction();
    }

    public void BackToInvestigation()
    {
        if (isGameOver || IsMandatory) return;

        if (GameManager.Instance != null)
        {
            // Màn Deduction cuối đang tạm dừng đồng hồ. Khi quay lại điều tra,
            // tiếp tục phần thời gian còn lại và ghi Save với Scene đích là Investigation.
            GameManager.Instance.ResumeTimer();
            GameManager.Instance.SaveGame("Investigation");
        }

        SceneManager.LoadScene("Investigation");
    }

    private void SetSubmitInteractable(bool interactable)
    {
        if (submitButton != null) submitButton.interactable = interactable;
    }

    private void SetFeedback(string message)
    {

        if (!string.IsNullOrWhiteSpace(message)) Debug.LogWarning("[DEDUCTION] " + message);
    }
}
