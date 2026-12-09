using System;
using System.Collections.Generic;

[Serializable]
public class MainStoryData
{
    public int chapterId;
    public string chapterName;
    public List<MainStoryCaseData> commonCases;
    public List<MainStoryBranchData> branches;
}

[Serializable]
public class MainStoryBranchData
{
    public string branchId;
    public string killerCharacterId;

    // Danh sách ID nhân vật chết theo thứ tự sau từng Case.
    // Đây là cấu trúc mở, thay cho việc chỉ có bốn trường deadAfterCase cố định.
    public List<string> deathOrder;

    public List<MainStoryCaseData> cases;

    public string GetDeadCharacterAfterCase(int caseNumber)
    {
        if (caseNumber < 1) return null;
        if (deathOrder == null || caseNumber > deathOrder.Count) return null;
        return deathOrder[caseNumber - 1];
    }

    public List<string> GetDeathOrder()
    {
        return deathOrder != null ? new List<string>(deathOrder) : new List<string>();
    }
}

[Serializable]
public class MainStoryCaseData
{
    public int caseNumber;
    public string caseId;
    public string title;
    public string summary;
    public List<MainStoryDialogueData> dialogues;
    public List<string> exoneratedCharacterIds;
    public List<string> nextActiveSuspectIds;
}

[Serializable]
public class MainStoryDialogueData
{
    public string speaker;
    public string speakerCharacterId;
    public string backgroundId;
    public string text;
}

// C2: derive cleared suspects from completed cases, never from a mutable UI list.
public static class ChapterTwoSuspects
{
    public static HashSet<string> GetCleared(int chapterId)
    {
        var cleared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (chapterId != 2 || !CaseSessionData.IsSessionStarted) return cleared;
        var branch = MainStoryLoader.GetBranchConfiguration(chapterId, CaseSessionData.SelectedBranchId);
        if (branch == null || branch.cases == null) return cleared;
        foreach (var item in branch.cases)
        {
            if (item == null || item.caseNumber >= CaseSessionData.CurrentCaseNumber ||
                item.exoneratedCharacterIds == null) continue;
            foreach (var id in item.exoneratedCharacterIds)
                if (!string.IsNullOrWhiteSpace(id)) cleared.Add(id);
        }
        return cleared;
    }
}
