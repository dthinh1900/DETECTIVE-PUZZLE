using System;
using System.Collections.Generic;
using UnityEngine;

public static class CaseSessionData
{
    // CurrentCaseNumber là Case tiến trình cao nhất đã mở; ViewingCaseNumber là hiện trường đang xem.
    public static int CurrentCaseNumber { get; private set; }
    public static int ViewingCaseNumber { get; private set; }
    public static string SelectedBranchId { get; private set; }
    public static string SelectedKillerCharacterId { get; private set; }

    // Danh sách nạn nhân theo thứ tự sau mỗi Case, lấy từ MainStory JSON của Chapter.
    private static readonly List<string> deathOrder = new List<string>();
    public static ChapterData CurrentChapter { get; private set; }
    public static CaseBranchData CurrentBranch { get; private set; }
    public static ChapterData ViewingChapter { get; private set; }
    public static CaseBranchData ViewingBranch { get; private set; }
    public static bool IsSessionStarted { get; private set; }

    public static int InvestigationCaseCount
    {
        get
        {
            int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
            ChapterDefinition config = ChapterDefinition.Load(chapterId);
            return config != null ? Mathf.Max(0, config.investigationCaseCount) : 0;
        }
    }

    public static void StartNewSession(ChapterData chapter, int caseNumber = 1)
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || !IsValidChapter(chapter, chapterId) || caseNumber < 1 || caseNumber > config.investigationCaseCount)
        {
            Debug.LogError("[SESSION] Chapter/Case không hợp lệ.");
            return;
        }

        if (chapter.branches == null || chapter.branches.Count == 0)
        {
            Debug.LogError("[SESSION] Chapter không có Branch.");
            return;
        }

        int index = UnityEngine.Random.Range(0, chapter.branches.Count);
        CaseBranchData branch = chapter.branches[index];
        if (branch == null || string.IsNullOrWhiteSpace(branch.branchId)) return;
        StartNewSession(chapter, caseNumber, branch.branchId);
    }

    public static void StartNewSession(ChapterData chapter, int caseNumber, string selectedBranchId)
    {
        ClearSession();
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || !IsValidChapter(chapter, chapterId) || caseNumber < 1 ||
            caseNumber > config.investigationCaseCount || string.IsNullOrWhiteSpace(selectedBranchId))
        {
            Debug.LogError("[SESSION] Chapter/Case/Branch không hợp lệ.");
            return;
        }

        CaseBranchData branch = chapter.branches.Find(b => b != null &&
            string.Equals(b.branchId, selectedBranchId, StringComparison.OrdinalIgnoreCase));
        if (branch == null)
        {
            Debug.LogError("[SESSION] Không tìm thấy Branch đã chọn: " + selectedBranchId);
            return;
        }

        SetCurrent(chapter, branch, caseNumber);
        GameSessionData.ClearCharacterDeaths();
        if (!ConfigureBranchFate(chapterId, branch.branchId, null))
        {
            ClearSession();
            return;
        }

        Debug.Log("[SESSION] New Game | Chapter " + chapterId + " | Branch " + SelectedBranchId +
            " | Killer " + SelectedKillerCharacterId + " | Case " + CurrentCaseNumber);
    }

    public static string GetDeadCharacterAfterCase(int completedCaseNumber)
    {
        if (completedCaseNumber < 1 || completedCaseNumber > deathOrder.Count) return null;
        return deathOrder[completedCaseNumber - 1];
    }

    public static List<string> GetDeathOrder() => new List<string>(deathOrder);

    public static bool LoadNextCase(ChapterData nextChapter, int nextCaseNumber)
    {
        if (!IsSessionStarted || nextChapter == null || nextChapter.branches == null ||
            nextCaseNumber != CurrentCaseNumber + 1 || nextCaseNumber > InvestigationCaseCount ||
            !IsValidChapter(nextChapter, GetCurrentChapterId()))
            return false;

        CaseBranchData branch = nextChapter.branches.Find(b => b != null &&
            string.Equals(b.branchId, SelectedBranchId, StringComparison.OrdinalIgnoreCase));
        if (branch == null)
        {
            Debug.LogError("[SESSION] Không tìm thấy Branch " + SelectedBranchId + " ở Case " + nextCaseNumber);
            return false;
        }
        SetCurrent(nextChapter, branch, nextCaseNumber);
        return true;
    }

    public static bool RestoreSession(ChapterData chapter, string branchId, int caseNumber, string savedKillerCharacterId = null)
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || !IsValidChapter(chapter, chapterId) || string.IsNullOrWhiteSpace(branchId) ||
            caseNumber < 1 || caseNumber > config.investigationCaseCount)
            return false;

        CaseBranchData branch = chapter.branches.Find(b => b != null &&
            string.Equals(b.branchId, branchId, StringComparison.OrdinalIgnoreCase));
        if (branch == null) return false;
        SetCurrent(chapter, branch, caseNumber);
        if (!ConfigureBranchFate(chapterId, branchId, savedKillerCharacterId))
        {
            ClearSession();
            return false;
        }
        Debug.Log("[SESSION] Restore | Chapter " + chapterId + " | Branch " + branchId +
            " | Killer " + SelectedKillerCharacterId + " | Case " + CurrentCaseNumber);
        return true;
    }

    private static bool ConfigureBranchFate(int chapterId, string branchId, string savedKillerCharacterId)
    {
        SelectedKillerCharacterId = null;
        deathOrder.Clear();

        MainStoryBranchData fate = MainStoryLoader.GetBranchConfiguration(chapterId, branchId);
        if (!MainStoryLoader.IsValidBranchFateForChapterPublic(fate, chapterId))
        {
            Debug.LogError("[SESSION] Cấu hình hung thủ/thứ tự sát hại không hợp lệ cho Chapter " + chapterId + ", Branch " + branchId);
            return false;
        }

        SelectedKillerCharacterId = fate.killerCharacterId.Trim();
        deathOrder.AddRange(fate.GetDeathOrder());
        if (!string.IsNullOrWhiteSpace(savedKillerCharacterId) &&
            !string.Equals(savedKillerCharacterId.Trim(), SelectedKillerCharacterId, StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogWarning("[SESSION] Hung thủ trong Save khác cấu hình JSON. Giữ hung thủ cố định của Branch " + branchId + ".");
        }
        return true;
    }

    public static bool SetViewingCase(ChapterData chapter, int caseNumber)
    {
        if (!IsSessionStarted || caseNumber < 1 || caseNumber > CurrentCaseNumber ||
            !IsValidChapter(chapter, GetCurrentChapterId()))
        {
            Debug.LogWarning("[SESSION] Case chưa mở khóa hoặc dữ liệu hiện trường không hợp lệ: " + caseNumber);
            return false;
        }

        CaseBranchData branch = chapter.branches.Find(b => b != null &&
            string.Equals(b.branchId, SelectedBranchId, StringComparison.OrdinalIgnoreCase));
        if (branch == null)
        {
            Debug.LogError("[SESSION] Case " + caseNumber + " không có Branch " + SelectedBranchId);
            return false;
        }
        ViewingCaseNumber = caseNumber;
        ViewingChapter = chapter;
        ViewingBranch = branch;
        return true;
    }

    private static bool IsValidChapter(ChapterData chapter, int chapterId)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || chapter == null || chapter.items == null || chapter.branches == null) return false;
        if (chapter.items.Count != config.evidencePoolCount || chapter.branches.Count != config.branchCount) return false;
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CaseBranchData branch in chapter.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) || !seen.Add(branch.branchId.Trim())) return false;
            if (config.branchIds != null && !config.ContainsBranch(branch.branchId)) return false;
        }
        if (config.branchIds != null)
        {
            foreach (string expectedBranchId in config.branchIds)
                if (!seen.Contains(expectedBranchId)) return false;
        }
        return true;
    }

    private static void SetCurrent(ChapterData chapter, CaseBranchData branch, int caseNumber)
    {
        CurrentChapter = chapter;
        CurrentBranch = branch;
        SelectedBranchId = branch.branchId;
        CurrentCaseNumber = caseNumber;
        ViewingCaseNumber = caseNumber;
        ViewingChapter = chapter;
        ViewingBranch = branch;
        IsSessionStarted = true;
    }

    private static int GetCurrentChapterId() => GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;

    public static void ClearSession()
    {
        CurrentChapter = null;
        CurrentBranch = null;
        ViewingChapter = null;
        ViewingBranch = null;
        SelectedBranchId = null;
        SelectedKillerCharacterId = null;
        deathOrder.Clear();
        CurrentCaseNumber = 0;
        ViewingCaseNumber = 0;
        IsSessionStarted = false;
    }

    public static bool IsCorrectEvidence(string itemId)
    {
        return CurrentBranch != null && CurrentBranch.correctEvidence != null &&
               CurrentBranch.correctEvidence.Exists(x => x != null && x.itemId == itemId);
    }

    public static string GetEvidenceDetail(string itemId)
    {
        return GetEvidenceDetail(itemId, CurrentCaseNumber);
    }

    public static string GetEvidenceDetail(string itemId, int caseNumber)
    {
        ChapterData chapter;
        CaseBranchData branch;

        if (caseNumber == ViewingCaseNumber)
        {
            chapter = ViewingChapter;
            branch = ViewingBranch;
        }
        else if (caseNumber == CurrentCaseNumber)
        {
            chapter = CurrentChapter;
            branch = CurrentBranch;
        }
        else
        {
            return string.Empty;
        }

        if (chapter == null || chapter.items == null || branch == null)
            return string.Empty;

        CaseItemData item = chapter.items.Find(x => x != null && x.itemId == itemId);
        if (item == null) return string.Empty;

        CorrectEvidenceData correct = branch.correctEvidence?.Find(
            x => x != null && x.itemId == itemId);

        // Đúng (kể cả xác đáng): chỉ dùng thông tin phân tích đã khai báo.
        if (correct != null)
            return string.IsNullOrWhiteSpace(correct.killerInfo)
                ? item.description : correct.killerInfo;

        // Đặc biệt: decoyDetail đang chứa nội dung phân tích của tài liệu quá khứ.
        if (string.Equals(branch.specialEvidenceId, itemId, StringComparison.OrdinalIgnoreCase))
            return string.IsNullOrWhiteSpace(item.decoyDetail)
                ? item.description : item.decoyDetail;

        // Vật giả: giữ nguyên mô tả trước khi thu thập, không tiết lộ phân loại.
        return item.description;
    }
}
