using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class GameResourceCache
{
    private static readonly Dictionary<string, UnityEngine.Object> Assets =
        new Dictionary<string, UnityEngine.Object>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Sprite[]> Atlases =
        new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, object> Parsed = new Dictionary<string, object>();
    private static string Key(Type type, string path) => type.FullName + "|" + path;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { Assets.Clear(); Atlases.Clear(); Parsed.Clear(); }

    public static T Load<T>(string path) where T : UnityEngine.Object
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string key = Key(typeof(T), path);
        if (Assets.TryGetValue(key, out var item) && item != null) return item as T;
        T asset = Resources.Load<T>(path);
        if (asset != null) Assets[key] = asset;
        return asset;
    }

    // Only call for DTOs whose consumers treat the original as read-only.
    // CaseData and SaveData must always be parsed into independent mutable objects.
    public static T ReadOnlyJson<T>(TextAsset asset) where T : class
    {
        if (asset == null) return null;
        string key = typeof(T).FullName + "|" + asset.GetInstanceID();
        if (Parsed.TryGetValue(key, out object value)) return value as T;
        T parsed = JsonUtility.FromJson<T>(asset.text);
        if (parsed != null) Parsed[key] = parsed;
        return parsed;
    }

    public static Sprite[] LoadSprites(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return Array.Empty<Sprite>();
        if (Atlases.TryGetValue(path, out var sprites)) return sprites;
        sprites = Resources.LoadAll<Sprite>(path);
        if (sprites.Length > 0) Atlases[path] = sprites;
        return sprites;
    }

    public static IEnumerator Warm<T>(string path, Action<bool> complete = null) where T : UnityEngine.Object
    {
        string key = Key(typeof(T), path);
        if (Assets.TryGetValue(key, out var existing) && existing != null)
        { complete?.Invoke(true); yield break; }
        ResourceRequest request = Resources.LoadAsync<T>(path);
        yield return request;
        if (request.asset is T asset && asset != null)
        { Assets[key] = asset; complete?.Invoke(true); }
        else { Debug.LogWarning("[PRELOAD] Missing " + path); complete?.Invoke(false); }
    }

    public static void ReleaseChapterImages(int keepChapter = 0)
    {
        var remove = new List<string>();
        foreach (string key in Assets.Keys)
        {
            string path = key.Substring(key.IndexOf('|') + 1);
            if (IsOldImage(path, keepChapter)) remove.Add(key);
        }
        foreach (string key in remove) Assets.Remove(key);
        remove.Clear();
        foreach (string path in Atlases.Keys)
            if (IsOldImage(path, keepChapter)) remove.Add(path);
        foreach (string path in remove) Atlases.Remove(path);
        // Never force-unload a Sprite that may still belong to a live Scene or Save session.
        GameImageLibrary.ClearSpriteCache();
    }

    private static bool IsOldImage(string path, int keep)
    {
        bool chapterImage = path.StartsWith("GameImages/C", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("CipherImages/C", StringComparison.OrdinalIgnoreCase);
        if (!chapterImage || path.EndsWith("/ImageLibrary", StringComparison.OrdinalIgnoreCase)) return false;
        return keep == 0 || !(path.StartsWith("GameImages/C" + keep + "/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("CipherImages/C" + keep + "/", StringComparison.OrdinalIgnoreCase));
    }
}
