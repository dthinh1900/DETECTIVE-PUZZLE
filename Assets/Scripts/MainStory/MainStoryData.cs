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
}

[Serializable]
public class MainStoryDialogueData
{
    public string speaker;
    public string speakerCharacterId;
    public string backgroundId;
    public string text;
}
