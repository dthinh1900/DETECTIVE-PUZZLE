using UnityEngine;

/// <summary>
/// Lưu huy hiệu độc lập với Save của phiên chơi để không bị mất khi thắng/thua hoặc chơi lại.
/// Mỗi Chapter có 3 nhánh: BR01, BR02, BR03.
/// </summary>
public static class CollectionProgress
{
    private const string BadgeKeyPrefix = "DETECTIVE_PUZZLE_BADGE_";
    private const string SecretClaimedKey = "DETECTIVE_PUZZLE_SECRET_INFO_CLAIMED";

    public static int TotalBadges => 6;

    public static int GetBadgeIndex(int chapterId, string branchId)
    {
        if (chapterId < 1 || chapterId > 2 || string.IsNullOrWhiteSpace(branchId)) return -1;
        int branchIndex;
        switch (branchId.Trim().ToUpperInvariant())
        {
            case "BR01": branchIndex = 0; break;
            case "BR02": branchIndex = 1; break;
            case "BR03": branchIndex = 2; break;
            default: return -1;
        }
        return (chapterId - 1) * 3 + branchIndex;
    }

    public static string GetBadgeId(int index)
    {
        if (index < 0 || index >= TotalBadges) return string.Empty;
        int chapter = index / 3 + 1;
        int branch = index % 3 + 1;
        return "C" + chapter + "_BR0" + branch;
    }

    public static bool HasBadge(int chapterId, string branchId)
    {
        int index = GetBadgeIndex(chapterId, branchId);
        return index >= 0 && PlayerPrefs.GetInt(BadgeKeyPrefix + GetBadgeId(index), 0) == 1;
    }

    /// <summary>Trả true duy nhất ở lần nhận huy hiệu đầu tiên của nhánh.</summary>
    public static bool AwardBadge(int chapterId, string branchId)
    {
        int index = GetBadgeIndex(chapterId, branchId);
        if (index < 0)
        {
            Debug.LogError("[COLLECTION] Không xác định được huy hiệu: Chapter " + chapterId + ", Branch " + branchId);
            return false;
        }

        string key = BadgeKeyPrefix + GetBadgeId(index);
        if (PlayerPrefs.GetInt(key, 0) == 1)
        {
            Debug.Log("[COLLECTION] Huy hiệu đã được nhận trước đó: " + GetBadgeId(index));
            return false;
        }

        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        Debug.Log("[COLLECTION] ĐÃ NHẬN HUY HIỆU: " + GetBadgeId(index));
        return true;
    }

    public static int GetCollectedCount()
    {
        int count = 0;
        for (int i = 0; i < TotalBadges; i++)
            if (PlayerPrefs.GetInt(BadgeKeyPrefix + GetBadgeId(i), 0) == 1) count++;
        return count;
    }

    public static bool HasAllBadges() => GetCollectedCount() == TotalBadges;

    public static bool IsSecretInfoClaimed => PlayerPrefs.GetInt(SecretClaimedKey, 0) == 1;

    public static bool ClaimSecretInfo()
    {
        if (!HasAllBadges() || IsSecretInfoClaimed) return false;
        PlayerPrefs.SetInt(SecretClaimedKey, 1);
        PlayerPrefs.Save();
        Debug.Log("[COLLECTION] Đã mở khóa và nhận thông tin bí mật.");
        return true;
    }

    // Chỉ dùng khi người phát triển muốn reset dữ liệu sưu tầm trong lúc kiểm thử.
    public static void ResetCollectionForTesting()
    {
        for (int i = 0; i < TotalBadges; i++)
            PlayerPrefs.DeleteKey(BadgeKeyPrefix + GetBadgeId(i));
        PlayerPrefs.DeleteKey(SecretClaimedKey);
        PlayerPrefs.Save();
    }
}
