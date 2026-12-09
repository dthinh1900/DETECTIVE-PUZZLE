using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Đọc thông tin nhân vật theo chapter từ JSON Resources.</summary>
public static class CharacterDataRepository
{
    private static readonly Dictionary<int, CaseCharacterListData> Cache = new Dictionary<int, CaseCharacterListData>();
    private static readonly Dictionary<int, string> CacheText = new Dictionary<int, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() { ClearCache(); }

    public static CaseCharacterListData Load(int chapterId, bool forceReload = false)
    {
        if (!forceReload && Cache.TryGetValue(chapterId, out CaseCharacterListData cached) && cached != null)
            return cached;

        ChapterDefinition config = ChapterDefinition.Load(chapterId);
        if (config == null || string.IsNullOrWhiteSpace(config.charactersResourcePath))
            return null;

        TextAsset json = GameResourceCache.Load<TextAsset>(config.charactersResourcePath);
        if (json == null)
        {
            Debug.LogError("[CHARACTERS] Không tìm thấy Resources/" + config.charactersResourcePath + ".json");
            return null;
        }

        if (!forceReload && Cache.TryGetValue(chapterId, out cached) &&
            CacheText.TryGetValue(chapterId, out string oldText) && oldText == json.text)
            return cached;

        CaseCharacterListData data = JsonUtility.FromJson<CaseCharacterListData>(json.text);
        if (data == null || data.characters == null)
        {
            Debug.LogError("[CHARACTERS] JSON nhân vật Chapter " + chapterId + " không hợp lệ.");
            return null;
        }

        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CaseCharacterInfo character in data.characters)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.characterId) ||
                string.IsNullOrWhiteSpace(character.characterName) || !ids.Add(character.characterId.Trim()))
            {
                Debug.LogError("[CHARACTERS] Chapter " + chapterId + " có nhân vật thiếu ID/tên hoặc ID trùng.");
                return null;
            }
        }

        Cache[chapterId] = data;
        CacheText[chapterId] = json.text;
        return data;
    }

    public static CaseCharacterInfo Get(int chapterId, string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId)) return null;
        CaseCharacterListData data = Load(chapterId);
        if (data == null) return null;
        foreach (CaseCharacterInfo character in data.characters)
            if (character != null && string.Equals(character.characterId, characterId, StringComparison.OrdinalIgnoreCase))
                return character;
        return null;
    }

    public static string GetDisplayName(int chapterId, string characterId)
    {
        if (string.Equals(characterId?.Trim(), "THINH", StringComparison.OrdinalIgnoreCase))
            return "Thịnh";

        CaseCharacterInfo character = Get(chapterId, characterId);
        return character != null && !string.IsNullOrWhiteSpace(character.characterName)
            ? character.characterName
            : (characterId ?? "Chưa xác định");
    }

    public static Sprite LoadPortrait(int chapterId, string characterId)
    {
        CaseCharacterInfo character = Get(chapterId, characterId);
        if (character == null) return null;

        // Ảnh mới lấy từ thư viện tập trung. characterId nghiệp vụ (BAO, CHI...) được giữ nguyên;
        // imageId CHAR_001... được ánh xạ trong GameImages/C{chapter}/ImageLibrary.json.
        Sprite librarySprite = GameImageLibrary.GetCharacter(chapterId, character.characterId);
        if (librarySprite != null) return librarySprite;

        // CƠ CHẾ ẢNH CŨ ĐÃ TẠM KHÓA ĐỂ KIỂM THỬ THƯ VIỆN MỚI.
        // Không fallback sang portraitResourcePath / CharacterPortraits nữa.
        // Nếu thiếu ảnh, bổ sung mapping trong Resources/GameImages/C{chapterId}/ImageLibrary.json.
        return null;
    }

    public static string GetCharacterIdByName(int chapterId, string characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName)) return null;
        CaseCharacterListData data = Load(chapterId);
        if (data == null) return null;
        foreach (CaseCharacterInfo character in data.characters)
        {
            if (character != null && string.Equals(character.characterName, characterName.Trim(), StringComparison.OrdinalIgnoreCase))
                return character.characterId;
        }
        return null;
    }

    public static void ClearCache(int chapterId = 0)
    {
        if (chapterId > 0)
        {
            Cache.Remove(chapterId);
            CacheText.Remove(chapterId);
        }
        else
        {
            Cache.Clear();
            CacheText.Clear();
        }
    }

    public static List<string> GetCharacterIds(int chapterId)
    {
        List<string> result = new List<string>();
        CaseCharacterListData data = Load(chapterId);
        if (data == null) return result;
        foreach (CaseCharacterInfo character in data.characters)
            if (character != null && !string.IsNullOrWhiteSpace(character.characterId)) result.Add(character.characterId);
        return result;
    }
}
