using System;
using System.Collections.Generic;
using UnityEngine;

public static class CipherDataLoader
{
    private static readonly Dictionary<int, CipherChapterData> Cache = new Dictionary<int, CipherChapterData>();
    private static readonly Dictionary<int, string> CacheText = new Dictionary<int, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() { Cache.Clear(); CacheText.Clear(); }

    public static CipherChapterData LoadChapterData(int chapterId, bool forceReload = false)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || string.IsNullOrWhiteSpace(config.cipherResourcePath)) return null;
        TextAsset json = GameResourceCache.Load<TextAsset>(config.cipherResourcePath);
        if (json == null)
        {
            Debug.LogError("[CIPHER] Không tìm thấy Resources/" + config.cipherResourcePath + ".json");
            return null;
        }
        if (!forceReload && Cache.TryGetValue(chapterId, out CipherChapterData cached) &&
            CacheText.TryGetValue(chapterId, out string cachedText) && cachedText == json.text) return cached;

        CipherChapterData data = JsonUtility.FromJson<CipherChapterData>(json.text);
        if (data == null || data.chapterId != chapterId || data.branches == null || data.branches.Count != config.branchCount)
        {
            Debug.LogError("[CIPHER] Cipher JSON Chapter " + chapterId + " không hợp lệ hoặc số Branch không khớp ChapterConfig.");
            return null;
        }

        HashSet<string> branchSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> cipherSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CipherBranchData branch in data.branches)
        {
            if (branch == null || string.IsNullOrWhiteSpace(branch.branchId) || !branchSeen.Add(branch.branchId.Trim()) ||
                (config.branchIds != null && !config.ContainsBranch(branch.branchId)))
            {
                Debug.LogError("[CIPHER] Branch ID thiếu, trùng hoặc không có trong ChapterConfig.");
                return null;
            }
            MainStoryBranchData fate = MainStoryLoader.GetBranchConfiguration(chapterId, branch.branchId);
            if (!MainStoryLoader.IsValidBranchFateForChapterPublic(fate, chapterId))
            {
                Debug.LogError("[CIPHER] Chưa có cấu hình tử vong hợp lệ cho " + branch.branchId);
                return null;
            }
            List<string> deathOrder = fate.GetDeathOrder();
            if (branch.ciphers == null || branch.ciphers.Count != deathOrder.Count)
            {
                Debug.LogError("[CIPHER] Số mật mã phải bằng số mục tiêu không phải hung thủ trong " + branch.branchId);
                return null;
            }
            foreach (CipherEntryData cipher in branch.ciphers)
            {
                if (cipher == null || string.IsNullOrWhiteSpace(cipher.cipherId) ||
                    string.IsNullOrWhiteSpace(cipher.targetCharacterId) || string.IsNullOrWhiteSpace(cipher.imageResourcePath) ||
                    !cipherSeen.Add(cipher.cipherId.Trim()))
                {
                    Debug.LogError("[CIPHER] Mật mã thiếu trường bắt buộc hoặc cipherId trùng trong " + branch.branchId);
                    return null;
                }
                if (cipher.caseNumber < 0 || cipher.caseNumber >= deathOrder.Count ||
                    !string.Equals(cipher.targetCharacterId, deathOrder[cipher.caseNumber], StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogError("[CIPHER] Mục tiêu mật mã " + cipher.cipherId + " không khớp deathOrder của " + branch.branchId);
                    return null;
                }
                if (string.Equals(cipher.targetCharacterId, fate.killerCharacterId, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogError("[CIPHER] Không được tạo mật mã nhắm đến hung thủ: " + branch.branchId);
                    return null;
                }
            }
        }

        foreach (string branchId in config.branchIds ?? new string[0])
            if (!branchSeen.Contains(branchId)) { Debug.LogError("[CIPHER] Thiếu Branch " + branchId); return null; }

        Cache[chapterId] = data;
        CacheText[chapterId] = json.text;
        return data;
    }

    public static CipherChapterData LoadChapter1Data(bool forceReload = false) => LoadChapterData(1, forceReload);

    public static CipherEntryData GetIntroCipher(int chapterId, string branchId)
    {
        CipherBranchData branch = GetBranch(chapterId, branchId);
        return branch?.ciphers?.Find(c => c != null && c.caseNumber == 0);
    }
    public static CipherEntryData GetIntroCipher(string branchId) => GetIntroCipher(1, branchId);

    // Sau MainStory Case N, nhận bản ghi có caseNumber == N. ChapterConfig quyết định có phát hay không.
    public static CipherEntryData GetStoryCipher(int chapterId, string branchId, int completedCaseNumber)
    {
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || !config.HasCipherRewardAfterCase(completedCaseNumber)) return null;
        CipherBranchData branch = GetBranch(chapterId, branchId);
        return branch?.ciphers?.Find(c => c != null && c.caseNumber == completedCaseNumber);
    }
    public static CipherEntryData GetStoryCipher(string branchId, int completedCaseNumber) => GetStoryCipher(1, branchId, completedCaseNumber);

    public static List<CipherEntryData> GetCiphersForBranch(int chapterId, string branchId)
    {
        CipherBranchData branch = GetBranch(chapterId, branchId);
        List<CipherEntryData> result = branch?.ciphers != null ? new List<CipherEntryData>(branch.ciphers) : new List<CipherEntryData>();
        result.RemoveAll(c => c == null);
        result.Sort((a, b) => a.caseNumber.CompareTo(b.caseNumber));
        return result;
    }
    public static List<CipherEntryData> GetCiphersForBranch(string branchId) => GetCiphersForBranch(1, branchId);

    public static Sprite LoadCipherImage(int chapterId, CipherEntryData cipher)
    {
        if (cipher == null || string.IsNullOrWhiteSpace(cipher.imageResourcePath)) return null;
        Sprite sprite = GameResourceCache.Load<Sprite>(cipher.imageResourcePath.Trim());
        if (sprite == null) Debug.LogWarning("[CIPHER] Không tìm thấy Sprite tại Resources/" + cipher.imageResourcePath);
        return sprite;
    }
    public static Sprite LoadCipherImage(CipherEntryData cipher)
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        return LoadCipherImage(chapterId, cipher);
    }

    public static string GetCharacterDisplayName(int chapterId, string characterId) => CharacterDataRepository.GetDisplayName(chapterId, characterId);
    public static string GetCharacterDisplayName(string characterId)
    {
        int chapterId = GameManager.Instance != null ? GameManager.Instance.SelectedChapter : 1;
        return GetCharacterDisplayName(chapterId, characterId);
    }

    private static CipherBranchData GetBranch(int chapterId, string branchId)
    {
        if (string.IsNullOrWhiteSpace(branchId)) return null;
        CipherChapterData data = LoadChapterData(chapterId);
        return data?.branches?.Find(b => b != null && string.Equals(b.branchId, branchId, StringComparison.OrdinalIgnoreCase));
    }
}
