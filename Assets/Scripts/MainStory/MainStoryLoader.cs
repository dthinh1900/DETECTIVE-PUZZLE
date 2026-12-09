using System;
using System.Collections.Generic;
using UnityEngine;

public class MainStoryLoader : MonoBehaviour
{
    private MainStoryData storyData;
    private ChapterDefinition chapterDefinition;

    public static MainStoryData LoadChapter1Data()
    {
        return LoadChapterData(1);
    }

    public static MainStoryData LoadChapterData(int chapterId)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || string.IsNullOrWhiteSpace(config.mainStoryResourcePath))
        {
            Debug.LogError("[MAIN STORY] Chưa cấu hình mainStoryResourcePath cho Chapter " + chapterId + ".");
            return null;
        }

        TextAsset jsonFile = GameResourceCache.Load<TextAsset>(config.mainStoryResourcePath);
        if (jsonFile == null)
        {
            Debug.LogError("[MAIN STORY] Không tìm thấy Resources/" + config.mainStoryResourcePath + ".json");
            return null;
        }

        MainStoryData data = JsonUtility.FromJson<MainStoryData>(jsonFile.text);
        if (data == null || data.branches == null || (data.chapterId > 0 && data.chapterId != chapterId))
        {
            Debug.LogError("[MAIN STORY] JSON MainStory Chapter " + chapterId + " không hợp lệ hoặc chapterId không khớp.");
            return null;
        }
        return data;
    }

    public static MainStoryBranchData GetBranchConfiguration(string branchId)
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        return GetBranchConfiguration(chapterId, branchId);
    }

    public static MainStoryBranchData GetBranchConfiguration(int chapterId, string branchId)
    {
        if (string.IsNullOrWhiteSpace(branchId)) return null;
        MainStoryData data = LoadChapterData(chapterId);
        if (data == null || data.branches == null) return null;
        return data.branches.Find(b => b != null &&
            string.Equals(b.branchId, branchId, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Kiểm tra duy nhất ID hung thủ và danh sách nạn nhân; không khóa theo tên nhân vật Chương 1.</summary>
    public static bool IsValidBranchFate(MainStoryBranchData branch)
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 0;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        return config != null && IsValidBranchFateForChapter(branch, chapterId, config);
    }

    public bool LoadJson()
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        chapterDefinition = ChapterDefinition.Load(chapterId, true);
        storyData = LoadChapterData(chapterId);
        if (chapterDefinition == null || storyData == null) return false;
        if (storyData.chapterId != 0 && storyData.chapterId != chapterId)
        {
            Debug.LogError("[MAIN STORY] chapterId trong JSON không khớp cấu hình.");
            return false;
        }

        if (storyData.branches == null || storyData.branches.Count != chapterDefinition.branchCount)
        {
            Debug.LogError("[MAIN STORY] Số Branch không khớp ChapterConfig.");
            return false;
        }

        HashSet<string> branchIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (MainStoryBranchData branch in storyData.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) || !branchIds.Add(branch.branchId))
            {
                Debug.LogError("[MAIN STORY] Có Branch thiếu ID hoặc ID trùng.");
                return false;
            }
            if (chapterDefinition.branchIds != null && !chapterDefinition.ContainsBranch(branch.branchId))
            {
                Debug.LogError("[MAIN STORY] Branch " + branch.branchId + " không được khai báo trong ChapterConfig.");
                return false;
            }
            if (!IsValidBranchFateForChapter(branch, chapterId, chapterDefinition))
            {
                Debug.LogError("[MAIN STORY] Cấu hình hung thủ/thứ tự sát hại không hợp lệ ở Branch " + branch.branchId);
                return false;
            }
            if (branch.cases == null) branch.cases = new List<MainStoryCaseData>();
        }

        if (chapterDefinition.branchIds != null &&
            (branchIds.Count != chapterDefinition.branchIds.Length ||
             Array.Exists(chapterDefinition.branchIds, id => !branchIds.Contains(id))))
        {
            Debug.LogError("[MAIN STORY] Danh sách Branch trong MainStory không khớp ChapterConfig.");
            return false;
        }

        HashSet<int> commonCaseNumbers = new HashSet<int>();
        if (storyData.commonCases != null)
        {
            foreach (MainStoryCaseData commonCase in storyData.commonCases)
            {
                if (commonCase == null || commonCase.caseNumber < 1 || !commonCaseNumbers.Add(commonCase.caseNumber))
                {
                    Debug.LogError("[MAIN STORY] commonCases có Case null, số thứ tự không hợp lệ hoặc bị trùng.");
                    return false;
                }
            }
        }

        foreach (MainStoryBranchData branch in storyData.branches)
        {
            HashSet<int> branchCaseNumbers = new HashSet<int>();
            foreach (MainStoryCaseData branchCase in branch.cases)
            {
                if (branchCase == null || branchCase.caseNumber < 1 || !branchCaseNumbers.Add(branchCase.caseNumber) ||
                    commonCaseNumbers.Contains(branchCase.caseNumber))
                {
                    Debug.LogError("[MAIN STORY] Branch " + branch.branchId + " có Case null/trùng hoặc đã khai báo trong commonCases.");
                    return false;
                }
            }

            // Mọi Case không nằm trong commonCases phải có dữ liệu riêng ở từng Branch.
            for (int caseNumber = 1; caseNumber <= chapterDefinition.investigationCaseCount; caseNumber++)
            {
                if (!commonCaseNumbers.Contains(caseNumber) && !branchCaseNumbers.Contains(caseNumber))
                {
                    Debug.LogError("[MAIN STORY] Branch " + branch.branchId + " thiếu MainStory Case " + caseNumber + ".");
                    return false;
                }
            }

            int finalNumber = chapterDefinition.finalStoryCaseNumber;
            if (finalNumber > 0 && !commonCaseNumbers.Contains(finalNumber) && !branchCaseNumbers.Contains(finalNumber))
            {
                Debug.LogError("[MAIN STORY] Branch " + branch.branchId + " thiếu Case kết luận " + finalNumber + ".");
                return false;
            }
        }

        Debug.Log("[MAIN STORY] Đã tải Chapter " + chapterId + ": " +
            chapterDefinition.investigationCaseCount + " Case, " + storyData.branches.Count + " Branch.");
        return true;
    }

    public static bool ValidateChapterData(int chapterId)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        MainStoryData data = LoadChapterData(chapterId);
        if (config == null || data == null || data.branches == null || data.branches.Count != config.branchCount)
            return false;

        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (MainStoryBranchData branch in data.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) || !ids.Add(branch.branchId.Trim()) ||
                (config.branchIds != null && !config.ContainsBranch(branch.branchId)) ||
                !IsValidBranchFateForChapter(branch, chapterId, config))
                return false;
        }
        if (config.branchIds != null)
            foreach (string id in config.branchIds) if (!ids.Contains(id)) return false;

        HashSet<int> common = new HashSet<int>();
        if (data.commonCases != null)
            foreach (MainStoryCaseData item in data.commonCases)
                if (item == null || item.caseNumber < 1 || !common.Add(item.caseNumber)) return false;

        foreach (MainStoryBranchData branch in data.branches)
        {
            HashSet<int> local = new HashSet<int>();
            if (branch.cases != null)
                foreach (MainStoryCaseData item in branch.cases)
                    if (item == null || item.caseNumber < 1 || !local.Add(item.caseNumber) || common.Contains(item.caseNumber)) return false;
            for (int n = 1; n <= config.investigationCaseCount; n++)
                if (!common.Contains(n) && !local.Contains(n)) return false;
            if (config.finalStoryCaseNumber > 0 && !common.Contains(config.finalStoryCaseNumber) && !local.Contains(config.finalStoryCaseNumber)) return false;
        }
        return true;
    }

    private static bool IsValidBranchFateForChapter(MainStoryBranchData branch, int chapterId, ChapterDefinition config)
    {
        if (branch == null || string.IsNullOrWhiteSpace(branch.killerCharacterId)) return false;
        List<string> deaths = branch.GetDeathOrder();
        if (deaths == null || deaths.Count == 0 || deaths.Count > config.investigationCaseCount) return false;
        HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { branch.killerCharacterId.Trim() };
        foreach (string id in deaths)
        {
            if (string.IsNullOrWhiteSpace(id) || !unique.Add(id.Trim())) return false;
        }
        List<string> characterIds = CharacterDataRepository.GetCharacterIds(chapterId);
        if (characterIds.Count == 0) return false;
        foreach (string id in unique)
            if (!characterIds.Exists(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase))) return false;
        return true;
    }

    public static bool IsValidBranchFateForChapterPublic(MainStoryBranchData branch, int chapterId)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        return config != null && IsValidBranchFateForChapter(branch, chapterId, config);
    }

    public MainStoryCaseData GetCase(int caseNumber, string branchId)
    {
        if (storyData == null)
        {
            Debug.LogError("[MAIN STORY] Chưa tải JSON.");
            return null;
        }

        MainStoryCaseData common = FindCase(storyData.commonCases, caseNumber);
        if (common != null) return common;

        MainStoryBranchData selectedBranch = storyData.branches.Find(
            b => b != null && string.Equals(b.branchId, branchId, StringComparison.OrdinalIgnoreCase));
        if (selectedBranch == null) return null;
        return FindCase(selectedBranch.cases, caseNumber);
    }

    private static MainStoryCaseData FindCase(List<MainStoryCaseData> cases, int number)
    {
        return cases != null ? cases.Find(c => c != null && c.caseNumber == number) : null;
    }
}
