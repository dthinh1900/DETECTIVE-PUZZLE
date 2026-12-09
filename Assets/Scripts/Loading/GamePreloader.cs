using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The manifest is generated from the actual project Resources at patch creation.
// Only assets of the selected chapter are retained as image references.
public static class GamePreloader
{
    private static readonly HashSet<int> Validated = new HashSet<int>();
    private static int warmedChapter;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { Validated.Clear(); warmedChapter = 0; }
    public static bool IsValidated(int chapter) => Validated.Contains(chapter);
    public static void MarkValidated(int chapter) => Validated.Add(chapter);
    private static readonly string[] JsonPaths = {
        "ChapterConfig/Chapter1",
        "ChapterConfig/Chapter2",
        "Chapters/Chapter01/Cases/C1_Vuan1",
        "Chapters/Chapter01/Cases/C1_Vuan2",
        "Chapters/Chapter01/Cases/C1_Vuan3",
        "Chapters/Chapter01/Cases/C1_Vuan4",
        "Chapters/Chapter01/Cases/C1_Vuan5",
        "Chapters/Chapter01/Cases/C1_Vuan6",
        "Chapters/Chapter01/Characters",
        "Chapters/Chapter01/Cipher",
        "Chapters/Chapter01/Deduction",
        "Chapters/Chapter01/EndingDialogue",
        "Chapters/Chapter01/IntroDialogue",
        "Chapters/Chapter01/IntroSummary",
        "Chapters/Chapter01/MainStory",
        "Chapters/Chapter01/Questions",
        "Chapters/Chapter01/Stories",
        "Chapters/Chapter02/Cases/C2_Vuan1",
        "Chapters/Chapter02/Cases/C2_Vuan2",
        "Chapters/Chapter02/Cases/C2_Vuan3",
        "Chapters/Chapter02/Cases/C2_Vuan4",
        "Chapters/Chapter02/Cases/C2_Vuan5",
        "Chapters/Chapter02/Cases/C2_Vuan6",
        "Chapters/Chapter02/Characters",
        "Chapters/Chapter02/Cipher",
        "Chapters/Chapter02/Deduction",
        "Chapters/Chapter02/EndingDialogue",
        "Chapters/Chapter02/IntroDialogue",
        "Chapters/Chapter02/IntroSummary",
        "Chapters/Chapter02/MainStory",
        "Chapters/Chapter02/Questions",
        "Chapters/Chapter02/Stories",
        "GameImages/C1/ImageLibrary",
        "GameImages/C2/ImageLibrary",
    };
    private static readonly string[] SharedSprites = {
        "Collection/Badges/Badge_Locked",
        "Collection/Badges/C1_BR01",
        "Collection/Badges/C1_BR02",
        "Collection/Badges/C1_BR03",
        "Collection/Badges/C2_BR01",
        "Collection/Badges/C2_BR02",
        "Collection/Badges/C2_BR03",
        "Collection/SecretInfoPlaceholder",
    };
    private static readonly string[] Chapter1Images = {
        "CipherImages/C1/C1_BR01_CIPHER_01",
        "CipherImages/C1/C1_BR01_CIPHER_02",
        "CipherImages/C1/C1_BR01_CIPHER_03",
        "CipherImages/C1/C1_BR01_CIPHER_04",
        "CipherImages/C1/C1_BR02_CIPHER_01",
        "CipherImages/C1/C1_BR02_CIPHER_02",
        "CipherImages/C1/C1_BR02_CIPHER_03",
        "CipherImages/C1/C1_BR02_CIPHER_04",
        "CipherImages/C1/C1_BR03_CIPHER_01",
        "CipherImages/C1/C1_BR03_CIPHER_02",
        "CipherImages/C1/C1_BR03_CIPHER_03",
        "CipherImages/C1/C1_BR03_CIPHER_04",
        "GameImages/C1/Backgrounds/BG_Blackout",
        "GameImages/C1/Backgrounds/BG_Explore1",
        "GameImages/C1/Backgrounds/BG_Explore_Bao",
        "GameImages/C1/Backgrounds/BG_Explore_Chi",
        "GameImages/C1/Backgrounds/BG_Explore_Dung",
        "GameImages/C1/Backgrounds/BG_Explore_Giang",
        "GameImages/C1/Backgrounds/BG_Explore_Hai",
        "GameImages/C1/Backgrounds/BG_Hallway",
        "GameImages/C1/Backgrounds/BG_Kitchen",
        "GameImages/C1/Backgrounds/BG_Past_Chat",
        "GameImages/C1/Backgrounds/BG_Past_CLB",
        "GameImages/C1/Backgrounds/BG_Past_SchoolHall",
        "GameImages/C1/Backgrounds/BG_Past_SchoolYard",
        "GameImages/C1/Backgrounds/BG_PlayerRoom",
        "GameImages/C1/Backgrounds/BG_Recon_Bao",
        "GameImages/C1/Backgrounds/BG_Recon_Fade",
        "GameImages/C1/Backgrounds/BG_Recon_Giang",
        "GameImages/C1/Backgrounds/BG_Recon_Hai",
        "GameImages/C1/Backgrounds/BG_Recon_Minh",
        "GameImages/C1/Backgrounds/BG_Story1",
        "GameImages/C1/Backgrounds/BG_Story2",
        "GameImages/C1/Backgrounds/BG_Story3",
        "GameImages/C1/Backgrounds/BG_Story4",
        "GameImages/C1/Backgrounds/StoryPreview_Bao_normal",
        "GameImages/C1/Backgrounds/StoryPreview_Bao_special",
        "GameImages/C1/Backgrounds/StoryPreview_Giang_normal",
        "GameImages/C1/Backgrounds/StoryPreview_Giang_special",
        "GameImages/C1/Backgrounds/StoryPreview_Hai_normal",
        "GameImages/C1/Backgrounds/StoryPreview_Hai_special",
        "GameImages/C1/Backgrounds/StoryPreview_Minh_normal",
        "GameImages/C1/Backgrounds/StoryPreview_Minh_special",
        "GameImages/C1/Characters/CHAR_001",
        "GameImages/C1/Characters/CHAR_002",
        "GameImages/C1/Characters/CHAR_003",
        "GameImages/C1/Characters/CHAR_004",
        "GameImages/C1/Characters/CHAR_005",
        "GameImages/C1/Characters/CHAR_006",
        "GameImages/C1/Characters/CHAR_007",
        "GameImages/C1/Characters/CHAR_008",
        "GameImages/C1/Characters/CHAR_SHADOW",
        "GameImages/C1/Characters/INTER_001",
        "GameImages/C1/Characters/INTER_002",
        "GameImages/C1/Characters/INTER_003",
        "GameImages/C1/Characters/INTER_004",
        "GameImages/C1/Characters/INTER_005",
        "GameImages/C1/Characters/INTER_006",
        "GameImages/C1/Characters/INTER_007",
        "GameImages/C1/Characters/INTER_008",
        "GameImages/C1/Evidence/EVD_001",
        "GameImages/C1/Evidence/EVD_002",
        "GameImages/C1/Evidence/EVD_003",
        "GameImages/C1/Evidence/EVD_004",
        "GameImages/C1/Evidence/EVD_005",
        "GameImages/C1/Evidence/EVD_006",
        "GameImages/C1/Evidence/EVD_007",
        "GameImages/C1/Evidence/EVD_008",
        "GameImages/C1/Evidence/EVD_009",
        "GameImages/C1/Evidence/EVD_010",
        "GameImages/C1/Evidence/EVD_011",
        "GameImages/C1/Evidence/EVD_012",
        "GameImages/C1/Evidence/EVD_013",
        "GameImages/C1/Evidence/EVD_014",
        "GameImages/C1/Evidence/EVD_015",
        "GameImages/C1/Evidence/EVD_016",
        "GameImages/C1/Evidence/EVD_017",
        "GameImages/C1/Evidence/EVD_018",
        "GameImages/C1/Evidence/EVD_019",
        "GameImages/C1/Evidence/EVD_020",
        "GameImages/C1/Evidence/EVD_021",
        "GameImages/C1/Evidence/EVD_022",
        "GameImages/C1/Evidence/EVD_023",
        "GameImages/C1/Evidence/EVD_024",
        "GameImages/C1/Evidence/EVD_025",
        "GameImages/C1/Evidence/EVD_026",
        "GameImages/C1/Evidence/EVD_027",
        "GameImages/C1/Evidence/EVD_028",
        "GameImages/C1/Evidence/EVD_029",
        "GameImages/C1/Evidence/EVD_030",
        "GameImages/C1/Evidence/EVD_031",
        "GameImages/C1/Evidence/EVD_032",
        "GameImages/C1/Evidence/EVD_033",
        "GameImages/C1/Evidence/EVD_034",
        "GameImages/C1/Evidence/EVD_035",
        "GameImages/C1/Evidence/EVD_036",
        "GameImages/C1/Evidence/EVD_037",
        "GameImages/C1/Evidence/EVD_038",
        "GameImages/C1/Evidence/EVD_039",
        "GameImages/C1/Evidence/EVD_040",
        "GameImages/C1/Evidence/EVD_041",
        "GameImages/C1/Evidence/EVD_042",
        "GameImages/C1/Evidence/EVD_043",
        "GameImages/C1/Evidence/EVD_044",
        "GameImages/C1/Evidence/EVD_045",
        "GameImages/C1/Evidence/EVD_046",
        "GameImages/C1/Evidence/EVD_047",
        "GameImages/C1/Evidence/EVD_048",
        "GameImages/C1/Evidence/EVD_049",
        "GameImages/C1/Evidence/EVD_050",
        "GameImages/C1/Evidence/EVD_051",
        "GameImages/C1/Evidence/EVD_052",
        "GameImages/C1/Evidence/EVD_053",
        "GameImages/C1/Evidence/EVD_054",
        "GameImages/C1/Evidence/EVD_055",
        "GameImages/C1/Evidence/EVD_056",
        "GameImages/C1/Evidence/EVD_057",
        "GameImages/C1/Evidence/EVD_058",
        "GameImages/C1/Evidence/EVD_059",
        "GameImages/C1/Evidence/EVD_060",
        "GameImages/C1/Evidence/EVD_061",
        "GameImages/C1/Evidence/EVD_062",
        "GameImages/C1/Evidence/EVD_063",
        "GameImages/C1/Evidence/EVD_064",
        "GameImages/C1/Evidence/EVD_065",
        "GameImages/C1/Evidence/EVD_066",
        "GameImages/C1/Evidence/EVD_067",
        "GameImages/C1/Evidence/EVD_068",
        "GameImages/C1/Evidence/EVD_069",
        "GameImages/C1/Evidence/EVD_070",
        "GameImages/C1/Evidence/EVD_071",
        "GameImages/C1/Evidence/EVD_072",
        "GameImages/C1/Evidence/EVD_073",
        "GameImages/C1/Evidence/EVD_074",
        "GameImages/C1/Evidence/EVD_075",
        "GameImages/C1/Evidence/EVD_076",
        "GameImages/C1/Evidence/EVD_077",
        "GameImages/C1/Evidence/EVD_078",
        "GameImages/C1/Evidence/EVD_079",
        "GameImages/C1/Evidence/EVD_080",
        "GameImages/C1/Evidence/EVD_081",
        "GameImages/C1/Evidence/EVD_082",
        "GameImages/C1/Evidence/EVD_083",
        "GameImages/C1/Evidence/EVD_084",
        "GameImages/C1/Evidence/EVD_085",
        "GameImages/C1/Evidence/EVD_086",
        "GameImages/C1/Evidence/EVD_087",
        "GameImages/C1/Evidence/EVD_088",
        "GameImages/C1/Evidence/EVD_089",
        "GameImages/C1/Evidence/EVD_090",
        "GameImages/C1/Evidence/EVD_091",
        "GameImages/C1/Evidence/EVD_092",
        "GameImages/C1/Evidence/EVD_093",
        "GameImages/C1/Evidence/EVD_094",
        "GameImages/C1/Evidence/EVD_095",
        "GameImages/C1/Evidence/EVD_096",
        "GameImages/C1/Evidence/EVD_097",
        "GameImages/C1/Evidence/EVD_098",
        "GameImages/C1/Evidence/EVD_099",
        "GameImages/C1/Evidence/EVD_100",
        "GameImages/C1/Evidence/EVD_101",
        "GameImages/C1/Evidence/EVD_102",
        "GameImages/C1/Evidence/EVD_103",
        "GameImages/C1/Evidence/EVD_104",
        "GameImages/C1/Evidence/EVD_105",
        "GameImages/C1/Evidence/EVD_106",
        "GameImages/C1/Evidence/EVD_107",
        "GameImages/C1/Evidence/EVD_108",
        "GameImages/C1/Evidence/EVD_109",
        "GameImages/C1/Evidence/EVD_110",
        "GameImages/C1/Evidence/EVD_111",
        "GameImages/C1/Evidence/EVD_112",
        "GameImages/C1/Evidence/EVD_113",
        "GameImages/C1/Evidence/EVD_114",
        "GameImages/C1/Evidence/EVD_115",
        "GameImages/C1/Evidence/EVD_116",
        "GameImages/C1/Evidence/EVD_117",
        "GameImages/C1/Evidence/EVD_118",
        "GameImages/C1/Evidence/EVD_119",
        "GameImages/C1/Evidence/EVD_120",
    };
    private static readonly string[] Chapter2Images = {
        "CipherImages/C2/C2_BR01_CIPHER_01",
        "CipherImages/C2/C2_BR01_CIPHER_02",
        "CipherImages/C2/C2_BR01_CIPHER_03",
        "CipherImages/C2/C2_BR01_CIPHER_04",
        "CipherImages/C2/C2_BR02_CIPHER_01",
        "CipherImages/C2/C2_BR02_CIPHER_02",
        "CipherImages/C2/C2_BR02_CIPHER_03",
        "CipherImages/C2/C2_BR02_CIPHER_04",
        "CipherImages/C2/C2_BR03_CIPHER_01",
        "CipherImages/C2/C2_BR03_CIPHER_02",
        "CipherImages/C2/C2_BR03_CIPHER_03",
        "CipherImages/C2/C2_BR03_CIPHER_04",
        "GameImages/C2/Backgrounds/BG_Explore1",
        "GameImages/C2/Backgrounds/BG_Explore2",
        "GameImages/C2/Backgrounds/BG_Explore3",
        "GameImages/C2/Backgrounds/BG_Explore4",
        "GameImages/C2/Backgrounds/BG_Explore_HANH",
        "GameImages/C2/Backgrounds/BG_Explore_KHAI",
        "GameImages/C2/Backgrounds/BG_Explore_LINH",
        "GameImages/C2/Backgrounds/BG_Explore_PHUC",
        "GameImages/C2/Backgrounds/BG_Explore_SON",
        "GameImages/C2/Backgrounds/BG_Explore_TUAN",
        "GameImages/C2/Backgrounds/BG_IntroCity",
        "GameImages/C2/Backgrounds/BG_Past_HANH",
        "GameImages/C2/Backgrounds/BG_Past_KHAI",
        "GameImages/C2/Backgrounds/BG_Past_LINH",
        "GameImages/C2/Backgrounds/BG_Past_PHUC",
        "GameImages/C2/Backgrounds/BG_Past_SON",
        "GameImages/C2/Backgrounds/BG_Past_TUAN",
        "GameImages/C2/Backgrounds/BG_PlayerRoom",
        "GameImages/C2/Backgrounds/StoryPreview_HANH_normal",
        "GameImages/C2/Backgrounds/StoryPreview_HANH_special",
        "GameImages/C2/Backgrounds/StoryPreview_KHAI_normal",
        "GameImages/C2/Backgrounds/StoryPreview_KHAI_special",
        "GameImages/C2/Backgrounds/StoryPreview_LINH_normal",
        "GameImages/C2/Backgrounds/StoryPreview_LINH_special",
        "GameImages/C2/Backgrounds/StoryPreview_PHUC_normal",
        "GameImages/C2/Backgrounds/StoryPreview_PHUC_special",
        "GameImages/C2/Backgrounds/StoryPreview_SON_normal",
        "GameImages/C2/Backgrounds/StoryPreview_SON_special",
        "GameImages/C2/Backgrounds/StoryPreview_TUAN_normal",
        "GameImages/C2/Backgrounds/StoryPreview_TUAN_special",
        "GameImages/C2/Characters/CHAR_001",
        "GameImages/C2/Characters/CHAR_002",
        "GameImages/C2/Characters/CHAR_003",
        "GameImages/C2/Characters/CHAR_004",
        "GameImages/C2/Characters/CHAR_005",
        "GameImages/C2/Characters/CHAR_006",
        "GameImages/C2/Characters/CHAR_007",
        "GameImages/C2/Characters/CHAR_008",
        "GameImages/C2/Characters/CHAR_009",
        "GameImages/C2/Characters/CHAR_010",
        "GameImages/C2/Characters/CHAR_011",
        "GameImages/C2/Characters/CHAR_012",
        "GameImages/C2/Characters/CHAR_013",
        "GameImages/C2/Characters/CHAR_SHADOW",
        "GameImages/C2/Characters/INTER_001",
        "GameImages/C2/Characters/INTER_002",
        "GameImages/C2/Characters/INTER_003",
        "GameImages/C2/Characters/INTER_004",
        "GameImages/C2/Characters/INTER_005",
        "GameImages/C2/Characters/INTER_006",
        "GameImages/C2/Characters/INTER_007",
        "GameImages/C2/Characters/INTER_008",
        "GameImages/C2/Characters/INTER_009",
        "GameImages/C2/Characters/INTER_010",
        "GameImages/C2/Characters/INTER_011",
        "GameImages/C2/Characters/INTER_012",
        "GameImages/C2/Characters/INTER_013",
        "GameImages/C2/Evidence/EVD_001",
        "GameImages/C2/Evidence/EVD_002",
        "GameImages/C2/Evidence/EVD_003",
        "GameImages/C2/Evidence/EVD_004",
        "GameImages/C2/Evidence/EVD_005",
        "GameImages/C2/Evidence/EVD_006",
        "GameImages/C2/Evidence/EVD_007",
        "GameImages/C2/Evidence/EVD_008",
        "GameImages/C2/Evidence/EVD_009",
        "GameImages/C2/Evidence/EVD_010",
        "GameImages/C2/Evidence/EVD_011",
        "GameImages/C2/Evidence/EVD_012",
        "GameImages/C2/Evidence/EVD_013",
        "GameImages/C2/Evidence/EVD_014",
        "GameImages/C2/Evidence/EVD_015",
        "GameImages/C2/Evidence/EVD_016",
        "GameImages/C2/Evidence/EVD_017",
        "GameImages/C2/Evidence/EVD_018",
        "GameImages/C2/Evidence/EVD_019",
        "GameImages/C2/Evidence/EVD_020",
        "GameImages/C2/Evidence/EVD_021",
        "GameImages/C2/Evidence/EVD_022",
        "GameImages/C2/Evidence/EVD_023",
        "GameImages/C2/Evidence/EVD_024",
        "GameImages/C2/Evidence/EVD_025",
        "GameImages/C2/Evidence/EVD_026",
        "GameImages/C2/Evidence/EVD_027",
        "GameImages/C2/Evidence/EVD_028",
        "GameImages/C2/Evidence/EVD_029",
        "GameImages/C2/Evidence/EVD_030",
        "GameImages/C2/Evidence/EVD_031",
        "GameImages/C2/Evidence/EVD_032",
        "GameImages/C2/Evidence/EVD_033",
        "GameImages/C2/Evidence/EVD_034",
        "GameImages/C2/Evidence/EVD_035",
        "GameImages/C2/Evidence/EVD_036",
        "GameImages/C2/Evidence/EVD_037",
        "GameImages/C2/Evidence/EVD_038",
        "GameImages/C2/Evidence/EVD_039",
        "GameImages/C2/Evidence/EVD_040",
        "GameImages/C2/Evidence/EVD_041",
        "GameImages/C2/Evidence/EVD_042",
        "GameImages/C2/Evidence/EVD_043",
        "GameImages/C2/Evidence/EVD_044",
        "GameImages/C2/Evidence/EVD_045",
        "GameImages/C2/Evidence/EVD_046",
        "GameImages/C2/Evidence/EVD_047",
        "GameImages/C2/Evidence/EVD_048",
        "GameImages/C2/Evidence/EVD_049",
        "GameImages/C2/Evidence/EVD_050",
        "GameImages/C2/Evidence/EVD_051",
        "GameImages/C2/Evidence/EVD_052",
        "GameImages/C2/Evidence/EVD_053",
        "GameImages/C2/Evidence/EVD_054",
        "GameImages/C2/Evidence/EVD_055",
        "GameImages/C2/Evidence/EVD_056",
        "GameImages/C2/Evidence/EVD_057",
        "GameImages/C2/Evidence/EVD_058",
        "GameImages/C2/Evidence/EVD_059",
        "GameImages/C2/Evidence/EVD_060",
        "GameImages/C2/Evidence/EVD_061",
        "GameImages/C2/Evidence/EVD_062",
        "GameImages/C2/Evidence/EVD_063",
        "GameImages/C2/Evidence/EVD_064",
        "GameImages/C2/Evidence/EVD_065",
        "GameImages/C2/Evidence/EVD_066",
        "GameImages/C2/Evidence/EVD_067",
        "GameImages/C2/Evidence/EVD_068",
        "GameImages/C2/Evidence/EVD_069",
        "GameImages/C2/Evidence/EVD_070",
        "GameImages/C2/Evidence/EVD_071",
        "GameImages/C2/Evidence/EVD_072",
        "GameImages/C2/Evidence/EVD_073",
        "GameImages/C2/Evidence/EVD_074",
        "GameImages/C2/Evidence/EVD_075",
        "GameImages/C2/Evidence/EVD_076",
        "GameImages/C2/Evidence/EVD_077",
        "GameImages/C2/Evidence/EVD_078",
        "GameImages/C2/Evidence/EVD_079",
        "GameImages/C2/Evidence/EVD_080",
        "GameImages/C2/Evidence/EVD_081",
        "GameImages/C2/Evidence/EVD_082",
        "GameImages/C2/Evidence/EVD_083",
        "GameImages/C2/Evidence/EVD_084",
        "GameImages/C2/Evidence/EVD_085",
        "GameImages/C2/Evidence/EVD_086",
        "GameImages/C2/Evidence/EVD_087",
        "GameImages/C2/Evidence/EVD_088",
        "GameImages/C2/Evidence/EVD_089",
        "GameImages/C2/Evidence/EVD_090",
        "GameImages/C2/Evidence/EVD_091",
        "GameImages/C2/Evidence/EVD_092",
        "GameImages/C2/Evidence/EVD_093",
        "GameImages/C2/Evidence/EVD_094",
        "GameImages/C2/Evidence/EVD_095",
        "GameImages/C2/Evidence/EVD_096",
        "GameImages/C2/Evidence/EVD_097",
        "GameImages/C2/Evidence/EVD_098",
        "GameImages/C2/Evidence/EVD_099",
        "GameImages/C2/Evidence/EVD_100",
        "GameImages/C2/Evidence/EVD_101",
        "GameImages/C2/Evidence/EVD_102",
        "GameImages/C2/Evidence/EVD_103",
        "GameImages/C2/Evidence/EVD_104",
        "GameImages/C2/Evidence/EVD_105",
        "GameImages/C2/Evidence/EVD_106",
        "GameImages/C2/Evidence/EVD_107",
        "GameImages/C2/Evidence/EVD_108",
        "GameImages/C2/Evidence/EVD_109",
        "GameImages/C2/Evidence/EVD_110",
        "GameImages/C2/Evidence/EVD_111",
        "GameImages/C2/Evidence/EVD_112",
        "GameImages/C2/Evidence/EVD_113",
        "GameImages/C2/Evidence/EVD_114",
        "GameImages/C2/Evidence/EVD_115",
        "GameImages/C2/Evidence/EVD_116",
        "GameImages/C2/Evidence/EVD_117",
        "GameImages/C2/Evidence/EVD_118",
        "GameImages/C2/Evidence/EVD_119",
        "GameImages/C2/Evidence/EVD_120",
    };

    public static IEnumerable<string> JsonResourcePaths => JsonPaths;
    public static IEnumerable<string> ChapterImagePaths(int chapter) => chapter == 1 ? Chapter1Images : Chapter2Images;

    public static IEnumerator Startup(Action<float> progress)
    {
        // AudioClip references are also retained by AudioManager.
        yield return AudioManager.Ensure().PreloadAudio(p => progress?.Invoke(p * .40f));
        // Only chapter configurations are needed to present the chapter selection.
        // Full chapter JSON, validation and images are deferred to Chapter().
        for (int chapter = 1; chapter <= 2; chapter++)
        {
            yield return GameResourceCache.Warm<TextAsset>("ChapterConfig/Chapter" + chapter);
            ChapterDefinition.Load(chapter);
            progress?.Invoke(.40f + .20f * chapter / 2f);
            yield return null;
        }
        for (int i = 0; i < SharedSprites.Length; i++)
        {
            yield return GameResourceCache.Warm<Sprite>(SharedSprites[i]);
            progress?.Invoke(.60f + .35f * (i + 1) / SharedSprites.Length);
            yield return null;
        }
        yield return GameResourceCache.Warm<SharedLoadingAssets>("StartupLoading/SharedAssets");
        progress?.Invoke(.98f);
        yield return null;
        // MainMenu loads the remaining serialized dependencies when its Scene loads.
        GameSaveManager.HasSave(); // read only; never modify the save during startup
        progress?.Invoke(1f);
    }

    public static IEnumerator Chapter(int chapter, Action<float> progress)
    {
        if (chapter != 1 && chapter != 2) yield break;
        if (warmedChapter != chapter)
        {
            GameResourceCache.ReleaseChapterImages(chapter);
            yield return Resources.UnloadUnusedAssets();
            warmedChapter = 0;
        }
        // Warm only the selected chapter's JSON and mapping data, after Loading is visible.
        var selectedJson = new List<string>();
        string chapterFolder = "Chapters/Chapter0" + chapter + "/";
        foreach (string path in JsonPaths)
            if (path == "ChapterConfig/Chapter" + chapter ||
                path.StartsWith(chapterFolder, StringComparison.Ordinal) ||
                path == "GameImages/C" + chapter + "/ImageLibrary")
                selectedJson.Add(path);

        for (int i = 0; i < selectedJson.Count; i++)
        {
            yield return GameResourceCache.Warm<TextAsset>(selectedJson[i]);
            progress?.Invoke(.15f * (i + 1) / selectedJson.Count);
            yield return null; // also yield on cache hits
        }
        ChapterDefinition config = ChapterDefinition.Load(chapter, true);
        if (config == null) throw new InvalidOperationException("[PRELOAD] Invalid chapter " + chapter);
        GameImageLibrary.WarmData(chapter);
        yield return null;
        CharacterDataRepository.Load(chapter);
        yield return null;
        GameResourceCache.ReadOnlyJson<PanelQues.InterrogateData>(
            GameResourceCache.Load<TextAsset>(config.questionsResourcePath));
        yield return null;
        GameResourceCache.ReadOnlyJson<MainStoryData>(
            GameResourceCache.Load<TextAsset>(config.mainStoryResourcePath));
        progress?.Invoke(.20f);
        yield return null;
        string[] paths = chapter == 1 ? Chapter1Images : Chapter2Images;
        int missing = 0;
        for (int i = 0; i < paths.Length; i++)
        {
            yield return GameResourceCache.Warm<Sprite>(paths[i], ok => { if (!ok) missing++; });
            progress?.Invoke(.20f + .80f * (i + 1) / paths.Length);
            if ((i + 1) % 4 == 0) yield return null; // keep UI responsive on batches of cache hits
        }
        warmedChapter = chapter;
        Debug.Log("[PRELOAD] Chapter " + chapter + ": " + (paths.Length - missing) +
            "/" + paths.Length + " image resources loaded. Missing: " + missing);
        progress?.Invoke(1f);
    }

    public static void ReleaseImages()
    {
        GameResourceCache.ReleaseChapterImages();
        warmedChapter = 0;
    }

    // Keep existing validation rules; a successful check can be reused for this process.
    public static bool ValidateChapter(int chapter)
    {
        if (IsValidated(chapter)) return true;
        var gm = GameManager.Instance;
        var loader = gm != null ? gm.GetComponent<ChapterDataLoader>() : null;
        if (loader == null) return false;
        if (!loader.ValidateAllCasesForChapter(chapter)) return false;
        MarkValidated(chapter);
        return true;
    }
    // Main-thread validation, one bounded group per frame; retain the synchronous API for editor tools.
    public static IEnumerator ValidateChapterAsync(int chapter, Action<bool> complete)
    {
        if (IsValidated(chapter)) { complete?.Invoke(true); yield break; }
        var gm = GameManager.Instance;
        if (gm == null || gm.GetComponent<ChapterDataLoader>() == null)
        { complete?.Invoke(false); yield break; }

        foreach (bool ok in ChapterDataLoader.ValidateChapterResourceSteps(chapter))
        {
            if (!ok) { complete?.Invoke(false); yield break; }
            yield return null;
        }
        MarkValidated(chapter);
        complete?.Invoke(true);
    }
}
