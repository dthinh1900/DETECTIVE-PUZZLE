
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StoryBTN : MonoBehaviour
{
    [Header("Button")]
    [SerializeField] private Button button;

    [Header("Story Title")]
    [SerializeField] private TMP_Text titleText;

    [Header("Background")]
    [SerializeField] private Image backgroundImage;

    [Header("Item Icons")]
    [SerializeField] private Transform iconsRoot;
    [SerializeField] private Image icon1;
    [SerializeField] private Image icon2;
    [SerializeField] private Image icon3;

    public void Setup(
        string title,
        Sprite itemSprite1,
        Sprite itemSprite2,
        Sprite itemSprite3,
        bool unlocked,
        Color lockedColor,
        Color unlockedColor,
        Action onClick,
        Sprite unlockedBackground = null,
        bool compactTitle = false)
    {
        CacheReferences();

        bool useArtwork = unlocked && unlockedBackground != null && backgroundImage != null;
        if (titleText != null)
        {
            titleText.text = title;
            titleText.gameObject.SetActive(true);
            if (compactTitle)
            {
                RectTransform titleRect = titleText.rectTransform;
                titleRect.localScale = Vector3.one;
                titleRect.anchorMin = new Vector2(0.05f, 0.64f);
                titleRect.anchorMax = new Vector2(0.95f, 0.94f);
                titleRect.offsetMin = Vector2.zero;
                titleRect.offsetMax = Vector2.zero;
                titleText.color = useArtwork ? Color.white : new Color(0.32f, 0.13f, 0.04f);
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 14;
                titleText.fontSizeMax = 25;
                titleText.alignment = TextAlignmentOptions.Center;
                titleText.raycastTarget = false;
            }
        }

        if (useArtwork)
        {
            backgroundImage.sprite = unlockedBackground;
            backgroundImage.type = Image.Type.Simple;
            // Giữ đúng RectTransform BG và khung vàng gốc; chỉ thay nền.
            backgroundImage.preserveAspect = false;
            if (titleText != null)
            {
                RectTransform titleRect = titleText.rectTransform;
                GameObject shade = new GameObject("StoryTitleShade", typeof(RectTransform), typeof(Image));
                shade.transform.SetParent(titleRect.parent, false);
                shade.transform.SetSiblingIndex(titleRect.GetSiblingIndex());
                RectTransform shadeRect = shade.GetComponent<RectTransform>();
                shadeRect.anchorMin = titleRect.anchorMin;
                shadeRect.anchorMax = titleRect.anchorMax;
                shadeRect.offsetMin = Vector2.zero;
                shadeRect.offsetMax = Vector2.zero;
                Image shadeImage = shade.GetComponent<Image>();
                shadeImage.color = new Color(0.18f, 0.10f, 0.05f, 0.72f);
                shadeImage.raycastTarget = false;
            }
        }

        // Nền luôn màu trắng.
        if (backgroundImage != null)
            backgroundImage.color = Color.white;

        if (unlocked)
        {
            // Đã đủ vật chứng: ẩn toàn bộ icon.
            if (icon1 != null)
                icon1.gameObject.SetActive(false);

            if (icon2 != null)
                icon2.gameObject.SetActive(false);

            if (icon3 != null)
                icon3.gameObject.SetActive(false);
        }
        else
        {
            // Story đặc biệt: chỉ hiển thị ô giữa.
            bool isSpecialStory =
                itemSprite1 == null &&
                itemSprite2 != null &&
                itemSprite3 == null;

            if (icon1 != null)
                icon1.gameObject.SetActive(!isSpecialStory);

            if (icon2 != null)
                icon2.gameObject.SetActive(true);

            if (icon3 != null)
                icon3.gameObject.SetActive(!isSpecialStory);

            // Chỉ thay Sprite, giữ nguyên kích thước và vị trí.
            SetIcon(icon1, itemSprite1);
            SetIcon(icon2, itemSprite2);
            SetIcon(icon3, itemSprite3);
        }

        if (button != null)
        {
            button.interactable = unlocked;

            button.onClick.RemoveAllListeners();

            button.onClick.AddListener(() =>
            {
                onClick?.Invoke();
            });
        }

        if (iconsRoot != null)
            iconsRoot.gameObject.SetActive(!unlocked);
    }

    private void CacheReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (titleText == null)
        {
            titleText = transform
                .Find("StoryTitle")
                ?.GetComponent<TMP_Text>();
        }

        if (iconsRoot == null)
            iconsRoot = transform.Find("ItemIcons");

        if (icon1 == null && iconsRoot != null)
        {
            icon1 = iconsRoot
                .Find("Icon_Item_1")
                ?.GetComponent<Image>();
        }

        if (icon2 == null && iconsRoot != null)
        {
            icon2 = iconsRoot
                .Find("Icon_Item_2")
                ?.GetComponent<Image>();
        }

        if (icon3 == null && iconsRoot != null)
        {
            icon3 = iconsRoot
                .Find("Icon_Item_3")
                ?.GetComponent<Image>();
        }

        if (backgroundImage == null)
        {
            Transform bg = transform.Find("BG");

            if (bg != null)
                backgroundImage = bg.GetComponent<Image>();

            if (backgroundImage == null)
                backgroundImage = GetComponent<Image>();
        }
    }

    private void SetIcon(Image icon, Sprite sprite)
    {
        if (icon == null)
            return;

        if (sprite != null)
            icon.sprite = sprite;

        icon.enabled = true;

        // Giữ nguyên tỷ lệ và hiển thị toàn bộ ảnh.
        icon.preserveAspect = true;
    }
}
