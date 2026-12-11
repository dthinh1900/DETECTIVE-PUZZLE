
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PanelQues : MonoBehaviour
{
    [Serializable]
    public class StatementRequirement
    {
        public string characterId;
        public string questionId;
        public int caseNumber;
    }

    [Serializable]
    public class QuestionInfo
    {
        public string questionText;
        public string questionId;
        public int caseNumber;
        public string branchId;
        public string requiredEvidenceId;
        public string requiredStoryKey;
        public string[] requiredEvidenceIds;
        public string[] requiredStoryKeys;
        public StatementRequirement[] requiredStatements;

        // Biến thể cách hỏi: không phải điều kiện khóa câu hỏi.
        // Khi đã hỏi một ID liên quan ở vụ trước, dùng câu tiếp nối.
        public string followUpQuestionText;
        public string[] followUpQuestionIds;

        [TextArea(2, 5)]
        public string answerText;

        [NonSerialized]
        public bool asked;
    }

    [Serializable]
    public class CharacterQuestions
    {
        public string characterId;
        public QuestionInfo[] questions;
    }

    [Serializable]
    public class InterrogateData
    {
        public CharacterQuestions[] characters;
    }

    [Header("Danh sách câu hỏi")]
    [SerializeField] private Transform questionContent;
    [SerializeField] private Button questionButtonPrefab;

    [Header("Thông tin câu hỏi")]
    [SerializeField] private TMP_Text questionCountText;
    [SerializeField] private TMP_Text answerText;

    // Questions được tải theo questionsResourcePath trong ChapterConfig.
    [Header("Cài đặt")]
    [SerializeField] private int questionLimit = 3;

    [Header("Thông báo hết lượt")]
    [SerializeField] private GameObject limitNoticePanel;
    [SerializeField] private TMP_Text limitNoticeDescription;
    [SerializeField] private Button limitNoticeCloseButton;

    private bool IsLimitNoticeOpen => limitNoticePanel != null && limitNoticePanel.activeSelf;

    private readonly ReusableUIList questionPool = new ReusableUIList();
    private InterrogateData questionData;
    // Giữ nguyên nguồn JSON để các câu chưa mở có thể xuất hiện sau lời khai.
    private InterrogateData sourceQuestionData;

    private int selectedCharacterIndex = -1;
    private int[] askedCounts;

    private bool selectedCharacterIsDead;
    private bool questionSelectionEnabled;

    // Controller đóng panel sau khi một câu hỏi thực sự được chọn.
    public event Action OnQuestionAnswered;

    public void SetQuestionSelectionEnabled(bool enabled)
    {
        questionSelectionEnabled = enabled;
    }

    public bool HasSelectedCharacter =>
        selectedCharacterIndex >= 0;

    // Khởi tạo dữ liệu câu hỏi
    public void Initialize()
    {
        InitializeLimitNotice();
        LoadQuestionData();
    }

    // Đọc JSON câu hỏi
    private void LoadQuestionData()
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null) return;
        questionLimit = Mathf.Max(1, config.questionsPerCharacterLimit);

        TextAsset selectedQuestionJson = string.IsNullOrWhiteSpace(config.questionsResourcePath)
            ? null
            : GameResourceCache.Load<TextAsset>(config.questionsResourcePath);
        if (selectedQuestionJson == null)
        {
            Debug.LogError("[PANEL QUES] Không tìm thấy Questions JSON cho Chapter " + chapterId);
            return;
        }

        questionData = GameResourceCache.ReadOnlyJson<InterrogateData>(selectedQuestionJson);

        if (questionData == null ||
            questionData.characters == null)
        {
            Debug.LogError("[PANEL QUES] JSON câu hỏi không hợp lệ!");
            return;
        }

        HashSet<string> questionCharacterIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CharacterQuestions character in questionData.characters)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.characterId) ||
                !questionCharacterIds.Add(character.characterId.Trim()))
            {
                Debug.LogError("[PANEL QUES] Questions.json có characterId rỗng hoặc trùng.");
                questionData = null;
                return;
            }
        }

        List<string> configuredCharacterIds = CharacterDataRepository.GetCharacterIds(chapterId);
        if (configuredCharacterIds.Count == 0 || configuredCharacterIds.Count != questionCharacterIds.Count)
        {
            Debug.LogError("[PANEL QUES] Số nhân vật trong Questions.json không khớp Characters.json của Chapter " + chapterId + ".");
            questionData = null;
            return;
        }
        foreach (string characterId in configuredCharacterIds)
        {
            if (!questionCharacterIds.Contains(characterId))
            {
                Debug.LogError("[PANEL QUES] Thiếu câu hỏi cho Character ID " + characterId + ".");
                questionData = null;
                return;
            }
        }

        sourceQuestionData = questionData;
        RefreshAvailableQuestions();

        Debug.Log("[PANEL QUES] Đã tải dữ liệu " + questionData.characters.Length + " nhân vật.");
    }

    // Tạo lại danh sách từ dữ liệu gốc + trạng thái phiên chơi, không sửa nguồn.
    private void RefreshAvailableQuestions()
    {
        if (sourceQuestionData == null || GameManager.Instance == null) return;
        int chapterId = GameManager.Instance.SelectedChapter;
        int currentCase = CaseSessionData.CurrentCaseNumber;
        var evidence = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Chỉ vật chứng đúng (gồm xác đáng) và đặc biệt đã thu thập mới mở câu hỏi.
        // Dùng đúng Branch và loại vật chứng sau khi chuẩn hóa theo thứ tự vụ án.
        // Giữ khả năng đối chiếu vật chứng ở các vụ trước cho cả hai chương.
        ChapterDefinition config = ChapterDefinition.Load(chapterId);
        for (int n = 1; n <= currentCase; n++)
        {
            List<string> collected = GameSessionData.GetCollectedEvidenceIds(n);
            if (collected.Count == 0) continue;
            HashSet<string> eligible = GetQuestionEvidenceIds(config, n);
            foreach (string id in collected)
                if (eligible.Contains(id)) evidence.Add(id);
        }
        var stories = new HashSet<string>(GameSessionData.GetCompletedStoryKeys(), StringComparer.OrdinalIgnoreCase);
        questionData = new InterrogateData { characters = new CharacterQuestions[sourceQuestionData.characters.Length] };
        askedCounts = new int[questionData.characters.Length];

        // Khôi phục câu hỏi đã hỏi và ghép các câu hỏi mới do Story bổ sung.
        // Việc ghép chỉ diễn ra trong bộ nhớ runtime; Questions.json không bị sửa.
        for (int characterIndex = 0; characterIndex < questionData.characters.Length; characterIndex++)
        {
            CharacterQuestions source = sourceQuestionData.characters[characterIndex];
            if (source == null) continue;
            CharacterQuestions character = new CharacterQuestions { characterId = source.characterId };
            questionData.characters[characterIndex] = character;
            var history = GameSessionData.GetOriginalStatements(chapterId, character.characterId);
            var visible = new List<QuestionInfo>();
            foreach (StatementInfo old in history)
            {
                visible.Add(new QuestionInfo { questionText = old.question, questionId = old.questionId,
                    answerText = old.answer, caseNumber = old.caseNumber, asked = true });
                if (old.caseNumber == currentCase) askedCounts[characterIndex]++;
            }
            if (!GameSessionData.IsCharacterDead(chapterId, character.characterId))
            {
                foreach (QuestionInfo q in source.questions ?? new QuestionInfo[0])
                {
                    if (q == null || (q.caseNumber > 0 && q.caseNumber != currentCase) ||
                        (!string.IsNullOrEmpty(q.branchId) && q.branchId != CaseSessionData.SelectedBranchId)) continue;
                    if (!RequirementsMet(q, chapterId, currentCase, evidence, stories)) continue;
                    string displayQuestion = ResolveQuestionText(q, currentCase, history);
                    if (chapterId == 1 && string.Equals(character.characterId, "GIANG", StringComparison.OrdinalIgnoreCase))
                        displayQuestion = AddressGiang(displayQuestion);
                    if (visible.Exists(x =>
                        (x.caseNumber == currentCase && !string.IsNullOrEmpty(q.questionId) && string.Equals(x.questionId, q.questionId, StringComparison.OrdinalIgnoreCase)) ||
                        ((x.caseNumber == currentCase) && string.Equals(x.questionText?.Trim(), displayQuestion?.Trim(), StringComparison.OrdinalIgnoreCase)))) continue;
                    // Không dùng chung instance với nguồn JSON: asked/answer có thể thay đổi.
                    visible.Add(new QuestionInfo { questionId = q.questionId, questionText = displayQuestion,
                        answerText = q.answerText, caseNumber = q.caseNumber, branchId = q.branchId });
                }
                foreach (StatementInfo update in GameSessionData.GetStoryStatementOverrides(chapterId, character.characterId))
                {
                    if (update.caseNumber != currentCase) continue;
                    if (!visible.Exists(x => (x.caseNumber == currentCase) && string.Equals(x.questionText, update.question, StringComparison.OrdinalIgnoreCase)))
                        visible.Add(new QuestionInfo { questionText = update.question, answerText = update.answer, caseNumber = currentCase });
                }
            }
            character.questions = visible.ToArray();
        }

    }

    // Không dựa vào hậu tố ID, không sửa dữ liệu Case đang chơi hoặc Save.
    private static HashSet<string> GetQuestionEvidenceIds(ChapterDefinition config, int caseNumber)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (config == null || !CaseSessionData.IsSessionStarted ||
            string.IsNullOrWhiteSpace(CaseSessionData.SelectedBranchId)) return ids;

        CaseBranchData branch;
        if (caseNumber == CaseSessionData.CurrentCaseNumber)
        {
            branch = CaseSessionData.CurrentBranch;
        }
        else
        {
            string path = config.GetInvestigationResourcePath(caseNumber, CaseSessionData.SelectedBranchId);
            if (string.IsNullOrWhiteSpace(path)) return ids;
            TextAsset json = GameResourceCache.Load<TextAsset>(path);
            if (json == null) return ids;
            // Tạo instance riêng: NormalizeSessionEvidence thay đổi ID trong dữ liệu.
            ChapterData data = JsonUtility.FromJson<ChapterData>(json.text);
            if (data == null || data.items == null || data.branches == null) return ids;
            ChapterDataLoader.NormalizeSessionEvidence(config.chapterId, caseNumber, data);
            branch = data.branches.Find(b => b != null && string.Equals(
                b.branchId, CaseSessionData.SelectedBranchId, StringComparison.OrdinalIgnoreCase));
        }
        if (branch == null) return ids;
        if (branch.correctEvidence != null)
            foreach (CorrectEvidenceData item in branch.correctEvidence)
                if (item != null && !string.IsNullOrWhiteSpace(item.itemId)) ids.Add(item.itemId);
        if (!string.IsNullOrWhiteSpace(branch.specialEvidenceId)) ids.Add(branch.specialEvidenceId);
        return ids;
    }

    private static string AddressGiang(string question)
    {
        if (string.IsNullOrEmpty(question)) return question;
        // Không thay "cậu ấy" (đang chỉ người khác). Chỉ đổi cách gọi trực tiếp.
        return System.Text.RegularExpressions.Regex.Replace(question, @"\b[Cc]ậu\b(?!\s+ấy\b)",
            m => char.IsUpper(m.Value[0]) ? "Chị" : "chị");
    }

    private string ResolveQuestionText(QuestionInfo q, int currentCase, List<StatementInfo> history)
    {
        if (string.IsNullOrWhiteSpace(q.followUpQuestionText) || q.followUpQuestionIds == null || history == null)
            return q.questionText;

        foreach (string priorId in q.followUpQuestionIds)
        {
            if (string.IsNullOrWhiteSpace(priorId)) continue;
            if (history.Exists(s => s.caseNumber > 0 && s.caseNumber < currentCase &&
                string.Equals(s.questionId, priorId, StringComparison.OrdinalIgnoreCase)))
                return q.followUpQuestionText;
        }
        return q.questionText;
    }

    private bool RequirementsMet(QuestionInfo q, int chapterId, int currentCase,
        HashSet<string> evidence, HashSet<string> stories)
    {
        if (!string.IsNullOrEmpty(q.requiredEvidenceId) && !evidence.Contains(q.requiredEvidenceId)) return false;
        if (!string.IsNullOrEmpty(q.requiredStoryKey) && !stories.Contains(q.requiredStoryKey)) return false;
        if (q.requiredEvidenceIds != null)
            foreach (string id in q.requiredEvidenceIds)
                if (string.IsNullOrWhiteSpace(id) || !evidence.Contains(id)) return false;
        if (q.requiredStoryKeys != null)
            foreach (string key in q.requiredStoryKeys)
                if (string.IsNullOrWhiteSpace(key) || !stories.Contains(key)) return false;
        if (q.requiredStatements != null)
            foreach (StatementRequirement req in q.requiredStatements)
            {
                if (req == null || string.IsNullOrWhiteSpace(req.characterId) ||
                    string.IsNullOrWhiteSpace(req.questionId) || req.caseNumber < 1 || req.caseNumber > currentCase)
                    return false;
                // Chỉ tính lời khai thực sự đã hỏi, không tính lời khai do Story tự bổ sung.
                // Chapter/nhân vật/vụ/ID được lưu sẵn trong Save. ID theo nhánh được kiểm tra bởi validator.
                bool heard = GameSessionData.GetOriginalStatements(chapterId, req.characterId).Exists(s =>
                    s.caseNumber == req.caseNumber &&
                    string.Equals(s.questionId, req.questionId, StringComparison.OrdinalIgnoreCase));
                if (!heard) return false;
            }
        return true;
    }

    // Cập nhật nội dung AnsewText
    public void SetAnswerText(string message)
    {
        if (answerText != null)
        {
            answerText.text = message;
        }
        else
        {
            Debug.LogWarning(
                "[PANEL QUES] Chưa gán Answer Text trong Inspector!"
            );
        }
    }

    // Nhận nhân vật được chọn từ Controller
    public void SelectCharacter(string characterId, bool isDead)
    {
        if (questionData == null ||
            questionData.characters == null)
        {
            Debug.LogError("[PANEL QUES] Chưa tải dữ liệu câu hỏi!");
            selectedCharacterIndex = -1;
            return;
        }

        RefreshAvailableQuestions();
        selectedCharacterIndex = -1;
        selectedCharacterIsDead = isDead;

        for (int i = 0; i < questionData.characters.Length; i++)
        {
            if (questionData.characters[i] != null &&
                questionData.characters[i].characterId == characterId)
            {
                selectedCharacterIndex = i;
                break;
            }
        }

        if (selectedCharacterIndex == -1)
        {
            ClearQuestionList();

            if (questionCountText != null)
                questionCountText.text = "";

            Debug.LogWarning(
                "[PANEL QUES] Không tìm thấy câu hỏi cho: " +
                characterId
            );
            return;
        }

        GenerateQuestions();
        UpdateQuestionCount();

        Debug.Log(
            "[PANEL QUES] Đã chọn nhân vật: " + characterId
        );
    }

    // Xóa danh sách câu hỏi trên giao diện
    private void ClearQuestionList()
    {
        if (questionContent == null)
            return;

        questionPool.Clear(questionContent);
    }

    // Tạo danh sách câu hỏi
    private void GenerateQuestions()
    {
        if (questionContent == null ||
            questionButtonPrefab == null)
        {
            Debug.LogError(
                "[PANEL QUES] Chưa gán QuestionContent hoặc Prefab!"
            );
            return;
        }

        ClearQuestionList();

        if (questionData == null ||
            selectedCharacterIndex < 0)
            return;

        QuestionInfo[] questions =
            questionData.characters[selectedCharacterIndex].questions;

        if (questions == null)
            return;

        for (int i = 0; i < questions.Length; i++)
        {
            int questionIndex = i;
            int characterIndex = selectedCharacterIndex;

            QuestionInfo question = questions[i];

            if (question == null)
                continue;

            Button button = questionPool.Rent(questionButtonPrefab.gameObject, questionContent).GetComponent<Button>();
            button.colors = questionButtonPrefab.colors;

            TMP_Text buttonText =
                button.GetComponentInChildren<TMP_Text>(true);

            if (buttonText != null)
            {
                bool previousCase = GameManager.Instance != null &&
                    question.asked && question.caseNumber > 0 && question.caseNumber < CaseSessionData.CurrentCaseNumber;
                string prefix = previousCase ? "[Vụ " + question.caseNumber + "] " : "";
                string suffix = question.asked ? " (Đã hỏi)" : "";
                string label = question.questionText ?? string.Empty;
                {
                    int limit = 65 - prefix.Length - suffix.Length;
                    if (label.Length > limit)
                    {
                        int cut = label.LastIndexOf(' ', limit - 1);
                        if (cut < limit / 2) cut = limit - 1;
                        label = label.Substring(0, cut).TrimEnd() + "…";
                    }
                }
                buttonText.text = prefix + label + suffix;
            }

            // Nhân vật đã chết:
            // Chỉ câu hỏi từng được hỏi mới có thể bấm.
            bool canAsk =
                question.asked ||
                (!selectedCharacterIsDead &&
                 askedCounts[characterIndex] < questionLimit);

            // Hết lượt: nút vẫn có thể bấm để hiện thông báo nhưng giữ màu xám.
            // Nhân vật đã tử vong vẫn khóa câu hỏi mới như trước.
            button.interactable = question.asked || !selectedCharacterIsDead;

            if (!canAsk)
            {
                ColorBlock colors = button.colors;

                colors.normalColor = Color.gray;
                colors.highlightedColor = Color.gray;
                colors.selectedColor = Color.gray;
                colors.pressedColor = Color.gray;
                colors.disabledColor = Color.gray;

                button.colors = colors;
            }

            button.onClick.RemoveAllListeners();

            button.onClick.AddListener(() =>
            {
                AskQuestion(characterIndex, questionIndex);
            });
            button.gameObject.SetActive(true);
        }
    }

    // Xử lý khi chọn câu hỏi
    private void AskQuestion(
        int characterIndex,
        int questionIndex)
    {
        if (IsLimitNoticeOpen || SceneTransitionManager.IsBusy ||
            !questionSelectionEnabled || questionData == null ||
            characterIndex < 0 ||
            characterIndex >= questionData.characters.Length || characterIndex != selectedCharacterIndex)
            return;

        QuestionInfo[] questions =
            questionData.characters[characterIndex].questions;

        if (questions == null ||
            questionIndex < 0 ||
            questionIndex >= questions.Length)
            return;

        QuestionInfo question = questions[questionIndex];

        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0;

        // Nếu đã hỏi: hiển thị đúng bản ghi người chơi từng nghe.
        if (question.asked)
        {
            question.asked = true;
            SetAnswerText(question.answerText);
            OnQuestionAnswered?.Invoke();
            return;
        }

        // Nhân vật đã mất: không được hỏi câu mới
        if (selectedCharacterIsDead || GameSessionData.IsCharacterDead(chapterId, questionData.characters[characterIndex].characterId))
            return;

        // Đã hết lượt hỏi mới
        if (askedCounts[characterIndex] >= questionLimit)
        {
            ShowLimitNotice("Bạn đã hết lượt thẩm vấn nhân vật này trong vụ án hiện tại.\n" +
                "Mỗi nghi phạm chỉ được hỏi tối đa " + questionLimit + " câu hỏi mới.");
            return;
        }

        if (GameManager.Instance == null)
        {
            Debug.LogError("[PANEL QUES] Không tìm thấy GameManager!");
            return;
        }

        // Đánh dấu đã hỏi và lưu trạng thái vào SaveData.
        question.asked = true;
        askedCounts[characterIndex]++;

        string characterId = questionData.characters[characterIndex].characterId;
        // AddStatement lưu trạng thái và nội dung cùng nhau.

        string effectiveAnswer = GameSessionData.GetEffectiveStatementAnswer(
            chapterId, characterId, question.questionText, question.answerText, question.questionId
        );

        // Lưu đúng câu trả lời người chơi thực sự nhìn thấy.
        GameSessionData.AddStatement(
            chapterId,
            characterId,
            question.questionText,
            effectiveAnswer, question.questionId
        );
        question.answerText = effectiveAnswer;

        Debug.Log(
            "[THẨM VẤN] Đã lưu: " +
            characterId +
            " | " + question.questionText
        );

        SetAnswerText(effectiveAnswer);

        // Mở ngay câu hỏi tiếp nối trên cùng màn hình, cả nhân vật khác khi được chọn.
        RefreshAvailableQuestions();
        GenerateQuestions();
        UpdateQuestionCount();
        OnQuestionAnswered?.Invoke();
    }

    // Cập nhật số câu đã hỏi
    private void UpdateQuestionCount()
    {
        if (questionCountText == null ||
            askedCounts == null ||
            selectedCharacterIndex < 0 ||
            selectedCharacterIndex >= askedCounts.Length)
            return;

        questionCountText.text =
            "Đã hỏi: " +
            askedCounts[selectedCharacterIndex] +
            "/" +
            questionLimit;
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
