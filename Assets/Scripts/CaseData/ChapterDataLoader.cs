using System.Collections.Generic;
using UnityEngine;

public class ChapterDataLoader : MonoBehaviour
{
    public ChapterData LoadCase(int chapterNumber, int caseNumber, string branchId = null)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterNumber, true);
        if (config == null) return null;
        if (caseNumber < 1 || caseNumber > config.investigationCaseCount)
        {
            Debug.LogError("[CASE DATA] Case " + caseNumber + " nằm ngoài số vụ án đã cấu hình cho Chapter " + chapterNumber + ".");
            return null;
        }

        ChapterData chapter = LoadResource(config, config.GetInvestigationResourcePath(caseNumber, branchId ?? CaseSessionData.SelectedBranchId));
        NormalizeSessionEvidence(config.chapterId, caseNumber, chapter);
        return chapter;
    }

    // Chapters 1 and 2: raw IDs A-F belong to victims; runtime IDs A-D belong to the case order.
    public static void NormalizeSessionEvidence(int chapterId, int caseNumber, ChapterData chapter)
    {
        if ((chapterId != 1 && chapterId != 2) || chapter == null || caseNumber < 1 || caseNumber > 4) return;
        string prefix = ((char)('A' + caseNumber - 1)).ToString();
        foreach (CaseItemData item in chapter.items)
        {
            if (item == null || string.IsNullOrEmpty(item.itemId)) continue;
            item.itemId = prefix + item.itemId.Substring(1);
            if (caseNumber == 4 && item.itemId == "D006")
            {
                // Vật phẩm 006 ở vụ cuối là vật giả, không tiết lộ Story đặc biệt.
                if (item.itemName == "Nhật ký của Giang") item.description = "Một cuốn nhật ký cũ của Giang.";
                else if (item.itemName == "Sổ cá cược Dũng") item.description = "Một cuốn sổ cá nhân cũ của Dũng.";
                else item.description = "Một tài liệu cá nhân cũ của nạn nhân.";
                item.decoyDetail = "Chưa phát hiện ghi chép đủ liên hệ với vụ án.";
            }
        }
        foreach (CaseBranchData branch in chapter.branches)
        {
            if (branch == null) continue;
            foreach (CorrectEvidenceData item in branch.correctEvidence)
                if (item != null && !string.IsNullOrEmpty(item.itemId))
                    item.itemId = prefix + item.itemId.Substring(1);
            if (!string.IsNullOrEmpty(branch.significantEvidenceId))
                branch.significantEvidenceId = prefix + branch.significantEvidenceId.Substring(1);
            branch.specialEvidenceId = caseNumber == 4 ? "" :
                (string.IsNullOrEmpty(branch.specialEvidenceId) ? "" : prefix + branch.specialEvidenceId.Substring(1));
        }
    }

    // Inverse lookup for every image consumer, including restored saves and old cases.
    public static string GetSourceEvidenceId(int chapterId, string sessionId, string branchId)
    {
        if ((chapterId != 1 && chapterId != 2) || string.IsNullOrEmpty(sessionId) || sessionId.Length != 4) return sessionId;
        int caseNumber = sessionId[0] - 'A' + 1;
        if (caseNumber < 1 || caseNumber > 4) return sessionId;
        ChapterDefinition config = ChapterDefinition.Load(chapterId);
        if (config == null) return sessionId;
        string resourcePath = config.GetInvestigationResourcePath(caseNumber, branchId);
        if (string.IsNullOrEmpty(resourcePath)) return sessionId;
        for (int i = 1; i <= config.EvidencePoolFileCount; i++)
            if (resourcePath == config.GetCaseResourcePath(i))
                return ((char)('A' + i - 1)).ToString() + sessionId.Substring(1);
        return sessionId;
    }

    private static ChapterData LoadResource(ChapterDefinition config, string resourcePath)
    {
        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            Debug.LogError("[CASE DATA] Chưa cấu hình đường dẫn JSON hiện trường cho Chapter " + config.chapterId + ".");
            return null;
        }

        TextAsset jsonFile = GameResourceCache.Load<TextAsset>(resourcePath);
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

            if (!string.IsNullOrWhiteSpace(branch.significantEvidenceId) && !correctIds.Contains(branch.significantEvidenceId))
            { Debug.LogError("[CASE DATA] Significant Evidence phải thuộc Correct Evidence."); return null; }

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
    public bool ValidateAllCasesForChapter(int chapterId) => ValidateChapterResources(chapterId);

    public static bool ValidateChapterResources(int chapterId)
    {
        foreach (bool ok in ValidateChapterResourceSteps(chapterId))
            if (!ok) return false;
        return true;
    }

    public static IEnumerable<bool> ValidateChapterResourceSteps(int chapterId)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null) { yield return false; yield break; }

        HashSet<string> chapterEvidenceIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int caseNumber = 1; caseNumber <= config.EvidencePoolFileCount; caseNumber++)
        {
            ChapterData chapter = LoadResource(config, config.GetCaseResourcePath(caseNumber));
            if (chapter == null) { yield return false; yield break; }

            foreach (CaseItemData item in chapter.items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.itemId) || !chapterEvidenceIds.Add(item.itemId.Trim()))
                {
                    Debug.LogError("[CHAPTER VALIDATION] Evidence ID bị rỗng hoặc trùng giữa các Case trong Chapter " + chapterId + ": " +
                        (item != null ? item.itemId : "null"));
                    yield return false; yield break;
                }
            }
            yield return true; // One evidence pool per step.
        }

        if (!MainStoryLoader.ValidateChapterData(chapterId))
        {
            Debug.LogError("[CHAPTER VALIDATION] MainStory/Branch fate không hợp lệ ở Chapter " + chapterId + ".");
            yield return false; yield break;
        }

        yield return true;
        foreach (bool ok in ChapterContentValidator.ValidatePlayableChapterSteps(chapterId, config, chapterEvidenceIds))
        {
            if (!ok)
            {
                Debug.LogError("[CHAPTER VALIDATION] Có dữ liệu hỗ trợ không hợp lệ ở Chapter " + chapterId + ".");
                yield return false; yield break;
            }
            yield return true;
        }

        Debug.Log("[CHAPTER VALIDATION] Đã kiểm tra " + config.EvidencePoolFileCount +
            " Case, " + chapterEvidenceIds.Count + " Evidence ID duy nhất và các JSON liên kết của Chapter " + chapterId + ".");
        yield return true;
    }

}
