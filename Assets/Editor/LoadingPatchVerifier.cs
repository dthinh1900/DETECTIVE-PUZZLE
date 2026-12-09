#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class LoadingPatchVerifier
{
    [MenuItem("DETECTIVE PUZZLE/Verify Loading Patch")]
    public static void Verify()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var errors = new List<string>();
        var build = EditorBuildSettings.scenes.Where(x => x.enabled).ToArray();
        string[] expected = { "StartupLoading", "MainMenu", "ChapterSelect", "CaseIntro",
            "Investigation", "Explore", "Interrogate", "Story", "CaseFile", "MainStory", "Deduction" };
        if (build.Length == 0 || System.IO.Path.GetFileNameWithoutExtension(build[0].path) != "StartupLoading")
            errors.Add("StartupLoading must be the first enabled Build Scene.");
        foreach (string scene in expected)
            if (!build.Any(x => System.IO.Path.GetFileNameWithoutExtension(x.path) == scene))
                errors.Add("Missing enabled Scene: " + scene);

        int json = 0, sprites = 0, audio = 0;
        foreach (string path in GamePreloader.JsonResourcePaths)
        {
            if (AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/" + path + ".json") == null)
                errors.Add("Missing JSON: " + path);
            else json++;
        }
        for (int chapter = 1; chapter <= 2; chapter++)
            foreach (string path in GamePreloader.ChapterImagePaths(chapter))
            {
                string file = "Assets/Resources/" + path + ".png";
                if (!AssetDatabase.LoadAllAssetsAtPath(file).Any(x => x is Sprite))
                    errors.Add("Missing imported Sprite: " + path);
                else sprites++;
            }
        foreach (string name in new[] { "Logo", "Status", "Ornament", "BarFrame", "BarFill", "Tip", "Ready", "Error" })
            if (AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/StartupLoading/" + name + ".png") == null)
                errors.Add("Missing loading texture: " + name);
        var shared = AssetDatabase.LoadAssetAtPath<SharedLoadingAssets>("Assets/Resources/StartupLoading/SharedAssets.asset");
        if (shared == null || shared.assets == null || shared.assets.Any(x => x == null))
            errors.Add("Shared UI/font manifest has missing references.");
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/Audio" }))
        {
            string file = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(file) as AudioImporter;
            if (importer == null) { errors.Add("Missing audio importer: " + file); continue; }
            var settings = importer.defaultSampleSettings;
            if (file.Contains("/SFX/") &&
                (settings.loadType != AudioClipLoadType.DecompressOnLoad ||
                 settings.compressionFormat != AudioCompressionFormat.PCM || importer.loadInBackground))
                errors.Add("SFX settings need checking: " + file);
            audio++;
        }
        if (audio != 13) errors.Add("Expected 13 audio clips; found " + audio);
        // Actual data validation in Unity, with original project's validation rules.
        for (int chapter = 1; chapter <= 2; chapter++)
        {
            try
            {
                var config = ChapterDefinition.Load(chapter);
                if (config != null && config.isPlayable && !ChapterDataLoader.ValidateChapterResources(chapter))
                    errors.Add("Chapter " + chapter + " data validation failed. See Console.");
            }
            catch (System.Exception e) { errors.Add("Chapter " + chapter + ": " + e.Message); }
        }
        foreach (string error in errors) Debug.LogError("[LOADING VERIFY] " + error);
        string result = json + " JSON, " + sprites + " chapter Sprites, " + audio + " audio clips. " +
            (errors.Count == 0 ? "PASS (import/build/data checks)." : errors.Count + " issue(s). See Console.");
        Debug.Log("[LOADING VERIFY] " + result);
        EditorUtility.DisplayDialog("Loading Patch", result + "\nPlay Mode is still required for gameplay testing.", "OK");
    }
}
#endif
