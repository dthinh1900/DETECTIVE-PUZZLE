using System.Collections.Generic;
using UnityEngine;

public class ChapterDataLoader : MonoBehaviour
{
    public ChapterData LoadCase(int chapterNumber, int caseNumber)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterNumber, true);
        if (config == null) return null;
        if (caseNumber < 1 || caseNumber > config.investigationCaseCount)
        {
            Debug.LogError("[CASE DATA] Case " + caseNumber + " nằm ngoài số vụ án đã cấu hình cho Chapter " + chapterNumber + ".");
            return null;
        }

        string resourcePath = config.GetCaseResourcePath(caseNumber);
        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            Debug.LogError("[CASE DATA] Chưa cấu hình đường dẫn JSON hiện trường cho Chapter " + chapterNumber + ".");
            return null;
        }

        TextAsset jsonFile = Resources.Load<TextAsset>(resourcePath);
        if (jsonFile == null)
        {
            Debug.LogError("[CASE DATA] Không tìm thấy Resources/" + resourcePath + ".json");
            return null;
        }

        ChapterData chapter = JsonUtility.FromJson<ChapterData>(jsonFile.text);
        if (chapter == null || chapter.items == null || chapter.branches == null)
        {
            Debug.LogError("[CASE DATA] JSON " + resourcePath + " không hợp lệ.");
            return null;
        }

        if (chapter.items.Count != config.evidencePoolCount)
        {
            Debug.LogError("[CASE DATA] " + resourcePath + " cần " + config.evidencePoolCount + " vật chứng theo ChapterConfig; hiện có " + chapter.items.Count + ".");
            return null;
        }
        if (chapter.branches.Count != config.branchCount)
        {
            Debug.LogError("[CASE DATA] " + resourcePath + " cần " + config.branchCount + " Branch theo ChapterConfig; hiện có " + chapter.branches.Count + ".");
            return null;
        }

        HashSet<string> itemIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (CaseItemData item in chapter.items)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.itemId) || !itemIds.Add(item.itemId.Trim()))
            {
                Debug.LogError("[CASE DATA] Có Evidence thiếu ID hoặc ID trùng trong " + resourcePath + ".");
                return null;
            }
        }

        HashSet<string> seenBranches = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (CaseBranchData branch in chapter.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) || !seenBranches.Add(branch.branchId.Trim()))
            {
                Debug.LogError("[CASE DATA] Branch thiếu branchId trong " + resourcePath + ".");
                return null;
            }
            if (config.branchIds != null && !config.ContainsBranch(branch.branchId))
            {
                Debug.LogError("[CASE DATA] Branch " + branch.branchId + " không có trong ChapterConfig.");
                return null;
            }
            if (branch.correctEvidence == null || branch.correctEvidence.Count != config.correctEvidencePoolCount)
            {
                Debug.LogError("[CASE DATA] Branch " + branch.branchId + " cần " + config.correctEvidencePoolCount + " Correct Evidence.");
                return null;
            }
            if (string.IsNullOrWhiteSpace(branch.specialEvidenceId))
            {
                Debug.LogError("[CASE DATA] Branch " + branch.branchId + " chưa có specialEvidenceId.");
                return null;
            }

            HashSet<string> correctIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (CorrectEvidenceData correct in branch.correctEvidence)
            {
                if (correct == null || string.IsNullOrWhiteSpace(correct.itemId) ||
                    !itemIds.Contains(correct.itemId.Trim()) || !correctIds.Add(correct.itemId.Trim()))
                {
                    Debug.LogError("[CASE DATA] Correct Evidence không hợp lệ hoặc bị trùng ở Branch " + branch.branchId + ".");
                    return null;
                }
            }

            bool specialExists = itemIds.Contains(branch.specialEvidenceId.Trim());
            bool specialIsCorrect = correctIds.Contains(branch.specialEvidenceId.Trim());
            if (!specialExists || specialIsCorrect)
            {
                Debug.LogError("[CASE DATA] Special Evidence phải tồn tại trong item pool và không được trùng Correct Evidence.");
                return null;
            }
        }

        if (config.branchIds != null)
        {
            foreach (string expectedBranchId in config.branchIds)
            {
                if (!seenBranches.Contains(expectedBranchId))
                {
                    Debug.LogError("[CASE DATA] Thiếu Branch " + expectedBranchId + " trong " + resourcePath + ".");
                    return null;
                }
            }
        }

        Debug.Log("[CASE DATA] Đọc thành công " + resourcePath + ": " + chapter.items.Count +
            " Evidence, " + chapter.branches.Count + " Branch.");
        return chapter;
    }

    /// <summary>
    /// Kiểm tra toàn bộ Evidence pool của một Chapter trước khi random Branch.
    /// Evidence ID phải duy nhất trong phạm vi Chapter vì Story/Timeline tham chiếu bằng ID.
    /// </summary>
    public bool ValidateAllCasesForChapter(int chapterId)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null) return false;

        HashSet<string> chapterEvidenceIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int caseNumber = 1; caseNumber <= config.investigationCaseCount; caseNumber++)
        {
            ChapterData chapter = LoadCase(chapterId, caseNumber);
            if (chapter == null) return false;

            foreach (CaseItemData item in chapter.items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.itemId) || !chapterEvidenceIds.Add(item.itemId.Trim()))
                {
                    Debug.LogError("[CHAPTER VALIDATION] Evidence ID bị rỗng hoặc trùng giữa các Case trong Chapter " + chapterId + ": " +
                        (item != null ? item.itemId : "null"));
                    return false;
                }
            }
        }

        if (!MainStoryLoader.ValidateChapterData(chapterId))
        {
            Debug.LogError("[CHAPTER VALIDATION] MainStory/Branch fate không hợp lệ ở Chapter " + chapterId + ".");
            return false;
        }

        if (!ChapterContentValidator.ValidatePlayableChapter(chapterId, config, chapterEvidenceIds))
        {
            Debug.LogError("[CHAPTER VALIDATION] Có dữ liệu hỗ trợ không hợp lệ ở Chapter " + chapterId + ".");
            return false;
        }

        Debug.Log("[CHAPTER VALIDATION] Đã kiểm tra " + config.investigationCaseCount +
            " Case, " + chapterEvidenceIds.Count + " Evidence ID duy nhất và các JSON liên kết của Chapter " + chapterId + ".");
        return true;
    }

}
