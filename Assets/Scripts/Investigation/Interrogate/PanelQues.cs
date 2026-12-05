
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PanelQues : MonoBehaviour
{
    [Serializable]
    public class QuestionInfo
    {
        public string questionText;
        public string questionId;
        public int caseNumber;
        public string branchId;
        public string requiredEvidenceId;
        public string requiredStoryKey;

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

    private InterrogateData questionData;

    private int selectedCharacterIndex = -1;
    private int[] askedCounts;

    private bool selectedCharacterIsDead;

    public bool HasSelectedCharacter =>
        selectedCharacterIndex >= 0;

    // Khởi tạo dữ liệu câu hỏi
    public void Initialize()
    {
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
            : Resources.Load<TextAsset>(config.questionsResourcePath);
        if (selectedQuestionJson == null)
        {
            Debug.LogError("[PANEL QUES] Không tìm thấy Questions JSON cho Chapter " + chapterId);
            return;
        }

        questionData = JsonUtility.FromJson<InterrogateData>(selectedQuestionJson.text);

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

        askedCounts = new int[questionData.characters.Length];

        // Khôi phục câu hỏi đã hỏi và ghép các câu hỏi mới do Story bổ sung.
        // Việc ghép chỉ diễn ra trong bộ nhớ runtime; Questions.json không bị sửa.
        for (int characterIndex = 0; characterIndex < questionData.characters.Length; characterIndex++)
        {
            CharacterQuestions character = questionData.characters[characterIndex];
            if (character == null) continue;

            if (character.questions == null)
                character.questions = new QuestionInfo[0];

            int currentCase = CaseSessionData.CurrentCaseNumber;
            var history = GameSessionData.GetOriginalStatements(chapterId, character.characterId);
            var visible = new List<QuestionInfo>();
            foreach (StatementInfo old in history)
            {
                visible.Add(new QuestionInfo { questionText = old.question, questionId = old.questionId,
                    answerText = old.answer, caseNumber = old.caseNumber, asked = true });
                if (chapterId != 1 || old.caseNumber == currentCase) askedCounts[characterIndex]++;
            }
            if (!GameSessionData.IsCharacterDead(chapterId, character.characterId))
            {
                foreach (QuestionInfo q in character.questions)
                {
                    if (q == null || (q.caseNumber > 0 && q.caseNumber != currentCase) ||
                        (!string.IsNullOrEmpty(q.branchId) && q.branchId != CaseSessionData.SelectedBranchId)) continue;
                    if (!string.IsNullOrEmpty(q.requiredEvidenceId) && !GameSessionData.GetCollectedEvidenceIds(currentCase).Contains(q.requiredEvidenceId)) continue;
                    if (!string.IsNullOrEmpty(q.requiredStoryKey) && !GameSessionData.GetCompletedStoryKeys().Contains(q.requiredStoryKey)) continue;
                    if (visible.Exists(x => !string.IsNullOrEmpty(q.questionId) ? string.Equals(x.questionId, q.questionId, StringComparison.OrdinalIgnoreCase) : (chapterId != 1 || x.caseNumber == currentCase) && string.Equals(x.questionText, q.questionText, StringComparison.OrdinalIgnoreCase))) continue;
                    visible.Add(q);
                }
                foreach (StatementInfo update in GameSessionData.GetStoryStatementOverrides(chapterId, character.characterId))
                {
                    if (chapterId == 1 && update.caseNumber != currentCase) continue;
                    if (!visible.Exists(x => (chapterId != 1 || x.caseNumber == currentCase) && string.Equals(x.questionText, update.question, StringComparison.OrdinalIgnoreCase)))
                        visible.Add(new QuestionInfo { questionText = update.question, answerText = update.answer, caseNumber = currentCase });
                }
            }
            character.questions = visible.ToArray();
        }

        Debug.Log(
            "[PANEL QUES] Đã tải dữ liệu " +
            questionData.characters.Length +
            " nhân vật."
        );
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

        foreach (Transform child in questionContent)
        {
            Destroy(child.gameObject);
        }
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

            Button button = Instantiate(
                questionButtonPrefab,
                questionContent
            );

            TMP_Text buttonText =
                button.GetComponentInChildren<TMP_Text>(true);

            if (buttonText != null)
                buttonText.text = question.questionText + (question.asked ? " (Đã hỏi)" : "");

            // Nhân vật đã chết:
            // Chỉ câu hỏi từng được hỏi mới có thể bấm.
            bool canAsk =
                question.asked ||
                (!selectedCharacterIsDead &&
                 askedCounts[characterIndex] < questionLimit);

            button.interactable = canAsk;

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
        }
    }

    // Xử lý khi chọn câu hỏi
    private void AskQuestion(
        int characterIndex,
        int questionIndex)
    {
        if (questionData == null ||
            characterIndex < 0 ||
            characterIndex >= questionData.characters.Length)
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
            return;
        }

        // Nhân vật đã mất: không được hỏi câu mới
        if (selectedCharacterIsDead || GameSessionData.IsCharacterDead(chapterId, questionData.characters[characterIndex].characterId))
            return;

        // Đã hết lượt hỏi mới
        if (askedCounts[characterIndex] >= questionLimit)
            return;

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

        GenerateQuestions();
        UpdateQuestionCount();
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
}
