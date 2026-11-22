using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cấu hình dữ liệu cấp Chapter. Các số lượng và đường dẫn được khai báo trong JSON,
/// tránh khóa cứng số nhân vật/vụ án/vật chứng trong các controller.
/// </summary>
[Serializable]
public class ChapterDefinition
{
    public int chapterId;
    public string chapterName;
    public bool isPlayable;

    public int investigationCaseCount;
    public int finalStoryCaseNumber;
    public int branchCount;

    public int evidencePoolCount;
    public int correctEvidencePoolCount;
    public int spawnCorrectCount;
    public int spawnDecoyCount;
    public int spawnCount;
    public int maxCollectedEvidencePerCase;
    public int questionsPerCharacterLimit;

    public string caseResourcePathPattern;
    public string charactersResourcePath;
    public string questionsResourcePath;
    public string storyResourcePath;
    public string mainStoryResourcePath;
    public string cipherResourcePath;
    public string deductionResourcePath;
    public string introDialogueResourcePath;
    public string introSummaryResourcePath;
    public string timelineIntroResourcePath;

    public string[] branchIds;
    public string[] cipherRewardAfterCases;

    public static ChapterDefinition Load(int chapterId, bool requirePlayable = false)
    {
        if (chapterId <= 0) return null;
        TextAsset json = Resources.Load<TextAsset>("ChapterConfig/Chapter" + chapterId);
        if (json == null)
        {
            Debug.LogError("[CHAPTER CONFIG] Không tìm thấy Resources/ChapterConfig/Chapter" + chapterId + ".json");
            return null;
        }

        ChapterDefinition config = JsonUtility.FromJson<ChapterDefinition>(json.text);
        if (config == null || config.chapterId != chapterId)
        {
            Debug.LogError("[CHAPTER CONFIG] JSON Chapter" + chapterId + " không hợp lệ hoặc chapterId không khớp.");
            return null;
        }

        if (requirePlayable && !config.isPlayable)
        {
            Debug.LogWarning("[CHAPTER CONFIG] Chapter " + chapterId + " chưa được đánh dấu isPlayable=true; dữ liệu nội dung còn thiếu.");
            return null;
        }

        if (config.branchCount < 1 || config.branchIds == null ||
            config.branchIds.Length != config.branchCount)
        {
            Debug.LogError("[CHAPTER CONFIG] branchIds phải có đúng " + config.branchCount + " phần tử ở Chapter " + chapterId + ".");
            return null;
        }

        HashSet<string> uniqueBranches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string branchId in config.branchIds)
        {
            if (string.IsNullOrWhiteSpace(branchId) || !uniqueBranches.Add(branchId.Trim()))
            {
                Debug.LogError("[CHAPTER CONFIG] branchIds có ID rỗng hoặc trùng ở Chapter " + chapterId + ".");
                return null;
            }
        }

        if (requirePlayable)
        {
            bool countsValid = config.investigationCaseCount > 0 &&
                config.finalStoryCaseNumber > config.investigationCaseCount &&
                config.evidencePoolCount > 0 &&
                config.correctEvidencePoolCount > 0 &&
                config.correctEvidencePoolCount < config.evidencePoolCount &&
                config.spawnCorrectCount >= 0 &&
                config.spawnDecoyCount >= 0 &&
                config.spawnCount > 0 &&
                config.spawnCorrectCount + config.spawnDecoyCount == config.spawnCount &&
                config.spawnCorrectCount <= config.correctEvidencePoolCount &&
                config.spawnDecoyCount <= config.evidencePoolCount - config.correctEvidencePoolCount &&
                config.spawnCount <= config.evidencePoolCount &&
                config.maxCollectedEvidencePerCase > 0 &&
                config.questionsPerCharacterLimit > 0;
            if (!countsValid)
            {
                Debug.LogError("[CHAPTER CONFIG] Các số lượng Case/Evidence/Timer không hợp lệ ở Chapter " + chapterId + ".");
                return null;
            }

            if (string.IsNullOrWhiteSpace(config.caseResourcePathPattern) ||
                string.IsNullOrWhiteSpace(config.charactersResourcePath) ||
                string.IsNullOrWhiteSpace(config.questionsResourcePath) ||
                string.IsNullOrWhiteSpace(config.storyResourcePath) ||
                string.IsNullOrWhiteSpace(config.mainStoryResourcePath) ||
                string.IsNullOrWhiteSpace(config.deductionResourcePath) ||
                string.IsNullOrWhiteSpace(config.introDialogueResourcePath) ||
                string.IsNullOrWhiteSpace(config.introSummaryResourcePath))
            {
                Debug.LogError("[CHAPTER CONFIG] Thiếu đường dẫn dữ liệu bắt buộc ở Chapter " + chapterId + ".");
                return null;
            }
        }
        return config;
    }

    public string GetCaseResourcePath(int caseNumber)
    {
        if (string.IsNullOrWhiteSpace(caseResourcePathPattern)) return null;
        try { return string.Format(caseResourcePathPattern, chapterId, caseNumber); }
        catch (FormatException e)
        {
            Debug.LogError("[CHAPTER CONFIG] caseResourcePathPattern không đúng: " + e.Message);
            return null;
        }
    }

    public bool ContainsBranch(string branchId)
    {
        if (string.IsNullOrWhiteSpace(branchId) || branchIds == null) return false;
        foreach (string id in branchIds)
            if (string.Equals(id, branchId, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public bool HasCipherRewardAfterCase(int caseNumber)
    {
        if (cipherRewardAfterCases == null) return false;
        foreach (string value in cipherRewardAfterCases)
            if (int.TryParse(value, out int n) && n == caseNumber) return true;
        return false;
    }
}
