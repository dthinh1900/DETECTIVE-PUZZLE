using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Thư viện ảnh nội dung theo Chapter. Chỉ quản lý Background, Character và Evidence.
/// Cipher và ảnh UI không thuộc hệ thống này.
/// </summary>
public static class GameImageLibrary
{
    [Serializable]
    private class LibraryData
    {
        public BackgroundEntry[] backgrounds;
        public CharacterEntry[] characters;
        public InterrogateCharacterEntry[] interrogateCharacters;
        public EvidenceEntry[] evidence;
    }
    [Serializable] private class BackgroundEntry { public string id; public string file; public string group; }
    [Serializable] private class CharacterEntry { public string sourceId; public string imageId; public string file; }
    [Serializable] private class InterrogateCharacterEntry { public string sourceId; public string imageId; public string file; }
    [Serializable] private class EvidenceEntry { public string sourceId; public string imageId; public string file; }

    private static readonly Dictionary<int, LibraryData> DataCache = new Dictionary<int, LibraryData>();
    private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() { ClearCache(); }
    public static void WarmData(int chapterId) { LoadData(chapterId); }

    private static string ChapterFolder(int chapterId) => "GameImages/C" + chapterId;

    private static LibraryData LoadData(int chapterId)
    {
        if (chapterId < 1) return null;
        if (DataCache.TryGetValue(chapterId, out LibraryData cached) && cached != null) return cached;
        string path = ChapterFolder(chapterId) + "/ImageLibrary";
        TextAsset json = GameResourceCache.Load<TextAsset>(path);
        if (json == null)
        {
            Debug.LogWarning("[GAME IMAGE] Chưa có Resources/" + path + ".json. Hãy tạo theo mẫu trong thư mục GameImages.");
            return null;
        }
        LibraryData data = JsonUtility.FromJson<LibraryData>(json.text);
        if (data == null) data = new LibraryData();
        DataCache[chapterId] = data;
        return data;
    }

    private static Sprite LoadSprite(int chapterId, string folder, string file)
    {
        if (string.IsNullOrWhiteSpace(file)) return null;
        string fileValue = file.Trim().Replace('\\', '/');
        string path = ChapterFolder(chapterId) + "/" + folder + "/" + fileValue;
        if (SpriteCache.TryGetValue(path, out Sprite cached) && cached != null) return cached;

        // File có dạng "atlasName/spriteName" thì lấy Sprite con trong Sprite Atlas/Spritesheet.
        int separator = fileValue.LastIndexOf('/');
        if (separator >= 0 && separator < fileValue.Length - 1)
        {
            string atlasPath = ChapterFolder(chapterId) + "/" + folder + "/" + fileValue.Substring(0, separator);
            string spriteName = fileValue.Substring(separator + 1);
            Sprite[] subSprites = GameResourceCache.LoadSprites(atlasPath);
            foreach (Sprite subSprite in subSprites)
            {
                if (subSprite != null && string.Equals(subSprite.name, spriteName, StringComparison.OrdinalIgnoreCase))
                {
                    SpriteCache[path] = subSprite;
                    return subSprite;
                }
            }
            Debug.LogWarning("[GAME IMAGE] Không tìm thấy Sprite con '" + spriteName + "' trong Resources/" + atlasPath + ".png");
            return null;
        }

        Sprite sprite = GameResourceCache.Load<Sprite>(path);
        if (sprite == null) Debug.LogWarning("[GAME IMAGE] Không tìm thấy Sprite: Resources/" + path + ".png");
        else SpriteCache[path] = sprite;
        return sprite;
    }

    public static Sprite GetBackground(int chapterId, string imageId, string group = "Story")
    {
        if (string.IsNullOrWhiteSpace(imageId)) return null;
        LibraryData data = LoadData(chapterId);
        if (data?.backgrounds == null) return null;
        foreach (BackgroundEntry entry in data.backgrounds)
            if (entry != null && string.Equals(entry.id, imageId, StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrWhiteSpace(entry.group) || string.Equals(entry.group, group, StringComparison.OrdinalIgnoreCase)))
                return LoadSprite(chapterId, "Backgrounds", entry.file);
        Debug.LogWarning("[GAME IMAGE] Không khai báo Background ID '" + imageId + "' trong Chapter " + chapterId + ".");
        return null;
    }

    public static Sprite GetCharacter(int chapterId, string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId)) return null;
        LibraryData data = LoadData(chapterId);
        if (data?.characters == null) return null;
        foreach (CharacterEntry entry in data.characters)
            if (entry != null && string.Equals(entry.sourceId, characterId, StringComparison.OrdinalIgnoreCase))
                return LoadSprite(chapterId, "Characters", entry.file);
        return null;
    }

    /// <summary>
    /// Lấy ảnh chân dung riêng dùng trong màn hình Thẩm vấn.
    /// Tách biệt hoàn toàn với ảnh CHAR_### dùng ở các màn hình khác.
    /// </summary>
    public static Sprite GetInterrogateCharacter(int chapterId, string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId)) return null;
        LibraryData data = LoadData(chapterId);
        if (data?.interrogateCharacters == null) return null;
        foreach (InterrogateCharacterEntry entry in data.interrogateCharacters)
            if (entry != null && string.Equals(entry.sourceId, characterId, StringComparison.OrdinalIgnoreCase))
                return LoadSprite(chapterId, "Characters", entry.file);
        Debug.LogWarning("[GAME IMAGE] Không khai báo ảnh Thẩm vấn cho Character ID '" + characterId + "' trong Chapter " + chapterId + ".");
        return null;
    }

    public static Sprite GetCharacterByImageId(int chapterId, string imageId)
    {
        if (string.IsNullOrWhiteSpace(imageId)) return null;
        LibraryData data = LoadData(chapterId);
        if (data?.characters == null) return null;
        foreach (CharacterEntry entry in data.characters)
            if (entry != null && string.Equals(entry.imageId, imageId, StringComparison.OrdinalIgnoreCase))
                return LoadSprite(chapterId, "Characters", entry.file);
        return null;
    }

    public static Sprite GetEvidence(int chapterId, string evidenceId)
    {
        if (string.IsNullOrWhiteSpace(evidenceId)) return null;
        if ((chapterId == 1 || chapterId == 2) && CaseSessionData.IsSessionStarted)
            evidenceId = ChapterDataLoader.GetSourceEvidenceId(chapterId, evidenceId, CaseSessionData.SelectedBranchId);
        LibraryData data = LoadData(chapterId);
        if (data?.evidence == null) return null;
        foreach (EvidenceEntry entry in data.evidence)
            if (entry != null && string.Equals(entry.sourceId, evidenceId, StringComparison.OrdinalIgnoreCase))
                return LoadSprite(chapterId, "Evidence", entry.file);
        return null;
    }

    public static Sprite GetEvidenceByImageId(int chapterId, string imageId)
    {
        if (string.IsNullOrWhiteSpace(imageId)) return null;
        LibraryData data = LoadData(chapterId);
        if (data?.evidence == null) return null;
        foreach (EvidenceEntry entry in data.evidence)
            if (entry != null && string.Equals(entry.imageId, imageId, StringComparison.OrdinalIgnoreCase))
                return LoadSprite(chapterId, "Evidence", entry.file);
        return null;
    }

    public static void ClearSpriteCache() { SpriteCache.Clear(); }

    public static void ClearCache(int chapterId = 0)
    {
        if (chapterId > 0) DataCache.Remove(chapterId); else DataCache.Clear();
        SpriteCache.Clear();
    }
}
