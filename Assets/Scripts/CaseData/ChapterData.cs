using System;
using System.Collections.Generic;

[Serializable]
public class ChapterData
{
    public string chapterId;
    public List<CaseItemData> items;
    public List<CaseBranchData> branches;
}

[Serializable]
public class CaseItemData
{
    public string itemId;
    public string itemName;
    public string description;
    public string decoyDetail;
    // Tùy chọn: Resources path của Sprite. Nếu để trống, EvidenceSpawner dùng Sprite map cũ trong Inspector.
    public string imageResourcePath;
}

[Serializable]
public class CaseBranchData
{
    public string branchId;
    public string specialEvidenceId;
    public string significantEvidenceId;
    public List<CorrectEvidenceData> correctEvidence;
}

[Serializable]
public class CorrectEvidenceData
{
    public string itemId;
    public string killerInfo;
}
