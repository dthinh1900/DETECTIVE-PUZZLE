#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StartupLoadingInstaller
{
    private const string Boot = "Assets/Scenes/StartupLoading.unity";
    private const string Menu = "Assets/Scenes/MainMenu.unity";

    [MenuItem("DETECTIVE PUZZLE/Install Startup Loading")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Menu) == null)
        { EditorUtility.DisplayDialog("Startup Loading", "MainMenu scene not found: " + Menu, "OK"); return; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Boot) == null)
        {
            Scene original = SceneManager.GetActiveScene();
            Scene startup = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(startup);
                new GameObject("StartupLoading").AddComponent<StartupLoadingController>();
                var camera = new GameObject("StartupCamera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 0;
                if (!EditorSceneManager.SaveScene(startup, Boot))
                { Debug.LogError("[STARTUP LOADING] Could not save scene."); return; }
            }
            finally
            {
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(startup, true);
            }
        }
        // Import exact filenames, including textures not yet indexed by FindAssets.
        string[] art = { "Logo", "Status", "Ornament", "BarFrame", "BarFill", "Tip", "Ready", "Error" };
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (string name in art)
        {
            string resourcePath = "StartupLoading/" + name;
            string path = "Assets/Resources/" + resourcePath + ".png";
            if (!System.IO.File.Exists(path))
            {
                EditorUtility.DisplayDialog("Startup Loading", "Missing file: " + path +
                    "\nExtract the patch next to the Assets folder, not inside it.", "OK");
                return;
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                EditorUtility.DisplayDialog("Startup Loading", "Cannot import texture: " + path, "OK");
                return;
            }
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null ||
                Resources.Load<Texture2D>(resourcePath) == null)
            {
                EditorUtility.DisplayDialog("Startup Loading", "Resource could not be loaded: " + resourcePath, "OK");
                return;
            }
        }
        // Preserve all existing scenes and their enabled flags, except required MainMenu.
        var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(Boot, true) };
        bool found = false;
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.path == Boot) continue;
            if (scene.path == Menu) { scenes.Add(new EditorBuildSettingsScene(Menu, true)); found = true; }
            else scenes.Add(scene);
        }
        if (!found) scenes.Insert(1, new EditorBuildSettingsScene(Menu, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Startup Loading", "Installed. StartupLoading is now first in the build scene list. Open Assets/Scenes/StartupLoading and press Play to test.", "OK");
    }

    [MenuItem("DETECTIVE PUZZLE/Remove Startup From Build")]
    public static void RemoveFromBuild()
    {
        var scenes = new List<EditorBuildSettingsScene>();
        foreach (var s in EditorBuildSettings.scenes) if (s.path != Boot) scenes.Add(s);
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[STARTUP LOADING] Removed StartupLoading from build list. Existing assets are preserved.");
    }
}
#endif
