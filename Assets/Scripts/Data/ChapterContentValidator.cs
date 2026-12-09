using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kiểm tra liên kết dữ liệu giữa các JSON của một Chapter trước khi bắt đầu phiên chơi.
/// Các nội dung đáp án suy luận chưa được người viết cấu hình chỉ cảnh báo,
/// không chặn điều tra thường hoặc con đường thắng bằng Cipher.
/// </summary>
public static class ChapterContentValidator
{
    [Serializable] private class QuestionRoot { public QuestionCharacter[] characters; }
    [Serializable] private class QuestionCharacter { public string characterId; public QuestionEntry[] questions; }
    [Serializable] private class QuestionEntry { public string questionText; public string answerText; public string questionId; public int caseNumber; public string branchId; public PanelQues.StatementRequirement[] requiredStatements; }
    [Serializable] private class IntroRoot { public IntroLine[] dialogues; }
    [Serializable] private class IntroLine { public string speaker; public string speakerCharacterId; public string text; }
    [Serializable] private class IntroSummaryRoot { public string chapterName; public string summary; }
    [Serializable] private class StoryRoot { public StoryBranch[] branches; }
    [Serializable] private class StoryBranch { public string branchId; public StoryEntry[] stories; }
    [Serializable]
    private class StoryEntry
    {
        public int caseNumber;
        public string storyId;
        public string storyType;
        public string requiredEvidenceId;
        public string[] candidateEvidenceIds;
        public int requiredEvidenceCount;
        public StoryStatementUpdate[] statementUpdates;
        public StoryDialogue[] dialogues;
    }
    [Serializable] private class StoryStatementUpdate { public string characterId; public string question; public string answer; }
    [Serializable] private class StoryDialogue { public string speakerCharacterId; }

    public static bool ValidatePlayableChapter(int chapterId, ChapterDefinition config, HashSet<string> allEvidenceIds)
    {
        foreach (bool ok in ValidatePlayableChapterSteps(chapterId, config, allEvidenceIds))
            if (!ok) return false;
        return true;
    }

    public static IEnumerable<bool> ValidatePlayableChapterSteps(int chapterId, ChapterDefinition config, HashSet<string> allEvidenceIds)
    {
        if (config == null || !config.isPlayable || allEvidenceIds == null || allEvidenceIds.Count == 0)
        { yield return false; yield break; }

        CaseCharacterListData characters = CharacterDataRepository.Load(chapterId, true);
        if (characters == null || characters.characters == null || characters.characters.Length == 0)
            { yield return Fail("Không tải được Characters.json hoặc danh sách nhân vật rỗng."); yield break; }

        HashSet<string> characterIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CaseCharacterInfo character in characters.characters)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.characterId) ||
                string.IsNullOrWhiteSpace(character.characterName) || !characterIds.Add(character.characterId.Trim()))
                { yield return Fail("Characters.json có nhân vật thiếu ID/tên hoặc ID trùng."); yield break; }
        }

        yield return true; // Characters
        if (!ValidateQuestions(config, characterIds)) { yield return false; yield break; }
        yield return true;
        if (!ValidateIntro(config, characterIds)) { yield return false; yield break; }
        yield return true;
        if (!ValidateStories(chapterId, config, allEvidenceIds, characterIds)) { yield return false; yield break; }
        yield return true;
        if (!ValidateCiphers(chapterId, config)) { yield return false; yield break; }
        yield return true;
        ValidateDeductionScaffold(chapterId, config, allEvidenceIds, characterIds);

        Debug.Log("[CHAPTER VALIDATION] Characters, Questions, Intro, Story và Cipher đã liên kết hợp lệ cho Chapter " + chapterId + ".");
        yield return true;
    }

    private static bool ValidateQuestions(ChapterDefinition config, HashSet<string> characterIds)
    {
        TextAsset json = GameResourceCache.Load<TextAsset>(config.questionsResourcePath);
        if (json == null) return Fail("Không tìm thấy Questions JSON: " + config.questionsResourcePath);
        QuestionRoot root = JsonUtility.FromJson<QuestionRoot>(json.text);
        if (root == null || root.characters == null || root.characters.Length != characterIds.Count)
            return Fail("Questions.json không khớp số nhân vật trong Characters.json.");

        HashSet<string> questionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sharedQuestions = new Dictionary<string, QuestionEntry>(StringComparer.OrdinalIgnoreCase);
        var byCharacterQuestion = new Dictionary<string, QuestionEntry>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (QuestionCharacter character in root.characters)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.characterId) ||
                !seen.Add(character.characterId.Trim()) || !characterIds.Contains(character.characterId.Trim()))
                return Fail("Questions.json có characterId trùng hoặc không tồn tại trong Characters.json.");
            if (character.questions == null || character.questions.Length == 0)
                return Fail("Nhân vật " + character.characterId + " chưa có câu hỏi trong Questions.json.");
            foreach (QuestionEntry question in character.questions)
            {
                if (question == null || string.IsNullOrWhiteSpace(question.questionText) || string.IsNullOrWhiteSpace(question.answerText))
                    return Fail("Questions.json có câu hỏi/đáp án rỗng cho " + character.characterId + ".");
                if (config.chapterId == 1 && (string.IsNullOrWhiteSpace(question.questionId) || !questionIds.Add(character.characterId + "|" + question.questionId) ||
                    question.caseNumber < 1 || question.caseNumber > config.investigationCaseCount ||
                    (!string.IsNullOrWhiteSpace(question.branchId) && !config.ContainsBranch(question.branchId))))
                    return Fail("Questions.json có ID, Case hoặc Branch không hợp lệ: " + question.questionText);
                if (config.chapterId == 1)
                {
                    // Một ID dùng chung cho nhiều người nhưng nội dung câu hỏi, vụ, nhánh phải giống nhau.
                    if (sharedQuestions.TryGetValue(question.questionId, out QuestionEntry first))
                    {
                        if (first.caseNumber != question.caseNumber ||
                            !string.Equals(first.branchId ?? "", question.branchId ?? "", StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(first.questionText, question.questionText, StringComparison.Ordinal))
                            return Fail("Question ID dùng chung không nhất quán: " + question.questionId);
                    }
                    else sharedQuestions.Add(question.questionId, question);
                    byCharacterQuestion.Add(character.characterId + "|" + question.questionId, question);
                }
            }
        }
        if (config.chapterId == 1)
        {
            foreach (var pair in byCharacterQuestion)
            {
                QuestionEntry q = pair.Value;
                if (q.requiredStatements == null) continue;
                foreach (var req in q.requiredStatements)
                {
                    if (req == null || string.IsNullOrWhiteSpace(req.characterId) || string.IsNullOrWhiteSpace(req.questionId) ||
                        req.caseNumber < 1 || req.caseNumber > q.caseNumber ||
                        !byCharacterQuestion.TryGetValue(req.characterId + "|" + req.questionId, out QuestionEntry source) ||
                        source.caseNumber != req.caseNumber ||
                        (!string.IsNullOrEmpty(source.branchId) && !string.Equals(source.branchId, q.branchId, StringComparison.OrdinalIgnoreCase)))
                        return Fail("Điều kiện lời khai không hợp lệ: " + pair.Key);
                }
            }
            // Loại bỏ vòng lặp điều kiện (A cần B, B lại cần A).
            var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in byCharacterQuestion.Keys)
                if (!ValidateQuestionDependencies(key, byCharacterQuestion, visiting, visited))
                    return Fail("Vòng lặp điều kiện lời khai: " + key);
        }
        return true;
    }

    private static bool ValidateQuestionDependencies(string key, Dictionary<string, QuestionEntry> entries,
        HashSet<string> visiting, HashSet<string> visited)
    {
        if (visited.Contains(key)) return true;
        if (!visiting.Add(key)) return false;
        var reqs = entries[key].requiredStatements;
        if (reqs != null)
            foreach (var req in reqs)
                if (!ValidateQuestionDependencies(req.characterId + "|" + req.questionId, entries, visiting, visited)) return false;
        visiting.Remove(key);
        visited.Add(key);
        return true;
    }

    private static bool ValidateIntro(ChapterDefinition config, HashSet<string> characterIds)
    {
        TextAsset intro = GameResourceCache.Load<TextAsset>(config.introDialogueResourcePath);
        if (intro == null) return Fail("Không tìm thấy Intro JSON: " + config.introDialogueResourcePath);
        IntroRoot introData = JsonUtility.FromJson<IntroRoot>(intro.text);
        if (introData == null || introData.dialogues == null || introData.dialogues.Length == 0)
            return Fail("Intro JSON không có dialogues hợp lệ.");
        foreach (IntroLine line in introData.dialogues)
        {
            if (line == null || string.IsNullOrWhiteSpace(line.text)) return Fail("Intro có dòng thoại rỗng.");
            // THINH là ID dành riêng cho người chơi,
            // không thuộc dàn nhân vật điều tra trong Characters.json.
            bool isReservedPlayer =
                string.Equals(line.speakerCharacterId?.Trim(), "THINH", StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(line.speakerCharacterId) && !isReservedPlayer &&
                !characterIds.Contains(line.speakerCharacterId.Trim()))
                return Fail("Intro tham chiếu Character ID không tồn tại: " + line.speakerCharacterId);
        }

        TextAsset summary = GameResourceCache.Load<TextAsset>(config.introSummaryResourcePath);
        if (summary == null) return Fail("Không tìm thấy Intro Summary JSON: " + config.introSummaryResourcePath);
        IntroSummaryRoot summaryData = JsonUtility.FromJson<IntroSummaryRoot>(summary.text);
        if (summaryData == null || string.IsNullOrWhiteSpace(summaryData.chapterName) || string.IsNullOrWhiteSpace(summaryData.summary))
            return Fail("Intro Summary JSON thiếu chapterName hoặc summary.");
        return true;
    }

    private static bool ValidateStories(int chapterId, ChapterDefinition config, HashSet<string> allEvidenceIds, HashSet<string> characterIds)
    {
        TextAsset json = GameResourceCache.Load<TextAsset>(config.storyResourcePath);
        if (json == null) return Fail("Không tìm thấy Story JSON: " + config.storyResourcePath);
        StoryRoot root = JsonUtility.FromJson<StoryRoot>(json.text);
        if (root == null || root.branches == null || root.branches.Length != config.branchCount)
            return Fail("Story JSON không khớp số Branch trong ChapterConfig.");

        HashSet<string> branchSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> storyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (StoryBranch branch in root.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) || !branchSeen.Add(branch.branchId.Trim()) ||
                !config.ContainsBranch(branch.branchId))
                return Fail("Story JSON có Branch ID rỗng, trùng hoặc không được khai báo trong ChapterConfig.");
            if (branch.stories == null || branch.stories.Length == 0 || ((chapterId == 1 || chapterId == 2) && branch.stories.Length != 6))
                return Fail("Branch " + branch.branchId + " chưa có Story.");

            foreach (StoryEntry story in branch.stories)
            {
                if (story == null || string.IsNullOrWhiteSpace(story.storyId) || !storyIds.Add(branch.branchId + "|" + story.storyId))
                    return Fail("Story trong Branch " + branch.branchId + " thiếu storyId hoặc bị trùng.");
                if (story.caseNumber < 1 || story.caseNumber > ((chapterId == 1 || chapterId == 2) ? 3 : config.investigationCaseCount))
                    return Fail("Story " + story.storyId + " có caseNumber ngoài phạm vi Case điều tra.");
                bool special = string.Equals(story.storyType, "special", StringComparison.OrdinalIgnoreCase);
                bool normal = string.Equals(story.storyType, "normal", StringComparison.OrdinalIgnoreCase);
                if (!special && !normal) return Fail("Story " + story.storyId + " có storyType không hợp lệ.");

                if (special)
                {
                    if (string.IsNullOrWhiteSpace(story.requiredEvidenceId) || !allEvidenceIds.Contains(story.requiredEvidenceId.Trim()))
                        return Fail("Special Story " + story.storyId + " tham chiếu Evidence không tồn tại.");
                    string casePath = config.GetInvestigationResourcePath(story.caseNumber, branch.branchId);
                    TextAsset caseJson = GameResourceCache.Load<TextAsset>(casePath);
                    ChapterData caseData = caseJson != null ? JsonUtility.FromJson<ChapterData>(caseJson.text) : null;
                    ChapterDataLoader.NormalizeSessionEvidence(chapterId, story.caseNumber, caseData);
                    CaseBranchData caseBranch = caseData?.branches?.Find(x => x != null && string.Equals(x.branchId, branch.branchId, StringComparison.OrdinalIgnoreCase));
                    if (caseBranch == null || !string.Equals(caseBranch.specialEvidenceId, story.requiredEvidenceId, StringComparison.OrdinalIgnoreCase))
                        return Fail("Special Story " + story.storyId + " không trùng Special Evidence của Case/Branch tương ứng.");
                }
                else
                {
                    if (story.candidateEvidenceIds == null || story.candidateEvidenceIds.Length == 0 ||
                        story.requiredEvidenceCount < 1 || story.requiredEvidenceCount > story.candidateEvidenceIds.Length)
                        return Fail("Normal Story " + story.storyId + " có candidateEvidenceIds/requiredEvidenceCount không hợp lệ.");
                    HashSet<string> candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (config.evidenceVictimIds != null && config.evidenceVictimIds.Length > 0)
                    {
                        string normalPath = config.GetInvestigationResourcePath(story.caseNumber, branch.branchId);
                        if (string.IsNullOrEmpty(normalPath)) return Fail("Không ánh xạ được Case của Story " + story.storyId);
                        TextAsset normalJson = GameResourceCache.Load<TextAsset>(normalPath);
                        ChapterData normalCase = normalJson != null ? JsonUtility.FromJson<ChapterData>(normalJson.text) : null;
                        ChapterDataLoader.NormalizeSessionEvidence(chapterId, story.caseNumber, normalCase);
                        CaseBranchData normalBranch = normalCase?.branches?.Find(x => x != null && string.Equals(x.branchId, branch.branchId, StringComparison.OrdinalIgnoreCase));
                        if (normalBranch == null || normalBranch.correctEvidence == null) return Fail("Thiếu Case/Branch cho Story " + story.storyId);
                        CaseBranchData finalBranch = null;
                        if (chapterId == 1 || chapterId == 2)
                        {
                            TextAsset finalJson = GameResourceCache.Load<TextAsset>(config.GetInvestigationResourcePath(4, branch.branchId));
                            ChapterData finalCase = finalJson != null ? JsonUtility.FromJson<ChapterData>(finalJson.text) : null;
                            ChapterDataLoader.NormalizeSessionEvidence(chapterId, 4, finalCase);
                            finalBranch = finalCase?.branches?.Find(x => x != null && string.Equals(x.branchId, branch.branchId, StringComparison.OrdinalIgnoreCase));
                            if (finalBranch == null || finalBranch.correctEvidence == null) return Fail("Thiếu vật chứng vụ cuối.");
                            foreach (CorrectEvidenceData correct in normalBranch.correctEvidence)
                                if (Array.IndexOf(story.candidateEvidenceIds, correct.itemId) < 0)
                                    return Fail("Story " + story.storyId + " thiếu vật chứng đúng.");
                        }
                        foreach (string candidate in story.candidateEvidenceIds)
                        {
                            bool own = normalBranch.correctEvidence.Exists(x => x != null && string.Equals(x.itemId, candidate, StringComparison.OrdinalIgnoreCase));
                            bool supplemental = finalBranch != null && finalBranch.correctEvidence.Exists(x => x != null && string.Equals(x.itemId, candidate, StringComparison.OrdinalIgnoreCase));
                            if ((!own && !supplemental) || (chapterId != 1 && chapterId != 2 && string.Equals(normalBranch.significantEvidenceId, candidate, StringComparison.OrdinalIgnoreCase)))
                                return Fail("Story " + story.storyId + " có vật chứng không thuộc nhóm đúng được phép.");
                        }
                    }
                    foreach (string id in story.candidateEvidenceIds)
                        if (string.IsNullOrWhiteSpace(id) || !allEvidenceIds.Contains(id.Trim()) || !candidates.Add(id.Trim()))
                            return Fail("Normal Story " + story.storyId + " có Evidence ID rỗng, không tồn tại hoặc bị trùng.");
                }

                if (story.statementUpdates != null)
                    foreach (StoryStatementUpdate update in story.statementUpdates)
                        if (update == null || string.IsNullOrWhiteSpace(update.characterId) || !characterIds.Contains(update.characterId.Trim()) ||
                            string.IsNullOrWhiteSpace(update.question) || string.IsNullOrWhiteSpace(update.answer))
                            return Fail("Story " + story.storyId + " có Statement Update không hợp lệ.");

                if (story.dialogues == null || story.dialogues.Length == 0)
                    return Fail("Story " + story.storyId + " không có Dialogue.");
                foreach (StoryDialogue line in story.dialogues)
                {
                    bool isReservedPlayer = line != null &&
                        (string.Equals(line.speakerCharacterId?.Trim(), "THINH", StringComparison.OrdinalIgnoreCase) ||
                         (chapterId == 1 &&
                          (string.Equals(line.speakerCharacterId?.Trim(), "SHADOW", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(line.speakerCharacterId?.Trim(), "MINH", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(line.speakerCharacterId?.Trim(), "AN", StringComparison.OrdinalIgnoreCase))) ||
                          (chapterId == 2 &&
                           (string.Equals(line.speakerCharacterId?.Trim(), "SHADOW", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(line.speakerCharacterId?.Trim(), "KHAI", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(line.speakerCharacterId?.Trim(), "YEN", StringComparison.OrdinalIgnoreCase))));

                    if (line != null &&
                        !string.IsNullOrWhiteSpace(line.speakerCharacterId) &&
                        !isReservedPlayer &&
                        !characterIds.Contains(line.speakerCharacterId.Trim()))
                    {
                        return Fail("Story " + story.storyId + " tham chiếu speakerCharacterId không tồn tại: " + line.speakerCharacterId);
                    }
                }
            }
        }
        foreach (string expected in config.branchIds)
            if (!branchSeen.Contains(expected)) return Fail("Story JSON thiếu Branch " + expected + ".");
        return true;
    }

    private static bool ValidateCiphers(int chapterId, ChapterDefinition config)
    {
        if (string.IsNullOrWhiteSpace(config.cipherResourcePath))
            return Fail("Chapter playable chưa cấu hình cipherResourcePath.");
        CipherChapterData data = CipherDataLoader.LoadChapterData(chapterId, true);
        if (data == null || data.branches == null) return Fail("Cipher JSON không hợp lệ.");
        foreach (CipherBranchData branch in data.branches)
        {
            foreach (CipherEntryData cipher in branch.ciphers)
            {
                if (string.IsNullOrWhiteSpace(cipher.answer) && (cipher.acceptedAnswers == null || cipher.acceptedAnswers.Count == 0))
                    return Fail("Mật mã " + cipher.cipherId + " chưa cấu hình đáp án.");
            }
        }
        return true;
    }

    private static void ValidateDeductionScaffold(int chapterId, ChapterDefinition config, HashSet<string> allEvidenceIds, HashSet<string> characterIds)
    {
        if (string.IsNullOrWhiteSpace(config.deductionResourcePath))
        {
            Debug.LogWarning("[DEDUCTION DATA] Chapter " + chapterId + " chưa cấu hình dữ liệu Deduction.");
            return;
        }
        TextAsset json = GameResourceCache.Load<TextAsset>(config.deductionResourcePath);
        if (json == null)
        {
            Debug.LogWarning("[DEDUCTION DATA] Chưa có Deduction JSON: " + config.deductionResourcePath);
            return;
        }
        DeductionChapterData data = JsonUtility.FromJson<DeductionChapterData>(json.text);
        if (data == null || data.chapterId != chapterId || data.branches == null || data.branches.Count != config.branchCount)
        {
            Debug.LogWarning("[DEDUCTION DATA] Deduction JSON chưa hoàn chỉnh; con đường kết luận cuối có thể chưa sử dụng được.");
            return;
        }

        HashSet<string> seenBranches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DeductionBranchData branch in data.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) || !seenBranches.Add(branch.branchId.Trim()) ||
                !config.ContainsBranch(branch.branchId))
            {
                Debug.LogWarning("[DEDUCTION DATA] Branch trong Deduction JSON bị thiếu/trùng/không hợp lệ.");
                return;
            }
            List<string> suspects = branch.suspectCharacterIds ?? CharacterDataRepository.GetCharacterIds(chapterId);
            if (suspects.Count == 0 || !suspects.Contains(CaseSessionData.SelectedKillerCharacterId))
            {
                // Branch sẽ được kiểm tra lại trong DeductionController khi phiên chơi đã chọn killer.
                foreach (string id in suspects)
                    if (!characterIds.Contains(id)) Debug.LogWarning("[DEDUCTION DATA] Suspect ID không có trong Characters.json: " + id);
            }
            if (branch.correctEvidenceIds == null || branch.correctEvidenceIds.Count == 0 ||
                branch.motiveOptions == null || branch.motiveOptions.Count == 0 ||
                branch.correctMotiveIds == null || branch.correctMotiveIds.Count == 0)
                Debug.LogWarning("[DEDUCTION DATA] Branch " + branch.branchId + " chưa có đủ đáp án vật chứng/động cơ. Cần điền C1_Deduction.json trước khi test con đường thắng Deduction.");

            if (branch.evidenceOptionIds != null)
                foreach (string id in branch.evidenceOptionIds)
                    if (!allEvidenceIds.Contains(id)) Debug.LogWarning("[DEDUCTION DATA] evidenceOptionId không tồn tại: " + id);
            if (branch.correctEvidenceIds != null)
                foreach (string id in branch.correctEvidenceIds)
                    if (!allEvidenceIds.Contains(id)) Debug.LogWarning("[DEDUCTION DATA] correctEvidenceId không tồn tại: " + id);
        }
    }

    private static bool Fail(string message)
    {
        Debug.LogError("[CHAPTER VALIDATION] " + message);
        return false;
    }
}
