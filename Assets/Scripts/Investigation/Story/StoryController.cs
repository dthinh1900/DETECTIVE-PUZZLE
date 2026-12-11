using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StoryController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject sceneStory;
    [SerializeField] private GameObject storyDetailPanel;

    [Header("Danh sach Story")]
    [SerializeField] private Transform storyContent;
    [SerializeField] private Button storyItemPrefab;

    [Header("Icon Story dac biet")]
    [SerializeField] private Sprite questionMarkSprite;

    [Header("Mau nen")]
    [SerializeField]
    private Color lockedColor =
        new Color(0.27f, 0.27f, 0.27f, 1f);

    [SerializeField]
    private Color unlockedColor =
        new Color(1f, 0.9f, 0.65f, 1f);

    [Header("Story Detail")]
    [SerializeField]
    private StoryDetailController storyDetailController;

    private StoryDetailController.ChapterStoryData chapterData;
    private StoryDetailController.BranchStoryData selectedBranch;

    private IEnumerator Start()
    {
        // Cho StoryDetailController khoi tao UI truoc.
        yield return null;

        if (!LoadChapterData())
            yield break;

        if (storyDetailController == null)
        {
            Debug.LogError(
                "StoryController: Chua gan StoryDetailController."
            );
            yield break;
        }

        storyDetailController.SetChapterData(
            chapterData,
            CaseSessionData.SelectedBranchId
        );

        ShowStoryList();
        GenerateStoryItems();

        // Neu vua thu thap Evidence dac biet,
        // tu dong mo Story tuong ung.
        TryOpenPendingSpecialStory();
    }

    private bool LoadChapterData()
    {
        if (GameManager.Instance == null || !CaseSessionData.IsSessionStarted ||
            string.IsNullOrWhiteSpace(CaseSessionData.SelectedBranchId))
        {
            Debug.LogError("StoryController: Chưa có phiên chơi hoặc Branch hợp lệ.");
            return false;
        }

        int chapterId = GameManager.Instance.SelectedChapter;
        ChapterDefinition config = ChapterDefinition.Load(chapterId, true);
        if (config == null || string.IsNullOrWhiteSpace(config.storyResourcePath)) return false;

        TextAsset json = GameResourceCache.Load<TextAsset>(config.storyResourcePath);
        if (json == null)
        {
            Debug.LogError("StoryController: Không tìm thấy Story JSON tại " + config.storyResourcePath);
            return false;
        }

        chapterData = JsonUtility.FromJson<StoryDetailController.ChapterStoryData>(json.text);
        if (chapterData == null || chapterData.branches == null)
        {
            Debug.LogError("Story JSON Chapter " + chapterId + " không hợp lệ hoặc thiếu branches.");
            return false;
        }

        selectedBranch = chapterData.branches == null
            ? null
            : Array.Find(
                chapterData.branches,
                branch => branch != null &&
                string.Equals(
                    branch.branchId,
                    CaseSessionData.SelectedBranchId,
                    StringComparison.OrdinalIgnoreCase
                )
            );
        if (selectedBranch == null)
        {
            Debug.LogError("Không tìm thấy Story của Branch: " + CaseSessionData.SelectedBranchId);
            return false;
        }

        Debug.Log("[STORY] Đã tải " + (selectedBranch.stories != null ? selectedBranch.stories.Length : 0) +
            " Story của Chapter " + chapterId + ", Branch " + selectedBranch.branchId);
        return true;
    }

    private void GenerateStoryItems()
    {
        if (storyContent == null || storyItemPrefab == null)
        {
            Debug.LogError(
                "StoryController: Chua gan Content hoac StoryItemPrefab."
            );
            return;
        }

        if (selectedBranch == null ||
            selectedBranch.stories == null)
        {
            return;
        }

        foreach (Transform child in storyContent)
        {
            Destroy(child.gameObject);
        }

        foreach (
            StoryDetailController.StoryData story
            in selectedBranch.stories
        )
        {
            if (story == null)
                continue;

            // Story đặc biệt chưa xuất hiện trong danh sách cho đến khi nhặt được Special Evidence tương ứng.
            if (string.Equals(story.storyType, "special", StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrWhiteSpace(story.requiredEvidenceId) ||
                 !GameSessionData.IsEvidenceCollectedInAnyCase(story.requiredEvidenceId)))
                continue;

            Button item = Instantiate(
                storyItemPrefab,
                storyContent
            );

            StoryBTN storyButton =
                item.GetComponent<StoryBTN>();

            if (storyButton == null)
            {
                Debug.LogError(
                    "StoryController: Prefab chua co StoryBTN."
                );

                Destroy(item.gameObject);
                continue;
            }

            bool unlocked;

            Sprite[] icons = BuildStoryIcons(
                story,
                out unlocked
            );

            string title =
                string.IsNullOrWhiteSpace(story.title)
                    ? story.storyId
                    : story.title;

            Sprite unlockedBackground = null;
            if (GameManager.Instance != null)
            {
                bool special = string.Equals(story.storyType, "special", StringComparison.OrdinalIgnoreCase);
                title = (special ? "Hội thoại đặc biệt " : "Hội thoại ") + story.caseNumber;
                if (unlocked)
                {
                    string imageId = story.previewImageId;
                    string path = "GameImages/C" + GameManager.Instance.SelectedChapter + "/Backgrounds/" + imageId;
                    if (!string.IsNullOrWhiteSpace(imageId))
                        unlockedBackground = GameResourceCache.Load<Sprite>(path);
                    if (unlockedBackground == null && !string.IsNullOrWhiteSpace(imageId))
                    {
                        Sprite[] sprites = GameResourceCache.LoadSprites(path);
                        if (sprites.Length > 0) unlockedBackground = sprites[0];
                    }
                    if (unlockedBackground == null)
                        Debug.LogWarning("[STORY] Thiếu ảnh nút: " + path);
                }
            }

            storyButton.Setup(
                title,
                icons[0],
                icons[1],
                icons[2],
                unlocked,
                lockedColor,
                unlockedColor,
                () => OpenStory(story),
                unlockedBackground,
                GameManager.Instance != null
            );
        }
    }


    private Sprite[] BuildStoryIcons(
        StoryDetailController.StoryData story,
        out bool unlocked)
    {
        Sprite[] icons = new Sprite[3];
        unlocked = false;

        if (story == null)
            return icons;

        // STORY ĐẶC BIỆT: chỉ hiện dấu hỏi ở ô giữa.
        if (story.storyType == "special")
        {
            icons[1] = questionMarkSprite;

            unlocked =
                !string.IsNullOrWhiteSpace(story.requiredEvidenceId) &&
                GameSessionData.IsEvidenceCollectedInAnyCase(
                    story.requiredEvidenceId
                );

            if (unlocked)
            {
                CollectedEvidenceInfo info =
                    FindCollectedEvidence(story.requiredEvidenceId);

                if (info != null)
                {
                    Sprite resolved = info.evidenceImage != null ? info.evidenceImage : EvidenceSpawner.FindSprite(info.evidenceId);
                    if (resolved != null) icons[1] = resolved;
                }
            }

            return icons;
        }

        // STORY THƯỜNG: mặc định cả 3 ô đều là dấu hỏi.
        if (story.storyType == "normal")
        {
            for (int i = 0; i < 3; i++)
                icons[i] = questionMarkSprite;

            if (story.candidateEvidenceIds == null ||
                story.candidateEvidenceIds.Length == 0)
            {
                Debug.LogWarning(
                    story.storyId +
                    ": Chua khai bao candidateEvidenceIds."
                );

                return icons;
            }

            HashSet<string> countedIds =
                new HashSet<string>();

            int collectedCount = 0;

            foreach (string evidenceId in story.candidateEvidenceIds)
            {
                if (string.IsNullOrWhiteSpace(evidenceId))
                    continue;

                if (!countedIds.Add(evidenceId))
                    continue;

                if (!GameSessionData.IsEvidenceCollectedInAnyCase(evidenceId))
                    continue;

                if (collectedCount < 3)
                {
                    CollectedEvidenceInfo info =
                        FindCollectedEvidence(evidenceId);

                    if (info != null)
                    {
                        Sprite resolved = info.evidenceImage != null ? info.evidenceImage : EvidenceSpawner.FindSprite(info.evidenceId);
                        if (resolved != null) icons[collectedCount] = resolved;
                    }
                }

                collectedCount++;
            }

            int requiredCount =
                Mathf.Max(1, story.requiredEvidenceCount);

            unlocked = collectedCount >= requiredCount;

            return icons;
        }

        Debug.LogWarning(
            story.storyId + ": storyType khong hop le."
        );

        return icons;
    }


    private CollectedEvidenceInfo FindCollectedEvidence(
        string evidenceId)
    {
        List<CollectedEvidenceInfo> collected =
            GameSessionData.GetCollectedEvidence();

        foreach (CollectedEvidenceInfo info in collected)
        {
            if (info != null &&
                info.evidenceId == evidenceId)
            {
                return info;
            }
        }

        return null;
    }

    private bool IsStoryUnlocked(
        StoryDetailController.StoryData story)
    {
        bool unlocked;

        BuildStoryIcons(story, out unlocked);

        return unlocked;
    }

    private void OpenStory(
        StoryDetailController.StoryData story)
    {
        if (story == null || storyDetailController == null)
            return;

        if (!IsStoryUnlocked(story))
        {
            Debug.LogWarning(
                "Story chua du dieu kien mo khoa: " +
                story.storyId
            );
            return;
        }

        storyDetailController.OpenStory(story);
    }

    private void TryOpenPendingSpecialStory()
    {
        string pendingEvidenceId =
            GameSessionData.PendingSpecialEvidenceId;

        if (string.IsNullOrWhiteSpace(pendingEvidenceId))
            return;

        foreach (
            StoryDetailController.StoryData story
            in selectedBranch.stories
        )
        {
            if (story == null ||
                story.storyType != "special")
            {
                continue;
            }

            if (story.requiredEvidenceId != pendingEvidenceId)
                continue;

            GameSessionData.ClearPendingSpecialEvidenceId();

            if (IsStoryUnlocked(story))
            {
                OpenStory(story);

                Debug.Log(
                    "Tu dong mo Story dac biet: " +
                    story.storyId
                );
            }

            return;
        }

        Debug.LogWarning(
            "Khong tim thay Story dac biet cho Evidence: " +
            pendingEvidenceId
        );

        GameSessionData.ClearPendingSpecialEvidenceId();
    }

    public void ShowStoryList()
    {
        if (sceneStory != null)
            sceneStory.SetActive(true);

        if (storyDetailPanel != null)
            storyDetailPanel.SetActive(false);
    }

    public void OnBack()
    {
        SceneTransitionManager.Load("Investigation");
    }
}