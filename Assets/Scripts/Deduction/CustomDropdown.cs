using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime popup for the existing TMP_Dropdown. The latter remains the data/value
/// adapter; the existing authored Template/BG is cloned for the popup.
/// No Inspector assignments are required.
/// </summary>
[DisallowMultipleComponent]
public sealed class CustomDropdown : MonoBehaviour
{
    private static CustomDropdown opened;
    private TMP_Dropdown source;
    private Button trigger;
    private GameObject overlay;
    private RectTransform canvasRect;
    private Vector2 canvasSize;
    private bool initialized;
    private bool visualStateKnown;
    private bool lastEnabled;
    private Material grayMaterial;
    private readonly List<Image> fieldImages = new List<Image>();
    private readonly List<Material> fieldMaterials = new List<Material>();
    private readonly List<Color> fieldColors = new List<Color>();
    private Color captionColor;
    private const float TextLeft = 24f;
    private const float TextRight = 9f;
    private const float RowGap = 1f;
    private const float ScrollSpace = 13f;

    public static void Install(TMP_Dropdown dropdown)
    {
        if (dropdown == null) return;
        CustomDropdown custom = dropdown.GetComponent<CustomDropdown>();
        if (custom == null) custom = dropdown.gameObject.AddComponent<CustomDropdown>();
        custom.Initialize(dropdown);
    }

    private void Initialize(TMP_Dropdown dropdown)
    {
        source = dropdown;
        if (initialized)
        {
            SyncInteractable();
            return;
        }

        // Keep the original selected field, arrow, caption and serialized value.
        // Only disable the stock popup behaviour. A transparent Button handles clicks.
        source.Hide();
        source.enabled = false;
        // Cache the authored field and arrow images, not the popup Template.
        foreach (Image fieldImage in source.GetComponentsInChildren<Image>(true))
        {
            if (source.template != null &&
                (fieldImage.transform == source.template || fieldImage.transform.IsChildOf(source.template)))
                continue;
            fieldImages.Add(fieldImage);
            fieldMaterials.Add(fieldImage.material);
            fieldColors.Add(fieldImage.color);
        }
        if (source.captionText != null) captionColor = source.captionText.color;
        RectTransform hit = CreateRect("CustomDropdown_Trigger", transform);
        Stretch(hit, 0f, 0f, 0f, 0f);
        Image image = hit.gameObject.AddComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = true;
        trigger = hit.gameObject.AddComponent<Button>();
        trigger.targetGraphic = image;
        trigger.transition = Selectable.Transition.None;
        Navigation nav = trigger.navigation;
        nav.mode = Navigation.Mode.None;
        trigger.navigation = nav;
        trigger.interactable = source.interactable;
        trigger.onClick.AddListener(TogglePopup);
        hit.SetAsLastSibling();

        // The same caption is used after a choice, with wrapping and autosizing.
        if (source.captionText != null)
        {
            source.captionText.enableAutoSizing = true;
            source.captionText.fontSizeMin = 10f;
            source.captionText.fontSizeMax = 14f;
            source.captionText.textWrappingMode = TextWrappingModes.Normal;
            source.captionText.overflowMode = TextOverflowModes.Ellipsis;
        }
        initialized = true;
        SyncInteractable();
    }

    private void SyncInteractable()
    {
        if (source == null || trigger == null) return;
        bool canChoose = source.interactable && source.options != null && source.options.Count > 1;
        trigger.interactable = canChoose;
        if (visualStateKnown && lastEnabled == canChoose) return;
        visualStateKnown = true;
        lastEnabled = canChoose;
        if (!canChoose && grayMaterial == null)
        {
            Shader shader = GameResourceCache.Load<Shader>("UI/DropdownGrayscale");
            if (shader != null && shader.isSupported)
                grayMaterial = new Material(shader);
        }
        for (int i = 0; i < fieldImages.Count; i++)
        {
            Image fieldImage = fieldImages[i];
            if (fieldImage == null) continue;
            fieldImage.material = !canChoose && grayMaterial != null
                ? grayMaterial : fieldMaterials[i];
            fieldImage.color = canChoose || grayMaterial != null
                ? fieldColors[i] : new Color(0.50f, 0.55f, 0.74f, fieldColors[i].a);
            // Clear the old TMP selectable's CanvasRenderer color tween.
            fieldImage.canvasRenderer.SetColor(Color.white);
        }
        if (source.captionText != null)
            source.captionText.color = canChoose ? captionColor : new Color32(83, 83, 83, 255);
        if (!canChoose) Close();
    }

    private void TogglePopup()
    {
        if (overlay != null) Close();
        else Open();
    }

    private void Open()
    {
        if (source == null || !source.interactable || source.options.Count <= 1 ||
            trigger == null || !trigger.IsInteractable() || source.template == null)
            return;

        if (opened != null && opened != this) opened.Close();
        Canvas parentCanvas = source.GetComponentInParent<Canvas>();
        if (parentCanvas == null) return;
        canvasRect = parentCanvas.rootCanvas.transform as RectTransform;
        RectTransform sourceRect = source.transform as RectTransform;
        if (canvasRect == null || sourceRect == null) return;
        Canvas.ForceUpdateCanvases();

        Rect area = canvasRect.rect;
        if (area.width <= 0f || area.height <= 0f ||
            sourceRect.rect.width <= 0f || sourceRect.rect.height <= 0f) return;
        Vector3[] corners = new Vector3[4];
        sourceRect.GetWorldCorners(corners);
        Vector3 bottomLeft = canvasRect.InverseTransformPoint(corners[0]);
        Vector3 topRight = canvasRect.InverseTransformPoint(corners[2]);
        float sx = Mathf.Max(0.01f, (topRight.x - bottomLeft.x) / sourceRect.rect.width);
        float sy = Mathf.Max(0.01f, (topRight.y - bottomLeft.y) / sourceRect.rect.height);
        float safe = Mathf.Min(10f, area.height * 0.025f);
        float width = Mathf.Min(sourceRect.rect.width, (area.width - safe * 2f) / sx);
        if (width <= 30f) return;

        RectTransform overlayRect = CreateRect("CustomDropdown_Overlay", canvasRect);
        overlay = overlayRect.gameObject;
        Stretch(overlayRect, 0f, 0f, 0f, 0f);
        overlayRect.SetAsLastSibling();
        Image blockerImage = overlay.AddComponent<Image>();
        blockerImage.color = Color.clear;
        blockerImage.raycastTarget = true;
        Button blocker = overlay.AddComponent<Button>();
        blocker.targetGraphic = blockerImage;
        blocker.transition = Selectable.Transition.None;
        Navigation blockerNav = blocker.navigation;
        blockerNav.mode = Navigation.Mode.None;
        blocker.navigation = blockerNav;
        blocker.onClick.AddListener(Close);

        // Reuse the authored Template, including BG sprite and scrollbar.
        // No new graphical frame is drawn; the original template remains inactive.
        RectTransform panel = Instantiate(source.template, overlayRect, false);
        panel.name = "Popup_Template";
        panel.gameObject.SetActive(false);
        panel.anchorMin = panel.anchorMax = Vector2.zero;
        panel.pivot = new Vector2(0f, 1f);
        panel.localScale = new Vector3(sx, sy, 1f);
        panel.sizeDelta = new Vector2(width, 100f);
        ScrollRect scroll = panel.GetComponent<ScrollRect>();
        Transform bgNode = panel.Find("BG");
        Image frame = bgNode != null ? bgNode.GetComponent<Image>() : null;
        if (scroll == null || scroll.viewport == null || scroll.content == null ||
            frame == null || frame.sprite == null)
        {
            Debug.LogWarning("[CustomDropdown] Template thiếu BG hoặc ScrollRect.");
            Close();
            return;
        }

        // Template's BG is an actual gold frame. Keep its authored sprite and
        // 9-slice configuration, but anchor it to the popup itself.
        Stretch(frame.rectTransform, 0f, 0f, 0f, 0f);
        frame.rectTransform.SetAsFirstSibling();
        frame.color = Color.white;
        frame.raycastTarget = true;
        frame.preserveAspect = false;
        frame.fillCenter = true;
        Image rootImage = panel.GetComponent<Image>();
        if (rootImage != null) rootImage.color = Color.clear;

        float padLeft = 10f, padRight = 10f, padTop = 10f, padBottom = 10f;
        if (frame.type == Image.Type.Sliced)
        {
            Vector4 border = frame.sprite.border;
            float units = Mathf.Max(0.01f, frame.pixelsPerUnit * frame.pixelsPerUnitMultiplier);
            float largest = Mathf.Max(Mathf.Max(border.x, border.z), Mathf.Max(border.y, border.w));
            // Retain the original nine-slice when practical. Cap the border only
            // if the source artwork would otherwise consume the entire viewport.
            if (largest / units > 18f)
            {
                frame.pixelsPerUnitMultiplier *= largest / (units * 18f);
                units = Mathf.Max(0.01f, frame.pixelsPerUnit * frame.pixelsPerUnitMultiplier);
            }
            padLeft = Mathf.Max(10f, border.x / units + 3f);
            padRight = Mathf.Max(10f, border.z / units + 3f);
            padTop = Mathf.Max(10f, border.w / units + 3f);
            padBottom = Mathf.Max(10f, border.y / units + 3f);
        }

        RectTransform viewport = scroll.viewport;
        RectTransform content = scroll.content;
        // We position only the dynamic rows; disable conflicting auto layout on the clone.
        foreach (LayoutGroup layout in content.GetComponents<LayoutGroup>())
            layout.enabled = false;
        foreach (ContentSizeFitter fitter in content.GetComponents<ContentSizeFitter>())
            fitter.enabled = false;
        foreach (Transform item in content)
        {
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }
        Image viewportImage = viewport.GetComponent<Image>();
        if (viewportImage != null)
        {
            viewportImage.color = Color.clear;
            viewportImage.raycastTarget = true;
        }
        Mask oldMask = viewport.GetComponent<Mask>();
        if (oldMask != null) oldMask.enabled = false;
        if (viewport.GetComponent<RectMask2D>() == null)
            viewport.gameObject.AddComponent<RectMask2D>();

        // Open over the source field rather than above/below with a gap.
        // Use the authored Template height as a maximum, shrink for short lists.
        float cap = Mathf.Max(sourceRect.rect.height, source.template.rect.height);
        // Keep a shared compact upper bound even for the taller motive template.
        cap = Mathf.Min(cap, 150f);
        float below = Mathf.Max(0f, topRight.y - area.yMin - safe) / sy;
        float above = Mathf.Max(0f, area.yMax - safe - bottomLeft.y) / sy;
        float innerWidth = Mathf.Max(1f, width - padLeft - padRight);
        TMP_Text measuring = CreateLabel("Measure", overlayRect);
        measuring.color = Color.clear;
        List<float> heights = MeasureRows(measuring, innerWidth);
        float total = TotalHeight(heights);
        float desired = total + padTop + padBottom;
        float requested = Mathf.Min(cap, desired);
        bool openDown = requested <= below || (requested > above && below >= above);
        float available = Mathf.Min(cap, openDown ? below : above);
        if (available < padTop + padBottom + 22f)
            available = Mathf.Min(cap, (area.height - 2f * safe) / sy);
        bool needsScroll = desired > available + 0.01f;
        Scrollbar bar = scroll.verticalScrollbar;
        float scrollWidth = needsScroll && bar != null ? ScrollSpace : 0f;
        if (scrollWidth > 0f)
        {
            innerWidth = Mathf.Max(1f, width - padLeft - padRight - scrollWidth);
            heights = MeasureRows(measuring, innerWidth);
            total = TotalHeight(heights);
            desired = total + padTop + padBottom;
        }
        measuring.gameObject.SetActive(false);
        Destroy(measuring.gameObject);
        float height = Mathf.Min(available, Mathf.Max(sourceRect.rect.height, desired));
        if (height <= padTop + padBottom + 1f)
        {
            Close();
            return;
        }

        float panelX = Mathf.Clamp(bottomLeft.x, area.xMin + safe,
            Mathf.Max(area.xMin + safe, area.xMax - safe - width * sx));
        float panelTop = openDown ? topRight.y : bottomLeft.y + height * sy;
        panelTop = Mathf.Clamp(panelTop, area.yMin + safe + height * sy,
            Mathf.Max(area.yMin + safe + height * sy, area.yMax - safe));
        panel.sizeDelta = new Vector2(width, height);
        panel.anchoredPosition = new Vector2(panelX - area.xMin, panelTop - area.yMin);

        Stretch(viewport, padLeft, padRight + scrollWidth, padTop, padBottom);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, total);
        float y = 0f;
        float selectedTop = 0f, selectedHeight = 0f;
        for (int i = 0; i < heights.Count; i++)
        {
            AddRow(content, i, y, heights[i]);
            if (source.value == i) { selectedTop = y; selectedHeight = heights[i]; }
            y += heights[i] + RowGap;
        }

        scroll.horizontal = false;
        scroll.vertical = needsScroll;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;
        scroll.scrollSensitivity = 26f;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        scroll.verticalScrollbarSpacing = 0f;
        if (bar != null)
        {
            bar.gameObject.SetActive(needsScroll);
            RectTransform track = (RectTransform)bar.transform;
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.offsetMin = new Vector2(-padRight - 9f, padBottom);
            track.offsetMax = new Vector2(-padRight, -padTop);
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.numberOfSteps = 0;
            if (bar.targetGraphic != null)
                bar.targetGraphic.color = new Color32(156, 101, 39, 255);
            Image trackImage = bar.GetComponent<Image>();
            if (trackImage != null) trackImage.color = new Color32(218, 178, 110, 255);
        }
        panel.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        if (needsScroll)
        {
            float viewHeight = height - padTop - padBottom;
            float maxOffset = Mathf.Max(0f, total - viewHeight);
            float offset = Mathf.Clamp(selectedTop + selectedHeight - viewHeight, 0f, maxOffset);
            scroll.verticalNormalizedPosition = maxOffset > 0f ? 1f - offset / maxOffset : 1f;
        }
        else content.anchoredPosition = Vector2.zero;
        canvasSize = area.size;
        opened = this;
    }

    private TMP_Text CreateLabel(string name, Transform parent)
    {
        RectTransform rt = CreateRect(name, parent);
        TextMeshProUGUI text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_Text reference = source.itemText != null ? source.itemText : source.captionText;
        if (reference != null)
        {
            text.font = reference.font;
            if (reference.fontSharedMaterial != null)
                text.fontSharedMaterial = reference.fontSharedMaterial;
        }
        text.color = new Color32(74, 45, 24, 255);
        text.fontSize = 14f;
        text.enableAutoSizing = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.richText = false;
        text.margin = Vector4.zero;
        text.raycastTarget = false;
        return text;
    }

    private List<float> MeasureRows(TMP_Text measure, float width)
    {
        List<float> result = new List<float>(source.options.Count);
        float textWidth = Mathf.Max(1f, width - TextLeft - TextRight);
        for (int i = 0; i < source.options.Count; i++)
        {
            string label = source.options[i].text ?? string.Empty;
            float preferred = measure.GetPreferredValues(label, textWidth, Mathf.Infinity).y;
            if (float.IsNaN(preferred) || float.IsInfinity(preferred)) preferred = 17f;
            result.Add(Mathf.Max(29f, Mathf.Ceil(preferred) + 11f));
        }
        return result;
    }

    private static float TotalHeight(List<float> heights)
    {
        float sum = Mathf.Max(0, heights.Count - 1) * RowGap;
        foreach (float h in heights) sum += h;
        return sum;
    }

    private void AddRow(RectTransform content, int index, float y, float height)
    {
        RectTransform rect = CreateRect("Option_" + index, content);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -y);
        rect.sizeDelta = new Vector2(0f, height);

        bool selected = source.value == index;
        Color tint = index == 0 ? new Color32(239, 211, 158, 255) :
            (index % 2 == 1 ? new Color32(250, 230, 188, 255) : new Color32(241, 216, 168, 255));
        if (selected) tint = new Color32(228, 190, 121, 255);
        Image bg = rect.gameObject.AddComponent<Image>();
        bg.color = tint;
        bg.raycastTarget = true;
        Button row = rect.gameObject.AddComponent<Button>();
        row.targetGraphic = bg;
        row.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = row.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.96f, 0.88f, 1f);
        colors.pressedColor = new Color(0.94f, 0.86f, 0.71f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.07f;
        row.colors = colors;
        Navigation nav = row.navigation;
        nav.mode = Navigation.Mode.None;
        row.navigation = nav;

        // A small gold diamond marks the selected row; no font glyph needed.
        if (selected)
        {
            RectTransform marker = CreateRect("SelectedMark", rect);
            marker.anchorMin = marker.anchorMax = new Vector2(0f, 0.5f);
            marker.pivot = new Vector2(0.5f, 0.5f);
            marker.anchoredPosition = new Vector2(12f, 0f);
            marker.sizeDelta = new Vector2(7f, 7f);
            marker.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image mark = marker.gameObject.AddComponent<Image>();
            mark.color = new Color32(156, 97, 32, 255);
            mark.raycastTarget = false;
        }

        TMP_Text label = CreateLabel("Label", rect);
        Stretch(label.rectTransform, TextLeft, TextRight, 4f, 4f);
        label.text = source.options[index].text ?? string.Empty;
        row.onClick.AddListener(() => Select(index));
    }

    private void Select(int index)
    {
        if (source == null || !source.interactable || index < 0 || index >= source.options.Count)
        {
            Close();
            return;
        }
        Close();
        // TMP_Dropdown.value updates the existing caption and fires the same
        // onValueChanged event already bound by DeductionController.
        source.value = index;
        source.RefreshShownValue();
    }

    private void LateUpdate()
    {
        SyncInteractable();
        if (overlay != null && (source == null || !source.interactable ||
            trigger == null || !trigger.IsInteractable() ||
            canvasRect == null || canvasRect.rect.size != canvasSize))
            Close();
    }

    private void OnDisable() { Close(); }
    private void OnDestroy()
    {
        Close();
        if (grayMaterial != null)
        {
            for (int i = 0; i < fieldImages.Count; i++)
                if (fieldImages[i] != null && fieldImages[i].material == grayMaterial)
                    fieldImages[i].material = fieldMaterials[i];
            Destroy(grayMaterial);
        }
    }

    public void Close()
    {
        if (opened == this) opened = null;
        if (overlay == null) return;
        overlay.SetActive(false); // Remove raycasts immediately, before deferred Destroy.
        Destroy(overlay);
        overlay = null;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;
        return rect;
    }

    private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }
}
