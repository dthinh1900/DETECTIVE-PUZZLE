using System;
using System.Collections.Generic;

[Serializable]
public class DeductionChapterData
{
    public int chapterId;
    public List<DeductionBranchData> branches;
}

[Serializable]
public class DeductionBranchData
{
    public string branchId;
    // Nếu để trống, hệ thống lấy toàn bộ nhân vật từ Characters.json.
    public List<string> suspectCharacterIds;
    // Nếu để trống, hệ thống lấy các Evidence người chơi đã thu thập.
    public List<string> evidenceOptionIds;
    // Các đáp án đúng phải do người viết nội dung xác định; không suy đoán từ Correct Evidence.
    public List<string> correctEvidenceIds;
    public List<DeductionMotiveOptionData> motiveOptions;
    public List<string> correctMotiveIds;
}

[Serializable]
public class DeductionMotiveOptionData
{
    public string optionId;
    public string title;
    public string description;
    // Resources path tùy chọn để Deduction tự tải ảnh động cơ mà không kéo Sprite cố định vào Inspector.
    public string imageResourcePath;
}
